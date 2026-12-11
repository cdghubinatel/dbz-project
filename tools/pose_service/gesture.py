"""Geometria do gesto de Kamehameha a partir dos 17 keypoints COCO.

O gesto é lido apenas em 2D, então não depende de profundidade: carga é
"mãos na altura do quadril, cotovelos dobrados"; disparo é "mãos separadas na
altura do peito, braços esticados". As distâncias usam o tronco (ombro→quadril)
como escala, para continuar valendo quando a webcam corta as pernas. A
classificação é pura para poder ser testada sem modelo nem câmera.
"""

from __future__ import annotations

import math
from dataclasses import dataclass
from typing import Sequence

LEFT_SHOULDER = 5
RIGHT_SHOULDER = 6
LEFT_ELBOW = 7
RIGHT_ELBOW = 8
LEFT_WRIST = 9
RIGHT_WRIST = 10
LEFT_HIP = 11
RIGHT_HIP = 12

ARMS = (
    (LEFT_SHOULDER, LEFT_ELBOW, LEFT_WRIST),
    (RIGHT_SHOULDER, RIGHT_ELBOW, RIGHT_WRIST),
)

# Todas as distâncias são relativas ao tronco (ombro→quadril), não à altura
# visível. Numa webcam de mesa as pernas somem do quadro; usar a altura
# visível encolhia a escala e rejeitava poses válidas de carga e disparo.
CHARGE_WRIST_SPREAD = 1.60
CHARGE_ARM_REACH = 1.60
CHARGE_HIP_MARGIN = 0.40
CHARGE_ELBOW_MAX_DEGREES = 140.0
FIRE_SHOULDER_MARGIN = 0.70
# Braços estendidos ficam na altura do peito: exigir os punhos até 60% do
# tronco abaixo do ombro separa o disparo de braços relaxados/caídos.
FIRE_CHEST_DROP = 0.60
FIRE_ELBOW_DEGREES = 132.0
FIRE_HANDS_HIGH = 0.14
FIRE_HANDS_HIGH_SPREAD = 0.56
# Kamehameha com as mãos juntas acima da cabeça: na projeção 2D um dos
# cotovelos pode aparecer dobrado mesmo com o braço esticado. Exigir só um
# cotovelo reto separa esse disparo de uma pose com os dois braços dobrados.
FIRE_CLASPED_SPREAD = 0.55
HIP_FALLBACK = 0.35


def _point(
    keypoints: Sequence[Sequence[float]], scores: Sequence[float], index: int, threshold: float
) -> tuple[float, float] | None:
    if index >= len(keypoints) or index >= len(scores):
        return None
    if float(scores[index]) < threshold:
        return None

    x, y = (float(value) for value in keypoints[index][:2])
    if x == 0.0 and y == 0.0:
        return None

    return (x, y)


def _person_height(
    keypoints: Sequence[Sequence[float]], scores: Sequence[float], threshold: float
) -> float | None:
    ys = [
        float(keypoints[index][1])
        for index in range(min(len(keypoints), len(scores)))
        if float(scores[index]) >= threshold
        and not (float(keypoints[index][0]) == 0.0 and float(keypoints[index][1]) == 0.0)
    ]

    if len(ys) < 2:
        return None

    height = max(ys) - min(ys)
    return height if height > 1e-6 else None


def _distance(a: tuple[float, float], b: tuple[float, float]) -> float:
    return math.hypot(a[0] - b[0], a[1] - b[1])


def _elbow_angle(
    shoulder: tuple[float, float],
    elbow: tuple[float, float],
    wrist: tuple[float, float],
) -> float:
    upper = (shoulder[0] - elbow[0], shoulder[1] - elbow[1])
    lower = (wrist[0] - elbow[0], wrist[1] - elbow[1])
    upper_length = math.hypot(*upper)
    lower_length = math.hypot(*lower)

    if upper_length < 1e-6 or lower_length < 1e-6:
        return 0.0

    cosine = (upper[0] * lower[0] + upper[1] * lower[1]) / (upper_length * lower_length)
    return math.degrees(math.acos(max(-1.0, min(1.0, cosine))))


def _hip_y(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
    shoulder_y: float,
    person_height: float,
) -> float:
    hips = [
        _point(keypoints, scores, index, threshold) for index in (LEFT_HIP, RIGHT_HIP)
    ]
    visible = [point for point in hips if point is not None]

    if visible:
        return sum(point[1] for point in visible) / len(visible)

    return shoulder_y + HIP_FALLBACK * person_height


def _torso_height(shoulder_y: float, hip_y: float, person_height: float) -> float:
    """Escala estável mesmo com pernas/quadril fora do quadro."""
    torso = hip_y - shoulder_y

    if torso <= 1e-6:
        torso = HIP_FALLBACK * person_height

    return max(torso, 1e-6)


def _raw_point(keypoints: Sequence[Sequence[float]], index: int) -> tuple[float, float] | None:
    """Ponto para diagnóstico: ignora o score, mas não inventa coordenada."""
    if index >= len(keypoints):
        return None

    x, y = (float(value) for value in keypoints[index][:2])
    if x == 0.0 and y == 0.0:
        return None

    return (x, y)


def _raw_confidence(scores: Sequence[float], index: int) -> float:
    return float(scores[index]) if index < len(scores) else -1.0


def _hip_metrics(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
    shoulder_y: float,
    person_height: float,
) -> tuple[float, str]:
    hips = [
        _point(keypoints, scores, index, threshold) for index in (LEFT_HIP, RIGHT_HIP)
    ]
    visible = [point for point in hips if point is not None]

    if visible:
        return sum(point[1] for point in visible) / len(visible), "hips"

    return shoulder_y + HIP_FALLBACK * person_height, "fallback"


@dataclass(frozen=True)
class GestureAnalysis:
    hands_together: bool
    arms_extended: bool
    gesture: str
    torso_px: float | None
    torso_source: str
    visible_keypoints: int
    wrist_confidence: tuple[float, float]
    hip_confidence: tuple[float, float]
    elbow_degrees: tuple[float, float]


def _metrics(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
) -> tuple[float | None, str, int, tuple[float, float], tuple[float, float], tuple[float, float]]:
    visible = sum(
        1
        for index in range(min(len(keypoints), len(scores)))
        if float(scores[index]) >= threshold
        and not (
            float(keypoints[index][0]) == 0.0 and float(keypoints[index][1]) == 0.0
        )
    )
    wrist_confidence = (
        _raw_confidence(scores, LEFT_WRIST),
        _raw_confidence(scores, RIGHT_WRIST),
    )
    hip_confidence = (
        _raw_confidence(scores, LEFT_HIP),
        _raw_confidence(scores, RIGHT_HIP),
    )

    elbow_degrees: list[float] = []
    for shoulder_index, elbow_index, wrist_index in ARMS:
        shoulder = _raw_point(keypoints, shoulder_index)
        elbow = _raw_point(keypoints, elbow_index)
        wrist = _raw_point(keypoints, wrist_index)
        if shoulder is None or elbow is None or wrist is None:
            elbow_degrees.append(-1.0)
        else:
            elbow_degrees.append(_elbow_angle(shoulder, elbow, wrist))

    person_height = _person_height(keypoints, scores, threshold)
    left_shoulder = _point(keypoints, scores, LEFT_SHOULDER, threshold)
    right_shoulder = _point(keypoints, scores, RIGHT_SHOULDER, threshold)

    if person_height is None or left_shoulder is None or right_shoulder is None:
        return (
            None,
            "none",
            visible,
            wrist_confidence,
            hip_confidence,
            (elbow_degrees[0], elbow_degrees[1]),
        )

    shoulder_y = (left_shoulder[1] + right_shoulder[1]) / 2.0
    hip_y, hip_source = _hip_metrics(
        keypoints, scores, threshold, shoulder_y, person_height
    )
    torso = _torso_height(shoulder_y, hip_y, person_height)
    source = "hips" if hip_source == "hips" and hip_y - shoulder_y > 1e-6 else "fallback"

    return (
        torso,
        source,
        visible,
        wrist_confidence,
        hip_confidence,
        (elbow_degrees[0], elbow_degrees[1]),
    )


def analyze(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
) -> GestureAnalysis:
    torso_px, torso_source, visible, wrist_conf, hip_conf, elbows = _metrics(
        keypoints, scores, threshold
    )
    charging = hands_together(keypoints, scores, threshold)
    firing = arms_extended(keypoints, scores, threshold)

    return GestureAnalysis(
        hands_together=charging,
        arms_extended=firing,
        gesture="firing" if firing else "charging" if charging else "idle",
        torso_px=torso_px,
        torso_source=torso_source,
        visible_keypoints=visible,
        wrist_confidence=wrist_conf,
        hip_confidence=hip_conf,
        elbow_degrees=elbows,
    )


def analysis_payload(analysis: GestureAnalysis, frame_height: float) -> dict:
    """Resumo que vai no protocolo: tronco em fração do frame, sem keypoints."""
    torso = (
        -1.0
        if analysis.torso_px is None or frame_height <= 0.0
        else round(analysis.torso_px / frame_height, 4)
    )

    return {
        "torso": torso,
        "torso_source": analysis.torso_source,
        "visible": int(analysis.visible_keypoints),
        "wrist_conf": [round(value, 3) for value in analysis.wrist_confidence],
        "hip_conf": [round(value, 3) for value in analysis.hip_confidence],
        "elbow": [round(value, 1) for value in analysis.elbow_degrees],
    }


def normalize_keypoints(
    keypoints: Sequence[Sequence[float]],
    frame_width: float,
    frame_height: float,
) -> list[list[float]]:
    """Converte keypoints de pixels para fração do frame, preservando (0,0)."""
    if frame_width <= 0.0 or frame_height <= 0.0:
        return [[float(x), float(y)] for x, y in keypoints]

    normalized: list[list[float]] = []
    for point in keypoints:
        x, y = (float(value) for value in point[:2])
        if x == 0.0 and y == 0.0:
            normalized.append([0.0, 0.0])
        else:
            normalized.append([x / frame_width, y / frame_height])

    return normalized


def hands_together(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
) -> bool:
    person_height = _person_height(keypoints, scores, threshold)
    if person_height is None:
        return False

    left_wrist = _point(keypoints, scores, LEFT_WRIST, threshold)
    right_wrist = _point(keypoints, scores, RIGHT_WRIST, threshold)
    left_shoulder = _point(keypoints, scores, LEFT_SHOULDER, threshold)
    right_shoulder = _point(keypoints, scores, RIGHT_SHOULDER, threshold)

    if None in (left_wrist, right_wrist, left_shoulder, right_shoulder):
        return False

    shoulder_y = (left_shoulder[1] + right_shoulder[1]) / 2.0
    hip_y = _hip_y(keypoints, scores, threshold, shoulder_y, person_height)
    torso = _torso_height(shoulder_y, hip_y, person_height)

    if _distance(left_wrist, right_wrist) > CHARGE_WRIST_SPREAD * torso:
        return False

    minimum_y = shoulder_y + CHARGE_HIP_MARGIN * torso
    maximum_y = hip_y + CHARGE_HIP_MARGIN * torso

    for wrist in (left_wrist, right_wrist):
        if not minimum_y <= wrist[1] <= maximum_y:
            return False

    if (
        _distance(left_wrist, left_shoulder) > CHARGE_ARM_REACH * torso
        or _distance(right_wrist, right_shoulder) > CHARGE_ARM_REACH * torso
    ):
        return False

    left_elbow = _point(keypoints, scores, LEFT_ELBOW, threshold)
    right_elbow = _point(keypoints, scores, RIGHT_ELBOW, threshold)

    if left_elbow is None or right_elbow is None:
        return False

    return (
        _elbow_angle(left_shoulder, left_elbow, left_wrist)
        <= CHARGE_ELBOW_MAX_DEGREES
        and _elbow_angle(right_shoulder, right_elbow, right_wrist)
        <= CHARGE_ELBOW_MAX_DEGREES
    )


def arms_extended(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
) -> bool:
    person_height = _person_height(keypoints, scores, threshold)
    if person_height is None:
        return False

    left_wrist = _point(keypoints, scores, LEFT_WRIST, threshold)
    right_wrist = _point(keypoints, scores, RIGHT_WRIST, threshold)
    left_shoulder = _point(keypoints, scores, LEFT_SHOULDER, threshold)
    right_shoulder = _point(keypoints, scores, RIGHT_SHOULDER, threshold)

    if None in (left_wrist, right_wrist, left_shoulder, right_shoulder):
        return False

    shoulder_y = (left_shoulder[1] + right_shoulder[1]) / 2.0
    hip_y = _hip_y(keypoints, scores, threshold, shoulder_y, person_height)
    torso = _torso_height(shoulder_y, hip_y, person_height)

    # Alternativa natural: as duas mãos acima dos ombros e afastadas, mesmo
    # que os braços venham na direção da câmera (a distância 2D encolhe).
    # Precisa vir antes da faixa de altura, senão mãos muito altas são
    # rejeitadas antes de chegar aqui.
    hands_high = (
        left_wrist[1] < shoulder_y - FIRE_HANDS_HIGH * torso
        and right_wrist[1] < shoulder_y - FIRE_HANDS_HIGH * torso
    )

    if (
        hands_high
        and _distance(left_wrist, right_wrist)
        >= FIRE_HANDS_HIGH_SPREAD * torso
    ):
        return True

    # Kamehameha com as mãos juntas acima da cabeça: um cotovelo pode aparecer
    # dobrado na projeção 2D. Um braço comprovadamente esticado basta, mas os
    # dois dobrados continuam rejeitados.
    if (
        hands_high
        and _distance(left_wrist, right_wrist) <= FIRE_CLASPED_SPREAD * torso
    ):
        clasped_angles = []
        for shoulder_index, elbow_index, wrist_index in ARMS:
            shoulder = _point(keypoints, scores, shoulder_index, threshold)
            elbow = _point(keypoints, scores, elbow_index, threshold)
            wrist = _point(keypoints, scores, wrist_index, threshold)
            if shoulder is None or elbow is None or wrist is None:
                return False
            clasped_angles.append(_elbow_angle(shoulder, elbow, wrist))

        if max(clasped_angles) >= FIRE_ELBOW_DEGREES:
            return True

    # Braços estendidos à frente/para os lados: os punhos ficam na altura do
    # peito. Não comparamos a distância ombro→punho com a altura do corpo,
    # porque um braço humano (~0.32 da altura) nunca alcança o limiar antigo.
    minimum_y = shoulder_y - FIRE_SHOULDER_MARGIN * torso
    maximum_y = shoulder_y + FIRE_CHEST_DROP * torso

    for wrist in (left_wrist, right_wrist):
        if not minimum_y <= wrist[1] <= maximum_y:
            return False

    for shoulder_index, elbow_index, wrist_index in ARMS:
        shoulder = _point(keypoints, scores, shoulder_index, threshold)
        elbow = _point(keypoints, scores, elbow_index, threshold)
        wrist = _point(keypoints, scores, wrist_index, threshold)

        if shoulder is None or elbow is None or wrist is None:
            return False
        if _elbow_angle(shoulder, elbow, wrist) < FIRE_ELBOW_DEGREES:
            return False

    return True


def classify_gesture(
    keypoints: Sequence[Sequence[float]],
    scores: Sequence[float],
    threshold: float,
) -> str:
    if arms_extended(keypoints, scores, threshold):
        return "firing"
    if hands_together(keypoints, scores, threshold):
        return "charging"
    return "idle"
