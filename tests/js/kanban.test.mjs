// Node tests for the dashboard's live view helpers (web/kanban/live.js).
import { test } from "node:test";
import assert from "node:assert/strict";
import { isLocalHost, liveBadge, liveSummary, liveTooltip } from "../../web/kanban/live.js";

const esc = (s) => String(s).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
const TITLES = { in_progress: "In progress", review: "Review" };
const task = (live, status = "review") => ({ id: "T-1", title: "x", agent: "executor", status, live });

test("the live view exists only on the local server", () => {
  for (const host of ["localhost", "127.0.0.1", "[::1]"]) assert.ok(isLocalHost(host), host);
  assert.ok(!isLocalHost("farevalon.github.io"));
});

test("badge only for tasks ahead of the local board, escaped", () => {
  assert.equal(liveBadge(task({ source: "local", kind: "local", ahead: false, base_status: "review" }), esc), "");
  assert.equal(liveBadge(task(undefined), esc), "");  // the committed board (toggle off, or GitHub Pages)
  const html = liveBadge(task({ source: "feature/<b>", kind: "branch", ahead: true, base_status: "in_progress" }), esc, TITLES);
  assert.match(html, /^<span class="live" title="[^"]*">on feature\/&lt;b&gt; · not merged<\/span>$/);
  assert.match(html, /&quot;Review&quot; comes from branch feature\/&lt;b&gt; \(committed\)/);
});

test("tooltip names the worktree and the local status", () => {
  const worktree = liveTooltip(task({ source: "feature/a", kind: "worktree", ahead: true, base_status: "in_progress" }), TITLES);
  assert.match(worktree, /worktree on feature\/a \(uncommitted changes included\)/);
  assert.match(worktree, /still says "In progress"/);
  const fresh = liveTooltip(task({ source: "feature/a", kind: "branch", ahead: true, base_status: null }), TITLES);
  assert.match(fresh, /does not have this task yet/);
});

test("summary counts tasks ahead, places and warnings", () => {
  assert.equal(liveSummary({ tasks: [] }), "");
  const board = {
    tasks: [
      task({ source: "a", kind: "branch", ahead: true }),
      task({ source: "a", kind: "branch", ahead: true }),
      task({ source: "b", kind: "worktree", ahead: true }),
      task({ source: "local", kind: "local", ahead: false }),
    ],
    live: { sources: [{ name: "local" }, { name: "a" }, { name: "b" }], warnings: ["branch c: invalid"] },
  };
  assert.equal(liveSummary(board), "live: 3 tasks not merged, from 2 branches (2 other boards read) · 1 warning");
  board.tasks = [board.tasks[3]];
  board.live.warnings = [];
  assert.equal(liveSummary(board), "live: nothing ahead of this checkout (2 other boards read)");
});
