"""Configuração do serviço de pose.

Todos os valores podem vir de um JSON, de argumentos de linha de comando ou
dos padrões abaixo. O arquivo de configuração é o mesmo usado pela ferramenta
de calibração de ROI.
"""

from __future__ import annotations

import json
import math
import os
from dataclasses import asdict, dataclass, field, fields
from pathlib import Path
from typing import Any


def _clamp(value: float, minimum: float, maximum: float) -> float:
    return max(minimum, min(maximum, value))


@dataclass
class ServiceConfig:
    # Transporte
    host: str = "127.0.0.1"
    port: int = 5005
    fps: float = 12.0

    # Captura
    source: str = "none"  # camera | video | none
    camera_index: int = 0
    video_path: str = ""
    width: int = 1280
    height: int = 720

    # Detector
    detector: str = "replay"  # replay | null | pose
    replay_path: str = ""
    replay_loop: bool = True

    # Modelo de pose
    pose_mode: str = "lightweight"  # lightweight | balanced | performance
    pose_device: str = "cpu"  # cpu | cuda
    keypoint_threshold: float = 0.30
    hand_margin: float = 0.08
    min_visible_keypoints: int = 6
    pose_padding: float = 0.05

    # ROI: x, y, largura, altura em coordenadas normalizadas (0..1)
    roi: list[float] = field(default_factory=lambda: [0.0, 0.0, 1.0, 1.0])

    # Filtros e tracker
    min_box_height: float = 0.06
    min_confidence: float = 0.35
    track_iou: float = 0.30
    track_max_age: int = 5
    track_min_hits: int = 3
    raised_on_frames: int = 3
    raised_off_frames: int = 5

    # Gesto de duelo (Kamehameha)
    duel_slots: str = "off"  # off | single | left_right
    duel_charge_seconds: float = 2.0
    duel_charge_decay_per_second: float = 0.15
    duel_gesture_on_frames: int = 3
    duel_gesture_off_frames: int = 5
    duel_fire_hold_seconds: float = 0.4
    duel_min_charge: float = 0.25

    # Protocolo / operação
    session_token: str = ""
    include_people: bool = True
    warmup_frames: int = 3
    preview: bool = False
    quiet: bool = False

    # Controle pelo menu do jogo
    control_enabled: bool = True
    control_port: int = 5006
    camera_scan_max: int = 8

    def sanitize(self) -> "ServiceConfig":
        """Corrige valores fora de faixa sem falhar a execução."""
        self.host = (self.host or "127.0.0.1").strip()
        self.port = int(_clamp(int(self.port), 1, 65535))
        self.fps = _clamp(float(self.fps), 1.0, 60.0)

        self.source = (self.source or "camera").lower()
        if self.source not in {"camera", "video", "none"}:
            self.source = "camera"
        self.detector = (self.detector or "replay").lower()

        self.pose_mode = (self.pose_mode or "lightweight").lower()
        if self.pose_mode not in {"lightweight", "balanced", "performance"}:
            self.pose_mode = "lightweight"
        self.pose_device = (self.pose_device or "cpu").lower()
        if self.pose_device not in {"cpu", "cuda"}:
            self.pose_device = "cpu"
        self.keypoint_threshold = _clamp(float(self.keypoint_threshold), 0.0, 1.0)
        self.hand_margin = _clamp(float(self.hand_margin), 0.0, 0.5)
        self.min_visible_keypoints = int(
            _clamp(int(self.min_visible_keypoints), 1, 17)
        )
        self.pose_padding = _clamp(float(self.pose_padding), 0.0, 0.5)

        self.camera_index = max(0, int(self.camera_index))
        self.width = int(_clamp(int(self.width), 160, 7680))
        self.height = int(_clamp(int(self.height), 120, 4320))

        roi = list(self.roi) if self.roi else [0.0, 0.0, 1.0, 1.0]
        if len(roi) != 4:
            roi = [0.0, 0.0, 1.0, 1.0]
        x, y, w, h = (float(v) for v in roi)
        x = _clamp(x, 0.0, 1.0)
        y = _clamp(y, 0.0, 1.0)
        w = _clamp(w, 0.01, 1.0 - x)
        h = _clamp(h, 0.01, 1.0 - y)
        self.roi = [x, y, w, h]

        self.min_box_height = _clamp(float(self.min_box_height), 0.0, 1.0)
        self.min_confidence = _clamp(float(self.min_confidence), 0.0, 1.0)
        self.track_iou = _clamp(float(self.track_iou), 0.0, 1.0)
        self.track_max_age = int(_clamp(int(self.track_max_age), 0, 120))
        self.track_min_hits = max(1, int(self.track_min_hits))
        self.raised_on_frames = max(1, int(self.raised_on_frames))
        self.raised_off_frames = max(1, int(self.raised_off_frames))

        self.duel_slots = (self.duel_slots or "off").lower()
        if self.duel_slots not in {"off", "single", "left_right"}:
            self.duel_slots = "off"
        self.duel_charge_seconds = _clamp(float(self.duel_charge_seconds), 0.1, 60.0)
        self.duel_charge_decay_per_second = _clamp(
            float(self.duel_charge_decay_per_second), 0.0, 10.0
        )
        self.duel_gesture_on_frames = max(1, int(self.duel_gesture_on_frames))
        self.duel_gesture_off_frames = max(1, int(self.duel_gesture_off_frames))
        self.duel_fire_hold_seconds = _clamp(float(self.duel_fire_hold_seconds), 0.0, 10.0)
        self.duel_min_charge = _clamp(float(self.duel_min_charge), 0.0, 1.0)
        self.warmup_frames = max(0, int(self.warmup_frames))
        self.session_token = str(self.session_token or "").strip()

        self.control_port = int(_clamp(int(self.control_port), 1, 65535))
        self.camera_scan_max = int(_clamp(int(self.camera_scan_max), 0, 16))

        return self

    def to_dict(self) -> dict[str, Any]:
        return asdict(self)

    def save(self, path: str | Path) -> None:
        target = Path(path)
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(
            json.dumps(self.to_dict(), indent=2, ensure_ascii=False) + "\n",
            encoding="utf-8",
        )

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "ServiceConfig":
        known = {item.name for item in fields(cls)}
        filtered = {key: value for key, value in data.items() if key in known}
        return cls(**filtered).sanitize()

    @classmethod
    def load(cls, path: str | Path) -> "ServiceConfig":
        source = Path(path)
        data = json.loads(source.read_text(encoding="utf-8"))
        if not isinstance(data, dict):
            raise ValueError(f"Configuração inválida em {source}: esperado um objeto JSON.")
        return cls.from_dict(data)


def merge_cli(config: ServiceConfig, values: dict[str, Any]) -> ServiceConfig:
    """Aplica apenas os argumentos explicitamente informados na CLI."""
    for key, value in values.items():
        if value is None:
            continue
        if not hasattr(config, key):
            continue
        setattr(config, key, value)
    return config.sanitize()


def parse_roi(value: str) -> list[float]:
    parts = [item.strip() for item in value.replace(";", ",").split(",")]
    if len(parts) != 4:
        raise ValueError("ROI deve ter quatro valores: x,y,largura,altura.")
    try:
        return [float(item) for item in parts]
    except ValueError as error:
        raise ValueError(f"ROI inválida: {value!r}") from error


def default_config_path() -> Path:
    """Caminho persistente compartilhado entre execuções do serviço."""
    override = os.environ.get("GENKI_POSE_CONFIG")
    if override:
        return Path(override).expanduser()

    if os.name == "nt":
        base = os.environ.get("APPDATA") or str(Path.home())
        return Path(base) / "genki-dama" / "pose_service.json"

    base = os.environ.get("XDG_CONFIG_HOME") or str(Path.home() / ".config")
    return Path(base) / "genki-dama" / "pose_service.json"


def format_roi(roi: list[float]) -> str:
    return ",".join(f"{value:.4f}" for value in roi)


def validate_replay_document(data: Any) -> list[dict[str, Any]]:
    """Valida o JSON de replay usado pelo detector sintético."""
    if not isinstance(data, list) or not data:
        raise ValueError("Replay deve ser uma lista JSON não vazia.")

    frames: list[dict[str, Any]] = []
    last_time = -math.inf

    for index, raw in enumerate(data):
        if not isinstance(raw, dict):
            raise ValueError(f"Replay: frame {index} não é um objeto.")

        try:
            time_value = float(raw["time"])
        except (KeyError, TypeError, ValueError) as error:
            raise ValueError(f"Replay: frame {index} sem 'time' numérico.") from error

        if not math.isfinite(time_value) or time_value < 0:
            raise ValueError(f"Replay: frame {index} tem 'time' inválido.")
        if time_value < last_time:
            raise ValueError(f"Replay: frame {index} está fora de ordem.")

        try:
            detected = max(0, int(raw.get("detected", 0)))
            raised = max(0, int(raw.get("raised", 0)))
        except (TypeError, ValueError) as error:
            raise ValueError(f"Replay: contagens inválidas no frame {index}.") from error

        status = str(raw.get("status", "ok")).lower()
        if status not in {"ok", "warming_up", "stale", "offline"}:
            raise ValueError(f"Replay: status inválido no frame {index}: {status!r}")

        people_raw = raw.get("people", [])
        if people_raw is None:
            people_raw = []
        if not isinstance(people_raw, list):
            raise ValueError(f"Replay: 'people' inválido no frame {index}.")

        people = []
        for person_raw in people_raw[:detected]:
            if not isinstance(person_raw, dict):
                raise ValueError(f"Replay: pessoa inválida no frame {index}.")
            people.append(
                {
                    "hands_together": bool(person_raw.get("hands_together", False)),
                    "arms_extended": bool(person_raw.get("arms_extended", False)),
                }
            )

        frames.append(
            {
                "time": time_value,
                "detected": detected,
                "raised": min(raised, detected),
                "status": status,
                "people": people,
            }
        )
        last_time = time_value

    return frames
