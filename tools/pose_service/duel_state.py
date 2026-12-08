"""Máquina de estados do gesto de duelo por pessoa.

Recebe as flags brutas de cada frame (mãos juntas / braços estendidos), aplica
histerese, acumula carga, detecta a borda de disparo e controla o tempo em que
o estado `firing` fica visível para o jogo. Pura: sem tempo real nem I/O.
"""

from __future__ import annotations

from dataclasses import dataclass, field

FIZZLE_HOLD_SECONDS = 0.4


@dataclass
class GestureState:
    on_frames: int = 3
    off_frames: int = 5
    charge_seconds: float = 2.0
    decay_per_second: float = 0.15
    fire_hold_seconds: float = 0.4
    min_charge: float = 0.25

    gesture: str = "idle"
    charge: float = 0.0
    fire_seq: int = 0

    _desired: str = field(default="idle", repr=False)
    _count: int = field(default=0, repr=False)
    _hold: float = field(default=0.0, repr=False)
    _fired_charge: float = field(default=0.0, repr=False)
    _armed: bool = field(default=True, repr=False)

    def update(self, hands_together: bool, arms_extended: bool, dt: float) -> None:
        dt = max(0.0, float(dt))
        desired = (
            "firing" if arms_extended else ("charging" if hands_together else "idle")
        )

        if desired == self._desired:
            self._count += 1
        else:
            self._desired = desired
            self._count = 1

        if desired == "charging":
            self.charge = min(1.0, self.charge + dt / max(0.1, self.charge_seconds))
        elif desired != "firing":
            self.charge = max(
                0.0, self.charge - dt * max(0.0, self.decay_per_second)
            )

        if desired != "firing" and self._count >= max(1, self.off_frames):
            self._armed = True

        if self._hold > 0.0:
            self._hold -= dt
            if self._hold <= 0.0:
                self._hold = 0.0
                self.gesture = "idle"
            return

        if desired == "firing" and self._count >= max(1, self.on_frames):
            if self._armed:
                self._fire()
            return

        if desired == "charging" and self._count >= max(1, self.on_frames):
            self.gesture = "charging"
            return

        if desired == "idle" and self._count >= max(1, self.off_frames):
            self.gesture = "idle"

    def _fire(self) -> None:
        self._armed = False
        charge = self.charge

        self._fired_charge = charge

        if charge >= self.min_charge:
            self.fire_seq += 1
            self.gesture = "firing"
            self._hold = max(0.0, self.fire_hold_seconds)
        else:
            self.gesture = "fizzle"
            self._hold = FIZZLE_HOLD_SECONDS

        self.charge = 0.0

    @property
    def published_charge(self) -> float:
        if self.gesture == "firing":
            return self._fired_charge
        return self.charge

    @property
    def fire_charge(self) -> float:
        """Carga do último disparo; permanece após o hold para o jogo não perdê-la."""
        return self._fired_charge

    def to_payload(self) -> dict:
        return {
            "gesture": self.gesture,
            "charge": round(max(0.0, min(1.0, self.published_charge)), 3),
            "fire_seq": int(self.fire_seq),
            "fire_charge": round(max(0.0, min(1.0, self.fire_charge)), 3),
        }
