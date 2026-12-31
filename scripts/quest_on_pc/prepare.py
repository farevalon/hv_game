"""Turn the checked-out Godot project into the one for a simulated headset on a PC (T-540); only for the checkout of
``.github/workflows/godot-quest-on-pc.yml``, since it changes ``project.godot``::

    uv run python scripts/quest_on_pc/prepare.py

It switches OpenXR on with the Quest build's settings and adds ``window_input.gd`` as an autoload.
"""

from __future__ import annotations

import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))

from godot_quest import GODOT, merge_settings, sections  # noqa: E402

SCRIPT = "window_input.gd"


def prepare(godot: Path = GODOT) -> None:
    project = godot / "project.godot"
    quest = sections((godot / "quest" / "settings.cfg").read_text(encoding="utf-8"))
    extra = "\n".join(["[xr]", *quest["xr"], "[autoload]", f'WindowInput="*res://{SCRIPT}"'])
    project.write_text(merge_settings(project.read_text(encoding="utf-8"), extra), encoding="utf-8", newline="\n")
    shutil.copyfile(HERE / SCRIPT, godot / SCRIPT)


if __name__ == "__main__":
    prepare()
    print(f"OpenXR on, {SCRIPT} added")
