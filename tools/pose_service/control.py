"""API HTTP local para o menu do jogo controlar câmera e ROI.

O jogo não fala diretamente com OpenCV. A tela de configurações consulta esta
API em ``127.0.0.1:5006`` para listar câmeras, trocar a câmera ativa, definir a
área de participação e abrir a janela de calibração no processo do serviço.

A API escuta apenas no loopback e não envia cabeçalhos CORS: o cliente é o
próprio jogo (Godot), não um navegador. Requisições de outras máquinas ou de
páginas web abertas no totem são recusadas por Host/Content-Type.
"""

from __future__ import annotations

import ipaddress
import json
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from typing import Any
from urllib.parse import urlparse

from .config import ServiceConfig
from .service import PoseService
from .sources import probe_cameras

_MAX_BODY_BYTES = 64 * 1024


class ControlError(RuntimeError):
    """Falha ao iniciar o servidor de controle."""


class ControlServer:
    def __init__(
        self,
        service: PoseService,
        config: ServiceConfig,
        host: str = "127.0.0.1",
        port: int | None = None,
    ) -> None:
        self.service = service
        self.config = config
        self.host = host or "127.0.0.1"
        self.port = int(port if port is not None else config.control_port)
        self._thread: threading.Thread | None = None

        try:
            self._httpd = ThreadingHTTPServer(
                (self.host, self.port),
                _make_handler(service, quiet=config.quiet),
            )
        except OSError as error:
            raise ControlError(
                f"Não foi possível iniciar a API de controle em "
                f"{self.host}:{self.port}: {error}"
            ) from error

        self.port = int(self._httpd.server_address[1])

    @property
    def url(self) -> str:
        return f"http://{self.host}:{self.port}"

    def start(self) -> None:
        if self._thread is not None:
            return
        self._thread = threading.Thread(
            target=self._httpd.serve_forever,
            name="pose-control",
            daemon=True,
        )
        self._thread.start()

    def stop(self) -> None:
        self._httpd.shutdown()
        self._httpd.server_close()
        if self._thread is not None:
            self._thread.join(timeout=2.0)
            self._thread = None

    def __enter__(self) -> "ControlServer":
        self.start()
        return self

    def __exit__(self, *_exc: object) -> None:
        self.stop()


def start_control_server(
    service: PoseService,
    config: ServiceConfig,
) -> ControlServer:
    server = ControlServer(service, config)
    server.start()
    return server


def _make_handler(
    service: PoseService,
    *,
    quiet: bool,
) -> type[BaseHTTPRequestHandler]:
    class Handler(BaseHTTPRequestHandler):
        server_version = "GenkiPoseControl/1.0"

        def log_message(self, format: str, *args: Any) -> None:
            if quiet:
                return

            # O menu consulta /status a cada dois segundos; não poluir o log.
            if "GET" in self.requestline and any(
                route in self.requestline
                for route in ("/status", "/health", "/cameras")
            ):
                return

            super().log_message(format, *args)

        def do_OPTIONS(self) -> None:  # noqa: N802 - assinatura do BaseHTTPRequestHandler
            if not self._host_allowed():
                self._send(403, {"ok": False, "error": "Host não permitido"})
                return
            self._send(204, None)

        def do_GET(self) -> None:  # noqa: N802
            if not self._host_allowed():
                self._send(403, {"ok": False, "error": "Host não permitido"})
                return

            path = urlparse(self.path).path.rstrip("/") or "/"

            if path == "/":
                self._send(
                    200,
                    {
                        "ok": True,
                        "service": "genki-dama-pose",
                        "endpoints": [
                            "GET /status",
                            "GET /health",
                            "GET /cameras",
                            "POST /camera",
                            "POST /roi",
                            "POST /calibrate",
                        ],
                    },
                )
                return

            if path == "/health":
                self._send(
                    200,
                    {
                        "ok": service.status in {"ok", "warming_up", "stale"},
                        "status": service.status,
                        "seq": service.seq,
                    },
                )
                return

            if path == "/status":
                payload = service.info()
                payload["ok"] = True
                self._send(200, payload)
                return

            if path == "/cameras":
                self._send(200, _camera_payload(service))
                return

            if path == "/preview.jpg":
                service.request_preview()
                data = service.preview_bytes()

                if not data:
                    self._send(404, {"ok": False, "error": "preview indisponível"})
                    return

                self._send_bytes(200, "image/jpeg", data)
                return

            self._send(404, {"ok": False, "error": f"rota desconhecida: {path}"})

        def do_POST(self) -> None:  # noqa: N802
            if not self._host_allowed():
                self._send(403, {"ok": False, "error": "Host não permitido"})
                return

            content_type = (
                self.headers.get("Content-Type") or ""
            ).split(";", 1)[0].strip().lower()

            if content_type != "application/json":
                self._send(
                    415,
                    {
                        "ok": False,
                        "error": "Content-Type deve ser application/json",
                    },
                )
                return

            path = urlparse(self.path).path.rstrip("/") or "/"

            try:
                body = self._read_json()
            except ValueError as error:
                self._send(400, {"ok": False, "error": str(error)})
                return

            if path == "/camera":
                self._post_camera(body)
                return

            if path == "/roi":
                self._post_roi(body)
                return

            if path == "/calibrate":
                service.request_calibration()
                self._send(
                    202,
                    {
                        "ok": True,
                        "pending": "calibration",
                        "message": "A janela de calibração abre no próximo frame.",
                    },
                )
                return

            self._send(404, {"ok": False, "error": f"rota desconhecida: {path}"})

        def _post_camera(self, body: dict[str, Any]) -> None:
            raw = body.get("index", body.get("camera_index"))
            try:
                index = int(raw)
            except (TypeError, ValueError):
                self._send(
                    400,
                    {"ok": False, "error": "informe 'index' inteiro da câmera"},
                )
                return

            if index < 0:
                self._send(400, {"ok": False, "error": "índice de câmera inválido"})
                return

            service.request_camera(index)
            self._send(
                202,
                {
                    "ok": True,
                    "pending": "camera",
                    "camera_index": index,
                    "message": "A troca de câmera ocorre no próximo frame.",
                },
            )

        def _post_roi(self, body: dict[str, Any]) -> None:
            raw = body.get("roi")

            if raw is None and all(
                key in body for key in ("x", "y", "width", "height")
            ):
                raw = [body["x"], body["y"], body["width"], body["height"]]

            if not isinstance(raw, (list, tuple)) or len(raw) != 4:
                self._send(
                    400,
                    {
                        "ok": False,
                        "error": "informe 'roi': [x, y, largura, altura]",
                    },
                )
                return

            try:
                roi = ServiceConfig(roi=[float(value) for value in raw]).sanitize().roi
            except (TypeError, ValueError):
                self._send(400, {"ok": False, "error": "ROI inválida"})
                return

            service.request_roi(roi)
            self._send(
                202,
                {
                    "ok": True,
                    "pending": "roi",
                    "roi": [round(value, 4) for value in roi],
                    "message": "A ROI é aplicada no próximo frame.",
                },
            )

        def _read_json(self) -> dict[str, Any]:
            try:
                length = int(self.headers.get("Content-Length") or 0)
            except ValueError as error:
                raise ValueError("Content-Length inválido") from error

            if length <= 0:
                return {}

            if length > _MAX_BODY_BYTES:
                raise ValueError(
                    f"corpo muito grande (máximo {_MAX_BODY_BYTES} bytes)"
                )

            raw = self.rfile.read(length)
            try:
                data = json.loads(raw.decode("utf-8"))
            except (UnicodeDecodeError, json.JSONDecodeError) as error:
                raise ValueError(f"JSON inválido: {error}") from error

            if not isinstance(data, dict):
                raise ValueError("o corpo deve ser um objeto JSON")
            return data

        def _host_allowed(self) -> bool:
            host = (self.headers.get("Host") or "").strip()

            if not host:
                return False

            if host.startswith("["):
                end = host.find("]")
                if end < 0:
                    return False
                host = host[1:end]
            elif host.count(":") == 1:
                host = host.rsplit(":", 1)[0]

            if host.lower() == "localhost":
                return True

            try:
                return ipaddress.ip_address(host).is_loopback
            except ValueError:
                return False

        def _send_bytes(self, status: int, content_type: str, body: bytes) -> None:
            self.send_response(status)
            self.send_header("Content-Type", content_type)
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.send_header("X-Content-Type-Options", "nosniff")
            self.end_headers()
            self.wfile.write(body)

        def _send(self, status: int, payload: dict[str, Any] | None) -> None:
            body = b""
            if payload is not None:
                body = json.dumps(payload, ensure_ascii=False).encode("utf-8")

            self.send_response(status)
            if body:
                self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.send_header("X-Content-Type-Options", "nosniff")
            self.end_headers()

            if body:
                self.wfile.write(body)

    return Handler


def _camera_payload(service: PoseService) -> dict[str, Any]:
    config = service.config
    current = config.camera_index
    exclude = {current} if config.source == "camera" else None

    try:
        indices = probe_cameras(config.camera_scan_max, exclude=exclude)
    except Exception as error:  # backend de vídeo quebrado não derruba a API
        return {
            "ok": False,
            "current": current,
            "cameras": [],
            "error": f"falha ao procurar câmeras: {error}",
        }

    cameras = [
        {
            "index": index,
            "label": f"Câmera {index}",
            "current": index == current,
        }
        for index in indices
    ]

    return {
        "ok": True,
        "current": current,
        "cameras": cameras,
    }
