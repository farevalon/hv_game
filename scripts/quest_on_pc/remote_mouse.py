"""Is this PC used over remote desktop (T-540)?

The Python twin of ``RemoteMouse.Likely`` (``godot/src/Player/RemoteMouse.cs``, T-377, T-431): change both.
``play.sh`` asks before it shuts the game off from the PC, since the game cannot see the PC's programs:
``remote_mouse.py <DISPLAY> <XRDP_SESSION>`` prints ``remote`` or ``capture``.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

SHARING = {"x11vnc", "x0vncserver", "x0tigervncserver", "vino-server", "krfb", "wayvnc"}
"""VNC servers that show a desktop which is there already."""
OWN_DESKTOP = {"Xvnc", "Xtigervnc", "Xtightvnc", "Xvnc4"}
"""VNC servers that are a desktop of their own."""


def _number(display: str | None) -> str | None:
    found = re.fullmatch(r":(\d+)(\..*)?", display or "")
    return found[1].lstrip("0") or "0" if found else None


def serves(command: list[str], display: str) -> bool:
    """The program shows this desktop to others."""
    words = [word for word in command if word]
    if not words:
        return False
    name = words[0].rsplit("/", 1)[-1]
    if name in SHARING:
        shown = None
        for at, word in enumerate(words):
            if word.startswith("-") and word.lstrip("-").split("=")[0] == "display":
                shown = _number(word.split("=", 1)[1] if "=" in word else " ".join(words[at + 1 : at + 2]))
                break
        own = _number(display)
        return shown is None or own is None or shown == own
    if name in OWN_DESKTOP or (name == "Xorg" and any(word.endswith("xrdp/xorg.conf") for word in words)):
        desktop = _number(next((word for word in words if word.startswith(":")), None))
        return desktop is not None and desktop == _number(display)
    return False


def likely(devices: str, commands: list[list[str]], display: str, xrdp: str = "") -> bool:
    """A guess: a remote desktop shows the screen, or there is no mouse at all."""
    if xrdp or any(serves(command, display) for command in commands):
        return True
    handlers = [line for line in devices.splitlines() if line.startswith("H:")]
    return bool(devices.strip()) and not any("mouse" in line for line in handlers)


def _text(file: Path) -> str:
    try:
        return file.read_text(encoding="utf-8", errors="replace")
    except OSError:  # the program has ended, or it is another user's
        return ""


def main(display: str = "", xrdp: str = "") -> None:
    commands = [_text(folder / "cmdline").split("\0") for folder in Path("/proc").glob("[0-9]*")]
    print("remote" if likely(_text(Path("/proc/bus/input/devices")), commands, display, xrdp) else "capture")


if __name__ == "__main__":
    main(*sys.argv[1:3])
