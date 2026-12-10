"""Publicação do protocolo de pose via UDP."""

from __future__ import annotations

import json
import socket
from dataclasses import dataclass, field
from typing import Protocol, Sequence

from .tracker import Snapshot, TrackView

PROTOCOL_VERSION = 2
VALID_STATUS = {"ok", "warming_up", "stale", "offline"}


@dataclass
class ProtocolFrame:
    seq: int
    status: str
    detected: int
    raised: int
    fps: float
    people: Sequence[TrackView] = field(default_factory=tuple)
    session: str = ""
    telemetry: bool = False
    recording: str = ""

    def payload(self, include_people: bool = True) -> dict:
        status = self.status if self.status in VALID_STATUS else "ok"
        detected = max(0, int(self.detected))
        raised = max(0, min(int(self.raised), detected))

        data = {
            "v": PROTOCOL_VERSION,
            "seq": int(self.seq),
            "status": status,
            "detected": detected,
            "raised": raised,
            "fps": round(max(0.0, float(self.fps)), 2),
        }

        if self.session:
            data["session"] = self.session

        if self.telemetry:
            data["telemetry"] = True
        if self.recording:
            data["recording"] = self.recording

        if include_people:
            data["people"] = [person.to_payload() for person in self.people]

        return data

    def encode(self, include_people: bool = True) -> bytes:
        return json.dumps(
            self.payload(include_people),
            separators=(",", ":"),
            ensure_ascii=False,
        ).encode("utf-8")


class FrameSender(Protocol):
    def send(self, frame: ProtocolFrame) -> None: ...

    def close(self) -> None: ...


class NullSender:
    def __init__(self) -> None:
        self.last_frame: ProtocolFrame | None = None

    def send(self, frame: ProtocolFrame) -> None:
        self.last_frame = frame

    def close(self) -> None:
        pass


class UdpSender:
    def __init__(self, host: str, port: int, *, include_people: bool = True) -> None:
        self.address = (host, int(port))
        self.include_people = include_people
        self._socket = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.sent = 0

    def send(self, frame: ProtocolFrame) -> None:
        self._socket.sendto(frame.encode(self.include_people), self.address)
        self.sent += 1

    def close(self) -> None:
        self._socket.close()


def make_frame(
    seq: int,
    status: str,
    snapshot: Snapshot,
    fps: float,
    session: str = "",
    telemetry: bool = False,
    recording: str = "",
) -> ProtocolFrame:
    return ProtocolFrame(
        seq=seq,
        status=status,
        detected=snapshot.detected,
        raised=snapshot.raised,
        fps=fps,
        people=snapshot.people,
        session=session,
        telemetry=telemetry,
        recording=recording,
    )
