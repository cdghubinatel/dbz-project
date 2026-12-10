"""Gravação local de landmarks em JSONL.

O arquivo é diagnóstico: uma linha de cabeçalho por sessão e uma linha por
frame processado. Não contém imagens, só caixas, keypoints normalizados,
scores e o estado derivado. O limite de tamanho evita que uma sessão longa
encha o disco; ao atingi-lo a gravação para e o treino continua.
"""

from __future__ import annotations

import json
from datetime import datetime
from pathlib import Path
from typing import Any

DEFAULT_MAX_BYTES = 20 * 1024 * 1024


class LandmarkRecorder:
    def __init__(self, path: str | Path, max_bytes: int = DEFAULT_MAX_BYTES) -> None:
        self.path = Path(path)
        self.max_bytes = max(1, int(max_bytes))
        self.status = "on"
        self._written = 0
        self._file = None

        try:
            self.path.parent.mkdir(parents=True, exist_ok=True)
            self._file = self.path.open("w", encoding="utf-8")
        except OSError:
            self.status = "error"
            self._file = None

    def write_header(
        self,
        keypoint_threshold: float,
        min_visible_keypoints: int,
        detector: str,
        created_at: str | None = None,
    ) -> None:
        self._write(
            {
                "v": 1,
                "kind": "header",
                "keypoint_threshold": float(keypoint_threshold),
                "min_visible_keypoints": int(min_visible_keypoints),
                "detector": str(detector),
                "created_at": created_at or datetime.now().isoformat(timespec="seconds"),
            }
        )

    def write_frame(self, line: dict[str, Any]) -> None:
        self._write(line)

    def close(self) -> None:
        self._close_file()

    def _write(self, record: dict[str, Any]) -> None:
        if self.status != "on" or self._file is None:
            return

        try:
            line = json.dumps(record, separators=(",", ":"), ensure_ascii=False) + "\n"
        except (TypeError, ValueError):
            self.fail()
            return

        encoded = line.encode("utf-8")
        if self._written + len(encoded) > self.max_bytes:
            self.status = "full"
            self._close_file()
            return

        try:
            self._file.write(line)
            self._file.flush()
        except OSError:
            self.fail()
            return

        self._written += len(encoded)
        if self._written >= self.max_bytes:
            self.status = "full"
            self._close_file()

    def fail(self) -> None:
        """Marca a gravação como quebrada sem interromper o serviço."""
        self.status = "error"
        self._close_file()

    def _close_file(self) -> None:
        if self._file is None:
            return

        try:
            self._file.close()
        except OSError:
            self.status = "error"
        finally:
            self._file = None
