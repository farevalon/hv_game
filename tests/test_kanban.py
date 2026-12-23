"""Kanban board script: load, move, render."""

import importlib.util
from pathlib import Path

import pytest

_SPEC = importlib.util.spec_from_file_location("kanban", Path(__file__).parents[1] / "scripts" / "kanban.py")
kanban = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(kanban)


def test_real_board_loads():
    board = kanban.load()
    assert {t["agent"] for t in board["tasks"]} <= set(kanban.AGENTS)
    ids = [t["id"] for t in board["tasks"]]
    assert len(ids) == len(set(ids)), "task ids must be unique (check board merges)"


def test_move_and_render(tmp_path):
    board = {
        "columns": ["backlog", "done"],
        "tasks": [{"id": "T-1", "title": "A <b>", "agent": "executor", "status": "backlog"}],
    }
    kanban.move(board, "T-1", "done")
    path = tmp_path / "board.json"
    kanban.save(board, path)
    assert kanban.load(path)["tasks"][0]["status"] == "done"
    page = kanban.as_markdown(board)
    assert "1 of 1 tasks done" in page and "A &lt;b&gt;" in page
    assert "== Done (1)" in kanban.as_text(board)
    with pytest.raises(ValueError):
        kanban.move(board, "T-1", "nowhere")
    with pytest.raises(ValueError):
        kanban.move(board, "T-9", "done")


def _board():
    return {
        "repo": "owner/repo",
        "columns": ["backlog", "done"],
        "tasks": [
            {"id": "T-1", "title": "Open task", "agent": "executor", "status": "backlog"},
            {"id": "T-2", "title": "Done task", "agent": "tester", "status": "done", "issue": 7},
        ],
    }


def test_sync_creates_and_updates_issues_with_a_fake_github():
    calls = []

    def fake_http(method, path, body):
        calls.append((method, path, body))
        return {"number": 12} if path.endswith("/issues") else {}

    board = _board()
    log = kanban.sync(board, fake_http)
    assert board["tasks"][0]["issue"] == 12
    assert ("PATCH", "/repos/owner/repo/issues/7", kanban.issue_payload(board["tasks"][1])) in calls
    assert kanban.issue_payload(board["tasks"][1])["state"] == "closed"
    assert any(path.endswith("/labels") and body["name"] == "agent:tester" for _, path, body in calls)
    assert log == ["create [T-1] Open task", "update #7 [T-2] Done task -> closed"]


def test_sync_dry_run_makes_no_calls():
    board = _board()
    log = kanban.sync(board, None, dry_run=True)
    assert "issue" not in board["tasks"][0]
    assert len(log) == 2


def test_read_token(monkeypatch, tmp_path):
    monkeypatch.delenv("KANBAN_GITHUB_TOKEN", raising=False)
    env = tmp_path / ".env"
    with pytest.raises(ValueError, match="not set"):
        kanban.read_token(env)
    env.write_text('OTHER=1\nKANBAN_GITHUB_TOKEN="abc"\n', encoding="utf-8")
    assert kanban.read_token(env) == "abc"
    monkeypatch.setenv("KANBAN_GITHUB_TOKEN", "from-env")
    assert kanban.read_token(env) == "from-env"


def test_sync_saves_issue_numbers_before_a_later_failure(tmp_path):
    path = tmp_path / "board.json"
    board = _board()
    board["tasks"].insert(1, {"id": "T-3", "title": "Another", "agent": "planner", "status": "backlog"})
    kanban.save(board, path)
    created = []

    def failing_http(method, path_, body):
        if path_.endswith("/issues"):
            if created:
                raise ValueError("GitHub POST /repos/owner/repo/issues failed: timed out")
            created.append(body["title"])
            return {"number": 21}
        return {}

    def persist(b):
        kanban.save_issues(b, path)

    with pytest.raises(ValueError, match="timed out"):
        kanban.sync(board, failing_http, on_created=persist)
    # A status change made by someone else meanwhile is kept, and the created issue number survived.
    saved = kanban.load(path)
    assert {t["id"]: t.get("issue") for t in saved["tasks"]} == {"T-1": 21, "T-3": None, "T-2": 7}
    # The next run updates #21 instead of creating a duplicate.
    calls = []
    kanban.sync(saved, lambda m, p, b: calls.append((m, p)) or {"number": 22})
    assert ("PATCH", "/repos/owner/repo/issues/21") in calls
    assert [p for m, p in calls if m == "POST" and p.endswith("/issues")] == ["/repos/owner/repo/issues"]


def test_save_issues_keeps_concurrent_status_changes(tmp_path):
    path = tmp_path / "board.json"
    kanban.save(_board(), path)
    on_disk = kanban.load(path)
    kanban.move(on_disk, "T-1", "done")
    kanban.save(on_disk, path)
    stale = _board()
    stale["tasks"][0]["issue"] = 5
    kanban.save_issues(stale, path)
    task = kanban.load(path)["tasks"][0]
    assert task["status"] == "done" and task["issue"] == 5


@pytest.mark.parametrize(
    "error",
    [
        kanban.urllib.error.URLError("no route to host"),
        TimeoutError("timed out"),
        ConnectionResetError("reset"),
    ],
)
def test_github_http_turns_network_errors_into_value_errors(monkeypatch, error):
    def fail(*args, **kwargs):
        raise error

    monkeypatch.setattr(kanban.urllib.request, "urlopen", fail)
    http = kanban.github_http("secret-token")
    with pytest.raises(ValueError, match="GitHub GET /repos/o/r failed") as info:
        http("GET", "/repos/o/r", None)
    assert "secret-token" not in str(info.value)


def test_main_sync_saves_numbers_when_a_request_fails(monkeypatch, tmp_path):
    path = tmp_path / "board.json"
    kanban.save(_board(), path)
    monkeypatch.setattr(kanban, "BOARD", path)
    monkeypatch.setattr(kanban, "PAGE", tmp_path / "kanban.md")
    monkeypatch.setattr(kanban, "read_token", lambda: "t")

    def fake_github(token):
        def http(method, path_, body):
            if method == "PATCH":
                raise ValueError("GitHub PATCH failed: 502 Bad Gateway")
            return {"number": 30} if path_.endswith("/issues") else {}

        return http

    monkeypatch.setattr(kanban, "github_http", fake_github)
    assert kanban.main(["sync"]) == 1
    assert kanban.load(path)["tasks"][0]["issue"] == 30


def _planned_board():
    return {
        "repo": "owner/repo",
        "columns": ["backlog", "planned", "in_progress", "done"],
        "tasks": [
            {"id": "T-1", "title": "Idea", "agent": "executor", "status": "backlog"},
            {"id": "T-2", "title": "Ready", "agent": "executor", "status": "backlog"},
        ],
    }


def test_planned_column_order_and_old_boards_get_it(tmp_path):
    assert list(kanban.TITLES)[:2] == ["backlog", "planned"]
    assert kanban.LABEL_COLOURS["planned"]
    assert kanban.load()["columns"][:2] == ["backlog", "planned"]
    path = tmp_path / "board.json"
    kanban.save({"columns": ["backlog", "in_progress", "done"], "tasks": []}, path)
    board = kanban.load(path)
    assert board["columns"] == ["backlog", "planned", "in_progress", "done"]


def test_move_to_planned_needs_description_and_done():
    board = _planned_board()
    with pytest.raises(ValueError, match="description and a definition of done"):
        kanban.move(board, "T-1", "planned")
    board["tasks"][0]["description"] = "Why"
    with pytest.raises(ValueError):
        kanban.move(board, "T-1", "planned")
    board["tasks"][0]["done"] = ["  "]
    with pytest.raises(ValueError):
        kanban.move(board, "T-1", "planned")
    board["tasks"][0]["done"] = ["Tests pass"]
    assert kanban.move(board, "T-1", "planned")["tasks"][0]["status"] == "planned"
    # Other moves stay free: a backlog task can still go straight to in_progress.
    assert kanban.move(board, "T-2", "in_progress")["tasks"][1]["status"] == "in_progress"


def test_plan_sets_fields_and_moves(tmp_path):
    board = _planned_board()
    kanban.plan(board, "T-2", " Add X ", ["a", " ", "b "])
    task = board["tasks"][1]
    assert task == {**task, "status": "planned", "description": "Add X", "done": ["a", "b"]}
    with pytest.raises(ValueError, match="at least one --done"):
        kanban.plan(board, "T-1", "desc", [])
    assert "description" not in board["tasks"][0] and board["tasks"][0]["status"] == "backlog"
    path = tmp_path / "board.json"
    kanban.save(board, path)
    assert kanban.load(path)["tasks"][1]["done"] == ["a", "b"]


def test_load_rejects_bad_planning_fields(tmp_path):
    path = tmp_path / "board.json"
    board = _planned_board()
    board["tasks"][0]["done"] = "not a list"
    kanban.save(board, path)
    with pytest.raises(ValueError, match="done must be a list"):
        kanban.load(path)


def test_main_plan_and_refusal(monkeypatch, tmp_path, capsys):
    path = tmp_path / "board.json"
    kanban.save(_planned_board(), path)
    monkeypatch.setattr(kanban, "BOARD", path)
    monkeypatch.setattr(kanban, "PAGE", tmp_path / "kanban.md")
    assert kanban.main(["move", "T-1", "planned"]) == 1
    assert "needs a description" in capsys.readouterr().err
    assert kanban.load(path)["tasks"][0]["status"] == "backlog"
    assert kanban.main(["plan", "T-1", "--description", "Do <it>", "--done", "c1", "--done", "c2"]) == 0
    task = kanban.load(path)["tasks"][0]
    assert task["status"] == "planned" and task["done"] == ["c1", "c2"]
    assert "Do &lt;it&gt;" in (tmp_path / "kanban.md").read_text(encoding="utf-8")
    assert kanban.main(["plan", "T-2", "--description"]) == 1
    assert kanban.main(["plan", "T-2", "--bogus", "x"]) == 1
    assert kanban.main(["plan"]) == 1


def test_render_shows_planning_details_escaped_only_for_active_stages():
    board = _planned_board()
    board["tasks"][0].update(description="Fix <script>", done=["a & b"], status="planned")
    board["tasks"][1].update(description="hidden idea", done=["x"])  # still in backlog
    page = kanban.as_markdown(board)
    assert '<div class="kanban-col kanban-planned"><h3>Planned (1)</h3>' in page
    assert "Fix &lt;script&gt;" in page and "<li>a &amp; b</li>" in page and "<script>" not in page
    assert "hidden idea" not in page


def test_sync_body_carries_description_and_done_checklist():
    calls = []
    board = _planned_board()
    board["tasks"][0].update(description="Explain", done=["one", "two"], status="planned")
    board["tasks"][1].update(issue=4, status="done", description="D", done=["ok"])

    def fake_http(method, path, body):
        calls.append((method, path, body))
        return {"number": 9} if path.endswith("/issues") else {}

    kanban.sync(board, fake_http)
    created = next(b for m, p, b in calls if m == "POST" and p.endswith("/issues"))
    assert "Explain" in created["body"] and "- [ ] one\n- [ ] two" in created["body"]
    assert "kanban:planned" in created["labels"]
    updated = next(b for m, p, b in calls if m == "PATCH" and p.endswith("/issues/4"))
    assert "- [x] ok" in updated["body"]
    assert any(b and b.get("name") == "kanban:planned" for _, _, b in calls)


def test_main_prints_non_ascii_on_a_cp1252_console(monkeypatch, tmp_path):
    import io

    path = tmp_path / "board.json"
    board = _planned_board()
    board["tasks"][0]["title"] = "Clearance ≥ 0.5 m, Δ check — ok"
    kanban.save(board, path)
    monkeypatch.setattr(kanban, "BOARD", path)
    raw = io.BytesIO()
    console = io.TextIOWrapper(raw, encoding="cp1252", errors="strict")
    monkeypatch.setattr(kanban.sys, "stdout", console)
    monkeypatch.setattr(kanban.sys, "stderr", io.TextIOWrapper(io.BytesIO(), encoding="cp1252"))
    assert kanban.main([]) == 0
    console.flush()
    assert "Clearance ≥ 0.5 m, Δ check — ok" in raw.getvalue().decode("utf-8")
