"""One try of the Quest view on a PC (T-540): Monado, the key list and the game, started and ended together.

``play.sh`` runs it with the Python of the Ubuntu folder, shut off from the rest of the PC. As soon as one of the
three ends, the others are ended too. Logs: one file each in the folder ``/logs``.

Where the picture comes from (``--picture``):

- ``game``: the game's own window, which shows the left eye. Monado draws its window on a hidden screen.
- ``monado``: Monado's window with both eyes, and the game's window small beside it for mouse and keys.
- ``null``: the game's own window; Monado draws nothing at all. A way out if Monado cannot open a window on the
  graphics card: 20 pictures a second at most (fixed in Monado, ``null_compositor.c``).

Exit codes: 0 ended by the player; 1 something failed; 3 it could not start.
"""

from __future__ import annotations

import argparse
import os
import signal
import subprocess
import sys
import threading
import time
from dataclasses import dataclass
from pathlib import Path

HERE = Path(__file__).resolve().parent
LOGS, GAME, RUNTIME = Path("/logs"), Path("/game/HvGameQuest.x86_64"), Path("/tmp/run")
MANIFEST = Path("/usr/share/openxr/1/openxr_monado.json")
PICTURES = ("game", "monado", "null")
MICE = ("remote", "capture")
BRIDGE_PORT = 4243
MOUSE_WORDS = {
    "remote": "free, as a remote desktop needs it. Hold the left button and move to look; a short click acts.",
    "capture": "the picture takes it at a click, F10 gives it back. Over a remote desktop use --mouse remote.",
}
HIDDEN, TEST = ":98", ":99"
"""The screens in memory: Monado's window for ``game``, and everything for ``--software``."""
NULL_VIEW, NULL_SCALE = (1.2, 0.9), 5.0
"""The null compositor asks for 320 x 240 pixels (4 : 3); five times that fills the window."""
VIEW = (1.2, 1.35)


@dataclass(frozen=True)
class Layout:
    """Places and sizes of the windows, in pixels: x, y, width, height without the title bar."""

    game: tuple[int, int, int, int]
    keys: tuple[int, int, int, int]


def layout(screen: tuple[int, int], picture: str) -> Layout:
    """The picture large on the left, the keys narrow on its right; room for a dock (72) and the bars above (64) is
    left free.
    """
    left, top, gap, below = 72, 64, 10, 16
    width, height = screen
    high = height - top - below
    keys = min(380, max(240, round(width * 0.2)))
    wide = width - left - 3 * gap - keys
    if picture == "monado":  # its window has 960 x 540 pixels and the window manager places it
        return Layout((width - keys - gap - 330, height - below - 200, 320, 200), (width - keys - gap, top, keys, high))
    return Layout((left, top, wide, high), (left + wide + 2 * gap, top, keys, high))


def monado_settings(picture: str, screen: str, software: bool) -> dict[str, str]:
    found = {
        "P_OVERRIDE_ACTIVE_CONFIG": "remote",
        "XRT_NO_STDIN": "1",
        "XRT_PRINT_OPTIONS": "1",
        "XRT_COMPOSITOR_LOG": "info",
    }
    if picture == "null":
        return found | {"XRT_COMPOSITOR_NULL": "1"}
    found |= {"XRT_COMPOSITOR_FORCE_XCB": "1", "DISPLAY": HIDDEN if picture == "game" else screen}
    return found | ({"XRT_COMPOSITOR_SCALE_PERCENTAGE": "45"} if software else {})


def where_to_click(picture: str) -> str:
    return "small picture" if picture == "monado" else "picture"


def bridge_settings(picture: str, plan: Layout, software: bool) -> dict[str, str]:
    x, y, wide, high = plan.keys
    view = NULL_VIEW if picture == "null" else VIEW
    counter = {"HVGAME_COUNT_FILE": str(RUNTIME / "pictures"), "HVGAME_SLOW": "33"} if software else {}
    return counter | {
        "HVGAME_KEYS_SIZE": f"{wide}x{high}",
        "HVGAME_CLICK": where_to_click(picture),
        "HVGAME_XR_VIEW": f"{view[0]}x{view[1]}",
        "HVGAME_SILENT_S": "20" if software else "1",
        "SDL_VIDEO_WINDOW_POS": f"{x},{y}",
        "PYTHONUNBUFFERED": "1",
    }


def game_command(plan: Layout, sound: bool, arguments: list[str]) -> list[str]:
    x, y, wide, high = plan.game
    command = [
        str(GAME),
        "--rendering-driver",
        "opengl3",
        "--windowed",
        "--position",
        f"{x},{y}",
        "--resolution",
        f"{wide}x{high}",
    ]
    return [*command, *([] if sound else ["--audio-driver", "Dummy"]), "--", *arguments]


class Session:
    """The programs of one try, in the order of their start."""

    def __init__(self) -> None:
        self.programs: list[tuple[str, subprocess.Popen]] = []

    def start(self, name: str, command: list[str], settings: dict[str, str], folder: Path = Path("/tmp")) -> None:
        with (LOGS / f"{name}.txt").open("w") as log:
            program = subprocess.Popen(
                command,
                env=os.environ | settings,
                cwd=folder,
                stdout=log,
                stderr=subprocess.STDOUT,
                stdin=subprocess.DEVNULL,
            )
        self.programs.append((name, program))

    def ended(self) -> tuple[str, int] | None:
        """The first program that is no longer there."""
        return next(((name, code) for name, program in self.programs if (code := program.poll()) is not None), None)

    def wait_for(self, file: Path, seconds: float) -> bool:
        end = time.monotonic() + seconds
        while time.monotonic() < end and self.ended() is None:
            if file.exists():
                return True
            time.sleep(0.1)
        return False

    def stop(self) -> None:
        """Ends the rest, the last one first."""
        for _, program in reversed(self.programs):
            if program.poll() is None:
                program.terminate()
                try:
                    program.wait(5)
                except subprocess.TimeoutExpired:
                    program.kill()
                    program.wait()


def screen_in_memory(session: Session, name: str, size: str) -> bool:
    session.start(f"screen{name[1:]}", ["Xvfb", name, "-screen", "0", f"{size}x24"], {})
    return session.wait_for(Path(f"/tmp/.X11-unix/X{name[1:]}"), 10)


def play(session: Session, options: argparse.Namespace) -> int:
    screen = TEST if options.software else os.environ.get("DISPLAY", "")
    if options.software and not screen_in_memory(session, TEST, options.screen):
        print("The screen in memory did not start")
        return 3
    if options.picture == "game" and not screen_in_memory(session, HIDDEN, "960x540"):
        print("The hidden screen did not start")
        return 3
    os.environ["DISPLAY"] = screen
    plan = layout(tuple(int(n) for n in options.screen.split("x")), options.picture)
    session.start("monado", ["monado-service"], monado_settings(options.picture, screen, options.software))
    if not session.wait_for(RUNTIME / "monado_comp_ipc", 30):
        print("The simulated headset (Monado) did not start: see monado.txt")
        return 3
    link = {"HVGAME_BRIDGE_PORT": str(BRIDGE_PORT), "HVGAME_MOUSE": options.mouse}
    session.start(
        "keys",
        [sys.executable, "-B", str(HERE / "bridge.py")],
        link | bridge_settings(options.picture, plan, options.software),
    )
    link["HVGAME_XR_VIEW"] = bridge_settings(options.picture, plan, options.software)["HVGAME_XR_VIEW"]
    if options.software:
        link["HVGAME_COUNT_FILE"] = str(RUNTIME / "pictures")
    scale = {"HVGAME_XR_SCALE": str(NULL_SCALE)} if options.picture == "null" else {}
    game = game_command(plan, options.sound, options.game)
    session.start("game", game, link | scale | {"XR_RUNTIME_JSON": str(MANIFEST)}, GAME.parent)
    if options.try_out:
        session.start("try-out", [sys.executable, "-B", str(HERE / "try_out.py")], link)
    print(f"Mouse: {MOUSE_WORDS[options.mouse]}")
    print(f"Started. Click the {where_to_click(options.picture)} to play; close a window to end.", flush=True)
    while (over := session.ended()) is None:
        time.sleep(0.2)
    name, code = over
    if code == 0:
        print(f"Ended ({name}).")
        return 0
    print(f"'{name}' ended with code {code}: see {name}.txt")
    return 1


def end_with_input() -> None:
    """``play.sh`` has let go of the pipe: Ctrl+C, or its terminal was closed."""
    while os.read(0, 1024):
        pass
    os.kill(os.getpid(), signal.SIGTERM)


def main(arguments: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--picture", choices=PICTURES, default="game")
    parser.add_argument("--mouse", choices=MICE, default="capture")
    parser.add_argument("--screen", default="1920x1080")
    parser.add_argument("--software", action="store_true")
    parser.add_argument("--try-out", action="store_true")
    parser.add_argument("--stop-with-input", action="store_true", help="end when nobody holds the input's pipe open")
    parser.add_argument("--sound", action="store_true")
    parser.add_argument("game", nargs="*")
    options = parser.parse_args(arguments)
    RUNTIME.mkdir(mode=0o700, exist_ok=True)
    os.environ["XDG_RUNTIME_DIR"] = str(RUNTIME)

    def interrupted(*_: object) -> None:
        signal.signal(signal.SIGTERM, signal.SIG_IGN)  # once is enough: the programs are being ended
        raise KeyboardInterrupt

    signal.signal(signal.SIGTERM, interrupted)
    if options.stop_with_input:
        threading.Thread(target=end_with_input, daemon=True).start()
    session = Session()
    try:
        return play(session, options)
    except KeyboardInterrupt:
        print("Interrupted.")
        return 0
    finally:
        session.stop()


if __name__ == "__main__":
    sys.exit(main())
