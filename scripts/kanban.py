"""Kanban board of the agents' work, stored in ``kanban/board.json``.

Usage::

    uv run python scripts/kanban.py                  # print the board
    uv run python scripts/kanban.py move T-3 review  # move a task
    uv run python scripts/kanban.py plan T-3 --description "What and why" --done "Criterion" --done "..."
                                                     # describe a task and move it to planned
    uv run python scripts/kanban.py render           # write docs/kanban.md
    uv run python scripts/kanban.py sync --dry-run   # show what a GitHub Issues sync would do
    uv run python scripts/kanban.py sync             # create/update one GitHub issue per task

Stages: backlog (every possible task; a title is enough) -> planned (selected by the planner, each with a
``description`` and ``done``, the definition of done as a list of checkable criteria) -> research or in_progress ->
review -> testing -> done. ``move <id> planned`` refuses a task without both fields; ``plan`` sets them.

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
    "planned": "Planned",
    "research": "Research",
    "in_progress": "In progress",
    "review": "Review",
    "testing": "Testing",
    "done": "Done",
}
"""Workflow stages in order; owners: planner (backlog, planned) -> researcher -> executor -> reviewer -> tester."""
DETAILED = ("planned", "research", "in_progress", "review", "testing")
"""Stages whose cards show the description and the definition of done."""
AGENTS = ("planner", "researcher", "executor", "reviewer", "tester", "generalist")
API = "https://api.github.com"
LABEL_COLOURS = {
    "backlog": "cfd8dc",
    "planned": "00838f",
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
    columns = board["columns"]
    if "planned" not in columns and "backlog" in columns:
        # Boards written before the Planned stage existed get it after Backlog (persisted at the next save).
        columns.insert(columns.index("backlog") + 1, "planned")
    for task in board["tasks"]:
        if task["status"] not in board["columns"]:
            raise ValueError(f"{task['id']}: unknown status {task['status']!r}")
        if task["agent"] not in AGENTS:
            raise ValueError(f"{task['id']}: unknown agent {task['agent']!r}")
        if not isinstance(task.get("description", ""), str):
            raise ValueError(f"{task['id']}: description must be a string")
        done = task.get("done", [])
        if not isinstance(done, list) or not all(isinstance(item, str) for item in done):
            raise ValueError(f"{task['id']}: done must be a list of strings")
    return board


def is_planned(task: dict) -> bool:
    """Whether a task has what the Planned stage needs: a description and a definition of done."""
    return bool(str(task.get("description", "")).strip()) and any(str(c).strip() for c in task.get("done") or [])


def find(board: dict, task_id: str) -> dict:
    """The task with this id."""
    for task in board["tasks"]:
        if task["id"] == task_id:
            return task
    raise ValueError(f"no task {task_id!r}")


def move(board: dict, task_id: str, status: str) -> dict:
    """Move a task to another column; a task enters ``planned`` only with a description and a definition of done."""
    if status not in board["columns"]:
        raise ValueError(f"unknown column {status!r}; use one of {', '.join(board['columns'])}")
    task = find(board, task_id)
    if status == "planned" and not is_planned(task):
        raise ValueError(
            f"{task_id} needs a description and a definition of done before it is planned; use "
            f'plan {task_id} --description "..." --done "criterion" [--done "..."]'
        )
    task["status"] = status
    return board


def plan(board: dict, task_id: str, description: str, done: list[str]) -> dict:
    """Give a task its description and definition of done, and move it to ``planned``."""
    task = find(board, task_id)
    fields = {"description": description.strip(), "done": [c.strip() for c in done if c.strip()]}
    if not is_planned(fields):
        raise ValueError(f"{task_id}: plan needs a non-empty --description and at least one --done criterion")
    task.update(fields)
    return move(board, task_id, "planned")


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
                f'<span class="kanban-agent">{html.escape(t["agent"])}</span>{card_details(t)}</div>'
            )
        parts.append("</div>")
    parts += ["</div>", ""]
    return "\n".join(parts)


def card_details(task: dict) -> str:
    """Collapsible description and definition of done for a task in an active stage (escaped HTML)."""
    if task["status"] not in DETAILED or not (task.get("description") or task.get("done")):
        return ""
    body = f"<p>{html.escape(task['description'])}</p>" if task.get("description") else ""
    if task.get("done"):
        items = "".join(f"<li>{html.escape(c)}</li>" for c in task["done"])
        body += f"<p><b>Definition of done</b></p><ul>{items}</ul>"
    return f'<details class="kanban-details"><summary>Details</summary>{body}</details>'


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


def issue_body(task: dict) -> str:
    """Issue text: description and the definition of done as a GitHub task list (ticked once the task is done)."""
    parts = [f"Kanban task {task['id']}, agent: {task['agent']}. Mirrored from `kanban/board.json`."]
    if task.get("description"):
        parts.append(task["description"])
    if task.get("done"):
        tick = "x" if task["status"] == "done" else " "
        parts.append("**Definition of done**\n\n" + "\n".join(f"- [{tick}] {c}" for c in task["done"]))
    return "\n\n".join(parts)


def issue_payload(task: dict) -> dict:
    """Title, body, labels and state of the issue mirroring a task."""
    return {
        "title": f"[{task['id']}] {task['title']}",
        "body": issue_body(task),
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
                body = {"title": payload["title"], "labels": payload["labels"], "body": payload["body"]}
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


def parse_plan(args: list[str]) -> tuple[str, str, list[str]]:
    """``<id> --description TEXT --done CRITERION [--done ...]`` -> (id, description, criteria)."""
    if not args or args[0].startswith("--"):
        raise ValueError('usage: plan <id> --description "..." --done "criterion" [--done "..."]')
    task_id, description, done, rest = args[0], "", [], args[1:]
    while rest:
        if len(rest) < 2 or rest[0] not in ("--description", "--done"):
            raise ValueError(f"plan: unexpected {rest[0]!r}; use --description TEXT and --done CRITERION")
        if rest[0] == "--description":
            description = rest[1]
        else:
            done.append(rest[1])
        rest = rest[2:]
    return task_id, description, done


def utf8_console() -> None:
    """Write stdout/stderr as UTF-8 so titles with characters such as ≥, Δ or — print on a cp1252 console."""
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8", errors="replace")


def main(argv: list[str]) -> int:
    """Command line entry point."""
    utf8_console()
    try:
        board = load()
        if argv[:1] == ["move"] and len(argv) == 3:
            save(move(board, argv[1], argv[2]))
            render(board)
            print(f"{argv[1]} -> {argv[2]}")
        elif argv[:1] == ["plan"]:
            task_id, description, done = parse_plan(argv[1:])
            save(plan(board, task_id, description, done))
            render(board)
            print(f"{task_id} -> planned")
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
