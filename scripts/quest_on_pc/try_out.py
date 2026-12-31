"""Plays the start of a run with real key presses on the screen in memory (``play.sh <folder> --software``, T-540).

xdotool presses what a player would press in the game's window, so everything takes part: ``window_input.gd``,
``bridge.py``, Monado and the game's OpenXR. Software drawing shows a picture every second or so, hence the long
waits. It saves a numbered picture after each step in ``/logs``; a person looks at them. It ends with 0, and
``session.py`` then ends the rest.
"""

from __future__ import annotations

import subprocess
import sys
import time

GAME = "HV Safety Trainer"
START = (-223, 197)
"""From the start pose to the button Start, in pixels of mouse movement (at 0.0022 rad each)."""


def tool(*arguments: str) -> str:
    return subprocess.run(["xdotool", *arguments], check=True, capture_output=True, text=True).stdout.strip()


class TryOut:
    """The window, and the number of the next picture."""

    def __init__(self) -> None:
        self.count = 0
        self.window = tool("search", "--sync", "--onlyvisible", "--name", f"^{GAME}$").splitlines()[0]

    def picture(self, name: str) -> None:
        self.count += 1
        subprocess.run(["import-im7.q16", "-window", "root", f"/logs/{self.count:02}-{name}.png"], check=True)
        print(name, flush=True)

    def click_window(self) -> None:
        tool("windowfocus", "--sync", self.window)
        tool("mousemove", "--window", self.window, "300", "300")
        time.sleep(1)
        tool("click", "1")
        time.sleep(4)

    def look(self, right: int, down: int) -> None:
        tool("mousemove_relative", "--sync", "--", str(right), str(down))
        time.sleep(5)

    def press(self, key: str, seconds: float = 3, after: float = 7) -> None:
        tool("keydown", key)
        time.sleep(seconds)
        tool("keyup", key)
        time.sleep(after)

    def button(self, number: int, seconds: float = 3, after: float = 7) -> None:
        tool("mousedown", str(number))
        time.sleep(seconds)
        tool("mouseup", str(number))
        time.sleep(after)

    def run(self) -> None:
        time.sleep(40)  # the start screen; behind it every material is drawn once
        self.picture("start")
        self.click_window()
        self.look(*START)
        self.picture("aim-at-start")
        self.button(1, after=14)
        self.look(-START[0], -START[1])
        self.picture("playing")
        self.press("w", 3)
        self.picture("walked")
        tool("keydown", "space")
        time.sleep(6)
        self.picture("jump-aimed")
        tool("keyup", "space")
        time.sleep(7)
        self.picture("jumped")
        self.press("i")
        self.picture("equipment-X")
        self.press("c")
        tool("keydown", "shift")
        time.sleep(5)
        self.picture("left-hand-up")
        tool("keyup", "shift")
        self.press("t")
        self.picture("task-panel-Y")
        self.press("q")
        self.picture("next-tool-A")
        self.button(3)
        self.picture("use-tool-grip")
        self.press("g")
        self.picture("turning-step")
        self.press("f")
        self.picture("dark-edges")
        self.press("Right")
        self.picture("turned")
        tool("keydown", "ctrl")
        self.look(-150, -100)
        self.picture("right-hand-moved")
        tool("keyup", "ctrl")
        self.press("r")
        self.picture("start-pose")
        self.press("Escape")
        self.picture("pause")
        self.press("F10", after=3)
        self.picture("mouse-given-back")


if __name__ == "__main__":
    TryOut().run()
    sys.exit(0)
