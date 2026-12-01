#!/usr/bin/env python3
"""Supervisor do totem: serviço de pose + Godot com watchdog e logs rotativos.

Uso típico no totem:

    python3 tools/run_totem.py

O script:
1. sobe o serviço de pose usando o Python do `.venv`;
2. espera a API de controle responder;
3. abre o Godot com `--kiosk`;
4. monitora o serviço e o reinicia se ele travar, cair ou ficar offline;
5. grava logs com rotação em `logs/`.

Para desenvolvimento, use `--no-godot` ou `--windowed`.
"""

from __future__ import annotations

import argparse
import json
import logging
import os
import shutil
import signal
import subprocess
import sys
import threading
import time
from logging.handlers import RotatingFileHandler
from pathlib import Path
from typing import Any
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[1]
STOP = threading.Event()


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Sobe e supervisiona o serviço de pose e o jogo no totem."
    )

    parser.add_argument("--project", default=str(ROOT), help="Diretório do projeto Godot.")
    parser.add_argument("--godot", help="Caminho do executável do Godot. Padrão: GODOT_BIN ou PATH.")
    parser.add_argument("--no-godot", action="store_true", help="Sobe apenas o serviço de pose.")
    parser.add_argument("--windowed", action="store_true", help="Abre o Godot sem --kiosk.")
    parser.add_argument("--godot-arg", action="append", default=[], help="Argumento extra para o Godot (repetível).")

    parser.add_argument("--source", default="camera", choices=["camera", "video", "none"])
    parser.add_argument("--detector", default="pose", choices=["pose", "null", "replay"])
    parser.add_argument("--pose-port", type=int, default=5005, help="Porta UDP consumida pelo jogo.")
    parser.add_argument("--control-port", type=int, default=5006, help="Porta HTTP da API de controle.")
    parser.add_argument("--config", help="Caminho do JSON de configuração do serviço.")
    parser.add_argument(
        "--service-arg",
        action="append",
        default=[],
        help="Argumento extra para tools/run_pose_service.py (repetível).",
    )

    parser.add_argument("--health-interval", type=float, default=2.0)
    parser.add_argument("--health-timeout", type=float, default=8.0)
    parser.add_argument("--offline-restart-after", type=float, default=30.0)
    parser.add_argument("--startup-timeout", type=float, default=30.0)
    parser.add_argument("--restart-delay", type=float, default=3.0)

    parser.add_argument("--log-dir", default=str(ROOT / "logs"))
    parser.add_argument("--log-max-bytes", type=int, default=5_000_000)
    parser.add_argument("--log-backups", type=int, default=3)
    parser.add_argument("--verbose", action="store_true", help="Mostra também os logs dos processos no terminal.")

    return parser.parse_args(argv)


def make_logger(
    name: str,
    path: Path,
    *,
    max_bytes: int,
    backups: int,
    console: bool,
) -> logging.Logger:
    logger = logging.getLogger(name)
    logger.setLevel(logging.INFO)
    logger.propagate = False
    logger.handlers.clear()

    formatter = logging.Formatter("%(asctime)s %(levelname)s %(message)s")

    file_handler = RotatingFileHandler(
        path,
        maxBytes=max(100_000, max_bytes),
        backupCount=max(0, backups),
        encoding="utf-8",
    )
    file_handler.setFormatter(formatter)
    logger.addHandler(file_handler)

    if console:
        console_handler = logging.StreamHandler()
        console_handler.setFormatter(formatter)
        logger.addHandler(console_handler)

    return logger


def find_godot(explicit: str | None) -> str | None:
    candidates = [
        explicit,
        os.environ.get("GODOT_BIN"),
        shutil.which("godot"),
        shutil.which("godot4"),
        str(
            Path.home()
            / "Godot_v4.7.2-stable_mono_linux_x86_64"
            / "Godot_v4.7.2-stable_mono_linux.x86_64"
        ),
        str(
            Path.home()
            / "Godot_v4.7.2-stable_mono_win64"
            / "Godot_v4.7.2-stable_mono_win64.exe"
        ),
    ]

    for candidate in candidates:
        if candidate and Path(candidate).is_file():
            return str(Path(candidate).expanduser())

    return None


def venv_python() -> Path:
    if os.name == "nt":
        return ROOT / ".venv" / "Scripts" / "python.exe"
    return ROOT / ".venv" / "bin" / "python"


def read_status(port: int, timeout: float = 1.5) -> dict[str, Any] | None:
    try:
        with urlopen(f"http://127.0.0.1:{port}/status", timeout=timeout) as response:
            if response.status != 200:
                return None
            return json.loads(response.read().decode("utf-8"))
    except Exception:
        return None


class ChildProcess:
    def __init__(
        self,
        name: str,
        command: list[str],
        logger: logging.Logger,
        *,
        env: dict[str, str] | None = None,
        cwd: Path | None = None,
    ) -> None:
        self.name = name
        self.logger = logger
        self.logger.info("iniciando: %s", " ".join(command))
        self.process = subprocess.Popen(
            command,
            cwd=str(cwd) if cwd else None,
            env=env,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            text=True,
            bufsize=1,
        )

        self._reader = threading.Thread(
            target=self._pump_output,
            name=f"{name}-log",
            daemon=True,
        )
        self._reader.start()

    def _pump_output(self) -> None:
        stream = self.process.stdout
        if stream is None:
            return

        try:
            for line in iter(stream.readline, ""):
                text = line.rstrip()
                if text:
                    self.logger.info(text)
        finally:
            stream.close()

    def poll(self) -> int | None:
        return self.process.poll()

    def stop(self, timeout: float = 8.0) -> None:
        if self.process.poll() is not None:
            return

        self.logger.info("encerrando %s", self.name)
        try:
            self.process.terminate()
        except ProcessLookupError:
            return

        try:
            self.process.wait(timeout=timeout)
        except subprocess.TimeoutExpired:
            self.logger.warning("%s não encerrou; matando", self.name)
            self.process.kill()
            try:
                self.process.wait(timeout=3.0)
            except subprocess.TimeoutExpired:
                pass


class TotemSupervisor:
    def __init__(self, args: argparse.Namespace) -> None:
        self.args = args
        self.project = Path(args.project).expanduser().resolve()
        self.log_dir = Path(args.log_dir).expanduser().resolve()
        self.log_dir.mkdir(parents=True, exist_ok=True)

        options = {
            "max_bytes": args.log_max_bytes,
            "backups": args.log_backups,
        }

        self.log = make_logger(
            "totem",
            self.log_dir / "totem.log",
            console=True,
            **options,
        )
        self.service_log = make_logger(
            "pose",
            self.log_dir / "pose_service.log",
            console=args.verbose,
            **options,
        )
        self.godot_log = make_logger(
            "godot",
            self.log_dir / "godot.log",
            console=args.verbose,
            **options,
        )

        self.service: ChildProcess | None = None
        self.godot: ChildProcess | None = None
        self._last_health_ok = 0.0
        self._offline_since: float | None = None
        self._last_probe = 0.0

    def service_command(self) -> list[str]:
        python = venv_python()
        if not python.is_file():
            raise RuntimeError(
                f"Python do ambiente não encontrado em {python}. "
                "Execute 'python3 tools/setup_pose_env.py'."
            )

        command = [
            str(python),
            str(ROOT / "tools" / "run_pose_service.py"),
            "--source",
            self.args.source,
            "--detector",
            self.args.detector,
            "--port",
            str(self.args.pose_port),
            "--control-port",
            str(self.args.control_port),
        ]

        command.extend(self.args.service_arg)
        return command

    def service_env(self) -> dict[str, str]:
        env = os.environ.copy()
        env["PYTHONUNBUFFERED"] = "1"

        if self.args.config:
            env["GENKI_POSE_CONFIG"] = str(Path(self.args.config).expanduser().resolve())

        return env

    def start_service(self) -> None:
        self.service = ChildProcess(
            "pose",
            self.service_command(),
            self.service_log,
            env=self.service_env(),
            cwd=self.project,
        )
        self._last_health_ok = time.monotonic()
        self._offline_since = None

    def stop_service(self) -> None:
        if self.service is not None:
            self.service.stop()
            self.service = None

    def restart_service(self, reason: str) -> None:
        self.log.warning("reiniciando serviço de pose: %s", reason)
        self.stop_service()

        if STOP.wait(max(0.0, self.args.restart_delay)):
            return

        try:
            self.start_service()
        except Exception as error:
            self.service_log.exception("falha ao reiniciar o serviço: %s", error)

    def wait_service(self) -> bool:
        deadline = time.monotonic() + max(0.0, self.args.startup_timeout)
        self.log.info(
            "aguardando API de controle em 127.0.0.1:%s",
            self.args.control_port,
        )

        while not STOP.is_set() and time.monotonic() < deadline:
            if self.service is not None and self.service.poll() is not None:
                self.log.error("serviço encerrou durante a inicialização")
                return False

            if read_status(self.args.control_port) is not None:
                self.log.info("serviço de pose pronto")
                return True

            STOP.wait(0.4)

        self.log.warning("API de controle não respondeu dentro do tempo limite")
        return False

    def start_godot(self) -> None:
        if self.args.no_godot:
            return

        godot = find_godot(self.args.godot)
        if not godot:
            raise RuntimeError(
                "Godot não encontrado. Use --godot /caminho/para/godot ou defina GODOT_BIN."
            )

        command = [godot, "--path", str(self.project)]
        command.extend(self.args.godot_arg)
        if not self.args.windowed:
            command.extend(["--", "--kiosk"])
        self.godot = ChildProcess(
            "godot",
            command,
            self.godot_log,
            cwd=self.project,
        )

    def check_health(self) -> None:
        now = time.monotonic()
        if now - self._last_probe < max(0.25, self.args.health_interval):
            return

        self._last_probe = now
        status = read_status(self.args.control_port)

        if status is None:
            if now - self._last_health_ok >= max(1.0, self.args.health_timeout):
                self.restart_service("sem resposta da API de controle")
                self._last_health_ok = time.monotonic()
            return

        self._last_health_ok = now
        state = str(status.get("status", "ok"))

        if state != "offline":
            self._offline_since = None
            return

        if self._offline_since is None:
            self._offline_since = now
            self.log.warning("serviço reportou offline; aguardando recuperação")
        elif now - self._offline_since >= max(1.0, self.args.offline_restart_after):
            self.restart_service("status offline persistente")
            self._offline_since = None

    def run(self) -> int:
        try:
            self.start_service()
        except Exception as error:
            self.log.exception("falha ao iniciar o serviço: %s", error)
            return 2

        self.wait_service()

        try:
            self.start_godot()
        except Exception as error:
            self.log.exception("falha ao iniciar o Godot: %s", error)
            self.stop_service()
            return 2

        self.log.info("supervisor em execução; Ctrl+C para encerrar")

        try:
            while not STOP.is_set():
                if self.service is None:
                    STOP.wait(max(0.5, self.args.restart_delay))
                    try:
                        self.start_service()
                    except Exception as error:
                        self.service_log.exception("falha ao iniciar o serviço: %s", error)
                    continue

                if self.service.poll() is not None:
                    self.restart_service(
                        f"processo encerrou com código {self.service.process.returncode}"
                    )

                if self.godot is not None and self.godot.poll() is not None:
                    self.log.info(
                        "Godot encerrou com código %s; supervisor saindo",
                        self.godot.process.returncode,
                    )
                    break

                self.check_health()
                STOP.wait(0.5)
        finally:
            self.shutdown()

        return 0

    def shutdown(self) -> None:
        self.log.info("encerrando supervisor")
        if self.godot is not None:
            self.godot.stop()
            self.godot = None
        self.stop_service()


def install_signal_handlers() -> None:
    def handle(_signum: int, _frame: object) -> None:
        STOP.set()

    for name in ("SIGINT", "SIGTERM"):
        signal_value = getattr(signal, name, None)
        if signal_value is not None:
            try:
                signal.signal(signal_value, handle)
            except (OSError, ValueError):
                pass


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    install_signal_handlers()
    supervisor = TotemSupervisor(args)
    return supervisor.run()


if __name__ == "__main__":
    raise SystemExit(main())
