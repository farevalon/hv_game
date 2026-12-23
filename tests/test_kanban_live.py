"""Live kanban board: merge across local branches and worktrees (temporary git repos, no network)."""

import json
import shutil
import subprocess

import pytest

from hv_game.kanban import live
from hv_game.kanban.live import Overlay, merge_boards

COLUMNS = list(live.STAGES)


@pytest.fixture(autouse=True)
def _isolated_git(monkeypatch):
    """Inside a git hook (pre-commit runs pytest) GIT_DIR/GIT_INDEX_FILE point at the real repository: drop them,
    so the temporary repositories below never touch it."""
    import os

    for key in [k for k in os.environ if k.startswith("GIT_")]:
        monkeypatch.delenv(key)


def _board(*tasks):
    return {"repo": "o/r", "columns": COLUMNS, "tasks": [dict(t) for t in tasks]}


def _task(tid, status, **extra):
    return {"id": tid, "title": f"title {tid}", "agent": "executor", "status": status, **extra}


def test_merge_takes_the_most_advanced_status_and_records_the_source():
    base = _board(_task("T-1", "in_progress", issue=7), _task("T-2", "review"), _task("T-3", "done"))
    overlays = [
        Overlay(
            "feature/a",
            "worktree",
            _board(_task("T-1", "review", description="new"), _task("T-2", "planned")),
            "2026-12-20T10:00:00+01:00",
        ),
        Overlay("feature/b", "branch", _board(_task("T-1", "review"), _task("T-3", "in_progress"))),
    ]
    merged = merge_boards(base, overlays)
    by_id = {t["id"]: t for t in merged["tasks"]}
    assert [t["id"] for t in merged["tasks"]] == ["T-1", "T-2", "T-3"]
    # ahead: the first source with the highest status wins (the worktree, listed first); its fields are shown
    assert by_id["T-1"]["status"] == "review" and by_id["T-1"]["description"] == "new"
    assert by_id["T-1"]["issue"] == 7  # kept from the base
    assert by_id["T-1"]["live"] == {
        "source": "feature/a",
        "kind": "worktree",
        "ahead": True,
        "base_status": "in_progress",
        "committed": "2026-12-20T10:00:00+01:00",
    }
    # behind or equal: the local status stays
    assert by_id["T-2"]["live"] == {
        "source": "local",
        "kind": "local",
        "ahead": False,
        "base_status": "review",
        "committed": None,
    }
    assert by_id["T-3"]["status"] == "done" and not by_id["T-3"]["live"]["ahead"]
    assert merged["live"]["ahead"] == 1
    assert [s["name"] for s in merged["live"]["sources"]] == ["local", "feature/a", "feature/b"]
    assert base["tasks"][0]["status"] == "in_progress" and "live" not in base["tasks"][0]  # inputs unchanged


def test_merge_includes_branch_only_tasks_in_id_order_and_skips_bad_tasks():
    base = _board(_task("T-2", "done"))
    overlays = [
        Overlay("x", "branch", _board(_task("T-10", "backlog"), _task("T-9", "planned"), _task("T-11", "weird"))),
    ]
    warnings = []
    merged = merge_boards(base, overlays, warnings)
    assert [t["id"] for t in merged["tasks"]] == ["T-2", "T-9", "T-10"]
    assert merged["tasks"][1]["live"] == {
        "source": "x",
        "kind": "branch",
        "ahead": True,
        "base_status": None,
        "committed": None,
    }
    assert any("T-11" in w and "weird" in w for w in warnings)
    assert merged["live"]["warnings"] == warnings


def test_parse_helpers():
    porcelain = (
        "worktree D:/repo\nHEAD abc\nbranch refs/heads/main\n\n"
        "worktree D:/repo/.claude/worktrees/x\nHEAD def\ndetached\n\n"
        "worktree D:/bare\nbare\n"
    )
    assert live.parse_worktrees(porcelain) == [
        {"path": "D:/repo", "head": "abc", "branch": "main", "bare": False},
        {"path": "D:/repo/.claude/worktrees/x", "head": "def", "branch": None, "bare": False},
        {"path": "D:/bare", "head": None, "branch": None, "bare": True},
    ]
    out = b"aaa blob 2\n{}\nb:kanban/board.json missing\nccc blob 0\n\n"
    assert live.parse_cat_file_batch(out, ["a", "b", "c"]) == {"a": b"{}", "b": None, "c": b""}
    # a tree at the path: its binary content (newlines included) is skipped by size, the next blob still parses
    tree = b"40000 x\x00\n\nbin\n"
    out = b"ttt tree " + str(len(tree)).encode() + b"\n" + tree + b"\nddd blob 2\n[]\n"
    assert live.parse_cat_file_batch(out, ["t", "d"]) == {"t": None, "d": b"[]"}
    warnings = []
    assert live.parse_board(b"{not json", "branch z", warnings) is None
    assert live.parse_board(b"[]", "branch y", warnings) is None
    assert "branch z" in warnings[0] and "branch y" in warnings[1]


# --- a real temporary repository ------------------------------------------------------------------------------

pytestmark_git = pytest.mark.skipif(shutil.which("git") is None, reason="git not installed")


def _git(cwd, *args):
    config = ["-c", "user.name=t", "-c", "user.email=t@example.com", "-c", "commit.gpgsign=false"]
    config += ["-c", "core.hooksPath=.no-hooks", "-c", "init.defaultBranch=main"]
    return subprocess.run(
        ["git", *config, "-C", str(cwd), *args], check=True, capture_output=True, text=True, env=live.git_env()
    ).stdout


def _write(root, board):
    (root / "kanban").mkdir(exist_ok=True)
    (root / "kanban" / "board.json").write_text(json.dumps(board), encoding="utf-8")


def _commit(root, message):
    _git(root, "add", "-A")
    _git(root, "commit", "-q", "-m", message)


@pytestmark_git
def test_live_board_reads_branches_and_worktrees_without_writing(tmp_path):
    repo = tmp_path / "repo"
    repo.mkdir()
    _git(repo, "init", "-q")
    (repo / "README").write_text("x", encoding="utf-8")
    _commit(repo, "no board yet")
    _git(repo, "branch", "old-no-board")  # a branch from before the board existed
    _write(repo, _board(_task("T-1", "planned"), _task("T-2", "planned")))
    _commit(repo, "board")

    _git(repo, "switch", "-q", "-c", "feature/committed")
    _write(repo, _board(_task("T-1", "review"), _task("T-2", "planned"), _task("T-5", "backlog")))
    _commit(repo, "move T-1")
    _git(repo, "switch", "-q", "-c", "broken")
    (repo / "kanban" / "board.json").write_text("{oops", encoding="utf-8")
    _commit(repo, "broken board")
    _git(repo, "switch", "-q", "-c", "tree-board")  # kanban/board.json is a folder here
    (repo / "kanban" / "board.json").unlink()
    (repo / "kanban" / "board.json").mkdir()
    (repo / "kanban" / "board.json" / "x").write_text("x\n\n", encoding="utf-8")
    _commit(repo, "board is a tree")
    _git(repo, "switch", "-q", "main")
    # a branch that committed T-4 in review; its worktree moved it back (failed review), uncommitted
    _git(repo, "switch", "-q", "-c", "feature/back")
    _write(repo, _board(_task("T-1", "planned"), _task("T-2", "planned"), _task("T-4", "review")))
    _commit(repo, "T-4 to review")
    _git(repo, "switch", "-q", "main")
    back = tmp_path / "back"
    _git(repo, "worktree", "add", "-q", str(back), "feature/back")
    _write(back, _board(_task("T-1", "planned"), _task("T-2", "planned"), _task("T-4", "in_progress")))

    # a worktree with an uncommitted move, and a detached one with its own uncommitted move
    wt = tmp_path / "wt"
    _git(repo, "worktree", "add", "-q", "-b", "feature/wt", str(wt))
    _write(wt, _board(_task("T-1", "planned"), _task("T-2", "testing")))
    detached = tmp_path / "det"
    _git(repo, "worktree", "add", "-q", "--detach", str(detached))
    _write(detached, _board(_task("T-1", "planned"), _task("T-2", "planned"), _task("T-3", "in_progress")))

    # the base: the checkout's working tree, itself with an uncommitted change
    _write(repo, _board(_task("T-1", "in_progress"), _task("T-2", "planned")))
    before = {p: p.read_bytes() for p in (repo / "kanban" / "board.json", wt / "kanban" / "board.json")}
    status_before = _git(repo, "status", "--porcelain")
    refs_before = _git(repo, "for-each-ref")

    board = live.live_board(repo)
    by_id = {t["id"]: t for t in board["tasks"]}
    assert by_id["T-1"]["status"] == "review"
    committed = by_id["T-1"]["live"].pop("committed")
    assert committed and committed[:4].isdigit() and "T" in committed  # ISO date of the branch's last commit
    assert by_id["T-1"]["live"] == {
        "source": "feature/committed",
        "kind": "branch",
        "ahead": True,
        "base_status": "in_progress",
    }
    assert by_id["T-2"]["status"] == "testing" and by_id["T-2"]["live"]["kind"] == "worktree"
    assert by_id["T-2"]["live"]["source"] == "feature/wt"  # uncommitted worktree change included
    assert by_id["T-3"]["live"]["source"] == "det (detached)" and by_id["T-3"]["live"]["base_status"] is None
    assert by_id["T-5"]["live"]["source"] == "feature/committed"
    assert by_id["T-3"]["live"]["committed"]  # the detached worktree's HEAD date
    # moved back in a worktree: its working tree wins over the branch's committed "review"
    assert by_id["T-4"]["status"] == "in_progress" and by_id["T-4"]["live"]["kind"] == "worktree"
    assert [t["id"] for t in board["tasks"]] == ["T-1", "T-2", "T-3", "T-4", "T-5"]
    sources = {(s["name"], s["kind"]) for s in board["live"]["sources"]}
    assert {("feature/committed", "branch"), ("feature/wt", "worktree"), ("det (detached)", "worktree")} <= sources
    # checked-out branches count only through their working tree (main is the base itself)
    assert not {("main", "branch"), ("feature/wt", "branch"), ("feature/back", "branch")} & sources
    names = {name for name, _ in sources}
    assert not {"old-no-board", "broken", "tree-board"} & names  # no board or a tree: silent; invalid JSON: warning
    assert not any("tree-board" in w for w in board["live"]["warnings"])
    assert any(w.startswith("branch broken: invalid board.json") for w in board["live"]["warnings"])

    # read-only: nothing written to the checkout, the worktree or the refs
    assert {p: p.read_bytes() for p in before} == before
    assert _git(repo, "status", "--porcelain") == status_before
    assert _git(repo, "for-each-ref") == refs_before


def test_live_board_outside_git_shows_the_local_board_with_a_warning(tmp_path, monkeypatch):
    monkeypatch.setenv("GIT_CEILING_DIRECTORIES", str(tmp_path.parent))  # even if the temp folder is inside a repo
    _write(tmp_path, _board(_task("T-1", "done")))
    board = live.live_board(tmp_path)
    assert [t["id"] for t in board["tasks"]] == ["T-1"]
    assert board["live"]["warnings"]  # git worktree list failed (not a repository)


@pytestmark_git
def test_git_ignores_hook_variables_that_point_at_another_repository(tmp_path, monkeypatch):
    repo = tmp_path / "repo"
    repo.mkdir()
    _git(repo, "init", "-q")
    _write(repo, _board(_task("T-1", "planned")))
    monkeypatch.setenv("GIT_DIR", str(tmp_path / "elsewhere" / ".git"))
    monkeypatch.setenv("GIT_INDEX_FILE", str(tmp_path / "elsewhere" / "index"))
    board = live.live_board(repo)
    assert board["live"]["warnings"] == []  # git ran in repo, not in the missing GIT_DIR


def test_live_board_rejects_an_invalid_local_board(tmp_path):
    (tmp_path / "kanban").mkdir()
    (tmp_path / "kanban" / "board.json").write_text("{", encoding="utf-8")
    with pytest.raises(ValueError, match=r"invalid board\.json"):
        live.live_board(tmp_path)


def test_tasks_removed_from_the_base_are_not_re_added():
    base = {"tasks": [{"id": "T-1", "status": "done"}, {"id": "T-5", "status": "planned"}]}
    old = live.Overlay(
        "old-branch",
        "branch",
        {
            "tasks": [
                {"id": "T-3", "status": "backlog"},  # removed from the base (number below its highest, T-5)
                {"id": "T-5", "status": "review"},
                {"id": "T-6", "status": "in_progress"},  # new on the branch (above the base's highest)
            ]
        },
    )
    merged = live.merge_boards(base, [old])
    ids = [t["id"] for t in merged["tasks"]]
    assert ids == ["T-1", "T-5", "T-6"]
    assert merged["live"]["removed"] == 1 and merged["live"]["ahead"] == 2
