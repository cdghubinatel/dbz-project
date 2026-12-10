from __future__ import annotations

import io
import json
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import patch

from pose_service.config import ServiceConfig
from pose_service.detectors import NullDetector, ReplayDetector
from pose_service.protocol import NullSender, ProtocolFrame
from pose_service.service import PoseService
from pose_service.sources import NullSource, SourceError
from pose_service.tracker import Tracker


class RecordingSender:
    def __init__(self) -> None:
        self.frames: list[ProtocolFrame] = []
        self.closed = False

    def send(self, frame: ProtocolFrame) -> None:
        self.frames.append(frame)

    def close(self) -> None:
        self.closed = True


class FailingSource:
    description = "fonte que falha"

    def read(self):
        raise SourceError("câmera desconectada")

    def close(self) -> None:
        pass


class ExplodingDetector:
    status = "ok"

    def detect(self, frame, now):
        raise RuntimeError("modelo quebrado")

    def close(self) -> None:
        pass


class FakeCameraSource:
    instances: list["FakeCameraSource"] = []

    def __init__(self, config: ServiceConfig) -> None:
        self.config = config
        self.index = config.camera_index
        self.description = f"câmera fake {self.index}"
        self.closed = False
        FakeCameraSource.instances.append(self)

    def read(self):
        return None, 0.0

    def close(self) -> None:
        self.closed = True


class FailingCameraSource:
    def __init__(self, config: ServiceConfig) -> None:
        raise SourceError("câmera ocupada")

    def read(self):
        return None, 0.0

    def close(self) -> None:
        pass


REPLAY = [
    {"time": 0.0, "detected": 4, "raised": 2, "status": "ok"},
    {"time": 1.0, "detected": 6, "raised": 5, "status": "ok"},
    {"time": 2.0, "detected": 6, "raised": 0, "status": "stale"},
    {"time": 3.0, "detected": 0, "raised": 0, "status": "offline"},
    {"time": 4.0, "detected": 5, "raised": 4, "status": "ok"},
]


class ServiceTests(unittest.TestCase):
    def setUp(self) -> None:
        self._directory = tempfile.TemporaryDirectory()
        path = Path(self._directory.name) / "replay.json"
        path.write_text(json.dumps(REPLAY), encoding="utf-8")

        self.config = ServiceConfig(
            source="none",
            detector="replay",
            replay_path=str(path),
            replay_loop=False,
            warmup_frames=0,
            track_min_hits=1,
            raised_on_frames=1,
            raised_off_frames=1,
            quiet=True,
        ).sanitize()

        self.sender = RecordingSender()
        self.service = PoseService(
            self.config,
            NullSource(),
            ReplayDetector(self.config),
            self.sender,
            tracker=Tracker(min_hits=1, raised_on_frames=1, raised_off_frames=1),
        )
        # O serviço usa tempo relativo ao primeiro processamento; fixa a origem.
        self.service.process(0.0)

    def tearDown(self) -> None:
        self._directory.cleanup()

    def test_counts_follow_replay(self) -> None:
        self.service.process(0.0)
        frame = self.service.process(0.1)

        self.assertEqual(frame.status, "ok")
        self.assertEqual(frame.detected, 4)
        self.assertEqual(frame.raised, 2)

        self.service.process(1.1)
        frame = self.service.process(1.2)
        self.assertEqual(frame.detected, 6)
        self.assertEqual(frame.raised, 5)

    def test_stale_keeps_last_counts(self) -> None:
        self.service.process(1.1)
        self.service.process(1.2)
        frame = self.service.process(2.1)

        self.assertEqual(frame.status, "stale")
        self.assertEqual(frame.detected, 6)
        self.assertEqual(frame.raised, 5)
        for person in frame.people:
            self.assertTrue(person.stale)

    def test_offline_zeroes_counts(self) -> None:
        self.service.process(1.1)
        self.service.process(1.2)
        frame = self.service.process(3.1)

        self.assertEqual(frame.status, "offline")
        self.assertEqual(frame.detected, 0)
        self.assertEqual(frame.raised, 0)

    def test_recovers_after_offline(self) -> None:
        self.service.process(3.1)
        self.service.process(4.1)
        frame = self.service.process(4.2)

        self.assertEqual(frame.status, "ok")
        self.assertEqual(frame.detected, 5)
        self.assertEqual(frame.raised, 4)

    def test_source_failure_is_reported_as_offline(self) -> None:
        service = PoseService(
            self.config,
            FailingSource(),
            NullDetector(),
            self.sender,
            tracker=Tracker(min_hits=1),
        )
        frame = service.process(0.0)

        self.assertEqual(frame.status, "offline")
        self.assertEqual(frame.detected, 0)
        self.assertEqual(frame.raised, 0)
        self.assertIsNotNone(service.last_error)

    def test_detector_failure_does_not_crash(self) -> None:
        service = PoseService(
            self.config,
            NullSource(),
            ExplodingDetector(),
            self.sender,
            tracker=Tracker(min_hits=1),
        )
        frame = service.process(0.0)

        self.assertEqual(frame.status, "offline")
        self.assertIn("modelo quebrado", service.last_error or "")

    def test_run_stops_after_max_frames(self) -> None:
        config = ServiceConfig(
            source="none",
            detector="null",
            fps=60,
            warmup_frames=0,
            quiet=True,
        ).sanitize()
        sender = NullSender()
        service = PoseService(config, NullSource(), NullDetector(), sender)

        stats = service.run(max_frames=3)

        self.assertEqual(stats.frames, 3)
        self.assertIsNotNone(sender.last_frame)

    def test_camera_switch_replaces_source_and_persists(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            config_path = Path(directory) / "pose.json"
            config = ServiceConfig(
                source="none",
                detector="null",
                warmup_frames=0,
                quiet=True,
            ).sanitize()
            service = PoseService(
                config,
                NullSource(),
                NullDetector(),
                self.sender,
                tracker=Tracker(min_hits=1),
                config_path=config_path,
            )

            FakeCameraSource.instances.clear()
            with patch("pose_service.service.CameraSource", FakeCameraSource):
                service.request_camera(2)
                service.process(0.0)

            self.assertEqual(service.config.camera_index, 2)
            self.assertEqual(service.config.source, "camera")
            self.assertIsInstance(service.source, FakeCameraSource)
            self.assertEqual(FakeCameraSource.instances[0].index, 2)
            self.assertTrue(config_path.exists())

            saved = ServiceConfig.load(config_path)
            self.assertEqual(saved.camera_index, 2)
            self.assertEqual(saved.source, "camera")

    def test_camera_switch_failure_keeps_current_source(self) -> None:
        config = ServiceConfig(
            source="none",
            detector="null",
            warmup_frames=0,
            quiet=True,
        ).sanitize()
        service = PoseService(
            config,
            NullSource(),
            NullDetector(),
            self.sender,
            tracker=Tracker(min_hits=1),
        )

        with patch("pose_service.service.CameraSource", FailingCameraSource):
            service.request_camera(1)
            frame = service.process(0.0)

        self.assertIsInstance(service.source, NullSource)
        self.assertEqual(service.config.camera_index, 0)
        self.assertIn("câmera ocupada", service.control_error or "")
        self.assertEqual(frame.status, "ok")

    def test_roi_request_updates_config_and_tracker(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            config_path = Path(directory) / "pose.json"
            config = ServiceConfig(
                source="none",
                detector="null",
                warmup_frames=0,
                quiet=True,
            ).sanitize()
            service = PoseService(
                config,
                NullSource(),
                NullDetector(),
                self.sender,
                tracker=Tracker(min_hits=1),
                config_path=config_path,
            )

            service.request_roi([0.1, 0.2, 0.5, 0.5])
            service.process(0.0)

            self.assertEqual(service.config.roi, [0.1, 0.2, 0.5, 0.5])
            self.assertEqual(service.tracker.roi, (0.1, 0.2, 0.5, 0.5))
            self.assertEqual(service.valid_frames, 1)

            saved = ServiceConfig.load(config_path)
            self.assertEqual(saved.roi, [0.1, 0.2, 0.5, 0.5])

    def test_roi_request_is_sanitized(self) -> None:
        config = ServiceConfig(
            source="none",
            detector="null",
            warmup_frames=0,
            quiet=True,
        ).sanitize()
        service = PoseService(
            config,
            NullSource(),
            NullDetector(),
            self.sender,
            tracker=Tracker(min_hits=1),
        )

        service.request_roi([0.8, 0.9, 0.9, 0.9])
        service.process(0.0)

        self.assertAlmostEqual(service.config.roi[2], 0.2)
        self.assertAlmostEqual(service.config.roi[3], 0.1)

    def test_calibration_request_is_consumed_once(self) -> None:
        config = ServiceConfig(
            source="none",
            detector="null",
            warmup_frames=0,
            quiet=True,
        ).sanitize()
        service = PoseService(
            config,
            NullSource(),
            NullDetector(),
            self.sender,
            tracker=Tracker(min_hits=1),
        )

        service.request_calibration()
        self.assertTrue(service._take_calibration_request())
        self.assertFalse(service._take_calibration_request())

    def test_info_reports_service_state(self) -> None:
        service = PoseService(
            self.config,
            NullSource(),
            NullDetector(),
            self.sender,
            tracker=Tracker(min_hits=1),
        )
        service.process(0.0)

        info = service.info()

        self.assertEqual(info["camera_index"], 0)
        self.assertEqual(info["detector"], "replay")
        self.assertIn("roi", info)
        self.assertIn("status", info)
        self.assertIn("seq", info)
        self.assertIn("frames_sent", info)
        self.assertIn("uptime_seconds", info)

    def test_recording_writes_header_and_frames(self) -> None:
        path = Path(self._directory.name) / "record" / "session.jsonl"
        service = PoseService(
            self.config,
            NullSource(),
            ReplayDetector(self.config),
            self.sender,
            tracker=Tracker(min_hits=1, raised_on_frames=1, raised_off_frames=1),
            record_landmarks=path,
        )
        service.process(0.0)
        service.close()

        lines = path.read_text(encoding="utf-8").splitlines()
        header = json.loads(lines[0])
        frame = json.loads(lines[1])
        self.assertEqual(header["kind"], "header")
        self.assertEqual(header["detector"], "replay")
        self.assertIn("raw", frame)
        self.assertIn("tracks", frame)
        self.assertEqual(frame["width"], service.config.width)
        self.assertEqual(frame["height"], service.config.height)
        self.assertEqual(frame["raw"][0]["keypoints"], [])
        self.assertNotIn("diag", frame["raw"][0])
        self.assertEqual(service.last_frame.recording, "on")
        self.assertTrue(service.last_frame.telemetry)


class DuelServiceIntegrationTests(unittest.TestCase):
    def _service(self, replay, **config_overrides):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        path = Path(directory.name) / "duel.json"
        path.write_text(json.dumps(replay), encoding="utf-8")

        options = {
            "source": "none",
            "detector": "replay",
            "replay_path": str(path),
            "replay_loop": False,
            "warmup_frames": 0,
            "track_min_hits": 1,
            "raised_on_frames": 1,
            "raised_off_frames": 1,
            "quiet": True,
            "duel_slots": "single",
            "duel_gesture_on_frames": 1,
            "duel_gesture_off_frames": 1,
            "duel_charge_seconds": 1.0,
            "duel_min_charge": 0.0,
        }
        options.update(config_overrides)
        config = ServiceConfig(**options).sanitize()

        service = PoseService(
            config,
            NullSource(),
            ReplayDetector(config),
            RecordingSender(),
        )
        return service

    def test_duel_config_reaches_the_real_tracker(self) -> None:
        replay = [
            {"time": 0.0, "detected": 1, "raised": 0, "people": [{"hands_together": True}]},
            {"time": 5.0, "detected": 1, "raised": 0, "people": [{"hands_together": True}]},
        ]
        service = self._service(replay)

        service.process(0.0)
        frame = service.process(0.4)

        person = frame.payload()["people"][0]
        self.assertEqual(person["slot"], "center")
        self.assertEqual(person["gesture"], "charging")
        self.assertGreater(person["charge"], 0.0)
        self.assertIn("fire_seq", person)
        self.assertIn("fire_charge", person)

    def test_gesture_transitions_are_logged_with_raw_flags(self) -> None:
        replay = [
            {
                "time": 0.0,
                "detected": 1,
                "raised": 0,
                "people": [{"hands_together": True}],
            },
            {
                "time": 0.5,
                "detected": 1,
                "raised": 0,
                "people": [{"hands_together": True}],
            },
            {
                "time": 1.0,
                "detected": 1,
                "raised": 0,
                "people": [{"arms_extended": True}],
            },
        ]
        service = self._service(replay, quiet=False)

        output = io.StringIO()
        with redirect_stdout(output):
            service.process(0.0)
            service.process(0.5)
            service.process(1.0)

        text = output.getvalue()
        self.assertIn("[pose] gesto", text)
        self.assertIn("hands=1", text)
        self.assertIn("gesture=charging", text)
        self.assertIn("arms=1", text)
        self.assertIn("gesture=firing", text)

    def test_tracker_uses_real_dt(self) -> None:
        replay = [
            {"time": 0.0, "detected": 1, "raised": 0, "people": [{"hands_together": True}]},
            {"time": 5.0, "detected": 1, "raised": 0, "people": [{"hands_together": True}]},
        ]
        service = self._service(replay)

        service.process(0.0)
        frame = service.process(0.5)

        person = frame.payload()["people"][0]
        self.assertAlmostEqual(person["charge"], 0.5, places=2)


if __name__ == "__main__":
    unittest.main()
