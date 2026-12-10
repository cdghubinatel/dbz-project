"""Linha de comando do serviço de pose."""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

from .config import ServiceConfig, default_config_path, merge_cli, parse_roi
from .control import ControlError, start_control_server
from .detectors import DetectorError, create_detector
from .protocol import NullSender, UdpSender
from .service import PoseService
from .sources import HAS_OPENCV, OPENCV_HINT, SourceError, create_source


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="run_pose_service",
        description=(
            "Captura pessoas com as mãos levantadas e publica o protocolo UDP "
            "consumido pelo Genki Dama."
        ),
    )

    parser.add_argument("--config", help="Arquivo JSON de configuração.")
    parser.add_argument("--print-config", action="store_true", help="Imprime a configuração efetiva e sai.")
    parser.add_argument("--save-config", help="Salva a configuração efetiva no caminho informado.")

    transport = parser.add_argument_group("transporte")
    transport.add_argument("--host")
    transport.add_argument("--port", type=int)
    transport.add_argument("--fps", type=float)

    capture = parser.add_argument_group("captura")
    capture.add_argument("--source", choices=["camera", "video", "none"])
    capture.add_argument("--camera-index", type=int)
    capture.add_argument("--video")
    capture.add_argument("--width", type=int)
    capture.add_argument("--height", type=int)

    detection = parser.add_argument_group("detecção")
    detection.add_argument("--detector", choices=["replay", "null", "pose"])
    detection.add_argument("--replay", help="Replay JSON para o detector sintético.")
    detection.add_argument("--no-loop", dest="replay_loop", action="store_false", default=None)
    detection.add_argument("--roi", help="Área de participação: x,y,largura,altura (0..1).")
    detection.add_argument("--pose-mode", choices=["lightweight", "balanced", "performance"])
    detection.add_argument("--pose-device", choices=["cpu", "cuda"])
    detection.add_argument("--keypoint-threshold", type=float)
    detection.add_argument("--hand-margin", type=float)
    detection.add_argument("--min-visible-keypoints", type=int)

    tracking = parser.add_argument_group("tracker")
    tracking.add_argument("--min-box-height", type=float)
    tracking.add_argument("--min-confidence", type=float)
    tracking.add_argument("--track-iou", type=float)
    tracking.add_argument("--track-max-age", type=int)
    tracking.add_argument("--track-min-hits", type=int)
    tracking.add_argument("--raised-on", type=int)
    tracking.add_argument("--raised-off", type=int)

    duel = parser.add_argument_group("duelo")
    duel.add_argument("--duel-slots", choices=["off", "single", "left_right"])
    duel.add_argument("--duel-charge-seconds", type=float)
    duel.add_argument("--duel-charge-decay", type=float)
    duel.add_argument("--duel-gesture-on", type=int)
    duel.add_argument("--duel-gesture-off", type=int)
    duel.add_argument("--duel-fire-hold", type=float)
    duel.add_argument("--duel-min-charge", type=float)

    operation = parser.add_argument_group("operação")
    operation.add_argument("--warmup", type=int)
    operation.add_argument("--session-token", help="Token de sessão exigido pelo jogo.")
    operation.add_argument("--no-people", dest="include_people", action="store_false", default=None)
    operation.add_argument("--preview", action="store_true", default=None)
    operation.add_argument("--quiet", action="store_true", default=None)
    operation.add_argument("--duration", type=float, help="Encerra após N segundos.")
    operation.add_argument("--max-frames", type=int, help="Encerra após N pacotes enviados.")
    operation.add_argument("--dry-run", action="store_true", help="Não envia UDP; apenas processa.")
    operation.add_argument(
        "--record-landmarks",
        help="Grava landmarks em JSONL no caminho informado (transiente, não salvo na config).",
    )

    control = parser.add_argument_group("controle")
    control.add_argument("--control-port", type=int, help="Porta da API local do menu.")
    control.add_argument(
        "--no-control",
        dest="control_enabled",
        action="store_false",
        default=None,
        help="Não inicia a API HTTP de controle.",
    )

    return parser


def main(argv: list[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)

    config = ServiceConfig()
    config_path = Path(args.config).expanduser() if args.config else default_config_path()

    if config_path.exists():
        try:
            config = ServiceConfig.load(config_path)
        except (OSError, ValueError) as error:
            print(f"erro: {error}", file=sys.stderr)
            return 2
    elif args.config:
        print(f"erro: configuração não encontrada: {config_path}", file=sys.stderr)
        return 2

    overrides = {
        "host": args.host,
        "port": args.port,
        "fps": args.fps,
        "source": args.source,
        "camera_index": args.camera_index,
        "video_path": args.video,
        "width": args.width,
        "height": args.height,
        "detector": args.detector,
        "replay_path": args.replay,
        "replay_loop": args.replay_loop,
        "pose_mode": args.pose_mode,
        "pose_device": args.pose_device,
        "keypoint_threshold": args.keypoint_threshold,
        "hand_margin": args.hand_margin,
        "min_visible_keypoints": args.min_visible_keypoints,
        "min_box_height": args.min_box_height,
        "min_confidence": args.min_confidence,
        "track_iou": args.track_iou,
        "track_max_age": args.track_max_age,
        "track_min_hits": args.track_min_hits,
        "raised_on_frames": args.raised_on,
        "raised_off_frames": args.raised_off,
        "duel_slots": args.duel_slots,
        "duel_charge_seconds": args.duel_charge_seconds,
        "duel_charge_decay_per_second": args.duel_charge_decay,
        "duel_gesture_on_frames": args.duel_gesture_on,
        "duel_gesture_off_frames": args.duel_gesture_off,
        "duel_fire_hold_seconds": args.duel_fire_hold,
        "duel_min_charge": args.duel_min_charge,
        "warmup_frames": args.warmup,
        "session_token": args.session_token,
        "include_people": args.include_people,
        "preview": args.preview,
        "quiet": args.quiet,
        "control_enabled": args.control_enabled,
        "control_port": args.control_port,
    }

    if args.roi:
        try:
            overrides["roi"] = parse_roi(args.roi)
        except ValueError as error:
            print(f"erro: {error}", file=sys.stderr)
            return 2

    config = merge_cli(config, overrides)

    if args.save_config:
        config.save(args.save_config)

    if args.print_config:
        print(json.dumps(config.to_dict(), indent=2, ensure_ascii=False))
        return 0

    if config.preview and not HAS_OPENCV:
        print(f"erro: --preview exige OpenCV.\n{OPENCV_HINT}", file=sys.stderr)
        return 2

    try:
        source = create_source(config)
        detector = create_detector(config)
    except (SourceError, DetectorError) as error:
        print(f"erro: {error}", file=sys.stderr)
        return 2

    sender = NullSender() if args.dry_run else UdpSender(
        config.host,
        config.port,
        include_people=config.include_people,
    )

    service = PoseService(
        config,
        source,
        detector,
        sender,
        config_path=config_path,
        record_landmarks=args.record_landmarks,
    )

    control = None
    if config.control_enabled:
        try:
            control = start_control_server(service, config)
        except ControlError as error:
            print(f"[pose] aviso: {error}", file=sys.stderr)

    if not config.quiet:
        print(
            f"[pose] fonte={source.description} detector={config.detector} "
            f"roi={config.roi}",
            flush=True,
        )
        target = "dry-run" if args.dry_run else f"{config.host}:{config.port}"
        print(
            f"[pose] enviando para {target} a {config.fps:.1f} fps "
            f"(mín. {config.track_min_hits} acertos, "
            f"histerese {config.raised_on_frames}/{config.raised_off_frames})",
            flush=True,
        )
        if control is not None:
            print(f"[pose] controle em {control.url}", flush=True)
        print("[pose] Ctrl+C para encerrar.", flush=True)

    try:
        stats = service.run(duration=args.duration, max_frames=args.max_frames)
    except KeyboardInterrupt:
        stats = None
    finally:
        if control is not None:
            control.stop()

    if stats is not None and not config.quiet:
        print(
            f"[pose] encerrado: {stats.frames} pacotes em {stats.elapsed:.1f}s "
            f"({stats.fps:.1f} fps), detected={stats.detected} "
            f"raised={stats.raised}, status={stats.status}",
            flush=True,
        )

    return 0


if __name__ == "__main__":  # pragma: no cover
    raise SystemExit(main())
