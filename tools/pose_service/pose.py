"""Detector de pose completo com RTMPose/RTMDet via rtmlib.

O rtmlib é importado de forma preguiçosa: o núcleo do serviço e os testes
continuam rodando sem o modelo instalado. Quando disponível, ele detecta todas
as pessoas do frame, estima 17 keypoints COCO e aplica a regra geométrica de
"mãos levantadas".
"""

from __future__ import annotations

import sys
from statistics import mean
from typing import Any, Sequence

from .config import ServiceConfig
from .detectors import DetectorError
from .gesture import analyze, analysis_payload, normalize_keypoints
from .tracker import Detection

# Ordem COCO usada pelo rtmlib (to_openpose=False).
NOSE = 0
LEFT_SHOULDER = 5
RIGHT_SHOULDER = 6
LEFT_ELBOW = 7
RIGHT_ELBOW = 8
LEFT_WRIST = 9
RIGHT_WRIST = 10

PAIRS = (
    (LEFT_SHOULDER, LEFT_ELBOW, LEFT_WRIST),
    (RIGHT_SHOULDER, RIGHT_ELBOW, RIGHT_WRIST),
)


def visible_keypoints(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
) -> list[tuple[float, float, float]]:
    points: list[tuple[float, float, float]] = []

    for index, (x, y) in enumerate(keypoints):
        score = float(scores[index])
        if score < threshold:
            continue
        if float(x) == 0.0 and float(y) == 0.0:
            continue
        points.append((float(x), float(y), score))

    return points


def person_box(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
    padding: float = 0.05,
) -> tuple[float, float, float, float] | None:
    points = visible_keypoints(keypoints, scores, threshold)
    if len(points) < 2:
        return None

    xs = [point[0] for point in points]
    ys = [point[1] for point in points]

    x1, x2 = min(xs), max(xs)
    y1, y2 = min(ys), max(ys)

    width = max(1.0, x2 - x1)
    height = max(1.0, y2 - y1)
    pad_x = width * padding
    pad_y = height * padding

    return (x1 - pad_x, y1 - pad_y, x2 + pad_x, y2 + pad_y)


def person_confidence(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
) -> float:
    visible_scores = [
        float(scores[index])
        for index, (x, y) in enumerate(keypoints)
        if float(scores[index]) >= threshold and not (float(x) == 0.0 and float(y) == 0.0)
    ]
    return mean(visible_scores) if visible_scores else 0.0


def hands_raised(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
    margin: float = 0.08,
) -> bool:
    """Uma mão acima do ombro e acima do cotovelo já conta como levantada."""
    points = visible_keypoints(keypoints, scores, threshold)
    if len(points) < 2:
        return False

    ys = [point[1] for point in points]
    person_height = max(ys) - min(ys)
    if person_height <= 1.0:
        return False

    for shoulder_index, elbow_index, wrist_index in PAIRS:
        if scores[shoulder_index] < threshold:
            continue
        if scores[elbow_index] < threshold:
            continue
        if scores[wrist_index] < threshold:
            continue

        shoulder_x, shoulder_y = (float(value) for value in keypoints[shoulder_index])
        elbow_x, elbow_y = (float(value) for value in keypoints[elbow_index])
        wrist_x, wrist_y = (float(value) for value in keypoints[wrist_index])

        if shoulder_x == 0.0 and shoulder_y == 0.0:
            continue
        if elbow_x == 0.0 and elbow_y == 0.0:
            continue
        if wrist_x == 0.0 and wrist_y == 0.0:
            continue

        above_shoulder = wrist_y < shoulder_y - person_height * margin
        above_elbow = wrist_y < elbow_y - person_height * 0.02

        if above_shoulder and above_elbow:
            return True

    return False


class PoseDetector:
    def __init__(self, config: ServiceConfig) -> None:
        try:
            from rtmlib import Body  # type: ignore
        except Exception as error:  # ImportError ou biblioteca quebrada
            raise DetectorError(
                "rtmlib não está disponível. Execute 'python3 tools/setup_pose_env.py' "
                "(ou instale rtmlib com --no-deps) para usar o detector de pose."
            ) from error

        self.status = "warming_up"
        self.keypoint_threshold = config.keypoint_threshold
        self.hand_margin = config.hand_margin
        self.min_visible_keypoints = config.min_visible_keypoints
        self.padding = config.pose_padding

        try:
            self._body = Body(
                mode=config.pose_mode,
                backend="onnxruntime",
                device=config.pose_device,
                to_openpose=False,
            )
        except Exception as error:
            if config.pose_device != "cpu":
                # GPU indisponível (driver/runtime): cai para CPU em vez de morrer.
                print(
                    f"pose_service: GPU indisponível ({error}); usando CPU.",
                    file=sys.stderr,
                )
                try:
                    self._body = Body(
                        mode=config.pose_mode,
                        backend="onnxruntime",
                        device="cpu",
                        to_openpose=False,
                    )
                except Exception as cpu_error:
                    raise DetectorError(
                        f"Falha ao iniciar o modelo de pose ({config.pose_mode}/cpu): "
                        f"{cpu_error}"
                    ) from cpu_error
            else:
                raise DetectorError(
                    f"Falha ao iniciar o modelo de pose ({config.pose_mode}/"
                    f"{config.pose_device}): {error}"
                ) from error

    def detect(self, frame: Any, now: float) -> list[Detection]:
        if frame is None:
            self.status = "offline"
            return []

        try:
            keypoints, scores = self._body(frame)
        except Exception as error:
            self.status = "offline"
            raise DetectorError(f"Falha na inferência de pose: {error}") from error

        self.status = "ok"

        if keypoints is None or len(keypoints) == 0:
            return []

        height, width = frame.shape[:2]
        detections: list[Detection] = []

        for person_keypoints, person_scores in zip(keypoints, scores):
            points = visible_keypoints(
                person_keypoints,
                person_scores,
                self.keypoint_threshold,
            )
            if len(points) < self.min_visible_keypoints:
                continue

            box = person_box(
                person_keypoints,
                person_scores,
                self.keypoint_threshold,
                self.padding,
            )
            if box is None:
                continue

            x1, y1, x2, y2 = box
            normalized = (
                x1 / width,
                y1 / height,
                x2 / width,
                y2 / height,
            )
            analysis = analyze(
                person_keypoints,
                person_scores,
                self.keypoint_threshold,
            )

            detections.append(
                Detection(
                    box=normalized,
                    raised=hands_raised(
                        person_keypoints,
                        person_scores,
                        self.keypoint_threshold,
                        self.hand_margin,
                    ),
                    confidence=person_confidence(
                        person_keypoints,
                        person_scores,
                        self.keypoint_threshold,
                    ),
                    hands_together=analysis.hands_together,
                    arms_extended=analysis.arms_extended,
                    diagnostics=analysis_payload(analysis, height),
                    keypoints=tuple(
                        tuple(point)
                        for point in normalize_keypoints(
                            person_keypoints, width, height
                        )
                    ),
                    scores=tuple(float(value) for value in person_scores),
                )
            )

        return detections

    def close(self) -> None:
        self._body = None
