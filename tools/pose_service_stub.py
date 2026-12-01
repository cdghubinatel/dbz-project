#!/usr/bin/env python3
"""Stub mínimo do protocolo de pose, sem dependências externas.

Envia contagens fixas ou variáveis para 127.0.0.1:5005 a ~12 fps. Serve para
um teste rápido de UDP/HUD. O serviço completo, com câmera, ROI, tracker e
replay, fica em `tools/pose_service/` e é executado por
`tools/run_pose_service.py`.
"""

import argparse
import json
import math
import socket
import time


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=5005)
    parser.add_argument("--fps", type=float, default=12.0)
    parser.add_argument("--detected", type=int, default=30)
    parser.add_argument("--raised", type=int, default=22)
    parser.add_argument("--status", default="ok")
    parser.add_argument(
        "--vary",
        action="store_true",
        help="Varia a contagem de mãos levantadas com uma senoide.",
    )
    args = parser.parse_args()

    interval = 1.0 / max(args.fps, 1.0)
    seq = 0
    start = time.monotonic()

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    print(
        f"Pose stub enviando para {args.host}:{args.port} "
        f"({args.detected} detectadas, {args.raised} levantadas, {args.fps:.1f} fps)"
    )

    try:
        while True:
            raised = args.raised

            if args.vary:
                wave = 0.5 + 0.5 * math.sin((time.monotonic() - start) * 0.6)
                raised = int(round(args.detected * (0.35 + 0.55 * wave)))

            payload = {
                "v": 1,
                "seq": seq,
                "status": args.status,
                "detected": args.detected,
                "raised": max(0, min(raised, args.detected)),
                "fps": args.fps,
            }

            sock.sendto(
                json.dumps(payload, separators=(",", ":")).encode("utf-8"),
                (args.host, args.port),
            )

            seq += 1
            time.sleep(interval)
    except KeyboardInterrupt:
        pass
    finally:
        sock.close()
        print("Pose stub encerrado.")


if __name__ == "__main__":
    main()
