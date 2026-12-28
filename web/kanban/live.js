// Live view of the dashboard: the board merged across local branches and worktrees (main.py serves it at
// /kanban/live.json, built by src/hv_game/kanban/live.py). Pure helpers, tested in tests/js/kanban.test.mjs.

/** A source whose last commit is older than this many days gets a dimmed badge (probably a stale branch). */
export const STALE_DAYS = 2;
const DAY_MS = 24 * 60 * 60 * 1000;

/** Whether the page is served by the local server (the live board exists only there, not on GitHub Pages). */
export function isLocalHost(hostname) {
  return ["localhost", "127.0.0.1", "[::1]", "::1"].includes(hostname);
}

/** Whole days between the source's last commit and `now`, or null if the date is unknown. */
export function commitAgeDays(live, now = Date.now()) {
  const time = live && live.committed ? Date.parse(live.committed) : NaN;
  return Number.isNaN(time) ? null : Math.max(0, Math.floor((now - time) / DAY_MS));
}

/** Whether the source's last commit is older than STALE_DAYS. */
export function isStale(live, now = Date.now()) {
  const time = live && live.committed ? Date.parse(live.committed) : NaN;
  return !Number.isNaN(time) && now - time > STALE_DAYS * DAY_MS;
}

/** Tooltip of a task whose status comes from another branch or worktree. */
export function liveTooltip(task, titles = {}, now = Date.now()) {
  const live = task.live;
  const status = titles[task.status] ?? task.status;
  const where = live.kind === "worktree"
    ? `the worktree on ${live.source} (uncommitted changes included)`
    : `branch ${live.source} (committed)`;
  const base = live.base_status
    ? `this checkout's board still says "${titles[live.base_status] ?? live.base_status}"`
    : "this checkout's board does not have this task yet";
  let text = `"${status}" comes from ${where}; ${base}. It is not merged yet.`;
  const days = commitAgeDays(live, now);
  if (days !== null) {
    const age = days === 0 ? "today" : days === 1 ? "1 day ago" : `${days} days ago`;
    text += ` Last commit on ${live.source}: ${live.committed.slice(0, 10)} (${age})`;
    text += isStale(live, now) ? `, older than ${STALE_DAYS} days: possibly a stale branch.` : ".";
  }
  return text;
}

/** HTML of the "on <branch> · not merged" badge (class "stale" when old), or "" for a task shown with the local status. */
export function liveBadge(task, esc, titles = {}, now = Date.now()) {
  if (!task.live || !task.live.ahead) return "";
  const cls = isStale(task.live, now) ? "live stale" : "live";
  return `<span class="${cls}" title="${esc(liveTooltip(task, titles, now))}">on ${esc(task.live.source)} · not merged</span>`;
}

const plural = (n, word, many = `${word}s`) => `${n} ${n === 1 ? word : many}`;

/** One line for the header: how many tasks are ahead of the local board and from how many branches and worktrees. */
export function liveSummary(board) {
  const live = board && board.live;
  if (!live) return "";
  const ahead = board.tasks.filter((t) => t.live && t.live.ahead);
  const from = (kind) => new Set(ahead.filter((t) => t.live.kind === kind).map((t) => t.live.source)).size;
  const others = live.sources.length - 1;
  let text = ahead.length
    ? `live: ${plural(ahead.length, "task")} not merged, from ${plural(from("branch"), "branch", "branches")} and ${plural(from("worktree"), "worktree")}`
    : "live: nothing ahead of this checkout";
  text += ` (${plural(others, "other board")} read)`;
  if (live.warnings && live.warnings.length) text += ` · ${plural(live.warnings.length, "warning")}`;
  return text;
}

const HEALTH_SYMBOL = { GREEN: "✓", YELLOW: "⚠", RED: "⛔" };
const HEALTH_WORD = { GREEN: "healthy", YELLOW: "busy: start nothing new", RED: "overloaded: pause agents" };

/** The tooltip line of the ramp-up rule (PC monitor only): how long it is GREEN and if one more agent may start. */
function rampLine({ latest, green_seconds: green, ramp_seconds: ramp }) {
  if (!ramp || latest.state !== "GREEN") return [];
  return [green >= ramp
    ? `green for ${Math.floor(green / 60)} min: one more agent may start if the last one started at least ${ramp / 60} min ago`
    : `green for ${green} s: watch until ${ramp / 60} min before adding an agent`];
}

/**
 * The computer-health badge (`health.host`: "PC", else the laptop) from /kanban/health.json: `{cls, text, title}`. The state has a symbol and a word, not only
 * a colour. A stale log (monitor not running) or a missing one shows as "monitor off".
 */
export function healthBadge(health) {
  const host = (health && health.host) || "laptop";
  if (!health || !health.available) {
    return { cls: "off", text: `${host}: monitor off`, title: (health && health.reason) || "no health data" };
  }
  const { latest, limits = {} } = health;
  if (health.stale) {
    return { cls: "off", text: `${host}: monitor stopped (${Math.round(health.age_seconds / 60)} min ago)`, title: "Start the load monitor again" };
  }
  const state = latest.state;
  const cores = Array.isArray(latest.cores_avg) && latest.cores_avg.length
    ? ` (cores ${latest.cores_avg.map((c) => Math.round(c)).join("/")})` : "";
  const temp = latest.temp_avg != null ? ` · ${Math.round(latest.temp_avg)} °C${cores}` : "";
  const lost = latest.sensors_lost ? ` · ⚠ ${plural(latest.sensors_lost, "temperature sensor")} lost`
    : health.host && latest.temp_avg == null ? " · no temperature sensor" : "";
  const text = `${HEALTH_SYMBOL[state] ?? "?"} ${host} ${state} · CPU ${Math.round(latest.cpu_avg)} % · RAM ${Math.round(latest.ram)} %${temp}${lost}`;
  const title = [`${state}: ${HEALTH_WORD[state] ?? ""}`, ...rampLine(health), `sample ${latest.time}, CPU now ${Math.round(latest.cpu)} %`,
    ...Object.entries(limits).map(([k, v]) => `${k.toUpperCase()}: ${v}`)].join("\n");
  return { cls: state, text, title };
}
