"""Tracker leve com histerese por pessoa.

O detector entrega caixas e o estado bruto "mãos levantadas". O tracker
associa caixas entre frames, confirma uma pessoa após alguns acertos e só
muda o estado de mãos depois de vários frames consecutivos. Isso evita que
uma falha isolada do modelo derrube o gate de participação.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Sequence

from .duel_state import GestureState
from .geometry import (
    Box,
    box_height,
    center_inside,
    iou,
    normalize_box,
)
from .slots import SlotAssigner

ROI = tuple[float, float, float, float]


@dataclass(frozen=True)
class Detection:
    box: Box
    raised: bool = False
    confidence: float = 1.0
    hands_together: bool = False
    arms_extended: bool = False
    # Dados brutos para a gravação local; não vão no protocolo UDP.
    diagnostics: dict | None = None
    keypoints: tuple = ()
    scores: tuple = ()

    def __post_init__(self) -> None:
        object.__setattr__(self, "box", normalize_box(self.box))
        object.__setattr__(self, "raised", bool(self.raised))
        object.__setattr__(self, "confidence", max(0.0, min(1.0, float(self.confidence))))
        object.__setattr__(self, "hands_together", bool(self.hands_together))
        object.__setattr__(self, "arms_extended", bool(self.arms_extended))


@dataclass(frozen=True)
class TrackView:
    id: int
    box: Box
    raised: bool
    confidence: float
    slot: str | None = None
    gesture: str | None = None
    charge: float | None = None
    fire_seq: int | None = None
    fire_charge: float | None = None
    # Flags brutas do frame; vão no protocolo para o treino mostrar o sinal.
    hands_together: bool = False
    arms_extended: bool = False
    diagnostics: dict | None = None
    stale: bool = False

    def to_payload(self) -> dict:
        data = {
            "id": self.id,
            "raised": self.raised,
            "conf": round(self.confidence, 3),
            "box": [round(value, 4) for value in self.box],
        }

        if self.slot is not None:
            data["slot"] = self.slot
        if self.gesture is not None:
            data["gesture"] = self.gesture
        if self.charge is not None:
            data["charge"] = round(max(0.0, min(1.0, float(self.charge))), 3)
        if self.fire_seq is not None:
            data["fire_seq"] = int(self.fire_seq)
        if self.fire_charge is not None:
            data["fire_charge"] = round(
                max(0.0, min(1.0, float(self.fire_charge))), 3
            )

        data["hands_together"] = bool(self.hands_together)
        data["arms_extended"] = bool(self.arms_extended)
        if self.diagnostics is not None:
            data["diag"] = self.diagnostics

        return data


@dataclass(frozen=True)
class Snapshot:
    detected: int
    raised: int
    people: tuple[TrackView, ...] = ()


@dataclass
class _Track:
    id: int
    box: Box
    confidence: float
    hits: int = 1
    misses: int = 0
    raised: bool = False
    raised_on: int = 0
    raised_off: int = 0
    hands_together: bool = False
    arms_extended: bool = False
    diagnostics: dict | None = None
    gesture: "GestureState | None" = field(default=None)

    def observe(self, detection: Detection, raised_on_frames: int, raised_off_frames: int) -> None:
        self.box = detection.box
        self.confidence = detection.confidence
        self.hits += 1
        self.misses = 0
        self.hands_together = detection.hands_together
        self.arms_extended = detection.arms_extended
        self.diagnostics = detection.diagnostics

        if detection.raised:
            self.raised_on += 1
            self.raised_off = 0
        else:
            self.raised_off += 1
            self.raised_on = 0

        if not self.raised and self.raised_on >= raised_on_frames:
            self.raised = True
        elif self.raised and self.raised_off >= raised_off_frames:
            self.raised = False


class Tracker:
    def __init__(
        self,
        *,
        roi: Sequence[float] = (0.0, 0.0, 1.0, 1.0),
        min_box_height: float = 0.06,
        min_confidence: float = 0.35,
        iou_threshold: float = 0.30,
        max_age: int = 5,
        min_hits: int = 3,
        raised_on_frames: int = 3,
        raised_off_frames: int = 5,
        duel_slots: str = "off",
        duel_charge_seconds: float = 2.0,
        duel_charge_decay_per_second: float = 0.15,
        duel_gesture_on_frames: int = 3,
        duel_gesture_off_frames: int = 5,
        duel_fire_hold_seconds: float = 0.4,
        duel_min_charge: float = 0.25,
    ) -> None:
        self.roi: ROI = tuple(float(value) for value in roi)  # type: ignore[assignment]
        self.min_box_height = max(0.0, float(min_box_height))
        self.min_confidence = max(0.0, min(1.0, float(min_confidence)))
        self.iou_threshold = max(0.0, min(1.0, float(iou_threshold)))
        self.max_age = max(0, int(max_age))
        self.min_hits = max(1, int(min_hits))
        self.raised_on_frames = max(1, int(raised_on_frames))
        self.raised_off_frames = max(1, int(raised_off_frames))

        self.duel_slots = (duel_slots or "off").lower()
        if self.duel_slots not in {"off", "single", "left_right"}:
            self.duel_slots = "off"
        self._duel_options = {
            "charge_seconds": max(0.1, float(duel_charge_seconds)),
            "decay_per_second": max(0.0, float(duel_charge_decay_per_second)),
            "on_frames": max(1, int(duel_gesture_on_frames)),
            "off_frames": max(1, int(duel_gesture_off_frames)),
            "fire_hold_seconds": max(0.0, float(duel_fire_hold_seconds)),
            "min_charge": max(0.0, min(1.0, float(duel_min_charge))),
        }
        self._slot_assigner = SlotAssigner(self.duel_slots, roi=self.roi)

        self._tracks: list[_Track] = []
        self._next_id = 1

    def reset(self) -> None:
        self._tracks.clear()
        self._next_id = 1
        self._slot_assigner.reset()

    def set_roi(self, roi: Sequence[float]) -> None:
        self.roi = tuple(float(value) for value in roi)  # type: ignore[assignment]
        self._slot_assigner.set_roi(self.roi)

    def update(self, detections: Sequence[Detection], dt: float = 1.0 / 12.0) -> Snapshot:
        eligible = [detection for detection in detections if self._eligible(detection)]

        matches, unmatched = self._match(eligible)

        matched_ids = {track.id for track, _detection in matches}

        for track, detection in matches:
            track.observe(
                detection,
                self.raised_on_frames,
                self.raised_off_frames,
            )
            if track.gesture is not None:
                track.gesture.update(
                    detection.hands_together,
                    detection.arms_extended,
                    dt,
                )

        for track in self._tracks:
            if track.id not in matched_ids:
                track.misses += 1
                track.hands_together = False
                track.arms_extended = False
                if track.gesture is not None:
                    track.gesture.update(False, False, dt)

        for detection in unmatched:
            self._tracks.append(
                _Track(
                    id=self._next_id,
                    box=detection.box,
                    confidence=detection.confidence,
                    raised=detection.raised and self.raised_on_frames <= 1,
                    raised_on=1 if detection.raised else 0,
                    raised_off=0 if detection.raised else 1,
                    hands_together=detection.hands_together,
                    arms_extended=detection.arms_extended,
                    diagnostics=detection.diagnostics,
                    gesture=self._make_gesture(),
                )
            )
            self._next_id += 1

        self._tracks = [track for track in self._tracks if track.misses <= self.max_age]

        return self.snapshot()

    def snapshot(self) -> Snapshot:
        active = [track for track in self._tracks if track.hits >= self.min_hits]
        active.sort(key=lambda track: track.id)

        slot_candidates = [track for track in active if track.misses == 0]
        slots = (
            self._slot_assigner.assign(slot_candidates)
            if self.duel_slots != "off"
            else {}
        )

        people = tuple(
            TrackView(
                id=track.id,
                box=track.box,
                raised=track.raised,
                confidence=track.confidence,
                slot=slots.get(track.id),
                gesture=track.gesture.gesture if track.gesture is not None else None,
                charge=(
                    track.gesture.published_charge if track.gesture is not None else None
                ),
                fire_seq=track.gesture.fire_seq if track.gesture is not None else None,
                fire_charge=(
                    track.gesture.fire_charge if track.gesture is not None else None
                ),
                hands_together=track.hands_together,
                arms_extended=track.arms_extended,
                diagnostics=track.diagnostics,
                stale=track.misses > 0,
            )
            for track in active
        )

        raised = sum(1 for view in people if view.raised)
        return Snapshot(detected=len(people), raised=min(raised, len(people)), people=people)

    def _make_gesture(self) -> "GestureState | None":
        if self.duel_slots == "off":
            return None
        return GestureState(**self._duel_options)

    def _eligible(self, detection: Detection) -> bool:
        if detection.confidence < self.min_confidence:
            return False
        if box_height(detection.box) < self.min_box_height:
            return False
        return center_inside(detection.box, self.roi)

    def _match(
        self,
        detections: Sequence[Detection],
    ) -> tuple[list[tuple[_Track, Detection]], list[Detection]]:
        """Associação gulosa por IoU decrescente."""
        if not self._tracks or not detections:
            return [], list(detections)

        candidates: list[tuple[float, int, int]] = []
        for track_index, track in enumerate(self._tracks):
            for detection_index, detection in enumerate(detections):
                score = iou(track.box, detection.box)
                if score >= self.iou_threshold:
                    candidates.append((score, track_index, detection_index))

        candidates.sort(reverse=True)

        used_tracks: set[int] = set()
        used_detections: set[int] = set()
        matches: list[tuple[_Track, Detection]] = []

        for _score, track_index, detection_index in candidates:
            if track_index in used_tracks or detection_index in used_detections:
                continue
            used_tracks.add(track_index)
            used_detections.add(detection_index)
            matches.append((self._tracks[track_index], detections[detection_index]))

        unmatched = [
            detection
            for index, detection in enumerate(detections)
            if index not in used_detections
        ]

        return matches, unmatched
