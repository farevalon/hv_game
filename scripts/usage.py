"""CHANGELOG usage line for a PR: Claude Code tokens and cost for this project since the branch started.

Usage::

    uv run python scripts/usage.py                 # since the merge base with origin/main
    uv run python scripts/usage.py --since 2026-12-21

Source: ccusage (https://github.com/ryoppippi/ccusage) over the local Claude Code logs, restricted to the sessions
stored for this project in ``~/.claude/projects/<project>/``. In a git worktree these are the main checkout's (T-391).
The game itself makes no LLM calls. Without a session there is no line, only a warning (exit code 1).
"""

from __future__ import annotations

import argparse
import json
import shutil
import subprocess
import sys
from datetime import UTC, datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CCUSAGE = "ccusage@20.1.4"


def project_slug(path: Path = ROOT) -> str:
    """Claude Code's folder name for a project: every non-alphanumeric character becomes '-'.

    ``path`` must be absolute (``ROOT`` is). It is not resolved, so a Windows path gives the same slug on any OS.
    """
    return "".join(c if c.isalnum() else "-" for c in str(path))


def main_checkout(root: Path = ROOT) -> Path:
    """The repository's main worktree, where Claude Code runs; ``root`` itself outside git."""
    try:
        listed = subprocess.run(
            ["git", "worktree", "list", "--porcelain"], cwd=root, capture_output=True, text=True, check=True
        ).stdout
    except (OSError, subprocess.CalledProcessError):
        return root
    first = listed.split("\n", 1)[0]  # git names the main worktree first
    return Path(first.removeprefix("worktree ")) if first.startswith("worktree ") else root


def project_sessions(since: datetime, projects_dir: Path | None = None, slug: str | None = None) -> set[str]:
    """Ids of this project's Claude Code sessions active since ``since``."""
    folder = (projects_dir or Path.home() / ".claude" / "projects") / (slug or project_slug(main_checkout()))
    if not folder.is_dir():
        return set()
    return {f.stem for f in folder.glob("*.jsonl") if datetime.fromtimestamp(f.stat().st_mtime, UTC) >= since}


def merge_base_time() -> datetime:
    """Commit time of the merge base with origin/main (start of the PR window)."""

    def git(*args: str) -> str:
        return subprocess.run(["git", *args], cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip()

    return datetime.fromisoformat(git("log", "-1", "--format=%cI", git("merge-base", "HEAD", "origin/main")))


def run_ccusage(since: datetime) -> dict:
    """ccusage session report (JSON) since a date."""
    npx = shutil.which("npx")
    if npx is None:
        raise ValueError("npx (Node.js) is needed to run ccusage")
    result = subprocess.run(
        [npx, "-y", CCUSAGE, "session", "--json", "--since", since.strftime("%Y%m%d")],
        capture_output=True,
        text=True,
        encoding="utf-8",
        check=False,
    )
    if result.returncode != 0:
        raise ValueError(f"ccusage failed: {result.stderr.strip()[:300]}")
    return json.loads(result.stdout)


def summarise(report: dict, session_ids: set[str]) -> dict:
    """Sum tokens and cost over the given sessions."""
    total = {"sessions": 0, "input": 0, "output": 0, "cache_write": 0, "cache_read": 0, "cost": 0.0, "models": set()}
    for s in report.get("session", []):
        if s.get("period") not in session_ids:
            continue
        total["sessions"] += 1
        total["input"] += s.get("inputTokens", 0)
        total["output"] += s.get("outputTokens", 0)
        total["cache_write"] += s.get("cacheCreationTokens", 0)
        total["cache_read"] += s.get("cacheReadTokens", 0)
        total["cost"] += s.get("totalCost", 0.0)
        total["models"].update(s.get("modelsUsed", []))
    return total


def usage_line(total: dict, since: datetime) -> str:
    """The CHANGELOG line."""
    tokens = total["input"] + total["output"] + total["cache_write"] + total["cache_read"]
    models = ", ".join(sorted(total["models"])) or "none"
    return (
        f"**Claude Code usage:** {total['sessions']} session{'' if total['sessions'] == 1 else 's'}, {tokens:,} tokens "
        f"({total['input']:,} in / {total['output']:,} out / {total['cache_write']:,} cache write / "
        f"{total['cache_read']:,} cache read), API-equivalent cost ${total['cost']:.2f} (estimate at Anthropic API "
        f"list prices, not a bill; covered by a Claude Pro subscription; models: {models}; source: {CCUSAGE} over the "
        f"local Claude Code logs of this project since {since:%Y-%m-%d}, subagents included; excludes sessions on "
        "other machines). "
        "**App LLM usage:** none (the game makes no LLM calls)."
    )


def main(argv: list[str] | None = None) -> int:
    """Print the usage line."""
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--since", help="start date YYYY-MM-DD (default: merge base with origin/main)")
    args = parser.parse_args(argv)
    try:
        since = datetime.fromisoformat(args.since).replace(tzinfo=UTC) if args.since else merge_base_time()
        total = summarise(run_ccusage(since), project_sessions(since))
    except (ValueError, subprocess.CalledProcessError, json.JSONDecodeError) as error:
        print(f"usage: {error}", file=sys.stderr)
        return 1
    if total["sessions"] == 0:
        print(
            f"usage: WARNING: no Claude Code session of {main_checkout()} since {since:%Y-%m-%d}; no line written. "
            "Was the work done on another machine, or in another folder?",
            file=sys.stderr,
        )
        return 1
    print(usage_line(total, since))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
