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

    def test_hands_on_the_sides_of_the_hips_charge(self) -> None:
        # Pose natural de Kamehameha: mãos nas laterais do quadril, cotovelos
        # dobrados para fora. Antes o spread de 0,35 rejeitava essa pose.
        keypoints, scores = pose(
            left_elbow=(0.32, 0.48),
            right_elbow=(0.68, 0.48),
            left_wrist=(0.35, 0.55),
            right_wrist=(0.65, 0.55),
        )

        self.assertTrue(hands_together(keypoints, scores, THRESHOLD))
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "charging")

    def test_cropped_legs_do_not_break_the_charge_pose(self) -> None:
        # Webcam de mesa costuma cortar as pernas. A escala não pode ser a
        # altura visível (que encolhe e rejeita o gesto), e sim o tronco.
        keypoints, scores = pose(
            left_elbow=(0.32, 0.48),
            right_elbow=(0.68, 0.48),
            left_wrist=(0.35, 0.55),
            right_wrist=(0.65, 0.55),
        )
        for index in (13, 14, 15, 16):
            keypoints[index] = (0.0, 0.0)
            scores[index] = 0.0

        self.assertTrue(hands_together(keypoints, scores, THRESHOLD))
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "charging")

    def test_cropped_legs_do_not_break_the_fire_pose(self) -> None:
        keypoints, scores = pose(
            left_elbow=(0.30, 0.45),
            right_elbow=(0.70, 0.45),
            left_wrist=(0.05, 0.45),
            right_wrist=(0.95, 0.45),
        )
        for index in (13, 14, 15, 16):
            keypoints[index] = (0.0, 0.0)
            scores[index] = 0.0

        self.assertTrue(arms_extended(keypoints, scores, THRESHOLD))
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "firing")

    def test_hanging_arms_do_not_charge(self) -> None:
        # Braços caídos: punhos perto do quadril, mas cotovelos retos. O ângulo
        # do cotovelo separa essa pose da carga.
        keypoints, scores = pose(
            left_elbow=(0.43, 0.50),
            right_elbow=(0.57, 0.50),
            left_wrist=(0.40, 0.65),
            right_wrist=(0.60, 0.65),
        )

        self.assertFalse(hands_together(keypoints, scores, THRESHOLD))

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

    def test_open_arms_at_realistic_length_fire(self) -> None:
        # Comprimento real de braço (~0.32 da altura): o teste antigo usava um
        # alcance anatomicamente impossível e mascarava a regressão.
        keypoints, scores = pose(
            left_elbow=(0.338, 0.35),
            right_elbow=(0.662, 0.35),
            left_wrist=(0.226, 0.35),
            right_wrist=(0.774, 0.35),
        )

        self.assertTrue(arms_extended(keypoints, scores, THRESHOLD))
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "firing")

    def test_arms_pushed_toward_camera_fire(self) -> None:
        # Braços apontando para a câmera: os punhos se projetam perto do corpo,
        # então a separação 2D não pode ser o critério principal.
        keypoints, scores = pose(
            left_elbow=(0.455, 0.385),
            right_elbow=(0.545, 0.385),
            left_wrist=(0.46, 0.42),
            right_wrist=(0.54, 0.42),
        )

        self.assertTrue(arms_extended(keypoints, scores, THRESHOLD))
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "firing")

    def test_hands_well_above_shoulders_fire(self) -> None:
        # O fallback de "mãos altas" precisa valer mesmo quando os punhos
        # estão acima da faixa de altura usada pelos braços estendidos.
        keypoints, scores = pose(
            left_elbow=(0.40, 0.30),
            right_elbow=(0.60, 0.30),
            left_wrist=(0.34, 0.15),
            right_wrist=(0.66, 0.15),
        )

        self.assertTrue(arms_extended(keypoints, scores, THRESHOLD))
        self.assertEqual(classify_gesture(keypoints, scores, THRESHOLD), "firing")

    def test_relaxed_arms_below_chest_are_idle(self) -> None:
        keypoints, scores = pose(
            left_elbow=(0.44, 0.48),
            right_elbow=(0.56, 0.48),
            left_wrist=(0.42, 0.58),
            right_wrist=(0.58, 0.58),
        )

        # Guarda contra afrouxar demais: braços caídos não podem virar disparo.
        self.assertFalse(arms_extended(keypoints, scores, THRESHOLD))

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
