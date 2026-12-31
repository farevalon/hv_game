"""Windows only (CI, T-512): does the window that F11 makes lie on the screen with its title bar?

uv run python scripts/unity_window.py <HvSafetyTrainer.exe>

Starts the game in full screen, presses F11 and measures. Exit 0: the whole window is on the screen without the task
bar; 1: it is not; 2: the game did not come so far.
"""

from __future__ import annotations

import ctypes
import subprocess
import sys
import tempfile
import time
from ctypes import wintypes
from pathlib import Path

START_S = 300  # without a graphics card the first picture takes long
F11, KEY_UP, EXTENDED_FRAME_BOUNDS, GET_WORK_AREA, CLOSE = 0x7A, 0x0002, 9, 0x0030, 0x0010


class NotReady(RuntimeError):
    """The game did not come so far."""


def wait_for(what: str, there, seconds: float):
    """Ask ``there`` until it answers, for at most ``seconds``."""
    until = time.monotonic() + seconds
    while time.monotonic() < until:
        found = there()
        if found:
            return found
        time.sleep(0.5)
    raise NotReady(f"no {what} within {seconds:.0f} s")


def window_of(user32, pid: int) -> int | None:
    """The visible window of the program ``pid``."""
    found: list[int] = []

    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def look(handle, _):
        owner = wintypes.DWORD()
        user32.GetWindowThreadProcessId(handle, ctypes.byref(owner))
        if owner.value == pid and user32.IsWindowVisible(handle):
            found.append(handle)
        return True

    user32.EnumWindows(look, 0)
    return found[0] if found else None


def rectangle(rect: wintypes.RECT) -> tuple[int, int, int, int]:
    """Left, top, right, bottom."""
    return rect.left, rect.top, rect.right, rect.bottom


def outside(frame: tuple[int, int, int, int], room: tuple[int, int, int, int]) -> bool:
    """Whether a part of ``frame`` lies outside ``room`` (left, top, right, bottom)."""
    return frame[0] < room[0] or frame[1] < room[1] or frame[2] > room[2] or frame[3] > room[3]


def check(player: Path) -> int:
    """Start ``player`` and check the window that F11 makes."""
    user32, dwmapi = ctypes.windll.user32, ctypes.windll.dwmapi
    user32.SetProcessDPIAware()
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
        log = Path(folder) / "player.log"
        game = subprocess.Popen([str(player), "-screen-fullscreen", "1", "-logFile", str(log)])

        def lines() -> str:
            if game.poll() is not None:
                raise NotReady(f"the game ended with {game.returncode}")
            return log.read_text(encoding="utf-8", errors="replace") if log.is_file() else ""

        try:
            wait_for("start screen", lambda: "[Boot] seed" in lines(), START_S)
            handle = wait_for("window", lambda: window_of(user32, game.pid), 30)
            time.sleep(10)
            user32.SetForegroundWindow(handle)
            time.sleep(1)
            user32.keybd_event(F11, user32.MapVirtualKeyW(F11, 0), 0, 0)
            time.sleep(0.5)
            user32.keybd_event(F11, user32.MapVirtualKeyW(F11, 0), KEY_UP, 0)
            wait_for("window after F11", lambda: "[Desktop] window " in lines(), 60)
            time.sleep(20)
            frame, inner, room = wintypes.RECT(), wintypes.RECT(), wintypes.RECT()
            dwmapi.DwmGetWindowAttribute(handle, EXTENDED_FRAME_BOUNDS, ctypes.byref(frame), ctypes.sizeof(frame))
            user32.GetClientRect(handle, ctypes.byref(inner))
            user32.SystemParametersInfoW(GET_WORK_AREA, 0, ctypes.byref(room), 0)
            print("\n".join(line for line in lines().splitlines() if "[Desktop]" in line))
            print(f"screen without the task bar {rectangle(room)}, window with its frame {rectangle(frame)}")
            print(f"picture {inner.right} x {inner.bottom}")
            title = frame.bottom - frame.top - inner.bottom
            if title < 20:  # F11 did nothing
                raise NotReady(f"the window has no title bar ({title} pixels)")
            if outside(rectangle(frame), rectangle(room)):
                print("a part of the window is outside", file=sys.stderr)
                return 1
            return 0
        except NotReady as error:
            text = log.read_text(encoding="utf-8", errors="replace") if log.is_file() else ""
            print(f"{error}\n{text[-4000:]}", file=sys.stderr)
            return 2
        finally:
            game.kill()
            game.wait()


if __name__ == "__main__":
    if sys.platform != "win32" or len(sys.argv) != 2:
        sys.exit(__doc__)
    sys.exit(check(Path(sys.argv[1]).resolve()))
