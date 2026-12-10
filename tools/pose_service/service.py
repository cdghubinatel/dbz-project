"""Loop do serviço de pose: captura -> detector -> tracker -> UDP."""

from __future__ import annotations

import threading
import time
from dataclasses import dataclass, replace
from pathlib import Path
from typing import Any, Sequence

from .config import ServiceConfig
from .detectors import Detector
from .landmarks import LandmarkRecorder
from .protocol import FrameSender, ProtocolFrame, make_frame
from .roi_calibration import CalibrationUnavailable, calibrate_roi
from .sources import CameraSource, FrameSource, SourceError
from .tracker import Detection, Snapshot, Tracker

try:  # pragma: no cover - opcional
    import cv2  # type: ignore
except ImportError:  # pragma: no cover
    cv2 = None  # type: ignore


@dataclass
class RunStats:
    frames: int
    elapsed: float
    detected: int
    raised: int
    status: str
    fps: float


class PoseService:
    def __init__(
        self,
        config: ServiceConfig,
        source: FrameSource,
        detector: Detector,
        sender: FrameSender,
        tracker: Tracker | None = None,
        config_path: str | Path | None = None,
        record_landmarks: str | Path | None = None,
    ) -> None:
        self.config = config
        self.source = source
        self.detector = detector
        self.sender = sender
        self.config_path = Path(config_path) if config_path else None
        self.recorder = LandmarkRecorder(record_landmarks) if record_landmarks else None
        self._recording_header_written = False
        self._recording_status: str | None = None

        self.tracker = tracker or Tracker(
            roi=config.roi,
            min_box_height=config.min_box_height,
            min_confidence=config.min_confidence,
            iou_threshold=config.track_iou,
            max_age=config.track_max_age,
            min_hits=config.track_min_hits,
            raised_on_frames=config.raised_on_frames,
            raised_off_frames=config.raised_off_frames,
            duel_slots=config.duel_slots,
            duel_charge_seconds=config.duel_charge_seconds,
            duel_charge_decay_per_second=config.duel_charge_decay_per_second,
            duel_gesture_on_frames=config.duel_gesture_on_frames,
            duel_gesture_off_frames=config.duel_gesture_off_frames,
            duel_fire_hold_seconds=config.duel_fire_hold_seconds,
            duel_min_charge=config.duel_min_charge,
        )

        self.seq = 0
        self.frames_sent = 0
        self.valid_frames = 0
        self.last_frame: ProtocolFrame | None = None
        self.last_snapshot = Snapshot(0, 0)
        self._last_tracker_at = None
        self.status = "warming_up"
        self.last_error: str | None = None
        self.control_error: str | None = None

        self._fps = 0.0
        self._last_process_at: float | None = None
        self._preview_jpeg: bytes = b""
        self._preview_until = 0.0
        self._preview_encoded_at = 0.0
        self._last_tracker_at: float | None = None
        self._started_at: float | None = None
        self._next_log_at = 0.0
        self._stop = False
        self._preview_window = "Genki Dama - pose"
        self._pending_camera: int | None = None
        self._pending_roi: list[float] | None = None
        self._calibration_requested = False
        self._pending_lock = threading.Lock()
        self._last_gesture_state: dict[int, tuple] = {}

    @property
    def fps(self) -> float:
        return self._fps

    def stop(self) -> None:
        self._stop = True

    def request_camera(self, index: int) -> None:
        with self._pending_lock:
            self._pending_camera = max(0, int(index))

    def request_roi(self, roi: Sequence[float]) -> None:
        if len(roi) != 4:
            raise ValueError("ROI deve ter quatro valores.")
        values = [float(value) for value in roi]
        with self._pending_lock:
            self._pending_roi = values

    def request_calibration(self) -> None:
        with self._pending_lock:
            self._calibration_requested = True

    def info(self) -> dict[str, Any]:
        """Estado atual para a API de controle e diagnóstico."""
        snapshot = self.last_snapshot
        uptime = (
            round(time.monotonic() - self._started_at, 2)
            if self._started_at is not None
            else 0.0
        )
        return {
            "status": self.status,
            "fps": round(self._fps, 2),
            "detected": snapshot.detected,
            "raised": snapshot.raised,
            "source": self.config.source,
            "camera_index": self.config.camera_index,
            "detector": self.config.detector,
            "roi": [round(value, 4) for value in self.config.roi],
            "error": self.last_error,
            "control_error": self.control_error,
            "seq": self.seq,
            "frames_sent": self.frames_sent,
            "uptime_seconds": uptime,
            "config_path": str(self.config_path) if self.config_path else None,
            "recording": self.recorder.status if self.recorder else "off",
        }

    def process(self, now: float | None = None) -> ProtocolFrame:
        now = time.monotonic() if now is None else now
        if self._started_at is None:
            self._started_at = now
        self._update_fps(now)

        self._apply_pending_camera()
        self._apply_pending_roi()
        calibrate = self._take_calibration_request()

        frame = None
        detections: Sequence[Detection] = ()
        snapshot = Snapshot(0, 0)
        status = "ok"
        detector_status = "ok"

        try:
            frame, _captured_at = self.source.read()

            if calibrate:
                self._run_calibration(frame)

            detections = self.detector.detect(frame, now - self._started_at)
            snapshot = self.tracker.update(detections, dt=self._tracker_dt(now))
            self._encode_preview(frame, now)
            detector_status = getattr(self.detector, "status", "ok")
            self.last_error = None
            self.valid_frames += 1
        except SourceError as error:
            status = "offline"
            self.last_error = str(error)
            detector_status = "offline"
            if calibrate:
                self.control_error = "Calibração: não foi possível ler a câmera."
        except Exception as error:  # detector quebrado não derruba o serviço
            status = "offline"
            self.last_error = f"{type(error).__name__}: {error}"
            detector_status = "offline"

        if status != "offline":
            status = self._resolve_status(detector_status)

        if status in {"offline", "warming_up"}:
            self.tracker.reset()
            snapshot = Snapshot(0, 0)
        elif status == "stale":
            snapshot = Snapshot(
                self.last_snapshot.detected,
                self.last_snapshot.raised,
                tuple(replace(person, stale=True) for person in self.last_snapshot.people),
            )
        else:
            self.last_snapshot = snapshot

        self._log_gestures(snapshot)
        self._record_safely(now, frame, detections, snapshot, status)
        self._log_recording_status()
        self.status = status
        self.seq += 1

        protocol_frame = make_frame(
            self.seq,
            status,
            snapshot,
            self._fps,
            session=self.config.session_token,
            telemetry=True,
            recording=self.recorder.status if self.recorder else "off",
        )
        self.sender.send(protocol_frame)
        self.frames_sent += 1
        self.last_frame = protocol_frame

        if self.config.preview and frame is not None:
            self._draw_preview(frame, snapshot)

        self._log_if_needed(now)
        return protocol_frame

    def _record_safely(
        self,
        now: float,
        frame: Any,
        detections: Sequence[Detection],
        snapshot: Snapshot,
        status: str,
    ) -> None:
        """A gravação é diagnóstico: nunca derruba o loop do serviço."""
        try:
            self._record_frame(now, frame, detections, snapshot, status)
        except Exception as error:
            if self.recorder is not None:
                self.recorder.fail()
            if not self.config.quiet:
                print(
                    f"[pose] gravação interrompida: {type(error).__name__}: {error}",
                    flush=True,
                )

    def _log_recording_status(self) -> None:
        if self.recorder is None or self.config.quiet:
            return

        current = self.recorder.status
        if current == self._recording_status:
            return

        self._recording_status = current
        print(
            f"[pose] gravação {current} arquivo={self.recorder.path}",
            flush=True,
        )

    def _record_frame(
        self,
        now: float,
        frame: Any,
        detections: Sequence[Detection],
        snapshot: Snapshot,
        status: str,
    ) -> None:
        if self.recorder is None:
            return

        if not self._recording_header_written:
            if self.recorder.status == "on":
                self.recorder.write_header(
                    self.config.keypoint_threshold,
                    self.config.min_visible_keypoints,
                    self.config.detector,
                )
            self._recording_header_written = True

        if frame is not None:
            height, width = frame.shape[:2]
        else:
            width = self.config.width
            height = self.config.height

        raw = []
        for detection in detections:
            item = {
                "box": [round(value, 4) for value in detection.box],
                "conf": round(detection.confidence, 3),
                "keypoints": [list(point) for point in detection.keypoints],
                "scores": [float(score) for score in detection.scores],
                "hands_together": bool(detection.hands_together),
                "arms_extended": bool(detection.arms_extended),
            }
            if detection.diagnostics is not None:
                item["diag"] = detection.diagnostics
            raw.append(item)

        tracks = []
        for person in snapshot.people:
            item = {
                "id": person.id,
                "slot": person.slot,
                "box": [round(value, 4) for value in person.box],
                "conf": round(person.confidence, 3),
                "hands_together": bool(person.hands_together),
                "arms_extended": bool(person.arms_extended),
                "stale": bool(person.stale),
                "gesture": person.gesture,
                "charge": (
                    round(person.charge, 3) if person.charge is not None else None
                ),
            }
            if person.diagnostics is not None:
                item["diag"] = person.diagnostics
            tracks.append(item)

        elapsed = round(now - self._started_at, 3) if self._started_at is not None else 0.0
        self.recorder.write_frame(
            {
                "v": 1,
                "t": elapsed,
                "fps": round(self._fps, 2),
                "status": status,
                "telemetry": True,
                "recording": self.recorder.status,
                "width": int(width),
                "height": int(height),
                "raw": raw,
                "tracks": tracks,
            }
        )

    def request_preview(self) -> None:
        """Mantém o JPEG de preview atualizado pelos próximos segundos."""
        self._preview_until = time.monotonic() + 3.0

    def preview_bytes(self) -> bytes:
        return self._preview_jpeg

    def _encode_preview(self, frame: Any, now: float) -> None:
        if frame is None or cv2 is None:
            return
        if time.monotonic() > self._preview_until:
            return
        if now - self._preview_encoded_at < 1.0 / 30.0:
            return

        self._preview_encoded_at = now
        try:
            height, width = frame.shape[:2]
            small = frame

            if width > 320:
                small = cv2.resize(
                    frame, (320, max(1, int(height * 320 / width))),
                    interpolation=cv2.INTER_AREA,
                )

            ok, buffer = cv2.imencode(
                ".jpg", small, [int(cv2.IMWRITE_JPEG_QUALITY), 60]
            )
            if ok:
                self._preview_jpeg = buffer.tobytes()
        except Exception:
            self._preview_jpeg = b""

    def _tracker_dt(self, now: float) -> float:
        if self._last_tracker_at is None:
            dt = 1.0 / max(1.0, float(self.config.fps))
        else:
            dt = now - self._last_tracker_at

        self._last_tracker_at = now
        return max(0.0, min(0.5, dt))

    def run(
        self,
        *,
        duration: float | None = None,
        max_frames: int | None = None,
    ) -> RunStats:
        period = 1.0 / max(1.0, self.config.fps)
        started = time.monotonic()
        next_tick = started

        try:
            while not self._stop:
                now = time.monotonic()
                if duration is not None and now - started >= duration:
                    break
                if max_frames is not None and self.frames_sent >= max_frames:
                    break

                self.process(now)

                next_tick += period
                now = time.monotonic()
                if next_tick > now:
                    time.sleep(next_tick - now)
                else:
                    next_tick = now
        finally:
            self.close()

        elapsed = time.monotonic() - started
        final = self.last_snapshot
        return RunStats(
            frames=self.frames_sent,
            elapsed=elapsed,
            detected=final.detected,
            raised=final.raised,
            status=self.status,
            fps=self._fps,
        )

    def close(self) -> None:
        self.source.close()
        self.detector.close()
        self.sender.close()
        if self.recorder is not None:
            self.recorder.close()

        if self.config.preview and cv2 is not None:
            try:
                cv2.destroyWindow(self._preview_window)
            except Exception:  # pragma: no cover - depende do backend gráfico
                pass

    def _take_calibration_request(self) -> bool:
        with self._pending_lock:
            requested = self._calibration_requested
            self._calibration_requested = False
        return requested

    def _apply_pending_camera(self) -> None:
        with self._pending_lock:
            index = self._pending_camera
            self._pending_camera = None

        if index is None:
            return

        if self.config.source == "camera" and index == self.config.camera_index:
            return

        try:
            candidate = replace(
                self.config,
                source="camera",
                camera_index=index,
            ).sanitize()
            new_source = CameraSource(candidate)
        except (SourceError, OSError) as error:
            self.control_error = f"câmera {index}: {error}"
            return
        except Exception as error:  # backend de vídeo inesperado
            self.control_error = f"câmera {index}: {type(error).__name__}: {error}"
            return

        previous = self.source
        self.source = new_source
        self.config.source = "camera"
        self.config.camera_index = index
        self.control_error = None

        try:
            previous.close()
        except Exception:  # pragma: no cover - depende do backend
            pass

        self._reset_tracking()
        self._save_config()

    def _apply_pending_roi(self) -> None:
        with self._pending_lock:
            roi = self._pending_roi
            self._pending_roi = None

        if roi is None:
            return

        self._commit_roi(roi)

    def _commit_roi(self, roi: Sequence[float]) -> None:
        normalized = ServiceConfig(roi=list(roi)).sanitize().roi
        if normalized == self.config.roi:
            return

        self.config.roi = normalized
        self.tracker.set_roi(normalized)
        self.control_error = None
        self._reset_tracking()
        self._save_config()

    def _run_calibration(self, frame: Any) -> None:
        if frame is None:
            self.control_error = "Calibração: não há frame da câmera."
            return

        try:
            roi = calibrate_roi(frame, self.config.roi)
        except CalibrationUnavailable as error:
            self.control_error = str(error)
            return
        except Exception as error:  # janela fechada ou backend sem GUI
            self.control_error = f"calibração: {error}"
            return

        if roi is not None:
            self._commit_roi(roi)
        else:
            self.control_error = None

    def _reset_tracking(self) -> None:
        self.tracker.reset()
        self.last_snapshot = Snapshot(0, 0)
        self.valid_frames = 0

    def _save_config(self) -> None:
        if self.config_path is None:
            return

        try:
            self.config.save(self.config_path)
        except OSError as error:
            self.control_error = f"configuração: {error}"

    def _resolve_status(self, detector_status: str) -> str:
        if self.valid_frames < self.config.warmup_frames:
            return "warming_up"

        if detector_status in {"offline", "warming_up", "stale"}:
            return detector_status

        return "ok"

    def _update_fps(self, now: float) -> None:
        if self._last_process_at is not None:
            delta = max(1e-6, now - self._last_process_at)
            instant = 1.0 / delta
            self._fps = instant if self._fps <= 0.0 else self._fps * 0.85 + instant * 0.15
        self._last_process_at = now

    def _draw_preview(self, frame: Any, snapshot: Snapshot) -> None:
        if cv2 is None:
            return

        image = frame.copy()
        height, width = image.shape[:2]
        x, y, roi_width, roi_height = self.config.roi

        cv2.rectangle(
            image,
            (int(x * width), int(y * height)),
            (int((x + roi_width) * width), int((y + roi_height) * height)),
            (0, 220, 255),
            2,
        )

        for person in snapshot.people:
            x1, y1, x2, y2 = person.box
            color = (80, 255, 120) if person.raised else (255, 140, 60)
            cv2.rectangle(
                image,
                (int(x1 * width), int(y1 * height)),
                (int(x2 * width), int(y2 * height)),
                color,
                2,
            )
            cv2.putText(
                image,
                f"{person.id}{' UP' if person.raised else ''}",
                (int(x1 * width), max(14, int(y1 * height) - 6)),
                cv2.FONT_HERSHEY_SIMPLEX,
                0.45,
                color,
                1,
                cv2.LINE_AA,
            )

        label = (
            f"{self.status}  {self._fps:4.1f} fps  "
            f"detected={snapshot.detected}  raised={snapshot.raised}"
        )
        cv2.putText(
            image,
            label,
            (12, 26),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.65,
            (0, 255, 180),
            2,
            cv2.LINE_AA,
        )

        cv2.imshow(self._preview_window, image)
        if cv2.waitKey(1) & 0xFF in (27, ord("q")):
            self._stop = True

    def _log_gestures(self, snapshot: Snapshot) -> None:
        """Loga transições de gesto com as flags brutas para calibração."""
        if self.config.quiet or self.config.duel_slots == "off":
            self._last_gesture_state.clear()
            return

        current: dict[int, tuple] = {}

        for person in snapshot.people:
            state = (
                person.id,
                person.gesture,
                person.fire_seq,
                person.hands_together,
                person.arms_extended,
            )
            current[person.id] = state

            # Só loga mudanças: a carga muda a cada frame e poluiria o log.
            if self._last_gesture_state.get(person.id) != state:
                charge = 0.0 if person.charge is None else person.charge
                fire_seq = 0 if person.fire_seq is None else person.fire_seq
                print(
                    f"[pose] gesto id={person.id} "
                    f"hands={int(person.hands_together)} "
                    f"arms={int(person.arms_extended)} "
                    f"gesture={person.gesture} "
                    f"charge={charge:.2f} fire_seq={fire_seq}",
                    flush=True,
                )

        self._last_gesture_state = current

    def _log_if_needed(self, now: float) -> None:
        if self.config.quiet:
            return

        if self._next_log_at == 0.0:
            self._next_log_at = now + 5.0
            return

        if now < self._next_log_at:
            return

        self._next_log_at = now + 5.0
        frame = self.last_frame
        if frame is None:
            return

        suffix = f" erro={self.last_error}" if self.last_error else ""
        print(
            f"[pose] {frame.status} {self._fps:4.1f} fps "
            f"detected={frame.detected} raised={frame.raised}{suffix}",
            flush=True,
        )
