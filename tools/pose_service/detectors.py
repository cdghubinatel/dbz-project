"""Detectores de pessoas com as mãos levantadas.

O contrato é deliberadamente pequeno: o detector recebe um frame e devolve
caixas normalizadas com um estado booleano `raised`. Câmera, ROI, tracker,
histerese e protocolo ficam no serviço.

Hoje existem dois detectores:

- `replay`: gera caixas sintéticas a partir de um replay JSON (valida o
  pipeline inteiro sem câmera nem modelo);
- `null`: não detecta nada (útil para testar câmera/preview).

O detector real (modelo de pose, detector de duas classes ou classificador de
crop) entra como um novo módulo que devolve `Detection`, sem alterar o jogo.
"""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any, Protocol

from .config import ServiceConfig, validate_replay_document
from .geometry import Box, roi_to_box
from .tracker import Detection


class DetectorError(RuntimeError):
    """Falha permanente do detector (arquivo ausente, modelo inválido etc.)."""


class Detector(Protocol):
    status: str

    def detect(self, frame: Any, now: float) -> list[Detection]: ...

    def close(self) -> None: ...


class NullDetector:
    def __init__(self) -> None:
        self.status = "ok"

    def detect(self, frame: Any, now: float) -> list[Detection]:
        return []

    def close(self) -> None:
        pass


class ReplayDetector:
    """Simula pessoas em posições fixas a partir de contagens de um replay.

    O objetivo é exercitar ROI, associação, histerese e protocolo com o mesmo
    caminho de código que o detector real usará. As caixas são distribuídas em
    uma grade estável: quando a contagem cresce, novas posições aparecem; quando
    diminui, as posições excedentes desaparecem e expiram no tracker.
    """

    def __init__(self, config: ServiceConfig) -> None:
        path = Path(config.replay_path) if config.replay_path else _default_replay()
        if not path.is_absolute():
            path = (_project_root() / path).resolve()

        try:
            raw = path.read_text(encoding="utf-8")
        except OSError as error:
            raise DetectorError(f"Replay não encontrado: {path}") from error

        try:
            document = json.loads(raw)
        except json.JSONDecodeError as error:
            raise DetectorError(f"Replay inválido em {path}: {error}") from error

        try:
            self.frames = validate_replay_document(document)
        except ValueError as error:
            raise DetectorError(str(error)) from error

        self.path = path
        self.loop = bool(config.replay_loop)
        self.duration = self.frames[-1]["time"]
        self.max_detected = max(frame["detected"] for frame in self.frames)
        self.roi = tuple(float(value) for value in config.roi)
        self.status = "warming_up"

        self._index = 0
        self._slots = _build_slots(self.roi, self.max_detected)

    def detect(self, frame: Any, now: float) -> list[Detection]:
        current = self._frame_at(now)
        self.status = current["status"]

        detected = current["detected"]
        raised = current["raised"]

        if self.status in {"offline", "warming_up"}:
            return []

        people = current.get("people", [])

        detections: list[Detection] = []
        for index in range(min(detected, len(self._slots))):
            flags = people[index] if index < len(people) else {}
            detections.append(
                Detection(
                    box=self._slots[index],
                    raised=index < raised,
                    confidence=0.92,
                    hands_together=bool(flags.get("hands_together", False)),
                    arms_extended=bool(flags.get("arms_extended", False)),
                )
            )

        return detections

    def close(self) -> None:
        pass

    def _frame_at(self, now: float) -> dict:
        if self.loop and self.duration > 0.0:
            position = now % self.duration
        else:
            position = min(max(0.0, now), self.duration)

        while (
            self._index + 1 < len(self.frames)
            and self.frames[self._index + 1]["time"] <= position
        ):
            self._index += 1

        if self.loop and self.duration > 0.0 and position < self.frames[self._index]["time"]:
            self._index = 0

        return self.frames[self._index]


def _build_slots(roi: tuple[float, ...], count: int) -> list[Box]:
    if count <= 0:
        return []

    x1, y1, x2, y2 = roi_to_box(roi)
    width = max(0.0, x2 - x1)
    height = max(0.0, y2 - y1)

    columns = max(1, math.ceil(math.sqrt(count * 1.4)))
    rows = max(1, math.ceil(count / columns))

    cell_width = width / columns
    cell_height = height / rows
    box_width = max(0.02, cell_width * 0.50)
    box_height = max(0.07, cell_height * 0.72)

    slots: list[Box] = []
    for index in range(count):
        column = index % columns
        row = index // columns
        center_x = x1 + (column + 0.5) * cell_width
        center_y = y1 + (row + 0.5) * cell_height
        slots.append(
            (
                center_x - box_width * 0.5,
                center_y - box_height * 0.5,
                center_x + box_width * 0.5,
                center_y + box_height * 0.5,
            )
        )

    return slots


def _project_root() -> Path:
    return Path(__file__).resolve().parents[2]


def _default_replay() -> Path:
    return _project_root() / "replays" / "participation_demo.json"


def create_detector(config: ServiceConfig) -> Detector:
    name = config.detector.lower()
    if name == "replay":
        return ReplayDetector(config)
    if name == "null":
        return NullDetector()
    if name == "pose":
        from .pose import PoseDetector

        return PoseDetector(config)
    raise DetectorError(
        f"Detector desconhecido: {config.detector!r}. "
        "Use 'replay', 'null' ou 'pose'."
    )
