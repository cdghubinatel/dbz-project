#!/usr/bin/env python3
"""Calibra a ROI de participação desenhando um retângulo na imagem.

Uso:
    python3 tools/calibrate_roi.py --source camera
    python3 tools/calibrate_roi.py --source video --video clipes/feira.mp4

Controles:
    arrastar  desenha a ROI
    R         limpa a seleção
    Enter     salva a ROI no arquivo de configuração
    Esc/Q     cancela

Com o serviço rodando, prefira o botão de calibração na tela de configurações
do jogo: ele usa o frame da própria câmera do serviço.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from pose_service.config import ServiceConfig, default_config_path  # noqa: E402
from pose_service.roi_calibration import (  # noqa: E402
    CalibrationUnavailable,
    calibrate_roi,
)
from pose_service.sources import HAS_OPENCV, OPENCV_HINT  # noqa: E402

try:  # pragma: no cover - depende do ambiente
    import cv2  # type: ignore
except ImportError:  # pragma: no cover
    cv2 = None  # type: ignore


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Calibra a ROI do serviço de pose.")
    parser.add_argument("--config", help="Arquivo JSON de configuração.")
    parser.add_argument("--source", choices=["camera", "video"], default="camera")
    parser.add_argument("--camera-index", type=int, default=0)
    parser.add_argument("--video")
    args = parser.parse_args(argv)

    if not HAS_OPENCV or cv2 is None:
        print(f"erro: {OPENCV_HINT}", file=sys.stderr)
        return 2

    config_path = Path(args.config) if args.config else default_config_path()
    config = ServiceConfig.load(config_path) if config_path.exists() else ServiceConfig()
    config.source = args.source
    config.camera_index = args.camera_index
    if args.video:
        config.video_path = args.video
        config.source = "video"

    if config.source == "video":
        if not config.video_path:
            print("erro: informe --video.", file=sys.stderr)
            return 2
        capture = cv2.VideoCapture(config.video_path)
    else:
        capture = cv2.VideoCapture(config.camera_index)
        capture.set(cv2.CAP_PROP_FRAME_WIDTH, config.width)
        capture.set(cv2.CAP_PROP_FRAME_HEIGHT, config.height)

    if not capture or not capture.isOpened():
        print("erro: não foi possível abrir a captura.", file=sys.stderr)
        return 2

    ok, frame = capture.read()
    capture.release()

    if not ok or frame is None:
        print("erro: não foi possível ler um frame.", file=sys.stderr)
        return 2

    try:
        roi = calibrate_roi(frame, config.roi)
    except CalibrationUnavailable as error:
        print(f"erro: {error}", file=sys.stderr)
        return 2

    if roi is None:
        print("Calibração cancelada.")
        return 0

    config.roi = roi
    config.sanitize()
    config.save(config_path)
    print(f"ROI salva em {config_path}: {config.roi}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
