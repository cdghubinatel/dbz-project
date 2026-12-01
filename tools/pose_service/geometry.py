"""Geometria normalizada usada por ROI, tracker e protocolo."""

from __future__ import annotations

from typing import Sequence, TypeAlias

Box: TypeAlias = tuple[float, float, float, float]  # x1, y1, x2, y2


def clamp(value: float, minimum: float = 0.0, maximum: float = 1.0) -> float:
    return max(minimum, min(maximum, value))


def normalize_box(box: Sequence[float]) -> Box:
    if len(box) != 4:
        raise ValueError("Caixa deve ter quatro valores.")

    x1, y1, x2, y2 = (clamp(float(value)) for value in box)
    if x2 < x1:
        x1, x2 = x2, x1
    if y2 < y1:
        y1, y2 = y2, y1
    return (x1, y1, x2, y2)


def roi_to_box(roi: Sequence[float]) -> Box:
    x, y, width, height = (float(value) for value in roi)
    return (x, y, x + width, y + height)


def box_area(box: Box) -> float:
    x1, y1, x2, y2 = box
    return max(0.0, x2 - x1) * max(0.0, y2 - y1)


def box_height(box: Box) -> float:
    return max(0.0, box[3] - box[1])


def box_center(box: Box) -> tuple[float, float]:
    return ((box[0] + box[2]) * 0.5, (box[1] + box[3]) * 0.5)


def center_inside(box: Box, roi: Sequence[float]) -> bool:
    cx, cy = box_center(box)
    x, y, width, height = (float(value) for value in roi)
    return x <= cx <= x + width and y <= cy <= y + height


def iou(first: Box, second: Box) -> float:
    x1 = max(first[0], second[0])
    y1 = max(first[1], second[1])
    x2 = min(first[2], second[2])
    y2 = min(first[3], second[3])

    intersection = max(0.0, x2 - x1) * max(0.0, y2 - y1)
    if intersection <= 0.0:
        return 0.0

    union = box_area(first) + box_area(second) - intersection
    if union <= 0.0:
        return 0.0

    return intersection / union
