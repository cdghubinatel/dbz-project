from __future__ import annotations

import unittest

from pose_service.gesture import classify_gesture, hands_together, arms_extended

THRESHOLD = 0.3


def pose(
    *,
    left_shoulder=(0.45, 0.35),
    right_shoulder=(0.55, 0.35),
    left_elbow=(0.40, 0.48),
    right_elbow=(0.60, 0.48),
    left_wrist=(0.45, 0.55),
    right_wrist=(0.55, 0.55),
    left_hip=(0.47, 0.60),
    right_hip=(0.53, 0.60),
    left_ankle=(0.47, 0.90),
    right_ankle=(0.53, 0.90),
):
    keypoints = [(0.0, 0.0) for _ in range(17)]
    scores = [0.0 for _ in range(17)]

    def put(index, point):
        keypoints[index] = point
        scores[index] = 0.9

    put(0, (0.5, 0.20))  # nariz
    put(5, left_shoulder)
    put(6, right_shoulder)
    put(7, left_elbow)
    put(8, right_elbow)
    put(9, left_wrist)
    put(10, right_wrist)
    put(11, left_hip)
    put(12, right_hip)
    put(15, left_ankle)
    put(16, right_ankle)

    return keypoints, scores


class GestureGeometryTests(unittest.TestCase):
    def test_hands_together_detects_charging_pose(self) -> None:
        keypoints, scores = pose()
        self.assertTrue(hands_together(keypoints, scores, THRESHOLD))
        self.assertFalse(arms_extended(keypoints, scores, THRESHOLD))
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "charging")

    def test_extended_arms_detect_firing_pose(self) -> None:
        keypoints, scores = pose(
            left_elbow=(0.30, 0.35),
            right_elbow=(0.70, 0.35),
            left_wrist=(0.05, 0.35),
            right_wrist=(0.95, 0.35),
        )
        self.assertFalse(hands_together(keypoints, scores, THRESHOLD))
        self.assertTrue(arms_extended(keypoints, scores, THRESHOLD))
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "firing")

    def test_neutral_pose_is_idle(self) -> None:
        keypoints, scores = pose(
            left_elbow=(0.40, 0.50),
            right_elbow=(0.60, 0.50),
            left_wrist=(0.35, 0.55),
            right_wrist=(0.65, 0.55),
        )
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "idle")

    def test_hands_high_with_forward_arms_fires(self) -> None:
        keypoints, scores = pose(
            left_elbow=(0.42, 0.40),
            right_elbow=(0.58, 0.40),
            left_wrist=(0.36, 0.30),
            right_wrist=(0.64, 0.30),
        )

        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "firing")

    def test_missing_keypoints_are_idle(self) -> None:
        keypoints = [(0.0, 0.0) for _ in range(17)]
        scores = [0.0 for _ in range(17)]
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "idle")

    def test_firing_wins_when_both_rules_match(self) -> None:
        keypoints, scores = pose(
            left_elbow=(0.30, 0.35),
            right_elbow=(0.70, 0.35),
            left_wrist=(0.05, 0.35),
            right_wrist=(0.95, 0.35),
            left_hip=(0.49, 0.38),
            right_hip=(0.51, 0.38),
        )
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "firing")


if __name__ == "__main__":
    unittest.main()
