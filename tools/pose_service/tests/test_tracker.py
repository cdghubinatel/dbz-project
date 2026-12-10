from __future__ import annotations

import unittest

from pose_service.tracker import Detection, Tracker

BOX = (0.40, 0.40, 0.60, 0.80)


def detection(box=BOX, raised=False, confidence=0.9) -> Detection:
    return Detection(box=box, raised=raised, confidence=confidence)


class TrackerTests(unittest.TestCase):
    def make_tracker(self, **overrides) -> Tracker:
        options = {
            "min_hits": 3,
            "max_age": 2,
            "raised_on_frames": 2,
            "raised_off_frames": 3,
        }
        options.update(overrides)
        return Tracker(**options)

    def test_track_is_only_counted_after_min_hits(self) -> None:
        tracker = self.make_tracker()
        self.assertEqual(tracker.update([detection()]).detected, 0)
        self.assertEqual(tracker.update([detection()]).detected, 0)
        self.assertEqual(tracker.update([detection()]).detected, 1)

    def test_raised_turns_on_after_consecutive_frames(self) -> None:
        tracker = self.make_tracker()
        for _ in range(3):
            tracker.update([detection(raised=False)])

        first = tracker.update([detection(raised=True)])
        second = tracker.update([detection(raised=True)])

        self.assertEqual(first.raised, 0)
        self.assertEqual(second.raised, 1)

    def test_raised_turns_off_after_consecutive_frames(self) -> None:
        tracker = self.make_tracker()
        for _ in range(3):
            tracker.update([detection(raised=True)])
        self.assertEqual(tracker.snapshot().raised, 1)

        for _ in range(2):
            snapshot = tracker.update([detection(raised=False)])
            self.assertEqual(snapshot.raised, 1)

        snapshot = tracker.update([detection(raised=False)])
        self.assertEqual(snapshot.raised, 0)

    def test_single_missed_raised_frame_does_not_drop_count(self) -> None:
        tracker = self.make_tracker(raised_off_frames=5)
        for _ in range(3):
            tracker.update([detection(raised=True)])

        snapshot = tracker.update([detection(raised=False)])
        self.assertEqual(snapshot.raised, 1)

    def test_track_expires_after_max_age(self) -> None:
        tracker = self.make_tracker()
        for _ in range(3):
            tracker.update([detection()])

        for _ in range(2):
            self.assertEqual(tracker.update([]).detected, 1)
        self.assertEqual(tracker.update([]).detected, 0)

    def test_roi_filters_people_outside_area(self) -> None:
        tracker = self.make_tracker(roi=(0.0, 0.0, 0.5, 1.0))
        outside = detection(box=(0.6, 0.4, 0.8, 0.8))
        for _ in range(5):
            snapshot = tracker.update([outside])
        self.assertEqual(snapshot.detected, 0)

    def test_min_box_height_filters_small_detections(self) -> None:
        tracker = self.make_tracker(min_box_height=0.5)
        for _ in range(5):
            snapshot = tracker.update([detection()])
        self.assertEqual(snapshot.detected, 0)

    def test_low_confidence_is_ignored(self) -> None:
        tracker = self.make_tracker(min_confidence=0.8)
        for _ in range(5):
            snapshot = tracker.update([detection(confidence=0.2)])
        self.assertEqual(snapshot.detected, 0)

    def test_two_people_are_counted_separately(self) -> None:
        tracker = self.make_tracker(min_hits=1, raised_on_frames=1)
        left = detection(box=(0.10, 0.40, 0.25, 0.80), raised=True)
        right = detection(box=(0.70, 0.40, 0.85, 0.80), raised=False)

        snapshot = tracker.update([left, right])

        self.assertEqual(snapshot.detected, 2)
        self.assertEqual(snapshot.raised, 1)
        self.assertEqual(len(snapshot.people), 2)

    def test_snapshot_raised_never_exceeds_detected(self) -> None:
        tracker = self.make_tracker(min_hits=1, raised_on_frames=1, raised_off_frames=1)
        snapshot = tracker.update([detection(raised=True)])
        self.assertLessEqual(snapshot.raised, snapshot.detected)

    def test_reset_clears_tracks(self) -> None:
        tracker = self.make_tracker(min_hits=1)
        tracker.update([detection(raised=True)])
        tracker.reset()
        self.assertEqual(tracker.snapshot().detected, 0)

    def test_track_keeps_diagnostics_but_payload_omits_landmarks(self) -> None:
        tracker = Tracker(min_hits=1)
        diag = {"torso": 0.21, "torso_source": "hips", "visible": 11,
                "wrist_conf": [0.9, 0.9], "hip_conf": [0.9, 0.9], "elbow": [120.0, 121.0]}
        detection = Detection(
            BOX,
            confidence=0.9,
            diagnostics=diag,
            keypoints=((0.5, 0.4),),
            scores=(0.9,),
        )

        person = tracker.update([detection], dt=0.1).people[0]

        self.assertEqual(person.diagnostics, diag)
        self.assertFalse(person.stale)
        self.assertEqual(person.to_payload()["diag"], diag)
        self.assertNotIn("keypoints", person.to_payload())
        self.assertNotIn("scores", person.to_payload())

    def test_missed_track_keeps_diagnostics_and_flags_stale(self) -> None:
        tracker = Tracker(min_hits=1, max_age=2)
        diag = {"torso": 0.21, "torso_source": "hips", "visible": 11,
                "wrist_conf": [0.9, 0.9], "hip_conf": [0.9, 0.9], "elbow": [120.0, 121.0]}
        tracker.update([Detection(BOX, hands_together=True, diagnostics=diag)], dt=0.1)

        person = tracker.update([], dt=0.1).people[0]

        self.assertTrue(person.stale)
        self.assertEqual(person.diagnostics, diag)
        self.assertFalse(person.hands_together)
        self.assertFalse(person.arms_extended)



class DuelTrackerTests(unittest.TestCase):
    def make_duel_tracker(self, **overrides) -> Tracker:
        options = {
            "min_hits": 1,
            "raised_on_frames": 2,
            "raised_off_frames": 2,
            "duel_slots": "single",
            "duel_charge_seconds": 1.0,
            "duel_gesture_on_frames": 2,
            "duel_gesture_off_frames": 2,
            "duel_fire_hold_seconds": 0.1,
            "duel_min_charge": 0.1,
        }
        options.update(overrides)
        return Tracker(**options)

    def test_single_slot_publishes_gesture_and_charge(self) -> None:
        tracker = self.make_duel_tracker()

        for _ in range(3):
            snapshot = tracker.update(
                [Detection(BOX, raised=False, confidence=0.9, hands_together=True)],
                dt=0.2,
            )

        person = snapshot.people[0]
        self.assertEqual(person.slot, "center")
        self.assertEqual(person.gesture, "charging")
        self.assertGreater(person.charge, 0.0)

    def test_firing_increments_fire_seq(self) -> None:
        tracker = self.make_duel_tracker()

        for _ in range(3):
            snapshot = tracker.update(
                [Detection(BOX, raised=False, confidence=0.9, hands_together=True)],
                dt=0.5,
            )

        for _ in range(2):
            snapshot = tracker.update(
                [Detection(BOX, raised=False, confidence=0.9, arms_extended=True)],
                dt=0.05,
            )

        self.assertEqual(snapshot.people[0].gesture, "firing")
        self.assertEqual(snapshot.people[0].fire_seq, 1)

    def test_fire_packet_keeps_used_charge(self) -> None:
        tracker = self.make_duel_tracker()

        for _ in range(4):
            tracker.update(
                [Detection(BOX, hands_together=True)], dt=0.5
            )

        for _ in range(2):
            snapshot = tracker.update(
                [Detection(BOX, arms_extended=True)], dt=0.05
            )

        person = snapshot.people[0]
        self.assertEqual(person.fire_seq, 1)
        self.assertGreaterEqual(person.charge, 0.9)
        self.assertGreaterEqual(person.fire_charge, 0.9)

        # O hold termina e charge zera, mas fire_charge continua publicado.
        for _ in range(4):
            snapshot = tracker.update([Detection(BOX)], dt=0.5)

        person = snapshot.people[0]
        self.assertEqual(person.fire_seq, 1)
        self.assertEqual(person.gesture, "idle")
        self.assertAlmostEqual(person.charge, 0.0)
        self.assertGreaterEqual(person.fire_charge, 0.9)
        self.assertGreaterEqual(person.to_payload()["fire_charge"], 0.9)

    def test_snapshot_exposes_raw_gesture_flags(self) -> None:
        tracker = self.make_duel_tracker()

        snapshot = tracker.update(
            [Detection(BOX, hands_together=True, arms_extended=False)], dt=0.1
        )
        person = snapshot.people[0]

        self.assertTrue(person.hands_together)
        self.assertFalse(person.arms_extended)
        self.assertIs(person.to_payload()["hands_together"], True)
        self.assertIs(person.to_payload()["arms_extended"], False)

        snapshot = tracker.update(
            [Detection(BOX, hands_together=False, arms_extended=True)], dt=0.1
        )
        person = snapshot.people[0]

        self.assertFalse(person.hands_together)
        self.assertTrue(person.arms_extended)

    def test_duel_off_keeps_slot_empty(self) -> None:
        tracker = Tracker(min_hits=1)
        snapshot = tracker.update([Detection(BOX)], dt=0.1)

        self.assertIsNone(snapshot.people[0].slot)


class DuelEdgeCaseTests(unittest.TestCase):
    def test_missing_detection_decays_charge_and_drops_slot(self) -> None:
        tracker = Tracker(
            min_hits=1,
            duel_slots="single",
            duel_charge_seconds=1.0,
            duel_gesture_on_frames=1,
            duel_gesture_off_frames=1,
        )

        tracker.update(
            [Detection(BOX, hands_together=True)], dt=0.5
        )
        tracker.update([Detection(BOX, hands_together=True)], dt=0.5)
        charged = tracker.update([Detection(BOX, hands_together=True)], dt=0.5).people[0]
        self.assertGreater(charged.charge, 0.0)

        for _ in range(3):
            snapshot = tracker.update([], dt=0.5)

        person = snapshot.people[0]
        self.assertEqual(person.gesture, "idle")
        self.assertLess(person.charge, 1.0)
        self.assertIsNone(person.slot)

    def test_left_right_uses_roi_midpoint(self) -> None:
        tracker = Tracker(
            roi=(0.5, 0.0, 0.5, 1.0),
            min_hits=1,
            duel_slots="left_right",
        )

        snapshot = tracker.update(
            [
                Detection((0.55, 0.2, 0.70, 0.9)),
                Detection((0.80, 0.2, 0.95, 0.9)),
            ]
        )

        slots = {person.id: person.slot for person in snapshot.people}
        self.assertEqual(slots[1], "left")
        self.assertEqual(slots[2], "right")

    def test_reset_clears_slot_memory(self) -> None:
        tracker = Tracker(min_hits=1, duel_slots="left_right")
        tracker.update([Detection((0.40, 0.2, 0.55, 0.9))])
        tracker.reset()

        snapshot = tracker.update([Detection((0.52, 0.2, 0.60, 0.9))])

        self.assertEqual(snapshot.people[0].slot, "right")


if __name__ == "__main__":
    unittest.main()
