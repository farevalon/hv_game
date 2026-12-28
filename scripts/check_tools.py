"""Check that the software needed to develop the HV safety trainer is installed.

Usage::

    uv run python scripts/check_tools.py

Prints a table of each tool (found / missing / too old, and its version) and exits with 1 if a required tool is
missing or too old. Version 2 (Unity) adds the .NET SDK (10 since T-291, also for the Godot game of version 3) and
Git LFS (required) and the Unity CLI and the Unity Editor 6000.7 with the WebGL module (optional: reported, never
failing). The full list with install commands is in ``docs/tools.md``.

The .NET check reads ``dotnet --list-sdks`` and keeps the newest SDK, so it reports what the ``dotnet`` found on the
PATH can really build with (an old 2.1 install first on the PATH is reported as too old, with a hint).
"""

from __future__ import annotations

import os
import re
import shutil
import subprocess
import sys
from collections.abc import Callable, Iterable, Sequence
from dataclasses import dataclass
from pathlib import Path

Version = tuple[int, ...]
Runner = Callable[[Sequence[str]], str]
Which = Callable[[str], str | None]


@dataclass(frozen=True)
class Tool:
    """A program to look for on the PATH."""

    name: str
    commands: tuple[str, ...]
    required: bool
    purpose: str
    min_version: Version | None = None
    version_args: tuple[str, ...] = ("--version",)
    newest: bool = False
    """Take the highest version in the output (e.g. ``dotnet --list-sdks``) instead of the first."""
    hint: str = ""
    """Printed below the table when the tool is missing or too old."""


@dataclass(frozen=True)
class Result:
    """What was found for one tool."""

    tool: Tool
    path: str | None
    version: Version | None
    problem: str | None = None
    """A reason the tool is not usable although found and new enough (e.g. a missing Unity module)."""

    @property
    def found(self) -> bool:
        return self.path is not None

    @property
    def new_enough(self) -> bool:
        if self.tool.min_version is None:
            return True
        return self.version is not None and self.version >= self.tool.min_version

    @property
    def ok(self) -> bool:
        """Found, at least the minimum version (if set) and without a problem."""
        return self.found and self.new_enough and self.problem is None

    @property
    def status(self) -> str:
        if not self.found:
            return "missing"
        if not self.new_enough:
            return "too old"
        return self.problem or "ok"


DOTNET_HINT = (
    "the .NET 10 SDK is needed for the rules library tests (rules/) and the Godot game (godot/). "
    "If it is installed but an older `dotnet` comes first "
    "on the PATH (e.g. C:\\Program Files\\dotnet with SDK 2.1), call it by its full path, e.g. "
    "D:\\dev-tools\\dotnet\\dotnet.exe, or move its folder before the old one in the PATH (task T-202). "
    "See docs/tools.md."
)
UNITY_EDITOR = "6000.7.1f1"
"""The Unity 6 LTS release version 2 is built with."""

TOOLS: tuple[Tool, ...] = (
    Tool("git", ("git",), True, "version control"),
    Tool("uv", ("uv",), True, "Python, dependencies and dev tools", (0, 13)),
    Tool("python", ("python", "python3"), True, "runs the content tools and tests", (3, 12)),
    Tool("gh", ("gh",), False, "GitHub CLI: pull requests, kanban sync"),
    Tool("node", ("node",), False, "JS logic tests, npx ccusage", (18,)),
    Tool(
        "dotnet",
        ("dotnet",),
        True,
        "versions 2-3: .NET SDK for the C# rules tests and Godot (newest SDK listed)",
        (10, 0),
        ("--list-sdks",),
        newest=True,
        hint=DOTNET_HINT,
    ),
    Tool(
        "git-lfs",
        ("git-lfs",),
        True,
        "version 2: Unity binaries under unity/ are stored in Git LFS",
        (3, 0),
        hint="install Git LFS, then run `git lfs install` once. See docs/tools.md.",
    ),
    Tool(
        "unity",
        ("unity",),
        False,
        "version 2: Unity CLI (installs editors and modules)",
        hint="optional; install the Unity CLI or Unity Hub to install the Editor. See docs/tools.md.",
    ),
)
EDITOR_TOOL = Tool(
    "unity editor",
    (),
    False,
    f"version 2: Unity Editor {UNITY_EDITOR} (6 LTS) with the WebGL module",
    (6000, 7),
    hint=f"optional; install Unity {UNITY_EDITOR} with the WebGL module (`unity install {UNITY_EDITOR} "
    "--module webgl` or Unity Hub). Set UNITY_EDITORS_DIR if it is in another folder. See docs/tools.md.",
)

_VERSION = re.compile(r"(\d+)\.(\d+)(?:\.(\d+))?")


def parse_versions(text: str) -> list[Version]:
    """Every ``major.minor[.patch]`` number in ``text``, in order."""
    return [tuple(int(part) for part in m.groups() if part is not None) for m in _VERSION.finditer(text)]


def parse_version(text: str) -> Version | None:
    """Return the first ``major.minor[.patch]`` number in ``text``, e.g. ``"git version 2.45.1"`` -> ``(2, 45, 1)``."""
    versions = parse_versions(text)
    return versions[0] if versions else None


def format_version(version: Version | None) -> str:
    """Render a version tuple as ``2.45.1`` (or ``?`` when unknown)."""
    return ".".join(str(part) for part in version) if version else "?"


def run_version(command: Sequence[str]) -> str:
    """Run ``command`` and return its combined output; empty when it cannot be run."""
    try:
        completed = subprocess.run(command, capture_output=True, text=True, timeout=15, check=False)
    except (OSError, subprocess.SubprocessError):
        return ""
    return f"{completed.stdout}\n{completed.stderr}"


def check_tool(tool: Tool, which: Which = shutil.which, run: Runner = run_version) -> Result:
    """Look for ``tool`` on the PATH and read its version output."""
    for command in tool.commands:
        path = which(command)
        if path:
            output = run([path, *tool.version_args])
            if tool.newest:
                versions = parse_versions(output)
                return Result(tool, path, max(versions) if versions else None)
            return Result(tool, path, parse_version(output))
    return Result(tool, None, None)


def editor_roots(env: dict[str, str] | None = None) -> list[Path]:
    """Folders that hold one sub-folder per installed Unity Editor version (``<root>/6000.7.1f1/...``)."""
    env = os.environ if env is None else env
    roots = [Path(env["UNITY_EDITORS_DIR"])] if env.get("UNITY_EDITORS_DIR") else []
    roots += [
        Path("D:/UnityEditors"),
        Path("C:/Program Files/Unity/Hub/Editor"),
        Path("/Applications/Unity/Hub/Editor"),
        Path.home() / "Unity" / "Hub" / "Editor",
    ]
    return roots


def editor_exe(folder: Path) -> Path | None:
    """The Editor executable in an install folder (``<root>/<version>``), or None."""
    for exe in (folder / "Editor" / "Unity.exe", folder / "Editor" / "Unity", folder / "Unity.app"):
        if exe.exists():
            return exe
    return None


def _has_webgl(folder: Path) -> bool:
    return any((base / "PlaybackEngines" / "WebGLSupport").is_dir() for base in (folder / "Editor" / "Data", folder))


def check_unity_editor(roots: Iterable[Path] | None = None) -> Result:
    """Find the newest Unity Editor in ``roots``, preferring one that is new enough and has the WebGL module."""
    found: list[tuple[bool, bool, Version, Path]] = []
    for root in editor_roots() if roots is None else roots:
        if not root.is_dir():
            continue
        for folder in root.iterdir():
            version = parse_version(folder.name)
            exe = editor_exe(folder) if version else None
            if version and exe:
                new_enough = version >= (EDITOR_TOOL.min_version or ())
                found.append((new_enough and _has_webgl(folder), new_enough, version, exe))
    if not found:
        return Result(EDITOR_TOOL, None, None)
    usable, _, version, exe = max(found)
    return Result(EDITOR_TOOL, str(exe), version, None if usable else "no WebGL module")


def format_table(results: Sequence[Result]) -> str:
    """The results as a plain-text table."""
    rows = [("Tool", "Needed", "Status", "Version", "Minimum", "Used for")]
    for r in results:
        minimum = format_version(r.tool.min_version) if r.tool.min_version else "-"
        version = format_version(r.version) if r.found else "-"
        rows.append(
            (r.tool.name, "required" if r.tool.required else "optional", r.status, version, minimum, r.tool.purpose)
        )
    widths = [max(len(row[i]) for row in rows) for i in range(len(rows[0]) - 1)]
    lines = ["  ".join(cell.ljust(width) for cell, width in zip(row[:-1], widths, strict=True)) for row in rows]
    return "\n".join(f"{line}  {row[-1]}" for line, row in zip(lines, rows, strict=True))


def main(
    argv: Sequence[str] | None = None,
    which: Which = shutil.which,
    run: Runner = run_version,
    editor_dirs: Iterable[Path] | None = None,
) -> int:
    """Check all tools, print the table and hints; return 1 if a required tool is missing or too old."""
    del argv  # no options yet
    results = [check_tool(tool, which, run) for tool in TOOLS]
    results.append(check_unity_editor(editor_dirs))
    print(format_table(results))
    hints = [f"- {r.tool.name} ({r.status}): {r.tool.hint}" for r in results if not r.ok and r.tool.hint]
    if hints:
        print("\nHints:\n" + "\n".join(hints))
    failed = [r.tool.name for r in results if r.tool.required and not r.ok]
    if failed:
        print(f"\nMissing or too old (required): {', '.join(failed)}. See docs/tools.md for install commands.")
        return 1
    print("\nAll required tools are installed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
