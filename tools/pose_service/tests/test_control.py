from __future__ import annotations

import json
import tempfile
import unittest
from pathlib import Path
from typing import Any
from unittest.mock import patch
from urllib.error import HTTPError
from urllib.request import Request, urlopen

from pose_service.config import ServiceConfig
from pose_service.control import ControlServer
from pose_service.detectors import NullDetector
from pose_service.protocol import NullSender
from pose_service.service import PoseService
from pose_service.sources import NullSource
from pose_service.tracker import Tracker


class ControlApiTests(unittest.TestCase):
    def setUp(self) -> None:
        self._directory = tempfile.TemporaryDirectory()
        self.config_path = Path(self._directory.name) / "pose.json"
        self.config = ServiceConfig(
            source="none",
            detector="null",
            warmup_frames=0,
            quiet=True,
        ).sanitize()
        self.sender = NullSender()
        self.service = PoseService(
            self.config,
            NullSource(),
            NullDetector(),
            self.sender,
            tracker=Tracker(min_hits=1),
            config_path=self.config_path,
        )
        self.server = ControlServer(self.service, self.config, port=0)
        self.server.start()
        self.base = self.server.url

    def tearDown(self) -> None:
        self.server.stop()
        self._directory.cleanup()

    def get(self, path: str) -> tuple[int, dict[str, Any]]:
        try:
            with urlopen(f"{self.base}{path}", timeout=5) as response:
                return response.status, json.loads(response.read().decode("utf-8"))
        except HTTPError as error:
            return error.code, json.loads(error.read().decode("utf-8"))

    def post(self, path: str, payload: dict[str, Any]) -> tuple[int, dict[str, Any]]:
        data = json.dumps(payload).encode("utf-8")
        request = Request(
            f"{self.base}{path}",
            data=data,
            headers={"Content-Type": "application/json"},
            method="POST",
        )
        try:
            with urlopen(request, timeout=5) as response:
                return response.status, json.loads(response.read().decode("utf-8"))
        except HTTPError as error:
            return error.code, json.loads(error.read().decode("utf-8"))

    def test_status_reports_service(self) -> None:
        self.service.process(0.0)
        status, payload = self.get("/status")

        self.assertEqual(status, 200)
        self.assertTrue(payload["ok"])
        self.assertEqual(payload["camera_index"], 0)
        self.assertEqual(payload["detector"], "null")
        self.assertEqual(payload["control_error"], None)
        self.assertEqual(payload["config_path"], str(self.config_path))

    def test_health_reports_service_state(self) -> None:
        self.service.process(0.0)
        status, payload = self.get("/health")

        self.assertEqual(status, 200)
        self.assertTrue(payload["ok"])
        self.assertEqual(payload["status"], "ok")
        self.assertGreaterEqual(payload["seq"], 1)

    def test_cameras_are_probed_and_current_is_marked(self) -> None:
        with patch("pose_service.control.probe_cameras", return_value=[0, 2]) as probe:
            status, payload = self.get("/cameras")

        self.assertEqual(status, 200)
        self.assertTrue(payload["ok"])
        self.assertEqual([item["index"] for item in payload["cameras"]], [0, 2])
        self.assertTrue(payload["cameras"][0]["current"])
        self.assertFalse(payload["cameras"][1]["current"])
        probe.assert_called_once()

    def test_roi_is_queued_and_applied(self) -> None:
        status, payload = self.post("/roi", {"roi": [0.1, 0.2, 0.5, 0.5]})

        self.assertEqual(status, 202)
        self.assertTrue(payload["ok"])

        self.service.process(0.0)

        self.assertEqual(self.service.config.roi, [0.1, 0.2, 0.5, 0.5])
        self.assertEqual(self.service.tracker.roi, (0.1, 0.2, 0.5, 0.5))
        self.assertTrue(self.config_path.exists())

    def test_roi_accepts_named_fields(self) -> None:
        status, _payload = self.post(
            "/roi",
            {"x": 0.0, "y": 0.1, "width": 1.0, "height": 0.8},
        )
        self.assertEqual(status, 202)

        self.service.process(0.0)
        self.assertEqual(self.service.config.roi, [0.0, 0.1, 1.0, 0.8])

    def test_invalid_roi_is_rejected(self) -> None:
        status, payload = self.post("/roi", {"roi": [0.1, 0.2]})

        self.assertEqual(status, 400)
        self.assertFalse(payload["ok"])

    def test_camera_request_is_queued(self) -> None:
        status, payload = self.post("/camera", {"index": 3})

        self.assertEqual(status, 202)
        self.assertEqual(payload["camera_index"], 3)

    def test_invalid_camera_is_rejected(self) -> None:
        status, payload = self.post("/camera", {"index": "x"})

        self.assertEqual(status, 400)
        self.assertFalse(payload["ok"])

    def test_calibration_request_is_queued(self) -> None:
        status, payload = self.post("/calibrate", {})

        self.assertEqual(status, 202)
        self.assertTrue(payload["ok"])
        self.assertTrue(self.service._take_calibration_request())

    def test_unknown_route_returns_404(self) -> None:
        status, payload = self.get("/desconhecida")

        self.assertEqual(status, 404)
        self.assertFalse(payload["ok"])

    def _raw(
        self,
        path: str,
        *,
        data: bytes | None = None,
        headers: dict[str, str] | None = None,
    ) -> tuple[int, dict[str, Any]]:
        request = Request(
            f"{self.base}{path}",
            data=data,
            headers=headers or {},
            method="POST" if data is not None else "GET",
        )
        try:
            with urlopen(request, timeout=5) as response:
                body = response.read()
                return (
                    response.status,
                    json.loads(body.decode("utf-8")) if body else {},
                )
        except HTTPError as error:
            body = error.read()
            return (
                error.code,
                json.loads(body.decode("utf-8")) if body else {},
            )

    def test_post_requires_json_content_type(self) -> None:
        status, payload = self._raw(
            "/roi",
            data=b'{"roi":[0,0,1,1]}',
            headers={"Content-Type": "text/plain"},
        )

        self.assertEqual(status, 415)
        self.assertFalse(payload["ok"])

    def test_non_loopback_host_is_rejected(self) -> None:
        status, payload = self._raw("/status", headers={"Host": "evil.example"})

        self.assertEqual(status, 403)
        self.assertFalse(payload["ok"])

    def test_oversized_body_is_rejected(self) -> None:
        big = b'{"roi":[0,0,1,1],"padding":"' + b"a" * (70 * 1024) + b'"}'
        status, payload = self._raw(
            "/roi",
            data=big,
            headers={"Content-Type": "application/json"},
        )

        self.assertEqual(status, 400)
        self.assertFalse(payload["ok"])


if __name__ == "__main__":
    unittest.main()
