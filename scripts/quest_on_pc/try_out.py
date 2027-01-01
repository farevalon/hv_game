"""Plays the start of a run with real key presses on the screen in memory (``play.sh <folder> --software``, T-540).

By default the mouse is a remote desktop's (``Remote``): absolute places of the pointer through XTEST, which is what
x11vnc does with a viewer's mouse. ``--mouse capture`` tries the captured mouse with relative movements.
xdotool presses what a player would press in the game's window, so everything takes part: ``window_input.gd``,
``bridge.py``, Monado and the game's OpenXR. Software drawing shows about one picture a second, so it waits for
pictures (``bridge.py`` counts them), not for seconds. The game says which board is open and where its buttons are
(``seen.json``), and a step without its effect ends the try-out with code 1. It saves a numbered picture after each step
in ``/logs``; a person looks at them too. At the end it closes the list of keys, and ``session.py`` ends the rest.
"""

from __future__ import annotations

import ctypes
import json
import math
import os
import subprocess
import sys
import time
from pathlib import Path

from controls import HEAD_M, LOOK_PER_PIXEL, picture_scale

GAME, KEYS = "HV Safety Trainer", "Quest view: keys"
TOOL, SECOND_TOOL = "HV voltage detector", "Two-pole voltage tester"
"""Words on two cards of the equipment board."""
COUNT, SEEN = Path("/tmp/run/pictures"), Path("/tmp/run/seen.json")
PATIENCE_S = 120


def tool(*arguments: str) -> str:
    return subprocess.run(["xdotool", *arguments], check=True, capture_output=True, text=True).stdout.strip()


def state() -> tuple[int, float, float, float]:
    """Pictures so far, and where the head looks: to the left and up, in degrees, and how far ahead it
    points, in metres (``bridge.py``)."""
    words = COUNT.read_text().split() if COUNT.exists() else []
    return (int(words[0]), *map(float, words[1:])) if len(words) == 4 else (0, 0.0, 0.0, 0.0)


def wait(pictures: int) -> None:
    """Until the game has drawn so many more."""

    goal, end = state()[0] + pictures, time.monotonic() + PATIENCE_S
    while state()[0] < goal:
        if time.monotonic() > end:
            sys.exit(f"no {pictures} pictures in {PATIENCE_S} s")
        time.sleep(0.1)


def seen() -> dict:
    """What the game says about its picture: the open board and the places of its buttons (``window_input.gd``)."""
    while True:
        try:
            return json.loads(SEEN.read_text())
        except (OSError, ValueError):  # not there yet, or just being written
            time.sleep(0.05)


def button(word: str) -> tuple[str, float, float]:
    """The words on a button of the open board, and its place in the window."""
    now = seen()
    for words, _, place in now.get("buttons", []):
        if words.startswith(word):
            return (words, *place)
    sys.exit(f"no button '{word}' on '{now.get('panel')}': {[words for words, *_ in now.get('buttons', [])]}")


def expect_board(name: str, what: str) -> None:
    """The board ``name`` is open now or soon ("": none)."""
    goal = state()[0] + 12
    while seen().get("panel", "") != name:
        if state()[0] > goal:
            sys.exit(f"{what}: the open board is '{seen().get('panel')}', not '{name}'")
        time.sleep(0.1)
    print(f"ok: {what}", flush=True)


def expect_on(word: str) -> None:
    """The equipment's card says that it is worn or carried."""
    wait(2)
    if "ON" not in button(word)[0].split():
        sys.exit(f"the click on '{word}' had no effect: '{button(word)[0]}'")
    print(f"ok: '{word}' is taken", flush=True)


class _Message(ctypes.Structure):
    """``XClientMessageEvent``, padded to the size of any event."""

    _fields_ = (
        ("type", ctypes.c_int),
        ("serial", ctypes.c_ulong),
        ("send_event", ctypes.c_int),
        ("display", ctypes.c_void_p),
        ("window", ctypes.c_ulong),
        ("message_type", ctypes.c_ulong),
        ("format", ctypes.c_int),
        ("data", ctypes.c_long * 5),
        ("rest", ctypes.c_long * 12),
    )


def window_of(title: str) -> int:
    tree = subprocess.run(["xwininfo", "-root", "-tree"], check=True, capture_output=True, text=True).stdout
    return int(next(line for line in tree.splitlines() if f'"{title}"' in line).split()[0], 16)


def close(title: str) -> None:
    """What a window manager sends when somebody closes the window (xdotool of Ubuntu cannot)."""
    window = window_of(title)
    x11 = ctypes.CDLL("libX11.so.6")
    x11.XOpenDisplay.restype = ctypes.c_void_p
    x11.XInternAtom.restype = ctypes.c_ulong
    screen = ctypes.c_void_p(x11.XOpenDisplay(None))
    protocols, delete = (x11.XInternAtom(screen, name, 0) for name in (b"WM_PROTOCOLS", b"WM_DELETE_WINDOW"))
    client_message = 33
    message = _Message(client_message, 0, 1, None, window, protocols, 32, (delete, 0, 0, 0, 0))
    x11.XSendEvent(screen, ctypes.c_ulong(window), 0, ctypes.c_long(0), ctypes.byref(message))
    x11.XCloseDisplay(screen)


class TryOut:
    """The window, and the number of the next picture."""

    def __init__(self) -> None:
        self.count = 0
        self.began = time.monotonic()
        self.window = tool("search", "--sync", "--onlyvisible", "--name", f"^{GAME}$").splitlines()[0]
        found = dict(line.split("=") for line in tool("getwindowgeometry", "--shell", self.window).splitlines())
        self.left, self.top, *self.size = (int(found[name]) for name in ("X", "Y", "WIDTH", "HEIGHT"))
        view = tuple(float(n) for n in os.environ["HVGAME_XR_VIEW"].split("x"))
        self.scale = picture_scale(self.size, view)

    def picture(self, name: str) -> None:
        self.count += 1
        subprocess.run(["import-im7.q16", "-window", "root", f"/logs/{self.count:02}-{name}.png"], check=True)
        count, *view = state()
        print(f"{time.monotonic() - self.began:4.0f} s, {count} pictures, view {view}: {name}", flush=True)

    def click_window(self) -> None:
        tool("windowfocus", "--sync", self.window)
        tool("mousemove", "--window", self.window, "100", "100")
        wait(1)
        tool("click", "1")
        wait(4)

    def look(self, right: int, down: int) -> None:
        tool("mousemove_relative", "--sync", "--", str(right), str(down))
        wait(6)

    def look_at(self, word: str) -> None:
        """Turns until the button is in the middle of the picture, where a captured mouse points."""
        for _ in range(8):
            _, x, y = button(word)
            aside, down = x - self.size[0] / 2, y - self.size[1] / 2
            if math.hypot(aside, down) < 12:
                return
            self.look(*(round(math.atan(way / self.scale) / LOOK_PER_PIXEL) for way in (aside, down)))
        sys.exit(f"the view does not reach the button '{word}': it stays {aside:.0f}, {down:.0f} pixels away")

    def hold(self, key: str, name: str) -> None:
        """A picture while the key is down."""
        tool("keydown", key)
        wait(6)
        self.picture(name)
        tool("keyup", key)
        wait(6)

    def press(self, key: str, name: str = "", pictures: int = 3) -> None:
        tool("keydown", key)
        wait(pictures)
        tool("keyup", key)
        wait(6)
        if name:
            self.picture(name)

    def button(self, number: int, name: str) -> None:
        tool("mousedown", str(number))
        wait(3)
        tool("mouseup", str(number))
        wait(10)
        self.picture(name)

    def run(self) -> None:
        wait(12)  # the start screen; behind it every material is drawn once
        self.picture("start")
        self.click_window()
        self.look_at("Start")
        self.picture("aim-at-start")
        self.button(1, "started")
        expect_board("", "Start starts the run")
        self.press("r", "playing")
        self.press("w", "walked", pictures=8)
        self.hold("space", "jump-aimed")
        self.picture("jumped")
        self.press("i", "equipment-X")
        expect_board("InventoryPanel", "I opens the equipment")
        for word, name in ((TOOL, "tool-taken"), (SECOND_TOOL, "second-tool-taken")):
            self.look_at(word)
            self.button(1, name)
            expect_on(word)
        self.press("c", "closed-with-B")
        expect_board("", "C closes the equipment")
        self.press("r")
        self.hold("shift", "left-hand-up")
        self.press("t", "task-panel-Y")
        self.press("q", "next-tool-A")
        self.button(3, "use-tool-grip")
        self.hold("g", "turning-step")
        self.hold("f", "dark-edges")
        self.press("Right", "turned")
        tool("keydown", "ctrl")
        self.look(-150, -100)
        self.picture("right-hand-moved")
        tool("keyup", "ctrl")
        self.press("r", "start-pose")
        tool("keydown", "space")
        wait(6)
        tool("windowfocus", "--sync", str(window_of(KEYS)))
        wait(8)
        self.picture("focus-lost-no-jump")
        tool("keyup", "space")
        self.click_window()
        expect_board("PausePanel", "without the focus the game pauses")
        self.press("Escape", "resumed")
        expect_board("", "Esc goes on")
        self.press("Escape", "pause")
        expect_board("PausePanel", "Esc pauses")
        self.press("F10", "mouse-given-back")
        close(KEYS)
        time.sleep(10)
        sys.exit("closing the list of keys did not end the session")


class Remote(TryOut):
    """The same with a remote desktop's mouse: it has places, no movements."""

    def __init__(self) -> None:
        super().__init__()
        self.x11, self.xtst = ctypes.CDLL("libX11.so.6"), ctypes.CDLL("libXtst.so.6")
        self.x11.XOpenDisplay.restype = ctypes.c_void_p
        self.screen = ctypes.c_void_p(self.x11.XOpenDisplay(None))
        self.at = (0, 0)

    def move(self, x: float, y: float) -> None:
        """The pointer is now at this place of the picture."""
        self.at = (round(x), round(y))
        self.xtst.XTestFakeMotionEvent(
            self.screen, -1, self.left + self.at[0], self.top + self.at[1], ctypes.c_ulong(0)
        )
        self.x11.XFlush(self.screen)
        time.sleep(0.02)

    def mouse(self, down: bool, number: int = 1) -> None:
        self.xtst.XTestFakeButtonEvent(self.screen, number, int(down), ctypes.c_ulong(0))
        self.x11.XFlush(self.screen)

    def point(self, right: float, up: float) -> None:
        """At a place of the view, as tangents from its middle."""
        self.move(self.size[0] / 2 + right * self.scale, self.size[1] / 2 - up * self.scale)

    def click(self, word: str, name: str) -> None:
        """The pointer comes from anywhere and clicks at once on a button, as a finger on a tablet does."""
        self.move(*button(word)[1:])
        self.mouse(True)
        self.mouse(False)
        time.sleep(9)  # the click begins and ends, HVGAME_SLOW times slower
        wait(6)
        self.picture(name)

    def drag(self, right: int, down: int) -> None:
        """From the place where the pointer is."""
        x, y = self.at
        self.mouse(True)
        steps = max(abs(right), abs(down)) // 40 + 1
        for step in range(1, steps + 1):
            self.move(x + right * step / steps, y + down * step / steps)
        self.mouse(False)
        wait(6)

    def expect(self, left: float, up: float, what: str) -> None:
        view = state()[1:3]
        if any(abs(a - b) > 1.5 for a, b in zip(view, (left, up), strict=True)):
            sys.exit(f"{what}: the view is at {view}, not at {[left, up]}")
        print(f"ok: {what}", flush=True)

    def run(self) -> None:
        degrees = math.degrees(LOOK_PER_PIXEL)
        wait(12)
        tool("windowfocus", "--sync", self.window)
        self.move(5, 5)
        wait(6)
        self.picture("start")
        self.expect(0, 0, "a pointer that moves alone does not turn the view")
        self.click("Start", "started")
        expect_board("", "Start starts the run")
        self.expect(0, 0, "a click does not turn the view")
        self.move(500, 400)
        self.drag(300, 0)
        self.expect(-300 * degrees, 0, "dragging to the right looks to the right")
        self.picture("looked-right")
        self.drag(-300, 0)
        self.move(700, 50)
        self.drag(0, 900)
        self.expect(0, -60, "looking down ends at 60 degrees")
        self.picture("looked-down")
        self.press("r", "straight-again")
        self.expect(0, 0, "R looks straight again")
        self.point(0, -0.7)
        wait(6)
        self.picture("points-at-the-ground")
        ahead, meant = state()[3], HEAD_M / 0.7
        if abs(ahead - meant) > 0.15:
            sys.exit(f"the hand points {ahead} m ahead, the ground is {meant:.2f} m away")
        self.press("w", "walked", pictures=8)
        self.press("i", "equipment")
        expect_board("InventoryPanel", "I opens the equipment")
        self.click(TOOL, "tool-taken")
        expect_on(TOOL)
        self.move(700, 500)
        self.drag(-100, 0)
        self.click(SECOND_TOOL, "second-tool-taken-after-a-drag")
        expect_on(SECOND_TOOL)
        self.click("Close", "closed-with-its-button")
        expect_board("", "Close closes the equipment, also with the view turned")
        self.move(700, 500)
        self.drag(100, 0)
        before = state()
        self.move(200, 500)
        self.mouse(True)
        self.move(1200, 600)
        wait(4)
        self.expect(*before[1:3], "a pointer that is suddenly far away does not turn the view")
        self.mouse(False)
        self.move(self.size[0] - 60, 500)
        self.mouse(True)
        self.move(self.size[0] + 60, 500)
        self.move(self.size[0] - 160, 500)
        self.mouse(False)
        wait(4)
        self.expect(*before[1:3], "leaving the picture lets the view go")
        tool("keydown", "Up")
        wait(4)
        tool("keyup", "Up")
        wait(4)
        self.picture("looked-up-with-a-key")
        time.sleep(5)  # HVGAME_SLOW: so long the key counts as pressed here
        self.press("r")
        self.expect(0, 0, "R looks straight again after a key")
        tool("keydown", "ctrl")
        self.move(700, 500)
        self.drag(-150, -100)
        self.expect(0, 0, "with Ctrl the view stays")
        self.picture("right-hand-moved")
        tool("keyup", "ctrl")
        tool("keydown", "space")
        wait(6)
        tool("windowfocus", "--sync", str(window_of(KEYS)))
        wait(8)
        self.picture("focus-lost-no-jump")
        tool("keyup", "space")
        expect_board("PausePanel", "without the focus the game pauses")
        close(KEYS)
        time.sleep(10)
        sys.exit("closing the list of keys did not end the session")


if __name__ == "__main__":
    (Remote if os.environ.get("HVGAME_MOUSE") == "remote" else TryOut)().run()
