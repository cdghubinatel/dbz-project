from __future__ import annotations

import json
import socket
import unittest

from pose_service.protocol import ProtocolFrame, UdpSender
from pose_service.tracker import TrackView


class ProtocolTests(unittest.TestCase):
    def test_payload_shape(self) -> None:
        frame = ProtocolFrame(
            seq=7,
            status="ok",
            detected=30,
            raised=22,
            fps=12.345,
            people=(
                TrackView(id=3, box=(0.1, 0.2, 0.3, 0.6), raised=True, confidence=0.9),
            ),
        )

        payload = frame.payload()

        self.assertEqual(payload["v"], 2)
        self.assertEqual(payload["seq"], 7)
        self.assertEqual(payload["detected"], 30)
        self.assertEqual(payload["raised"], 22)
        self.assertEqual(payload["fps"], 12.35)
        self.assertEqual(payload["people"][0]["id"], 3)
        self.assertTrue(payload["people"][0]["raised"])

    def test_raised_is_clamped_to_detected(self) -> None:
        payload = ProtocolFrame(seq=1, status="ok", detected=4, raised=9, fps=10).payload()
        self.assertEqual(payload["raised"], 4)

    def test_session_token_is_published_when_set(self) -> None:
        payload = ProtocolFrame(
            seq=1, status="ok", detected=1, raised=0, fps=10, session="abc123"
        ).payload()

        self.assertEqual(payload["session"], "abc123")

    def test_negative_and_invalid_values_are_sanitized(self) -> None:
        payload = ProtocolFrame(
            seq=-1,
            status="banana",
            detected=-5,
            raised=-2,
            fps=-3,
        ).payload()
        self.assertEqual(payload["status"], "ok")
        self.assertEqual(payload["detected"], 0)
        self.assertEqual(payload["raised"], 0)
        self.assertEqual(payload["fps"], 0.0)

    def test_people_can_be_disabled(self) -> None:
        frame = ProtocolFrame(seq=1, status="ok", detected=1, raised=1, fps=10)
        self.assertNotIn("people", frame.payload(include_people=False))

    def test_udp_sender_delivers_json(self) -> None:
        receiver = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        receiver.bind(("127.0.0.1", 0))
        receiver.settimeout(2.0)
        host, port = receiver.getsockname()

        sender = UdpSender(host, port, include_people=True)
        try:
            sender.send(
                ProtocolFrame(seq=1, status="ok", detected=5, raised=3, fps=11.0)
            )
            data, _ = receiver.recvfrom(65535)
        finally:
            sender.close()
            receiver.close()

        payload = json.loads(data.decode("utf-8"))
        self.assertEqual(payload["detected"], 5)
        self.assertEqual(payload["raised"], 3)


    def test_telemetry_and_recording_are_optional(self) -> None:
        frame = ProtocolFrame(
            seq=1,
            status="ok",
            detected=0,
            raised=0,
            fps=10,
            telemetry=True,
            recording="on",
        )
        payload = frame.payload()
        self.assertTrue(payload["telemetry"])
        self.assertEqual(payload["recording"], "on")

        default = ProtocolFrame(seq=1, status="ok", detected=0, raised=0, fps=10).payload()
        self.assertNotIn("telemetry", default)
        self.assertNotIn("recording", default)


class ProtocolV2Tests(unittest.TestCase):
    def test_version_is_two_and_duel_fields_are_optional(self) -> None:
        frame = ProtocolFrame(
            seq=1,
            status="ok",
            detected=2,
            raised=0,
            fps=12.0,
            people=(
                TrackView(
                    id=1,
                    box=(0.1, 0.2, 0.4, 0.8),
                    raised=False,
                    confidence=0.9,
                    slot="left",
                    gesture="charging",
                    charge=0.42,
                    fire_seq=3,
                    fire_charge=0.7,
                    hands_together=True,
                    arms_extended=False,
                ),
                TrackView(id=2, box=(0.6, 0.2, 0.9, 0.8), raised=False, confidence=0.8),
            ),
        )

        payload = frame.payload()

        self.assertEqual(payload["v"], 2)
        self.assertEqual(payload["people"][0]["slot"], "left")
        self.assertEqual(payload["people"][0]["gesture"], "charging")
        self.assertAlmostEqual(payload["people"][0]["charge"], 0.42)
        self.assertEqual(payload["people"][0]["fire_seq"], 3)
        self.assertAlmostEqual(payload["people"][0]["fire_charge"], 0.7)
        self.assertIs(payload["people"][0]["hands_together"], True)
        self.assertIs(payload["people"][0]["arms_extended"], False)
        self.assertNotIn("slot", payload["people"][1])


if __name__ == "__main__":
    unittest.main()
