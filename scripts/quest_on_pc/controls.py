"""Mouse and keys as the head and hands of the simulated headset (T-540). Pure: no window, no socket, no clock.

``window_input.gd`` reports what happens in the game's window, ``Controls.take`` notes it, ``Controls.step`` moves
head and hands and ``Controls.packet`` is what Monado gets. Keys have the names of their places on a US keyboard, as
Godot's ``physical_keycode`` gives them, so W A S D lie together on every keyboard. Where the desktop game has a key
for something, it is the same one.
"""

from __future__ import annotations

import math
from dataclasses import dataclass, field

from headset import VIEW, Hand, Vector, packet, turn

KEYS: tuple[tuple[str, tuple[tuple[str, str, tuple[str, ...]], ...]], ...] = (
    (
        "Look and walk",
        (
            ("Mouse", "look; the right hand points at the middle", ()),
            ("W A S D", "walk in the room", ("W", "A", "S", "D")),
            ("Space", "aim the jump, let go to jump (left stick)", ("Space",)),
            ("\u2190 \u2192", "turn by one step (right stick)", ("Left", "Right")),
            ("R", "head and hands back to the start", ("R",)),
        ),
    ),
    (
        "Buttons",
        (
            ("Left click, E", "trigger: act, choose", ("MouseLeft", "E")),
            ("Right click, X", "grip: use the tool in hand", ("MouseRight", "X")),
            ("Q", "A: next tool", ("Q",)),
            ("C", "B: climb down, go back", ("C",)),
            ("I", "X: equipment", ("I",)),
            ("T", "Y: task panel", ("T",)),
            ("Esc", "menu: pause", ("Escape",)),
            ("Wheel, \u2191 \u2193", "scroll a board (right stick)", ("Up", "Down")),
            ("G", "press right stick: turning step", ("G",)),
            ("F", "press left stick: dark edges", ("F",)),
        ),
    ),
    (
        "Hands",
        (
            ("Hold Shift", "left hand up, to read its boards", ("Shift",)),
            ("Hold Ctrl", "mouse and wheel move the right hand", ("Ctrl",)),
            ("Ctrl + Shift", "mouse and wheel move the left hand", ()),
        ),
    ),
)
"""The groups of the key list: what is written on the key, what it does, and the keys that light the line up."""

FREE_KEY = "F10"
"""Gives the mouse back; ``window_input.gd`` handles it."""

BUTTONS = {
    "Escape": ("left", "system"),
    "I": ("left", "a"),
    "T": ("left", "b"),
    "F": ("left", "stick_click"),
    "Q": ("right", "a"),
    "C": ("right", "b"),
    "G": ("right", "stick_click"),
}
TRIGGER, GRIP = ("MouseLeft", "E"), ("MouseRight", "X")

EYES_M = 1.6
WALK_MPS = 1.6
"""A person's walk. The app takes more than 3.5 m/s for a jump of the tracking (``HeadTrack.cs``)."""
LOOK_PER_PIXEL = 0.0022
MAX_PITCH = 1.35
"""Both as in the desktop game (``PlayerMotion.cs``)."""

RIGHT_AT: Vector = (0.2, -0.32, -0.4)
LEFT_AT: Vector = (-0.24, -0.42, -0.38)
"""The hands from the head, in the direction it faces: right, up, back (as ``SimulatedRun.cs``)."""
LEFT_READ: Vector = (-0.02, -0.26, -0.44)
"""The left hand while Shift holds it up."""
LEFT_READ_PITCH = -0.38
MEET_M, MEET_NEAR_M = 1.5, 0.5
"""How far away the right hand's ray meets the view: at the dialogs' board, or at the raised left hand's."""
HAND_PER_PIXEL, HAND_PER_NOTCH, HAND_REACH_M = 0.001, 0.04, 0.5
SHORTEST_PRESS_S = 0.12
"""A tap lasts at least this long, else it could fall between two pictures."""
NOTCH_S, SCROLL_AT_MOST_S = 0.1, 0.5
LOST_S = 0.3
"""So long the hands count as lost after a release that the player did not mean: a stick let go would jump, a trigger
choose.
"""


def _clamp(value: float, limit: float) -> float:
    return max(-limit, min(limit, value))


@dataclass
class Controls:
    """The state of head and hands."""

    view: tuple[float, float] = VIEW
    now: float = 0.0
    active: bool = False
    yaw: float = 0.0
    pitch: float = 0.0
    x: float = 0.0
    z: float = 0.0
    moved: dict[str, list[float]] = field(default_factory=lambda: {"left": [0.0] * 3, "right": [0.0] * 3})
    held: set[str] = field(default_factory=set)
    _until: dict[str, float] = field(default_factory=dict)
    _scroll: tuple[int, float] = (0, 0.0)
    _lost: float = -1.0
    _raised: float | None = None  # the direction in which the left hand was raised

    def take(self, news: dict) -> None:
        """One report of the game's window: ``active``, ``keys`` (down now or since the last report), ``dx``, ``dy``,
        ``wheel``.
        """
        if not news.get("active"):
            self.release()
            return
        self.active = True
        keys = set(news.get("keys", ()))
        for key in keys - self.held:
            self._until[key] = self.now + SHORTEST_PRESS_S
        if "R" in keys - self.held:
            self.start_pose()
        self.held = keys
        raised = "Shift" in keys and "Ctrl" not in keys
        self._raised = (self.yaw if self._raised is None else self._raised) if raised else None
        dx, dy, wheel = float(news.get("dx", 0)), float(news.get("dy", 0)), int(news.get("wheel", 0))
        if "Ctrl" in keys:
            hand = self.moved["left" if "Shift" in keys else "right"]
            for axis, by in enumerate((dx * HAND_PER_PIXEL, -dy * HAND_PER_PIXEL, -wheel * HAND_PER_NOTCH)):
                hand[axis] = _clamp(hand[axis] + by, HAND_REACH_M)
            return
        self.yaw = math.remainder(self.yaw - dx * LOOK_PER_PIXEL, math.tau)
        self.pitch = _clamp(self.pitch - dy * LOOK_PER_PIXEL, MAX_PITCH)
        if wheel:
            way = 1 if wheel > 0 else -1
            rest = max(self._scroll[1], self.now) if self._scroll[0] == way else self.now
            self._scroll = (way, min(rest + abs(wheel) * NOTCH_S, self.now + SCROLL_AT_MOST_S))

    def release(self) -> None:
        """The window has lost the mouse or gone silent: let everything go, without jumping or choosing anything."""
        if self.active and (self.held or self._until):
            self._lost = self.now + LOST_S
        self.active, self.held, self._raised = False, set(), None
        self._until.clear()
        self._scroll = (0, 0.0)

    def start_pose(self) -> None:
        self.yaw = self.pitch = self.x = self.z = 0.0
        self.moved = {"left": [0.0] * 3, "right": [0.0] * 3}

    def step(self, seconds: float) -> None:
        """Time goes on; the head walks."""
        self.now += seconds
        self._until = {key: end for key, end in self._until.items() if end > self.now}
        ahead, side = self._way("W", "S"), self._way("D", "A")
        if ahead or side:
            by = WALK_MPS * min(seconds, 0.1) / math.hypot(ahead, side)
            self.x += by * (side * math.cos(self.yaw) - ahead * math.sin(self.yaw))
            self.z += by * (-side * math.sin(self.yaw) - ahead * math.cos(self.yaw))

    def down(self, *keys: str) -> bool:
        """One of the keys is pressed, or was tapped a moment ago."""
        return any(key in self.held or key in self._until for key in keys)

    def _way(self, forth: str, back: str) -> int:
        return self.down(forth) - self.down(back)

    @property
    def head(self) -> Vector:
        return (self.x, EYES_M, self.z)

    def _beside(self, offset: Vector, yaw: float) -> Vector:
        right, up, back = offset
        x, y, z = self.head
        return (
            x + right * math.cos(yaw) + back * math.sin(yaw),
            y + up,
            z - right * math.sin(yaw) + back * math.cos(yaw),
        )

    def right_hand(self) -> Hand:
        """At the hip's height; it points at the place in the middle of the view."""
        at = self._beside(tuple(a + b for a, b in zip(RIGHT_AT, self.moved["right"], strict=True)), self.yaw)
        meet = MEET_M if self._raised is None else MEET_NEAR_M
        level = meet * math.cos(self.pitch)
        goal = (
            self.x - level * math.sin(self.yaw),
            EYES_M + meet * math.sin(self.pitch),
            self.z - level * math.cos(self.yaw),
        )
        dx, dy, dz = (g - a for g, a in zip(goal, at, strict=True))
        return Hand(
            at=at,
            turn=turn(math.atan2(-dx, -dz), math.atan2(dy, math.hypot(dx, dz))),
            trigger=float(self.down(*TRIGGER)),
            grip=float(self.down(*GRIP)),
            stick=(float(self._way("Right", "Left")), float(self._way("Up", "Down") or self._notch())),
            pressed=self._pressed("right"),
            tracked=self.now >= self._lost,
        )

    def left_hand(self) -> Hand:
        """Hanging, pointing where the head looks (so it throws the jump there), or held up with its boards towards
        the eyes.
        """
        raised = self._raised is not None
        yaw = self._raised if raised else self.yaw
        place = LEFT_READ if raised else LEFT_AT
        return Hand(
            at=self._beside(tuple(a + b for a, b in zip(place, self.moved["left"], strict=True)), yaw),
            turn=turn(yaw, LEFT_READ_PITCH if raised else self.pitch),
            stick=(0.0, float(self.down("Space"))),
            pressed=self._pressed("left"),
            tracked=self.now >= self._lost,
        )

    def _notch(self) -> int:
        return self._scroll[0] if self._scroll[1] > self.now else 0

    def _pressed(self, side: str) -> set[str]:
        return {button for key, (hand, button) in BUTTONS.items() if hand == side and self.down(key)}

    def packet(self) -> bytes:
        return packet(self.head, turn(self.yaw, self.pitch), self.left_hand(), self.right_hand(), self.view)
