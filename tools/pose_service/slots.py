"""Atribuição estável de slots (esquerda/direita) para o duelo.

O tracker já garante IDs estáveis; aqui garantimos que cada lado da tela tenha
no máximo um jogador e que uma pessoa parada no centro não fique trocando de
lado a cada frame. Puro: recebe caixas e devolve id → slot.
"""

from __future__ import annotations

from typing import Iterable, Protocol

from .geometry import box_area, box_center


class _Person(Protocol):
    id: int
    box: tuple[float, float, float, float]
    confidence: float


def _score(person: _Person) -> float:
    return box_area(person.box) * max(0.0, min(1.0, float(person.confidence)))


class SlotAssigner:
    def __init__(
        self,
        mode: str = "off",
        dead_zone: float = 0.03,
        roi: tuple[float, float, float, float] = (0.0, 0.0, 1.0, 1.0),
    ) -> None:
        self.mode = (mode or "off").lower()
        if self.mode not in {"off", "single", "left_right"}:
            self.mode = "off"
        self.dead_zone = max(0.0, min(0.49, float(dead_zone)))
        self._last: dict[int, str] = {}
        self.set_roi(roi)

    def set_roi(self, roi: tuple[float, float, float, float]) -> None:
        x, _y, width, _height = (float(value) for value in roi)
        self._split = min(1.0, max(0.0, x + width / 2.0))

    def reset(self) -> None:
        self._last.clear()

    def assign(self, people: Iterable[_Person]) -> dict[int, str]:
        if self.mode == "off":
            return {}

        ranked = sorted(people, key=_score, reverse=True)

        if self.mode == "single":
            if not ranked:
                return {}
            return {ranked[0].id: "center"}

        assigned: dict[int, str] = {}
        for person in ranked:
            slot = self._side(person)
            if slot is None or slot in assigned.values():
                continue
            assigned[person.id] = slot
            self._last[person.id] = slot

        active_ids = {person.id for person in ranked}
        self._last = {
            track_id: slot
            for track_id, slot in self._last.items()
            if track_id in active_ids
        }

        return assigned

    def _side(self, person: _Person) -> str | None:
        center_x, _ = box_center(person.box)

        if center_x < self._split - self.dead_zone:
            return "left"
        if center_x > self._split + self.dead_zone:
            return "right"

        previous = self._last.get(person.id)
        if previous is not None:
            return previous

        return "left" if center_x < self._split else "right"
