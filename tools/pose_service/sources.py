"""Fontes de frames: câmera, arquivo de vídeo ou nenhuma.

OpenCV é importado de forma opcional. O detector de replay e os testes rodam
sem OpenCV; só câmera, vídeo e preview exigem `opencv-python`.
"""

from __future__ import annotations

import os
import time
from typing import Any, Protocol

from .config import ServiceConfig

try:  # pragma: no cover - depende do ambiente
    import cv2  # type: ignore
except ImportError:  # pragma: no cover
    cv2 = None  # type: ignore

HAS_OPENCV = cv2 is not None

OPENCV_HINT = (
    "OpenCV não instalado. Crie o ambiente do projeto com:\n"
    "  python3 tools/setup_pose_env.py\n"
    "  source .venv/bin/activate\n"
    "Ou execute diretamente com .venv/bin/python."
)


class SourceError(RuntimeError):
    """Falha temporária/permanente de captura."""


class FrameSource(Protocol):
    description: str

    def read(self) -> tuple[Any, float]: ...

    def close(self) -> None: ...


class NullSource:
    """Fonte sem frames; usada com o detector de replay."""

    description = "sem captura (replay sintético)"

    def read(self) -> tuple[Any, float]:
        return None, time.monotonic()

    def close(self) -> None:
        pass


class CameraSource:
    def __init__(self, config: ServiceConfig) -> None:
        if cv2 is None:
            raise SourceError(OPENCV_HINT)

        self.index = max(0, int(config.camera_index))
        self.width = int(config.width)
        self.height = int(config.height)
        self.description = f"câmera {self.index} ({self.width}x{self.height})"
        self._capture = None
        self._last_open_attempt = -1e9
        self._open()

    def _open(self) -> None:
        self._last_open_attempt = time.monotonic()
        capture = cv2.VideoCapture(self.index)
        if not capture or not capture.isOpened():
            if capture:
                capture.release()
            raise SourceError(f"Não foi possível abrir a câmera {self.index}.")

        capture.set(cv2.CAP_PROP_FRAME_WIDTH, self.width)
        capture.set(cv2.CAP_PROP_FRAME_HEIGHT, self.height)
        capture.set(cv2.CAP_PROP_BUFFERSIZE, 1)
        self._capture = capture

    def read(self) -> tuple[Any, float]:
        if self._capture is None:
            if time.monotonic() - self._last_open_attempt < 1.0:
                raise SourceError(f"Câmera {self.index} indisponível.")
            self._open()

        ok, frame = self._capture.read()
        if not ok or frame is None:
            self.close()
            raise SourceError(f"Falha ao ler a câmera {self.index}.")

        return frame, time.monotonic()

    def close(self) -> None:
        if self._capture is not None:
            self._capture.release()
            self._capture = None


class VideoSource:
    def __init__(self, config: ServiceConfig) -> None:
        if cv2 is None:
            raise SourceError(OPENCV_HINT)

        if not config.video_path:
            raise SourceError("Informe --video para usar a fonte de vídeo.")

        self.path = config.video_path
        self.loop = True
        self.description = f"vídeo {self.path}"
        self._capture = cv2.VideoCapture(self.path)
        if not self._capture or not self._capture.isOpened():
            if self._capture:
                self._capture.release()
            raise SourceError(f"Não foi possível abrir o vídeo: {self.path}")

    def read(self) -> tuple[Any, float]:
        ok, frame = self._capture.read()
        if ok and frame is not None:
            return frame, time.monotonic()

        if self.loop:
            self._capture.set(cv2.CAP_PROP_POS_FRAMES, 0)
            ok, frame = self._capture.read()
            if ok and frame is not None:
                return frame, time.monotonic()

        raise SourceError(f"Fim ou falha de leitura do vídeo: {self.path}")

    def close(self) -> None:
        if self._capture is not None:
            self._capture.release()
            self._capture = None


def create_source(config: ServiceConfig) -> FrameSource:
    if config.source == "none":
        return NullSource()
    if config.source == "video":
        return VideoSource(config)
    return CameraSource(config)


def probe_cameras(max_index: int = 8, exclude: set[int] | None = None) -> list[int]:
    """Lista índices de câmera que abrem e entregam pelo menos um frame."""
    if cv2 is None:
        return []

    exclude = exclude or set()
    found: list[int] = []
    consecutive_failures = 0

    for index in range(max(0, max_index) + 1):
        if index in exclude:
            found.append(index)
            continue

        # No Linux, verifica se /dev/videoN existe antes de tentar abrir
        # Evita warnings do OpenCV para dispositivos inexistentes
        device_path = f"/dev/video{index}"
        if not os.path.exists(device_path):
            consecutive_failures += 1
            if consecutive_failures >= 3:
                break
            continue

        capture = cv2.VideoCapture(index)
        try:
            if capture and capture.isOpened():
                ok, frame = capture.read()
                if ok and frame is not None:
                    found.append(index)
                    consecutive_failures = 0
                    continue
        finally:
            if capture:
                capture.release()

        consecutive_failures += 1
        # Para após 3 falhas consecutivas para não tentar índices inexistentes
        # (3 permite gaps pequenos como câmera 0 e 3 sem a 1 e 2)
        if consecutive_failures >= 3:
            break

    return found
