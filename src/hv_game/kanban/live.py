"""Live kanban board: the checkout's board merged with the boards of every local branch and worktree.

Agents move tasks on their own branches and worktrees (often uncommitted), so the board on ``main`` lags until their
pull requests merge. `live_board` reads, without writing anything:

- the **base**: the working-tree ``kanban/board.json`` of the checkout;
- one **overlay** per worktree (``git worktree list --porcelain``): its working-tree board, uncommitted changes
  included; detached worktrees are named after their folder;
- one **overlay** per local branch (``git for-each-ref refs/heads``) that is not checked out anywhere: the committed
  board, read with one ``git cat-file --batch`` process. A checked-out branch is skipped because its working tree
  (read above, or the base for the checkout's own branch) replaces its last commit, so a task moved back there is
  not overridden by its committed status.

`merge_boards` is the pure part: per task the most advanced status wins (``STAGES`` order), tasks that exist
only on a branch are included, and every task gets a ``live`` record saying where its status comes from and whether
that is ahead of the base (not merged yet). Missing boards are skipped silently, unreadable ones with a warning.
Old branches only hold older statuses, so they never win; a task moved *back* (a failed review) on a branch that is
not checked out shows its higher status from an older branch until that branch is deleted. Each overlay carries
the date of its last commit, so the dashboard can flag stale sources.
"""

from __future__ import annotations

import json
import os
import re
import subprocess
from dataclasses import dataclass
from pathlib import Path

STAGES = ("backlog", "planned", "research", "in_progress", "review", "testing", "done")
"""Statuses from least to most advanced."""
RANK = {stage: i for i, stage in enumerate(STAGES)}
BOARD_PATH = "kanban/board.json"
LOCAL = "local"
"""Source name of the base board (the checkout's working tree)."""
GIT_TIMEOUT = 20
KEEP_GIT_ENV = ("GIT_EXEC_PATH", "GIT_CEILING_DIRECTORIES")
"""Kept: where git's helpers are, and a limit on repository discovery (it can only narrow it)."""


def git_env() -> dict[str, str]:
    """The environment for git: every ``GIT_*`` variable dropped except ``KEEP_GIT_ENV``, and no optional locks.

    Inside a hook git sets ``GIT_DIR``, ``GIT_INDEX_FILE`` and others; inherited, they would point ``git -C root`` at
    another repository. ``GIT_OPTIONAL_LOCKS=0`` keeps even ``git status``-like refreshes from writing.
    """
    env = {key: value for key, value in os.environ.items() if not key.startswith("GIT_") or key in KEEP_GIT_ENV}
    env["GIT_OPTIONAL_LOCKS"] = "0"
    return env


@dataclass(frozen=True)
class Overlay:
    """A board read from another place: ``kind`` is ``worktree`` or ``branch``; ``board`` the parsed JSON;
    ``committed`` the ISO date of the source's last commit (``None`` if unknown)."""

    name: str
    kind: str
    board: dict
    committed: str | None = None


def _task_id_key(task_id: str) -> tuple:
    """Sort ``T-9`` before ``T-10``; other ids after, alphabetically."""
    match = re.fullmatch(r"T-(\d+)", task_id)
    return (0, int(match.group(1)), "") if match else (1, 0, task_id)


def _tasks(board: dict, source: str, warnings: list[str]) -> dict[str, dict]:
    """The board's valid tasks by id; tasks with an unknown status or no id are skipped with a warning."""
    tasks = {}
    for task in board.get("tasks") or []:
        if not isinstance(task, dict) or not isinstance(task.get("id"), str):
            warnings.append(f"{source}: skipped a task without an id")
        elif task.get("status") not in RANK:
            warnings.append(f"{source}: {task['id']} has unknown status {task.get('status')!r}, skipped")
        else:
            tasks[task["id"]] = task
    return tasks


def merge_boards(base: dict, overlays: list[Overlay], warnings: list[str] | None = None) -> dict:
    """Merge ``overlays`` into ``base`` (neither is changed); returns a new board.

    Per task the most advanced status wins; on a tie the earlier source wins, the base first. The winning source's
    copy of the task is shown (its title and planning fields too), keeping the base's ``issue`` number if the copy
    has none. Each task gets ``live = {"source", "kind", "ahead", "base_status", "committed"}``: ``kind`` is ``local``,
    ``worktree`` or ``branch``; ``ahead`` is true when the status comes from elsewhere and is not on the base board
    yet; ``base_status`` is the base's status (``None`` for a task the base does not have); ``committed`` the date
    of the source's last commit (``None`` for the base). The board gets
    ``live = {"sources", "ahead", "removed", "warnings"}``. Tasks the base no longer has but whose number is at or
    below its highest (removed there, e.g. moved to ``docs/future-features.md``) are not re-added; ``removed`` counts
    them.
    """
    warnings = [] if warnings is None else warnings
    base_tasks = _tasks(base, LOCAL, warnings)
    chosen: dict[str, tuple[dict, Overlay | None]] = {tid: (t, None) for tid, t in base_tasks.items()}
    for overlay in overlays:
        for tid, task in _tasks(overlay.board, f"{overlay.kind} {overlay.name}", warnings).items():
            current = chosen.get(tid)
            if current is None or RANK[task["status"]] > RANK[current[0]["status"]]:
                chosen[tid] = (task, overlay)

    # A task missing from the base whose number is at or below the base's highest was removed there (e.g. moved to
    # docs/future-features.md): older branches must not bring it back. New tasks on branches get higher numbers.
    highest = max((_task_id_key(tid)[1] for tid in base_tasks if _task_id_key(tid)[0] == 0), default=0)
    removed = [
        tid for tid in chosen if tid not in base_tasks and _task_id_key(tid)[0] == 0 and _task_id_key(tid)[1] <= highest
    ]
    for tid in removed:
        del chosen[tid]
    order = [t["id"] for t in base.get("tasks") or [] if isinstance(t, dict) and t.get("id") in base_tasks]
    order += sorted((tid for tid in chosen if tid not in base_tasks), key=_task_id_key)
    tasks = []
    for tid in order:
        task, overlay = chosen[tid]
        kind = overlay.kind if overlay else LOCAL
        base_task = base_tasks.get(tid)
        merged = dict(task)
        if base_task and "issue" in base_task and "issue" not in merged:
            merged["issue"] = base_task["issue"]
        ahead = kind != LOCAL and (base_task is None or RANK[task["status"]] > RANK[base_task["status"]])
        merged["live"] = {
            "source": overlay.name if overlay else LOCAL,
            "kind": kind,
            "ahead": ahead,
            "base_status": base_task["status"] if base_task else None,
            "committed": overlay.committed if overlay else None,
        }
        tasks.append(merged)
    result = {key: value for key, value in base.items() if key != "tasks"}
    result["tasks"] = tasks
    result["live"] = {
        "sources": [{"name": LOCAL, "kind": LOCAL, "committed": None}]
        + [{"name": o.name, "kind": o.kind, "committed": o.committed} for o in overlays],
        "ahead": sum(t["live"]["ahead"] for t in tasks),
        "removed": len(removed),
        "warnings": list(warnings),
    }
    return result


def _git(root: Path, *args: str, stdin: bytes | None = None) -> bytes:
    """Run a read-only git command in ``root``; raises ``OSError`` or ``subprocess.CalledProcessError``."""
    return subprocess.run(
        ["git", "-C", str(root), *args],
        input=stdin,
        capture_output=True,
        check=True,
        timeout=GIT_TIMEOUT,
        env=git_env(),
    ).stdout


def parse_board(text: bytes | str, source: str, warnings: list[str]) -> dict | None:
    """Parse a board; invalid JSON or a board without a task list gives ``None`` and a warning."""
    try:
        board = json.loads(text)
    except (json.JSONDecodeError, UnicodeDecodeError) as error:
        warnings.append(f"{source}: invalid board.json ({error}), skipped")
        return None
    if not isinstance(board, dict) or not isinstance(board.get("tasks"), list):
        warnings.append(f"{source}: board.json has no task list, skipped")
        return None
    return board


def parse_worktrees(porcelain: str) -> list[dict]:
    """``git worktree list --porcelain`` -> ``[{"path", "head", "branch" (None when detached), "bare"}]``."""
    worktrees = []
    for block in porcelain.replace("\r\n", "\n").split("\n\n"):
        entry: dict = {"path": None, "head": None, "branch": None, "bare": False}
        for line in block.splitlines():
            key, _, value = line.partition(" ")
            if key == "worktree":
                entry["path"] = value
            elif key == "HEAD":
                entry["head"] = value
            elif key == "branch":
                entry["branch"] = value.removeprefix("refs/heads/")
            elif key == "bare":
                entry["bare"] = True
        if entry["path"]:
            worktrees.append(entry)
    return worktrees


def parse_cat_file_batch(output: bytes, names: list[str]) -> dict[str, bytes | None]:
    """Split ``git cat-file --batch`` output into the blob per requested name.

    ``None`` when the name is missing or ambiguous (a one- or two-field header) or names another object type, such
    as a tree at that path; any ``<sha> <type> <size>`` header is followed by ``size`` bytes and a newline.
    """
    result: dict[str, bytes | None] = {}
    pos = 0
    for name in names:
        end = output.index(b"\n", pos)
        header = output[pos:end].decode("utf-8", "replace").split()
        pos = end + 1
        if len(header) == 3:
            size = int(header[2])
            result[name] = output[pos : pos + size] if header[1] == "blob" else None
            pos += size + 1  # the object is followed by a newline
        else:  # "<name> missing" or "<name> ambiguous"
            result[name] = None
    return result


def commit_dates(root: Path, shas: list[str], warnings: list[str]) -> dict[str, str]:
    """ISO committer date per commit id (one ``git log --no-walk``); empty with a warning if git fails."""
    shas = [sha for sha in dict.fromkeys(shas) if sha.strip("0")]  # all zeros: a worktree without commits yet
    if not shas:
        return {}
    try:
        out = _git(root, "log", "--no-walk=unsorted", "--format=%H %cI", *shas)
    except (OSError, subprocess.SubprocessError) as error:
        warnings.append(f"reading the worktrees' commit dates failed ({error})")
        return {}
    return dict(line.split(" ", 1) for line in out.decode("utf-8", "replace").splitlines() if " " in line)


def _same_path(a: Path, b: Path) -> bool:
    try:
        return a.resolve() == b.resolve()
    except OSError:
        return False


def read_overlays(root: Path, warnings: list[str]) -> list[Overlay]:
    """The boards of every other worktree (working tree) and every branch not checked out (committed), read-only."""
    overlays: list[Overlay] = []
    try:
        porcelain = _git(root, "worktree", "list", "--porcelain").decode("utf-8", "replace")
    except (OSError, subprocess.SubprocessError) as error:
        warnings.append(f"git worktree list failed ({error}); showing the local board only")
        return overlays
    worktrees = parse_worktrees(porcelain)
    checked_out = {w["branch"] for w in worktrees if w["branch"]}  # their working trees replace their commits
    head_dates = commit_dates(root, [w["head"] for w in worktrees if w["head"]], warnings)
    for worktree in worktrees:
        path = Path(worktree["path"])
        if worktree["bare"] or _same_path(path, root):
            continue
        name = worktree["branch"] or f"{path.name} (detached)"
        board_file = path / BOARD_PATH
        if not board_file.is_file():
            continue  # a worktree of an old commit without a board, or one whose folder is gone
        try:
            text = board_file.read_bytes()
        except OSError as error:
            warnings.append(f"worktree {name}: cannot read board.json ({error}), skipped")
            continue
        board = parse_board(text, f"worktree {name}", warnings)
        if board is not None:
            overlays.append(Overlay(name, "worktree", board, head_dates.get(worktree["head"])))

    try:
        refs = _git(root, "for-each-ref", "--format=%(refname) %(committerdate:iso-strict)", "refs/heads")
        dates = {}
        for line in refs.decode("utf-8", "replace").splitlines():
            ref, _, date = line.strip().partition(" ")
            if ref:
                dates[ref.removeprefix("refs/heads/")] = date or None
        branches = [b for b in dates if b not in checked_out]
        specs = [f"refs/heads/{b}:{BOARD_PATH}" for b in branches]
        batch = _git(root, "cat-file", "--batch", stdin="".join(f"{spec}\n" for spec in specs).encode())
        blobs = parse_cat_file_batch(batch, specs)
    except (OSError, subprocess.SubprocessError, ValueError) as error:
        warnings.append(f"reading the branches' boards failed ({error}); branches skipped")
        return overlays
    for branch, spec in zip(branches, specs, strict=True):
        blob = blobs.get(spec)
        if blob is None:
            continue  # the branch has no board (e.g. older than the kanban)
        board = parse_board(blob, f"branch {branch}", warnings)
        if board is not None:
            overlays.append(Overlay(branch, "branch", board, dates[branch]))
    return overlays


def live_board(root: Path) -> dict:
    """The checkout's working-tree board merged with every worktree's and local branch's board (read-only)."""
    warnings: list[str] = []
    base = parse_board((root / BOARD_PATH).read_bytes(), LOCAL, warnings)
    if base is None:
        raise ValueError(f"{root / BOARD_PATH}: {warnings[-1]}")
    return merge_boards(base, read_overlays(root, warnings), warnings)
