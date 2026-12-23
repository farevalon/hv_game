// Live view of the dashboard: the board merged across local branches and worktrees (main.py serves it at
// /kanban/live.json, built by src/hv_game/kanban/live.py). Pure helpers, tested in tests/js/kanban.test.mjs.

/** Whether the page is served by the local server (the live board exists only there, not on GitHub Pages). */
export function isLocalHost(hostname) {
  return ["localhost", "127.0.0.1", "[::1]", "::1"].includes(hostname);
}

/** Tooltip of a task whose status comes from another branch or worktree. */
export function liveTooltip(task, titles = {}) {
  const live = task.live;
  const status = titles[task.status] ?? task.status;
  const where = live.kind === "worktree"
    ? `the worktree on ${live.source} (uncommitted changes included)`
    : `branch ${live.source} (committed)`;
  const base = live.base_status
    ? `this checkout's board still says "${titles[live.base_status] ?? live.base_status}"`
    : "this checkout's board does not have this task yet";
  return `"${status}" comes from ${where}; ${base}. It is not merged yet.`;
}

/** HTML of the "on <branch> · not merged" badge, or "" for a task shown with the local status. */
export function liveBadge(task, esc, titles = {}) {
  if (!task.live || !task.live.ahead) return "";
  return `<span class="live" title="${esc(liveTooltip(task, titles))}">on ${esc(task.live.source)} · not merged</span>`;
}

/** One line for the header: how many tasks are ahead of the local board and from how many places. */
export function liveSummary(board) {
  const live = board && board.live;
  if (!live) return "";
  const ahead = board.tasks.filter((t) => t.live && t.live.ahead);
  const places = new Set(ahead.map((t) => t.live.source)).size;
  const others = live.sources.length - 1;
  let text = ahead.length
    ? `live: ${ahead.length} task${ahead.length === 1 ? "" : "s"} not merged, from ${places} branch${places === 1 ? "" : "es"}`
    : "live: nothing ahead of this checkout";
  text += ` (${others} other board${others === 1 ? "" : "s"} read)`;
  if (live.warnings && live.warnings.length) text += ` · ${live.warnings.length} warning${live.warnings.length === 1 ? "" : "s"}`;
  return text;
}
