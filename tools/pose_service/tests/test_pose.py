from __future__ import annotations

import unittest

from pose_service.pose import (
    LEFT_ELBOW,
    LEFT_SHOULDER,
    LEFT_WRIST,
    NOSE,
    RIGHT_ELBOW,
    RIGHT_SHOULDER,
    RIGHT_WRIST,
    hands_raised,
    person_box,
    person_confidence,
    visible_keypoints,
)


def make_person(
    *,
    left_wrist_y: float = 50.0,
    right_wrist_y: float = 150.0,
) -> tuple[list[list[float]], list[float]]:
    keypoints = [[0.0, 0.0] for _ in range(17)]
    scores = [0.0 for _ in range(17)]

    keypoints[NOSE] = [100.0, 40.0]
    scores[NOSE] = 0.9

    keypoints[LEFT_SHOULDER] = [90.0, 100.0]
    keypoints[RIGHT_SHOULDER] = [110.0, 100.0]
    keypoints[LEFT_ELBOW] = [80.0, 130.0]
    keypoints[RIGHT_ELBOW] = [120.0, 130.0]
    keypoints[LEFT_WRIST] = [70.0, left_wrist_y]
    keypoints[RIGHT_WRIST] = [130.0, right_wrist_y]

    for index in (
        LEFT_SHOULDER,
        RIGHT_SHOULDER,
        LEFT_ELBOW,
        RIGHT_ELBOW,
        LEFT_WRIST,
        RIGHT_WRIST,
    ):
        scores[index] = 0.9

    return keypoints, scores


class PoseGeometryTests(unittest.TestCase):
    def test_visible_keypoints_filters_low_score_and_missing(self) -> None:
        keypoints, scores = make_person()
        scores[LEFT_WRIST] = 0.1
        keypoints[RIGHT_WRIST] = [0.0, 0.0]

        points = visible_keypoints(keypoints, scores, threshold=0.3)

        coordinates = {(x, y) for x, y, _score in points}
        self.assertNotIn((70.0, 50.0), coordinates)
        self.assertNotIn((0.0, 0.0), coordinates)
        self.assertIn((90.0, 100.0), coordinates)

    def test_one_hand_above_shoulder_is_enough(self) -> None:
        keypoints, scores = make_person(left_wrist_y=40.0, right_wrist_y=180.0)
        self.assertTrue(hands_raised(keypoints, scores, threshold=0.3, margin=0.05))

    def test_hand_below_shoulder_does_not_count(self) -> None:
        keypoints, scores = make_person(left_wrist_y=120.0, right_wrist_y=150.0)
        self.assertFalse(hands_raised(keypoints, scores, threshold=0.3, margin=0.05))

    def test_hand_raised_but_below_elbow_does_not_count(self) -> None:
        keypoints, scores = make_person(left_wrist_y=140.0, right_wrist_y=180.0)
        self.assertFalse(hands_raised(keypoints, scores, threshold=0.3, margin=0.01))

    def test_person_box_uses_visible_points_with_padding(self) -> None:
        keypoints, scores = make_person()
        box = person_box(keypoints, scores, threshold=0.3, padding=0.0)

        self.assertIsNotNone(box)
        x1, y1, x2, y2 = box  # type: ignore[misc]
        self.assertAlmostEqual(x1, 70.0)
        self.assertAlmostEqual(y1, 40.0)
        self.assertAlmostEqual(x2, 130.0)
        self.assertAlmostEqual(y2, 150.0)

    def test_person_box_needs_at_least_two_points(self) -> None:
        keypoints = [[0.0, 0.0] for _ in range(17)]
        scores = [0.0 for _ in range(17)]
        keypoints[NOSE] = [10.0, 10.0]
        scores[NOSE] = 0.9

        self.assertIsNone(person_box(keypoints, scores, threshold=0.3))

    def test_person_confidence_ignores_hidden_keypoints(self) -> None:
        keypoints, scores = make_person()
        scores[LEFT_WRIST] = 0.0

        confidence = person_confidence(keypoints, scores, threshold=0.3)

        self.assertGreater(confidence, 0.8)
        self.assertLessEqual(confidence, 1.0)


if __name__ == "__main__":
    unittest.main()
