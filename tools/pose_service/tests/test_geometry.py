from __future__ import annotations

import unittest

from pose_service.geometry import (
    box_height,
    center_inside,
    iou,
    normalize_box,
    roi_to_box,
)


class GeometryTests(unittest.TestCase):
    def test_iou_of_identical_boxes(self) -> None:
        box = (0.2, 0.3, 0.6, 0.9)
        self.assertAlmostEqual(iou(box, box), 1.0)

    def test_iou_of_disjoint_boxes(self) -> None:
        self.assertEqual(iou((0.0, 0.0, 0.2, 0.2), (0.5, 0.5, 0.8, 0.8)), 0.0)

    def test_iou_of_partial_overlap(self) -> None:
        value = iou((0.0, 0.0, 0.4, 0.4), (0.2, 0.2, 0.6, 0.6))
        self.assertAlmostEqual(value, 0.04 / 0.28, places=6)

    def test_center_inside_roi(self) -> None:
        self.assertTrue(center_inside((0.4, 0.4, 0.6, 0.8), (0.0, 0.0, 0.5, 1.0)))
        self.assertFalse(center_inside((0.6, 0.4, 0.8, 0.8), (0.0, 0.0, 0.5, 1.0)))

    def test_roi_to_box(self) -> None:
        box = roi_to_box((0.1, 0.2, 0.3, 0.4))
        expected = (0.1, 0.2, 0.4, 0.6)
        for value, target in zip(box, expected):
            self.assertAlmostEqual(value, target)

    def test_normalize_box_orders_coordinates_and_clamps(self) -> None:
        self.assertEqual(normalize_box((0.8, 0.9, 0.2, 0.1)), (0.2, 0.1, 0.8, 0.9))
        self.assertEqual(normalize_box((-1.0, -2.0, 2.0, 3.0)), (0.0, 0.0, 1.0, 1.0))

    def test_box_height(self) -> None:
        self.assertAlmostEqual(box_height((0.0, 0.2, 0.5, 0.7)), 0.5)


if __name__ == "__main__":
    unittest.main()
