from __future__ import annotations

import json
import tempfile
import unittest
from pathlib import Path

from pose_service.landmarks import LandmarkRecorder


class LandmarkRecorderTests(unittest.TestCase):
    def test_writes_header_and_frame(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            # Caminho com espaço, como "DBZ Project" no totem.
            path = Path(directory) / "DBZ Project" / "pose" / "landmarks.jsonl"
            recorder = LandmarkRecorder(path)
            recorder.write_header(0.3, 6, "pose", created_at="2026-12-10T14:30:00")
            recorder.write_frame({"v": 1, "t": 1.0, "raw": [], "tracks": []})
            recorder.close()

            lines = [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines()]

        self.assertEqual(lines[0]["kind"], "header")
        self.assertEqual(lines[0]["keypoint_threshold"], 0.3)
        self.assertEqual(lines[0]["min_visible_keypoints"], 6)
        self.assertEqual(lines[1]["t"], 1.0)

    def test_stops_when_max_bytes_is_reached(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "landmarks.jsonl"
            # Uma linha cabe; a segunda faria o arquivo passar do limite.
            recorder = LandmarkRecorder(path, max_bytes=20)
            recorder.write_frame({"v": 1, "t": 1.0})
            recorder.write_frame({"v": 1, "t": 2.0})
            recorder.close()

            self.assertEqual(recorder.status, "full")
            self.assertEqual(len(path.read_text(encoding="utf-8").splitlines()), 1)

    def test_invalid_path_sets_error_without_raising(self) -> None:
        recorder = LandmarkRecorder("/proc/nao-pode/landmarks.jsonl")
        recorder.write_frame({"v": 1})
        recorder.close()
        self.assertEqual(recorder.status, "error")

    def test_unserializable_frame_does_not_raise(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "landmarks.jsonl"
            recorder = LandmarkRecorder(path)
            recorder.write_frame({"v": 1, "invalido": object()})

            self.assertEqual(recorder.status, "error")


if __name__ == "__main__":
    unittest.main()
