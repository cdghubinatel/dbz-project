#!/usr/bin/env python3
"""Cria o ambiente Python do serviço de pose sem conflito de OpenCV.

O pacote `rtmlib` declara `opencv-python` e `opencv-contrib-python` ao mesmo
tempo. Os dois instalam o mesmo módulo `cv2` e a mistura remove `cv2.dnn`, que
o rtmlib precisa. Por isso o rtmlib é instalado com `--no-deps` depois das
dependências explícitas em `requirements.txt`.
"""

from __future__ import annotations

import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VENV = ROOT / ".venv"
REQUIREMENTS = ROOT / "requirements.txt"


def run(command: list[str], *, check: bool = True) -> subprocess.CompletedProcess[str]:
    print("+", " ".join(command), flush=True)
    return subprocess.run(command, check=check, text=True)


def venv_python() -> Path:
    if sys.platform == "win32":
        return VENV / "Scripts" / "python.exe"
    return VENV / "bin" / "python"


def module_installed(python: Path, module: str) -> bool:
    result = subprocess.run(
        [
            str(python),
            "-c",
            f"import importlib.metadata as m; m.version({module!r})",
        ],
        capture_output=True,
        text=True,
    )
    return result.returncode == 0


def main() -> int:
    if not REQUIREMENTS.exists():
        print(f"erro: {REQUIREMENTS} não encontrado.", file=sys.stderr)
        return 2

    python = venv_python()

    if not python.exists():
        if shutil.which("uv"):
            run(["uv", "venv", str(VENV)])
        else:
            run([sys.executable, "-m", "venv", str(VENV)])

    if not python.exists():
        print(f"erro: não foi possível criar o ambiente em {VENV}.", file=sys.stderr)
        return 2

    if shutil.which("uv"):
        pip = ["uv", "pip", "install", "--python", str(python)]
    else:
        pip = [str(python), "-m", "pip", "install"]

    if module_installed(python, "opencv-python"):
        print(
            "OpenCV duplicado encontrado; removendo opencv-python e "
            "opencv-contrib-python antes de reinstalar apenas o contrib.",
            flush=True,
        )
        run(pip + ["uninstall", "opencv-python", "opencv-contrib-python"], check=False)

    run(pip + ["-r", str(REQUIREMENTS)])
    run(pip + ["--no-deps", "rtmlib>=0.0.16"])

    check = subprocess.run(
        [
            str(python),
            "-c",
            "import cv2, rtmlib; assert hasattr(cv2, 'dnn'); "
            "print('OpenCV', cv2.__version__, 'ok'); print('rtmlib ok')",
        ],
        text=True,
    )

    if check.returncode != 0:
        print(
            "erro: o ambiente foi criado, mas cv2/rtmlib não carregaram. "
            "Remova .venv e execute este script novamente.",
            file=sys.stderr,
        )
        return 2

    print(f"\nAmbiente pronto em {VENV}")
    print(f"Use: {python} tools/run_pose_service.py --source camera --detector pose")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
