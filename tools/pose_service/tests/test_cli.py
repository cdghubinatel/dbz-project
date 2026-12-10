import io
import json
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path

from pose_service.cli import main


class CliTests(unittest.TestCase):
    def test_record_landmarks_is_not_persisted(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            saved = Path(directory) / "config.json"
            with redirect_stdout(io.StringIO()):
                code = main(
                    [
                        "--print-config",
                        "--save-config",
                        str(saved),
                        "--record-landmarks",
                        str(Path(directory) / "landmarks.jsonl"),
                    ]
                )

            self.assertEqual(code, 0)
            data = json.loads(saved.read_text(encoding="utf-8"))
            self.assertNotIn("record_landmarks", data)


if __name__ == "__main__":
    unittest.main()
