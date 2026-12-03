#!/usr/bin/env python3
"""Atalho para executar o pacote pose_service sem instalar nada."""

from __future__ import annotations

import ctypes
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))


def _preload_cuda_libraries() -> None:
    """Carrega as libs CUDA do venv antes do onnxruntime (pip não põe no path)."""
    root = Path(__file__).resolve().parent.parent / ".venv"
    nvidia = list(root.glob("lib/python*/site-packages/nvidia"))
    if not nvidia:
        return

    libraries = sorted(nvidia[0].glob("*/lib/*.so*"))

    for _ in range(3):
        pending = []

        for library in libraries:
            try:
                ctypes.CDLL(str(library), mode=ctypes.RTLD_GLOBAL)
            except OSError:
                pending.append(library)

        if len(pending) == len(libraries):
            break

        libraries = pending


_preload_cuda_libraries()

from pose_service.cli import main  # noqa: E402

if __name__ == "__main__":
    raise SystemExit(main())
