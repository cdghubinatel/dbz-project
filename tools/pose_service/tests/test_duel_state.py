from __future__ import annotations

import unittest

from pose_service.duel_state import GestureState


def make_state(**overrides) -> GestureState:
    options = {
        "on_frames": 3,
        "off_frames": 5,
        "charge_seconds": 2.0,
        "decay_per_second": 0.15,
        "fire_hold_seconds": 0.4,
        "min_charge": 0.25,
    }
    options.update(overrides)
    return GestureState(**options)


class GestureStateTests(unittest.TestCase):
    def test_extended_arms_fire_once(self) -> None:
        state = make_state()
        state.charge = 1.0

        for _ in range(3):
            state.update(False, True, 0.1)

        self.assertEqual(state.gesture, "firing")
        self.assertEqual(state.fire_seq, 1)

        for _ in range(10):
            state.update(False, True, 0.1)

        self.assertEqual(state.fire_seq, 1)

    def test_charging_accumulates_to_full(self) -> None:
        state = make_state()

        for _ in range(20):
            state.update(True, False, 0.1)

        self.assertGreaterEqual(state.charge, 0.99)

    def test_charge_decays_after_release(self) -> None:
        state = make_state()
        state.charge = 0.8

        state.update(False, False, 1.0)

        self.assertLess(state.charge, 0.8)

    def test_fire_below_minimum_is_fizzle(self) -> None:
        state = make_state()
        state.charge = 0.1

        for _ in range(3):
            state.update(False, True, 0.1)

        self.assertEqual(state.gesture, "fizzle")
        self.assertEqual(state.fire_seq, 0)
        self.assertAlmostEqual(state.to_payload()["fire_charge"], 0.1)

    def test_release_and_extend_fires_again(self) -> None:
        state = make_state()
        state.charge = 1.0

        for _ in range(3):
            state.update(False, True, 0.1)
        self.assertEqual(state.fire_seq, 1)

        for _ in range(6):
            state.update(False, False, 0.1)
        state.charge = 1.0

        for _ in range(3):
            state.update(False, True, 0.1)

        self.assertEqual(state.fire_seq, 2)

    def test_firing_holds_without_flags(self) -> None:
        state = make_state()
        state.charge = 1.0

        for _ in range(3):
            state.update(False, True, 0.1)

        state.update(False, False, 0.2)
        self.assertEqual(state.gesture, "firing")

        state.update(False, False, 0.3)
        self.assertEqual(state.gesture, "idle")

    def test_fire_packet_publishes_used_charge(self) -> None:
        state = make_state()
        state.charge = 0.7

        for _ in range(3):
            state.update(False, True, 0.05)

        payload = state.to_payload()

        self.assertEqual(payload["fire_seq"], 1)
        self.assertAlmostEqual(payload["charge"], 0.7)
        self.assertAlmostEqual(payload["fire_charge"], 0.7)

        # Depois do hold a carga publicada cai a zero, mas a carga do disparo
        # continua disponível para um jogo que só leia o frame seguinte.
        state.update(False, False, 1.0)
        payload = state.to_payload()
        self.assertEqual(payload["gesture"], "idle")
        self.assertAlmostEqual(payload["charge"], 0.0)
        self.assertAlmostEqual(payload["fire_charge"], 0.7)

    def test_payload_shape(self) -> None:
        state = make_state()
        state.charge = 0.42
        for _ in range(3):
            state.update(True, False, 0.0)

        payload = state.to_payload()

        self.assertEqual(payload["gesture"], "charging")
        self.assertAlmostEqual(payload["charge"], 0.42)
        self.assertEqual(payload["fire_seq"], 0)
        self.assertAlmostEqual(payload["fire_charge"], 0.0)


if __name__ == "__main__":
    unittest.main()
