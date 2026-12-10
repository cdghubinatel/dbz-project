import unittest

from pose_service.landmarks_fixture import build_fixture

HEADER = {
    "v": 1,
    "kind": "header",
    "keypoint_threshold": 0.3,
    "min_visible_keypoints": 6,
    "detector": "pose",
}


class LandmarkFixtureTests(unittest.TestCase):
    def test_denormalizes_keypoints_and_keeps_raw_flags(self) -> None:
        frame = {
            "v": 1,
            "t": 1.0,
            "width": 100,
            "height": 200,
            "raw": [
                {
                    "keypoints": [[0.5, 0.5], [0.25, 0.75]],
                    "scores": [0.9, 0.8],
                    "hands_together": False,
                    "arms_extended": True,
                }
            ],
            "tracks": [],
        }

        fixture = build_fixture([HEADER, frame])

        self.assertEqual(fixture["threshold"], 0.3)
        self.assertEqual(len(fixture["frames"]), 1)
        self.assertEqual(
            fixture["frames"][0]["keypoints"], [[50.0, 100.0], [25.0, 150.0]]
        )
        self.assertEqual(fixture["frames"][0]["scores"], [0.9, 0.8])
        self.assertEqual(
            fixture["frames"][0]["expect"],
            {"hands_together": False, "arms_extended": True},
        )

    def test_skips_frames_without_real_keypoints(self) -> None:
        frame = {
            "v": 1,
            "width": 100,
            "height": 200,
            "raw": [{"keypoints": [], "scores": [], "arms_extended": True}],
            "tracks": [],
        }

        fixture = build_fixture([HEADER, frame])

        self.assertEqual(fixture["frames"], [])

    def test_respects_the_limit(self) -> None:
        frame = {
            "v": 1,
            "width": 100,
            "height": 200,
            "raw": [
                {
                    "keypoints": [[0.5, 0.5]],
                    "scores": [0.9],
                    "hands_together": True,
                    "arms_extended": False,
                }
            ],
            "tracks": [],
        }

        fixture = build_fixture([HEADER, frame, frame, frame], limit=2)

        self.assertEqual(len(fixture["frames"]), 2)


if __name__ == "__main__":
    unittest.main()
