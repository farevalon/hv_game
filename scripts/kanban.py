"""Kanban board of the agents' work, stored in ``kanban/board.json``.

Usage::

    uv run python scripts/kanban.py                  # print the board
    uv run python scripts/kanban.py move T-3 review  # move a task
    uv run python scripts/kanban.py render           # write docs/kanban.md
    uv run python scripts/kanban.py sync --dry-run   # show what a GitHub Issues sync would do
    uv run python scripts/kanban.py sync             # create/update one GitHub issue per task

The docs build renders the page automatically (``docs/hooks.py``); the dashboard (``web/kanban/``) reads board.json.
``sync`` needs ``KANBAN_GITHUB_TOKEN`` (fine-grained token, Issues read/write on the repo) in ``.env`` or the
environment. The token is only sent to api.github.com and never written anywhere.
"""

from __future__ import annotations

import html
import json
import os
import sys
import urllib.error
import urllib.request
from collections.abc import Callable
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
BOARD = ROOT / "kanban" / "board.json"
PAGE = ROOT / "docs" / "kanban.md"
TITLES = {
    "backlog": "Backlog",
    "research": "Research",
    "in_progress": "In progress",
    "review": "Review",
    "testing": "Testing",
    "done": "Done",
}
"""Workflow stages and their owners: planner -> researcher -> executor -> reviewer -> tester -> done."""
AGENTS = ("planner", "researcher", "executor", "reviewer", "tester", "generalist")
API = "https://api.github.com"
LABEL_COLOURS = {
    "backlog": "cfd8dc",
    "research": "6a1b9a",
    "in_progress": "1565c0",
    "review": "ef6c00",
    "testing": "558b2f",
    "done": "2e7d32",
    "agent": "455a64",
}

# http(method, path, body) -> parsed JSON response; injected so tests never touch the network.
Http = Callable[[str, str, dict | None], dict]


def load(path: Path | None = None) -> dict:
    """Read and check the board (default: ``BOARD``)."""
    board = json.loads((path or BOARD).read_text(encoding="utf-8"))
    for task in board["tasks"]:
        if task["status"] not in board["columns"]:
            raise ValueError(f"{task['id']}: unknown status {task['status']!r}")
        if task["agent"] not in AGENTS:
            raise ValueError(f"{task['id']}: unknown agent {task['agent']!r}")
    return board


def move(board: dict, task_id: str, status: str) -> dict:
    """Move a task to another column."""
    if status not in board["columns"]:
        raise ValueError(f"unknown column {status!r}; use one of {', '.join(board['columns'])}")
    for task in board["tasks"]:
        if task["id"] == task_id:
            task["status"] = status
            return board
    raise ValueError(f"no task {task_id!r}")


def save(board: dict, path: Path | None = None) -> None:
    """Write the board back, one task per line so diffs stay readable."""
    tasks = ",\n".join("    " + json.dumps(task, ensure_ascii=False) for task in board["tasks"])
    head = "".join(f'  "{key}": {json.dumps(value)},\n' for key, value in board.items() if key != "tasks")
    (path or BOARD).write_text(f'{{\n{head}  "tasks": [\n{tasks}\n  ]\n}}\n', encoding="utf-8")


def as_text(board: dict) -> str:
    """The board as plain text, one column after another."""
    lines = []
    for column in board["columns"]:
        tasks = [t for t in board["tasks"] if t["status"] == column]
        lines.append(f"== {TITLES.get(column, column)} ({len(tasks)})")
        lines += [f"  {t['id']:<5} [{t['agent']}] {t['title']}" for t in tasks]
    return "\n".join(lines)


def as_markdown(board: dict) -> str:
    """The board as a docs page with the columns side by side."""
    done = sum(t["status"] == "done" for t in board["tasks"])
    parts = [
        "# Kanban board",
        "",
        "Progress of the agents (planner, researcher, executor, reviewer, tester, generalist). Generated from",
        "`kanban/board.json` at every docs build. Move tasks with `scripts/kanban.py move <id> <column>`.",
        "Interactive dashboard: [/kanban/](https://farevalon.github.io/hv_game/kanban/).",
        "",
        f"**{done} of {len(board['tasks'])} tasks done.**",
        "",
        '<div class="kanban">',
    ]
    for column in board["columns"]:
        tasks = [t for t in board["tasks"] if t["status"] == column]
        parts.append(f'<div class="kanban-col kanban-{column}"><h3>{TITLES.get(column, column)} ({len(tasks)})</h3>')
        for t in tasks:
            parts.append(
                f'<div class="kanban-card"><b>{html.escape(t["id"])}</b> {html.escape(t["title"])}'
                f'<span class="kanban-agent">{html.escape(t["agent"])}</span></div>'
            )
        parts.append("</div>")
    parts += ["</div>", ""]
    return "\n".join(parts)


def read_token(env_file: Path = ROOT / ".env") -> str:
    """The GitHub token from the environment or ``.env`` (never printed)."""
    token = os.environ.get("KANBAN_GITHUB_TOKEN", "")
    if not token and env_file.exists():
        for line in env_file.read_text(encoding="utf-8").splitlines():
            key, _, value = line.partition("=")
            if key.strip() == "KANBAN_GITHUB_TOKEN":
                token = value.strip().strip('"').strip("'")
    if not token:
        raise ValueError("KANBAN_GITHUB_TOKEN is not set (add it to .env, see .env.example)")
    return token


def github_http(token: str) -> Http:
    """A minimal GitHub REST client (stdlib only)."""

    def http(method: str, path: str, body: dict | None) -> dict:
        request = urllib.request.Request(
            API + path,
            method=method,
            data=json.dumps(body).encode() if body is not None else None,
            headers={
                "Authorization": f"Bearer {token}",
                "Accept": "application/vnd.github+json",
                "X-GitHub-Api-Version": "2022-11-28",
                "User-Agent": "hv-game-kanban-sync",
            },
        )
        try:
            with urllib.request.urlopen(request, timeout=20) as response:
                return json.loads(response.read() or b"{}")
        except urllib.error.HTTPError as error:
            if method == "POST" and path.endswith("/labels") and error.code == 422:
                return {}  # label already exists
            raise ValueError(f"GitHub {method} {path} failed: {error.code} {error.reason}") from error
        except (urllib.error.URLError, TimeoutError, OSError) as error:
            # Network failures become the script's error type; the message names the request, never the token.
            reason = getattr(error, "reason", None) or type(error).__name__
            raise ValueError(f"GitHub {method} {path} failed: {reason}") from error

    return http


def issue_payload(task: dict) -> dict:
    """Title, labels and state of the issue mirroring a task."""
    return {
        "title": f"[{task['id']}] {task['title']}",
        "labels": [f"kanban:{task['status']}", f"agent:{task['agent']}"],
        "state": "closed" if task["status"] == "done" else "open",
    }


def sync(
    board: dict, http: Http | None, dry_run: bool = False, on_created: Callable[[dict], None] | None = None
) -> list[str]:
    """Create or update one GitHub issue per task; stores new issue numbers in the board. Returns a log.

    ``on_created(board)`` runs right after each new issue, so its number can be saved before a later request
    fails (otherwise the next sync would create a duplicate).
    """
    repo = board["repo"]
    log = []
    if not dry_run:
        labels = [(f"kanban:{c}", LABEL_COLOURS.get(c, "cfd8dc")) for c in board["columns"]]
        labels += [(f"agent:{a}", LABEL_COLOURS["agent"]) for a in AGENTS]
        for name, colour in labels:
            http("POST", f"/repos/{repo}/labels", {"name": name, "color": colour})
    for task in board["tasks"]:
        payload = issue_payload(task)
        if task.get("issue"):
            log.append(f"update #{task['issue']} {payload['title']} -> {payload['state']}")
            if not dry_run:
                http("PATCH", f"/repos/{repo}/issues/{task['issue']}", payload)
        else:
            log.append(f"create {payload['title']}")
            if not dry_run:
                body = {
                    "title": payload["title"],
                    "labels": payload["labels"],
                    "body": f"Kanban task {task['id']}, agent: {task['agent']}. Mirrored from `kanban/board.json`.",
                }
                task["issue"] = http("POST", f"/repos/{repo}/issues", body)["number"]
                if on_created:
                    on_created(board)
                if payload["state"] == "closed":
                    http("PATCH", f"/repos/{repo}/issues/{task['issue']}", {"state": "closed"})
    return log


def save_issues(board: dict, path: Path | None = None) -> None:
    """Merge the board's issue numbers into the file and save it.

    The file is re-read first, so status changes made meanwhile (by other agents) are kept.
    """
    issues = {t["id"]: t["issue"] for t in board["tasks"] if t.get("issue")}
    current = load(path)
    for task in current["tasks"]:
        task.setdefault("issue", issues.get(task["id"]))
        if task["issue"] is None:
            del task["issue"]
    save(current, path)


def render(board: dict, path: Path | None = None) -> Path:
    """Write the docs page (default: ``PAGE``)."""
    path = path or PAGE
    path.write_text(as_markdown(board), encoding="utf-8")
    return path


def main(argv: list[str]) -> int:
    """Command line entry point."""
    try:
        board = load()
        if argv[:1] == ["move"] and len(argv) == 3:
            save(move(board, argv[1], argv[2]))
            render(board)
            print(f"{argv[1]} -> {argv[2]}")
        elif argv == ["render"]:
            print(f"wrote {render(board)}")
        elif argv[:1] == ["sync"] and argv[1:] in ([], ["--dry-run"]):
            if argv[1:] == ["--dry-run"]:
                log = sync(board, None, dry_run=True)
            else:
                http = github_http(read_token())
                try:
                    log = sync(board, http, on_created=save_issues)
                finally:
                    save_issues(board)  # keep the numbers of the issues created before any failure
            print("\n".join(log))
        elif not argv:
            print(as_text(board))
        else:
            print(__doc__)
            return 2
    except (ValueError, KeyError, json.JSONDecodeError) as error:
        print(f"kanban: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
