"""Janela interativa para desenhar a ROI de participação."""

from __future__ import annotations

from typing import Any, Sequence

try:  # pragma: no cover - depende do ambiente
    import cv2  # type: ignore
except ImportError:  # pragma: no cover
    cv2 = None  # type: ignore


class CalibrationUnavailable(RuntimeError):
    pass


def calibrate_roi(
    frame: Any,
    initial_roi: Sequence[float] = (0.0, 0.0, 1.0, 1.0),
    title: str = "Genki Dama - calibracao de ROI",
) -> list[float] | None:
    """Abre a janela de seleção e devolve a ROI normalizada, ou None."""
    if cv2 is None:
        raise CalibrationUnavailable(
            "A calibração exige OpenCV com interface gráfica."
        )

    if frame is None:
        raise CalibrationUnavailable("Não há frame da câmera para calibrar.")

    height, width = frame.shape[:2]
    x, y, roi_width, roi_height = (float(value) for value in initial_roi)

    start = [int(x * width), int(y * height)]
    end = [int((x + roi_width) * width), int((y + roi_height) * height)]
    state = {"dragging": False}

    def on_mouse(event: int, mouse_x: int, mouse_y: int, flags: int, data: object) -> None:
        if event == cv2.EVENT_LBUTTONDOWN:
            start[0], start[1] = mouse_x, mouse_y
            end[0], end[1] = mouse_x, mouse_y
            state["dragging"] = True
        elif event == cv2.EVENT_MOUSEMOVE and state["dragging"]:
            end[0], end[1] = mouse_x, mouse_y
        elif event == cv2.EVENT_LBUTTONUP:
            end[0], end[1] = mouse_x, mouse_y
            state["dragging"] = False

    cv2.namedWindow(title, cv2.WINDOW_NORMAL)
    cv2.setMouseCallback(title, on_mouse)

    try:
        while True:
            preview = frame.copy()

            x1, y1 = min(start[0], end[0]), min(start[1], end[1])
            x2, y2 = max(start[0], end[0]), max(start[1], end[1])

            if x2 - x1 > 2 and y2 - y1 > 2:
                cv2.rectangle(preview, (x1, y1), (x2, y2), (0, 220, 255), 2)
                cv2.putText(
                    preview,
                    f"{x2 - x1}x{y2 - y1}",
                    (x1, max(16, y1 - 6)),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.5,
                    (0, 220, 255),
                    1,
                    cv2.LINE_AA,
                )

            cv2.putText(
                preview,
                "Arraste a area de participacao | Enter salva | R limpa | Esc cancela",
                (12, 26),
                cv2.FONT_HERSHEY_SIMPLEX,
                0.55,
                (0, 255, 180),
                2,
                cv2.LINE_AA,
            )
            cv2.imshow(title, preview)

            key = cv2.waitKey(30) & 0xFF

            if key in (27, ord("q")):
                return None

            if key == ord("r"):
                start[0] = start[1] = end[0] = end[1] = 0
                continue

            if key in (10, 13):
                if x2 - x1 <= 2 or y2 - y1 <= 2:
                    continue

                return [
                    max(0.0, min(1.0, x1 / width)),
                    max(0.0, min(1.0, y1 / height)),
                    max(0.01, min(1.0, (x2 - x1) / width)),
                    max(0.01, min(1.0, (y2 - y1) / height)),
                ]
    finally:
        cv2.destroyWindow(title)
