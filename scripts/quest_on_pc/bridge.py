"""From the game's window to the simulated headset, and the list of keys (T-540); ``session.py`` starts it.

It takes the reports of ``window_input.gd`` (UDP on this computer), moves head and hands (``controls.py``) and sends
them to Monado's remote driver 90 times a second. Its own window only shows the keys: it never needs the focus.
Closing it ends the game.

Exit codes: 0 the window was closed; 1 Monado is gone or was never there.
"""

from __future__ import annotations

import json
import os
import socket
import sys
import time
from pathlib import Path

from controls import FREE_KEY, KEYS, Controls
from headset import PORT

RATE = 90
CONNECT_S = 30.0
SEND_S = 1.0

BACK, PANEL, INK, SOFT = (24, 28, 33), (38, 44, 51), (240, 242, 244), (176, 184, 192)
ON, OFF = (0, 158, 115), (230, 159, 0)
"""Green and orange of the colour-blind safe set that the game uses; the words say the same."""


class KeyList:
    """The narrow window with the keys."""

    def __init__(self, size: tuple[int, int], where: str) -> None:
        os.environ.setdefault("PYGAME_HIDE_SUPPORT_PROMPT", "1")
        import pygame

        self.pg, self.where = pygame, where
        pygame.display.init()
        pygame.font.init()
        pygame.display.set_caption("Quest view: keys")
        self.screen = pygame.display.set_mode(size)
        unit = min(size[0] / 380, size[1] / 950)
        folder = "/usr/share/fonts/truetype/dejavu/DejaVuSans"
        self.unit = unit
        self.small = pygame.font.Font(f"{folder}.ttf", round(13 * unit))
        self.bold = pygame.font.Font(f"{folder}-Bold.ttf", round(14 * unit))
        self.large = pygame.font.Font(f"{folder}-Bold.ttf", round(17 * unit))
        self._shown: object = None

    def closed(self) -> bool:
        return any(event.type == self.pg.QUIT for event in self.pg.event.get())

    def show(self, controls: Controls) -> None:
        lit = {key for _, lines in KEYS for _, _, keys in lines for key in keys if controls.down(key)}
        state = (controls.active, frozenset(lit))
        if state == self._shown:
            return
        self._shown = state
        u, screen = self.unit, self.screen
        screen.fill(BACK)
        wide = screen.get_width()
        self.pg.draw.rect(screen, ON if controls.active else OFF, (0, 0, wide, round(74 * u)))
        head = (
            ("You play", f"{FREE_KEY} gives the mouse back")
            if controls.active
            else (f"Click the {self.where} to play", "All buttons are let go")
        )
        self._text(self.large, head[0], (0, 0, 0), 14, 12)
        self._text(self.small, head[1], (0, 0, 0), 14, 42)
        y = 88.0
        for title, lines in KEYS:
            self._text(self.bold, title, SOFT, 14, y)
            y += 26
            for key, does, keys in lines:
                on = bool(lit & set(keys))
                box = (round(8 * u), round(y * u), wide - round(16 * u), round(39 * u))
                self.pg.draw.rect(screen, ON if on else PANEL, box, border_radius=4)
                ink = (0, 0, 0) if on else INK
                self._text(self.bold, key, ink, 16, y + 3)
                self._text(self.small, does, ink if on else SOFT, 16, y + 20)
                y += 42
            y += 10
        self.pg.display.flip()

    def _text(self, font, text: str, colour: tuple[int, int, int], x: float, y: float) -> None:
        self.screen.blit(font.render(text, True, colour), (round(x * self.unit), round(y * self.unit)))


def connect() -> socket.socket | None:
    """Monado's remote driver."""
    end = time.monotonic() + CONNECT_S
    while time.monotonic() < end:
        try:
            link = socket.create_connection(("127.0.0.1", PORT), timeout=SEND_S)
        except OSError:
            time.sleep(0.2)
            continue
        link.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
        return link
    return None


def reports(inbox: socket.socket) -> list[dict]:
    """Everything that the game's window has sent since the last time."""
    found = []
    while True:
        try:
            found.append(json.loads(inbox.recv(4096)))
        except BlockingIOError:
            return found
        except ValueError:
            continue


def main() -> int:
    size = tuple(int(n) for n in os.environ["HVGAME_KEYS_SIZE"].split("x"))
    view = tuple(float(n) for n in os.environ["HVGAME_XR_VIEW"].split("x"))
    silent_s = float(os.environ.get("HVGAME_SILENT_S", "1"))
    counter, pictures = os.environ.get("HVGAME_COUNT_FILE"), 0
    inbox = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    inbox.bind(("127.0.0.1", int(os.environ["HVGAME_BRIDGE_PORT"])))
    inbox.setblocking(False)
    link = connect()
    if link is None:
        print("Monado does not answer")
        return 1
    controls, window = Controls(view=view), KeyList(size, os.environ.get("HVGAME_CLICK", "picture"))
    print("connected to Monado", flush=True)
    last = heard = time.monotonic()
    while not window.closed():
        now = time.monotonic()
        news = reports(inbox)
        for report in news:
            controls.take(report)
        if counter and news:
            pictures += len(news)  # one report for each picture: try_out.py waits by them
            Path(counter).write_text(str(pictures))
        heard = now if news else heard
        if now - heard > silent_s:
            controls.release()  # the game hangs or is gone: nothing may stay pressed
        controls.step(now - last)
        last = now
        try:
            link.sendall(controls.packet())
        except OSError as error:
            print(f"Monado is gone: {error}")
            return 1
        window.show(controls)
        time.sleep(max(0.0, 1 / RATE - (time.monotonic() - now)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
