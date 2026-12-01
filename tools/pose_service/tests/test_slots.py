from __future__ import annotations

import unittest
from dataclasses import dataclass

from pose_service.slots import SlotAssigner


@dataclass(frozen=True)
class Person:
    id: int
    box: tuple[float, float, float, float]
    confidence: float = 0.9


def box(center_x: float, width: float = 0.2, height: float = 0.5):
    return (center_x - width / 2, 0.2, center_x + width / 2, 0.2 + height)


class SlotAssignerTests(unittest.TestCase):
    def test_off_mode_returns_nothing(self) -> None:
        assigner = SlotAssigner("off")
        self.assertEqual(assigner.assign([Person(1, box(0.3))]), {})

    def test_single_picks_largest_track(self) -> None:
        assigner = SlotAssigner("single")
        people = [
            Person(1, box(0.3, width=0.1, height=0.3)),
            Person(2, box(0.7, width=0.3, height=0.8)),
        ]

        self.assertEqual(assigner.assign(people), {2: "center"})

    def test_left_right_assigns_by_side(self) -> None:
        assigner = SlotAssigner("left_right")
        people = [Person(1, box(0.3)), Person(2, box(0.7))]

        self.assertEqual(assigner.assign(people), {1: "left", 2: "right"})

    def test_dead_zone_keeps_previous_side(self) -> None:
        assigner = SlotAssigner("left_right", dead_zone=0.03)
        assigner.assign([Person(1, box(0.40))])

        self.assertEqual(assigner.assign([Person(1, box(0.505))]), {1: "left"})

    def test_only_one_track_per_slot(self) -> None:
        assigner = SlotAssigner("left_right")
        people = [
            Person(1, box(0.20, width=0.1, height=0.3)),
            Person(2, box(0.30, width=0.3, height=0.9)),
            Person(3, box(0.80)),
        ]

        self.assertEqual(assigner.assign(people), {2: "left", 3: "right"})


if __name__ == "__main__":
    unittest.main()
