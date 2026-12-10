"""Converte uma gravação de landmarks em fixture de regressão.

A gravação usa frações do frame; o fixture volta para pixels porque a geometria
de gesto trabalha nessa unidade. As expectativas vêm das flags brutas do
detector (`raw`), não do estado pós-histerese do tracker, para o teste isolar a
geometria.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Sequence


def build_fixture(records: Sequence[dict], limit: int = 200) -> dict:
    threshold = 0.3
    frames: list[dict] = []

    for record in records:
        if record.get("kind") == "header":
            threshold = float(record.get("keypoint_threshold", threshold))
            break

    for record in records:
        if record.get("kind") == "header":
            continue
        if len(frames) >= limit:
            break

        width = float(record.get("width", 0.0))
        height = float(record.get("height", 0.0))

        for person in record.get("raw", []):
            keypoints = person.get("keypoints") or []
            scores = person.get("scores") or []
            if not keypoints or len(keypoints) != len(scores):
                continue

            frames.append(
                {
                    "keypoints": [
                        [round(float(x) * width, 2), round(float(y) * height, 2)]
                        for x, y in keypoints
                    ],
                    "scores": [float(score) for score in scores],
                    "expect": {
                        "hands_together": bool(person.get("hands_together", False)),
                        "arms_extended": bool(person.get("arms_extended", False)),
                    },
                }
            )
            if len(frames) >= limit:
                break

    return {"threshold": threshold, "frames": frames}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Converte landmarks JSONL em fixture JSON de regressão."
    )
    parser.add_argument("--input", required=True, help="Gravação JSONL de entrada.")
    parser.add_argument("--output", help="Fixture JSON de saída (padrão: stdout).")
    parser.add_argument("--limit", type=int, default=200, help="Máximo de frames.")
    args = parser.parse_args(argv)

    records = [
        json.loads(line)
        for line in Path(args.input).read_text(encoding="utf-8").splitlines()
        if line.strip()
    ]
    fixture = build_fixture(records, limit=max(1, args.limit))
    text = json.dumps(fixture, indent=2, ensure_ascii=False) + "\n"

    if args.output:
        Path(args.output).write_text(text, encoding="utf-8")
    else:
        sys.stdout.write(text)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
