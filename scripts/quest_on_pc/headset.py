"""The simulated headset of the Quest view on a PC (T-540): where head and hands are, and the packet for Monado.

Pure, standard library only: it runs with the Python of the Ubuntu folder that ``setup.sh`` makes. The packet is
``struct r_remote_data`` of Monado 25.0's remote driver (``src/xrt/drivers/remote/r_interface.h``, header "mndrmt3",
376 bytes, little endian), as in ``godot/runtime_tests/simulated/RemoteState.cs``. Metres, y up, ahead is -z.
"""

from __future__ import annotations

import math
import struct
from dataclasses import dataclass, field

PORT = 4242
HEADER = b"mndrmt3\0"
SIZE = 376
VIEW = (1.2, 1.35)
"""Half of the view's width and height as tangents: 100 x 107 degrees. The same shape as Monado's picture for one eye
(960 x 1080 pixels), so that nothing looks stretched in a window; the Quest 3 has about 110 x 96 degrees."""
EYES_M = 0.063

Vector = tuple[float, float, float]
Quaternion = tuple[float, float, float, float]
"""x, y, z, w."""

BUTTONS = ("system", "a", "b", "stick_click")
"""On the left hand Monado reports "a" and "b" as X and Y, and "system" as the menu button."""


def turn(yaw: float, pitch: float) -> Quaternion:
    """The direction ``yaw`` (radians, to the left) and then ``pitch`` (up); level sideways."""
    sy, cy, sp, cp = math.sin(yaw / 2), math.cos(yaw / 2), math.sin(pitch / 2), math.cos(pitch / 2)
    return (cy * sp, sy * cp, -sy * sp, cy * cp)


@dataclass
class Hand:
    """One Touch controller."""

    at: Vector = (0.0, 1.2, -0.3)
    turn: Quaternion = (0.0, 0.0, 0.0, 1.0)
    trigger: float = 0.0
    grip: float = 0.0
    stick: tuple[float, float] = (0.0, 0.0)
    pressed: set[str] = field(default_factory=set)
    tracked: bool = True

    def packed(self) -> bytes:
        def twice(on: bool) -> tuple[bool, bool]:  # pressed and touched
            return on, on

        flags = [
            False,  # hand tracking
            self.tracked,
            *(flag for name in ("system", "a", "b") for flag in twice(name in self.pressed)),
            self.trigger > 0.9,
            self.trigger > 0,
            "stick_click" in self.pressed,
            "stick_click" in self.pressed or self.stick != (0.0, 0.0),
            *[False] * 4,  # trackpad and padding
        ]
        numbers = [*self.turn, *self.at, *[0.0] * 11]  # then speeds and fingers
        numbers += [self.trigger, self.grip, self.grip, *self.stick, 0.0, 0.0, 0.0]
        return struct.pack("<26f16?", *numbers, *flags)


def packet(head_at: Vector, head_turn: Quaternion, left: Hand, right: Hand, view: tuple[float, float] = VIEW) -> bytes:
    """What the remote driver takes: the view of each eye, the head and both hands."""
    data = HEADER
    across, up = math.atan(view[0]), math.atan(view[1])
    for side in (-0.5, 0.5):
        data += struct.pack("<11fI", -across, across, up, -up, 0, 0, 0, 1, side * EYES_M, 0, 0, 0)
    data += struct.pack("<7fI", *head_turn, *head_at, 1)  # 1: use the views above
    return data + left.packed() + right.packed()
