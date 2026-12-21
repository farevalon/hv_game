"""Check that the software needed to develop the HV safety trainer is installed.

Usage::

    uv run python scripts/check_tools.py

Prints a table of each tool (found / missing / too old, and its version) and exits with 1 if a required tool is
missing or too old. The full list with install commands is in ``docs/tools.md``.
"""

from __future__ import annotations

import re
import shutil
import subprocess
import sys
from collections.abc import Callable, Sequence
from dataclasses import dataclass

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


@dataclass(frozen=True)
class Result:
    """What was found for one tool."""

    tool: Tool
    path: str | None
    version: Version | None

    @property
    def found(self) -> bool:
        return self.path is not None

    @property
    def ok(self) -> bool:
        """Found and, if a minimum version is set, at least that version."""
        if not self.found:
            return False
        if self.tool.min_version is None:
            return True
        return self.version is not None and self.version >= self.tool.min_version

    @property
    def status(self) -> str:
        if not self.found:
            return "missing"
        return "ok" if self.ok else "too old"


TOOLS: tuple[Tool, ...] = (
    Tool("git", ("git",), True, "version control"),
    Tool("uv", ("uv",), True, "Python, dependencies and dev tools", (0, 13)),
    Tool("python", ("python", "python3"), True, "runs the content tools and tests", (3, 12)),
    Tool("gh", ("gh",), False, "GitHub CLI: pull requests, kanban sync"),
    Tool("node", ("node",), False, "JS logic tests, npx ccusage", (18,)),
)

_VERSION = re.compile(r"(\d+)\.(\d+)(?:\.(\d+))?")


def parse_version(text: str) -> Version | None:
    """Return the first ``major.minor[.patch]`` number in ``text``, e.g. ``"git version 2.45.1"`` -> ``(2, 45, 1)``."""
    match = _VERSION.search(text)
    if match is None:
        return None
    return tuple(int(part) for part in match.groups() if part is not None)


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
    """Look for ``tool`` on the PATH and read its ``--version`` output."""
    for command in tool.commands:
        path = which(command)
        if path:
            return Result(tool, path, parse_version(run([path, "--version"])))
    return Result(tool, None, None)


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


def main(argv: Sequence[str] | None = None, which: Which = shutil.which, run: Runner = run_version) -> int:
    """Check all tools, print the table; return 1 if a required tool is missing or too old."""
    del argv  # no options yet
    results = [check_tool(tool, which, run) for tool in TOOLS]
    print(format_table(results))
    failed = [r.tool.name for r in results if r.tool.required and not r.ok]
    if failed:
        print(f"\nMissing or too old (required): {', '.join(failed)}. See docs/tools.md for install commands.")
        return 1
    print("\nAll required tools are installed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
