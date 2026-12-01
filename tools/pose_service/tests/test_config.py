from __future__ import annotations

import json
import tempfile
import unittest
from pathlib import Path

from pose_service.config import (
    ServiceConfig,
    parse_roi,
    validate_replay_document,
)


class ConfigTests(unittest.TestCase):
    def test_defaults_are_sane(self) -> None:
        config = ServiceConfig().sanitize()
        self.assertEqual(config.host, "127.0.0.1")
        self.assertEqual(config.port, 5005)
        self.assertEqual(config.detector, "replay")
        self.assertEqual(config.roi, [0.0, 0.0, 1.0, 1.0])

    def test_invalid_values_are_clamped(self) -> None:
        config = ServiceConfig(
            port=99999,
            fps=0.0,
            width=10,
            height=99999,
            roi=[0.8, 0.9, 0.5, 0.5],
            track_iou=3.0,
            min_confidence=-1.0,
            track_min_hits=0,
            raised_on_frames=0,
        ).sanitize()

        self.assertEqual(config.port, 65535)
        self.assertEqual(config.fps, 1.0)
        self.assertEqual(config.width, 160)
        self.assertEqual(config.height, 4320)
        self.assertEqual(config.roi[:2], [0.8, 0.9])
        self.assertAlmostEqual(config.roi[2], 0.2)
        self.assertAlmostEqual(config.roi[3], 0.1)
        self.assertEqual(config.track_iou, 1.0)
        self.assertEqual(config.min_confidence, 0.0)
        self.assertEqual(config.track_min_hits, 1)
        self.assertEqual(config.raised_on_frames, 1)

    def test_unknown_keys_are_ignored(self) -> None:
        config = ServiceConfig.from_dict({"fps": 15, "inexistente": True})
        self.assertEqual(config.fps, 15.0)

    def test_save_and_load_roundtrip(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "pose.json"
            config = ServiceConfig(
                source="camera",
                detector="null",
                roi=[0.1, 0.2, 0.3, 0.4],
                fps=10,
            ).sanitize()
            config.save(path)

            loaded = ServiceConfig.load(path)

            self.assertEqual(loaded.source, "camera")
            self.assertEqual(loaded.detector, "null")
            self.assertEqual(loaded.roi, [0.1, 0.2, 0.3, 0.4])
            self.assertEqual(loaded.fps, 10.0)

    def test_parse_roi(self) -> None:
        self.assertEqual(parse_roi("0,0.1,1,0.8"), [0.0, 0.1, 1.0, 0.8])
        with self.assertRaises(ValueError):
            parse_roi("1,2,3")

    def test_replay_document_is_validated_and_clamped(self) -> None:
        frames = validate_replay_document(
            [
                {"time": 0, "detected": 4, "raised": 9, "status": "OK"},
                {"time": 2.5, "detected": 3, "raised": 1},
            ]
        )
        self.assertEqual(frames[0]["raised"], 4)
        self.assertEqual(frames[0]["status"], "ok")
        self.assertEqual(frames[1]["status"], "ok")

    def test_replay_rejects_out_of_order_times(self) -> None:
        with self.assertRaises(ValueError):
            validate_replay_document(
                [
                    {"time": 2, "detected": 1, "raised": 0},
                    {"time": 1, "detected": 1, "raised": 0},
                ]
            )

    def test_replay_rejects_invalid_status(self) -> None:
        with self.assertRaises(ValueError):
            validate_replay_document(
                [{"time": 0, "detected": 1, "raised": 0, "status": "quebrado"}]
            )


class DuelConfigTests(unittest.TestCase):
    def test_duel_defaults(self) -> None:
        config = ServiceConfig().sanitize()
        self.assertEqual(config.duel_slots, "off")
        self.assertAlmostEqual(config.duel_charge_seconds, 2.0)
        self.assertAlmostEqual(config.duel_charge_decay_per_second, 0.15)
        self.assertEqual(config.duel_gesture_on_frames, 3)
        self.assertEqual(config.duel_gesture_off_frames, 5)
        self.assertAlmostEqual(config.duel_fire_hold_seconds, 0.4)
        self.assertAlmostEqual(config.duel_min_charge, 0.25)

    def test_replay_accepts_people_gesture_flags(self) -> None:
        frames = validate_replay_document(
            [
                {
                    "time": 0,
                    "detected": 2,
                    "raised": 0,
                    "people": [
                        {"hands_together": True},
                        {"arms_extended": True},
                    ],
                }
            ]
        )

        self.assertTrue(frames[0]["people"][0]["hands_together"])
        self.assertFalse(frames[0]["people"][0]["arms_extended"])
        self.assertTrue(frames[0]["people"][1]["arms_extended"])

    def test_duel_values_are_sanitized(self) -> None:
        config = ServiceConfig(
            duel_slots="lado",
            duel_charge_seconds=-1,
            duel_charge_decay_per_second=-2,
            duel_gesture_on_frames=0,
            duel_gesture_off_frames=0,
            duel_fire_hold_seconds=-1,
            duel_min_charge=2,
        ).sanitize()

        self.assertEqual(config.duel_slots, "off")
        self.assertGreater(config.duel_charge_seconds, 0)
        self.assertEqual(config.duel_charge_decay_per_second, 0.0)
        self.assertEqual(config.duel_gesture_on_frames, 1)
        self.assertEqual(config.duel_gesture_off_frames, 1)
        self.assertEqual(config.duel_fire_hold_seconds, 0.0)
        self.assertEqual(config.duel_min_charge, 1.0)


if __name__ == "__main__":
    unittest.main()
