"""Mouse and keys as the head and hands of the simulated headset (T-540). Pure: no window, no socket, no clock.

``window_input.gd`` reports what happens in the game's window, ``Controls.take`` notes it, ``Controls.step`` moves
head and hands and ``Controls.packet`` is what Monado gets. Keys have the names of their places on a US keyboard, as
Godot's ``physical_keycode`` gives them, so W A S D lie together on every keyboard. Where the desktop game has a key
for something, it is the same one.
"""

from __future__ import annotations

import math
from dataclasses import dataclass, field

from headset import EYES_M, VIEW, Hand, Vector, packet, turn

Lines = tuple[tuple[str, str, tuple[str, ...]], ...]
_WALK: Lines = (
    ("W A S D", "walk in the room", ("W", "A", "S", "D")),
    ("\u2190 \u2192", "turn by one step (right stick)", ("Left", "Right")),
    ("\u2191 \u2193", "look up and down", ("Up", "Down")),
    ("R", "look straight; head and hands back", ("R",)),
    ("Space", "aim the jump, let go to jump (left stick)", ("Space",)),
)
_BUTTONS: Lines = (
    ("Right click, X", "grip: use the tool in hand", ("MouseRight", "X")),
    ("Q", "A: next tool", ("Q",)),
    ("C", "B: climb down, go back", ("C",)),
    ("I", "X: equipment", ("I",)),
    ("T", "Y: task panel", ("T",)),
    ("Esc", "menu: pause", ("Escape",)),
    ("Wheel, Page up, Page down", "scroll a board (right stick)", ("PageUp", "PageDown")),
    ("G", "press right stick: turning step", ("G",)),
    ("F", "press left stick: dark edges", ("F",)),
)
KEYS: dict[bool, tuple[tuple[str, Lines], ...]] = {
    remote: (
        ("Look and walk", (*look, *_WALK)),
        ("Buttons", ((f"{click}, E", "trigger: act, choose", ("MouseLeft", "E")), *_BUTTONS)),
        (
            "Hands",
            (
                ("Hold Shift", "left hand up, to read its boards", ("Shift",)),
                ("Hold Ctrl", f"{mover} the right hand", ("Ctrl",)),
                ("Ctrl + Shift", f"{mover} the left hand", ()),
            ),
        ),
    )
    for remote, look, click, mover in (
        (False, (("Mouse", "look; the right hand points at the middle", ()),), "Left click", "mouse and wheel move"),
        (
            True,
            (
                ("Hold the left button and move", "look around", ("Drag",)),
                ("Pointer", "the right hand points at it", ()),
            ),
            "Short left click",
            "left button and wheel move",
        ),
    )
}
"""The groups of the key list, for a remote desktop's mouse and for a captured one: what is written on the key, what it
does, and the keys that light the line up.
"""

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

HEAD_M = 1.6
WALK_MPS = 1.6
"""A person's walk. The app takes more than 3.5 m/s for a jump of the tracking (``HeadTrack.cs``)."""
LOOK_PER_PIXEL = 0.0022
"""As in the desktop game (``PlayerMotion.cs``)."""
MAX_PITCH = math.radians(60)
"""Up and down; further than this, a view that went too far would show nothing but the floor."""
LOOK_KEYS = math.radians(45)
"""How fast the keys look up and down, each second."""
CLICK_PX = 6
"""A press that moves no further is a click of the free pointer, else it looks around."""
JUMP_SHARE, JUMP_LEAST_PX = 0.25, 200
"""A held pointer that is suddenly so much of the window's width away was put there: no movement."""
SETTLE_S = 0.06
"""The hand points at the clicked place for so long before the trigger: a remote pointer comes from anywhere."""

RIGHT_AT: Vector = (0.2, -0.32, -0.4)
LEFT_AT: Vector = (-0.24, -0.42, -0.38)
"""The hands from the head, in the direction it faces: right, up, back (as ``SimulatedRun.cs``)."""
LEFT_READ: Vector = (-0.02, -0.26, -0.44)
"""The left hand while Shift holds it up."""
LEFT_READ_PITCH = -0.38
MEET_M, NEAREST_M = 1.5, 0.5
"""How far ahead the right hand's ray meets the view if nothing is there, and at least."""
HAND_PER_PIXEL, HAND_PER_NOTCH, HAND_REACH_M = 0.001, 0.04, 0.5
SHORTEST_PRESS_S = 0.12
"""A tap lasts at least this long, else it could fall between two pictures."""
NOTCH_S, SCROLL_AT_MOST_S = 0.1, 0.5
AGAIN_S, AGAIN_PX = 0.5, 10
"""A double click: the second click on the same place of a dialog does not count, nor does any trigger so soon after a
dialog closed. The app takes a trigger anywhere at a station for "open the next question"."""
LOST_S = 0.3
"""So long the hands count as lost after a release that the player did not mean: a stick let go would jump, a trigger
choose.
"""


def picture_scale(size: tuple[float, float], view: tuple[float, float]) -> float:
    """Pixels of the window for a tangent of 1: Godot fills the window with the eye's picture and cuts off the rest."""
    return max(size[0] / (2 * view[0]), size[1] / (2 * view[1]))


def _depth(told: float) -> float:
    return max(NEAREST_M, float(told) or MEET_M)


def _clamp(value: float, limit: float) -> float:
    return max(-limit, min(limit, value))


@dataclass
class Controls:
    """The state of head and hands."""

    view: tuple[float, float] = VIEW
    remote: bool = False
    """The mouse is a free pointer (T-377, T-392): dragging looks, the hand points at it, a click is the trigger."""
    settle_s: float = SETTLE_S
    tap_s: float = SHORTEST_PRESS_S
    again_s: float = AGAIN_S
    now: float = 0.0
    active: bool = False
    yaw: float = 0.0
    pitch: float = 0.0
    x: float = 0.0
    z: float = 0.0
    moved: dict[str, list[float]] = field(default_factory=lambda: {"left": [0.0] * 3, "right": [0.0] * 3})
    held: set[str] = field(default_factory=set)
    _until: dict[str, float] = field(default_factory=dict)
    _from: dict[str, float] = field(default_factory=dict)
    _goal: Vector | None = None  # what the last click meant, in the room
    _spot: tuple[float, float] = (0.0, 0.0)  # where the hand points in the picture, as tangents: right, up
    _drag: tuple[int, int] | None = None  # the held pointer's last place
    _click: bool = False  # it has not moved since the press
    _inside: bool = True
    _dialog: bool = False
    _closed: float = -math.inf  # when the last dialog closed
    _last: tuple[float, float, float] = (-math.inf, 0, 0)  # the last click: when, where
    _muted: set[str] = field(default_factory=set)  # pressed too soon, until they are let go
    depth: float = MEET_M  # how far ahead the thing is that is seen there
    _scroll: tuple[int, float] = (0, 0.0)
    _lost: float = -1.0
    _raised: float | None = None  # the direction in which the left hand was raised

    def take(self, news: dict) -> None:
        """One report of the game's window: ``active``, ``keys`` (down now or since the last report), ``dx``, ``dy``,
        ``wheel``, ``dialog`` (one is open), ``depth`` (how far ahead the thing in the middle or under the pointer is,
        0: nothing); of a free pointer ``pointer`` (what it did, in order) and the window's ``size``.
        """
        if not news.get("active"):
            self.release()
            return
        self.active = True
        keys = set(news.get("keys", ()))
        self.depth = _depth(news.get("depth", 0))
        if self._dialog and not news.get("dialog"):
            self._closed = self.now
            if self._from.get("MouseLeft", 0) > self.now:
                self._until.pop("MouseLeft", None)  # a click that has not begun was meant for the dialog
        self._dialog = bool(news.get("dialog"))
        if self._soon():
            self._muted |= (keys - self.held) & set(TRIGGER)
        self._muted &= keys
        keys -= self._muted
        if self.remote:
            self._point(news.get("pointer", ()), news.get("size", (1, 1)), keys)
            if not self._inside:
                keys -= {"MouseRight"}
                self._until.pop("MouseRight", None)
        for key in keys - self.held:
            self._until[key] = self.now + self.tap_s
        if "R" in keys - self.held:
            self.start_pose()
        self.held = keys
        raised = "Shift" in keys and "Ctrl" not in keys
        self._raised = (self.yaw if self._raised is None else self._raised) if raised else None
        self._mouse(float(news.get("dx", 0)), float(news.get("dy", 0)), int(news.get("wheel", 0)), keys)

    def _point(self, events: list, size: tuple[int, int], keys: set[str]) -> None:
        """What the free pointer did. Leaving the picture lets go; only a new press takes hold again."""
        scale = picture_scale(size, self.view)
        for what, x, y, *ahead in events:
            self._inside = 0 <= x < size[0] and 0 <= y < size[1]
            if not self._inside:
                self._drag, self._spot = None, (0.0, 0.0)
                continue
            self._spot = ((x - size[0] / 2) / scale, (size[1] / 2 - y) / scale)
            if what == "press":
                self._drag, self._click = (x, y), True
            elif self._drag and what in ("drag", "release"):
                dx, dy = x - self._drag[0], y - self._drag[1]
                far = math.hypot(dx, dy)
                if far > CLICK_PX or not self._click:
                    self._drag, self._click = (x, y), False
                    if far <= max(JUMP_LEAST_PX, JUMP_SHARE * size[0]):
                        self._mouse(dx, dy, 0, keys)
            if what in ("release", "hover"):  # hover: the release was missed
                if what == "release" and self._drag and self._click and self._counts(x, y):
                    self._from["MouseLeft"] = self.now + self.settle_s
                    self._until["MouseLeft"] = self.now + self.settle_s + self.tap_s
                    self._goal = self._ahead(_depth(ahead[0]) if ahead else self.depth)
                self._drag = None

    def _soon(self) -> bool:
        return self.now < self._closed + self.again_s

    def _counts(self, x: float, y: float) -> bool:
        """A click, not the second one of a double click."""
        when, *where = self._last
        self._last = (self.now, x, y)
        twice = self._dialog and self.now < when + self.again_s and math.dist(where, (x, y)) <= AGAIN_PX
        return not twice and not self._soon()

    def _mouse(self, dx: float, dy: float, wheel: int, keys: set[str]) -> None:
        """The view turns, or with Ctrl a hand moves."""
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
        self._from.clear()
        self._drag, self._spot = None, (0.0, 0.0)
        self._scroll = (0, 0.0)

    def start_pose(self) -> None:
        self.yaw = self.pitch = self.x = self.z = 0.0
        self.moved = {"left": [0.0] * 3, "right": [0.0] * 3}

    def step(self, seconds: float) -> None:
        """Time goes on; the head walks."""
        self.now += seconds
        self._until = {key: end for key, end in self._until.items() if end > self.now}
        self.pitch = _clamp(self.pitch + self._way("Up", "Down") * LOOK_KEYS * min(seconds, 0.1), MAX_PITCH)
        ahead, side = self._way("W", "S"), self._way("D", "A")
        if ahead or side:
            by = WALK_MPS * min(seconds, 0.1) / math.hypot(ahead, side)
            self.x += by * (side * math.cos(self.yaw) - ahead * math.sin(self.yaw))
            self.z += by * (-side * math.sin(self.yaw) - ahead * math.cos(self.yaw))

    def down(self, *keys: str) -> bool:
        """One of the keys is pressed, or was tapped a moment ago. ``Drag``: the free pointer looks around."""
        if "Drag" in keys and self._drag and not self._click:
            return True
        return any(key in self.held or (key in self._until and self.now >= self._from.get(key, 0)) for key in keys)

    def _way(self, forth: str, back: str) -> int:
        return self.down(forth) - self.down(back)

    @property
    def head(self) -> Vector:
        return (self.x, HEAD_M, self.z)

    def _beside(self, offset: Vector, yaw: float) -> Vector:
        right, up, back = offset
        x, y, z = self.head
        return (
            x + right * math.cos(yaw) + back * math.sin(yaw),
            y + up,
            z - right * math.sin(yaw) + back * math.cos(yaw),
        )

    def _ahead(self, meet: float) -> Vector:
        """The place in the room that is seen in the middle of the picture, or under the free pointer."""
        across, up = (meet * tangent for tangent in self._spot)
        eye = -EYES_M / 2  # the window shows what the left eye sees
        level = meet * math.cos(self.pitch) - up * math.sin(self.pitch)
        rise = meet * math.sin(self.pitch) + up * math.cos(self.pitch)
        return self._beside((across + eye, rise, -level), self.yaw)

    def right_hand(self) -> Hand:
        """At the hip's height; it points at what is seen there, and at a clicked thing until the trigger is let go."""
        at = self._beside(tuple(a + b for a, b in zip(RIGHT_AT, self.moved["right"], strict=True)), self.yaw)
        clicked = self._goal if self.remote and "MouseLeft" in self._until else None
        goal = clicked or self._ahead(self.depth)
        dx, dy, dz = (g - a for g, a in zip(goal, at, strict=True))
        return Hand(
            at=at,
            turn=turn(math.atan2(-dx, -dz), math.atan2(dy, math.hypot(dx, dz))),
            trigger=float(self.down(*TRIGGER)),
            grip=float(self.down(*GRIP)),
            stick=(float(self._way("Right", "Left")), float(self._way("PageUp", "PageDown") or self._notch())),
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
