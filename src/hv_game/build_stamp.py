"""What a test build of the headset's apps calls itself: ``4.1.0-test1+1a2b3c4`` (T-549).

The start screen turns it into "Version 4.1.0, test build 1 (1a2b3c4)", so that whoever tries the app can say
what was tried. The version and the number stand once, in ``scripts/unity_quest.py`` and ``scripts/godot_quest.py``; the
commit is the one being built.
"""

import re
import subprocess
from pathlib import Path


def commit(root: Path) -> str:
    """The first seven characters of the commit checked out in ``root``."""
    command = ["git", "-C", str(root), "rev-parse", "HEAD"]
    return subprocess.run(command, capture_output=True, text=True, timeout=30, check=True).stdout.strip()[:7]


def stamped(version: str, root: Path) -> str:
    """``version`` with the commit checked out in ``root``."""
    return f"{version}+{commit(root)}"


def replaced(text: str, pattern: str, line: str) -> str:
    """``text`` with the one line that is ``pattern`` replaced by ``line``; none or several are an error."""
    new, count = re.subn(rf"(?m)^{pattern}$", lambda _: line, text)
    if count != 1:
        raise ValueError(f"{count} lines are {pattern}, not one")
    return new
