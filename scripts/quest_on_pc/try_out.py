"""Plays the start of a run with real key presses on the screen in memory (``play.sh <folder> --software``, T-540).

xdotool presses what a player would press in the game's window, so everything takes part: ``window_input.gd``,
``bridge.py``, Monado and the game's OpenXR. Software drawing shows about one picture a second, so it waits for
pictures (``bridge.py`` counts them), not for seconds. It saves a numbered picture after each step in ``/logs``; a
person looks at them. At the end it closes the list of keys, and ``session.py`` ends the rest.
"""

from __future__ import annotations

import ctypes
import subprocess
import sys
import time
from pathlib import Path

GAME, KEYS = "HV Safety Trainer", "Quest view: keys"
START = (-198, 203)
"""From the start pose to the button Start, in pixels of mouse movement (at 0.0022 rad each)."""
TOOL, SECOND_TOOL = (51, 92), (-46, 92)
"""From straight ahead to two tools beside each other on the equipment board."""
COUNT = Path("/tmp/run/pictures")
PATIENCE_S = 120


def tool(*arguments: str) -> str:
    return subprocess.run(["xdotool", *arguments], check=True, capture_output=True, text=True).stdout.strip()


def wait(pictures: int) -> None:
    """Until the game has drawn so many more."""

    def drawn() -> int:
        return int(COUNT.read_text() or 0) if COUNT.exists() else 0

    goal, end = drawn() + pictures, time.monotonic() + PATIENCE_S
    while drawn() < goal:
        if time.monotonic() > end:
            sys.exit(f"no {pictures} pictures in {PATIENCE_S} s")
        time.sleep(0.1)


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

    def picture(self, name: str) -> None:
        self.count += 1
        subprocess.run(["import-im7.q16", "-window", "root", f"/logs/{self.count:02}-{name}.png"], check=True)
        print(f"{time.monotonic() - self.began:4.0f} s, {COUNT.read_text()} pictures: {name}", flush=True)

    def click_window(self) -> None:
        tool("windowfocus", "--sync", self.window)
        tool("mousemove", "--window", self.window, "100", "100")
        wait(1)
        tool("click", "1")
        wait(4)

    def look(self, right: int, down: int) -> None:
        tool("mousemove_relative", "--sync", "--", str(right), str(down))
        wait(6)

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
        self.look(*START)
        self.picture("aim-at-start")
        self.button(1, "started")
        self.look(-START[0], -START[1])
        self.picture("playing")
        self.press("w", "walked", pictures=8)
        self.hold("space", "jump-aimed")
        self.picture("jumped")
        self.press("i", "equipment-X")
        self.look(*TOOL)
        self.button(1, "tool-taken")
        self.look(SECOND_TOOL[0] - TOOL[0], 0)
        self.button(1, "second-tool-taken")
        self.look(-SECOND_TOOL[0], -SECOND_TOOL[1])
        self.press("c", "closed-with-B")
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
        self.press("Escape", "resumed")  # the game had paused by itself
        self.press("Escape", "pause")
        self.press("F10", "mouse-given-back")
        close(KEYS)
        time.sleep(10)
        sys.exit("closing the list of keys did not end the session")


if __name__ == "__main__":
    TryOut().run()
