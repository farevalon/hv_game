"""Laptop health for the local dashboard: the latest CPU and memory load from a monitor log.

A load monitor (outside the repository, e.g. a PowerShell script started for a development session) appends one CSV
row per sample: ``time,cpu,cpu_avg,ram,state``. ``HVGAME_HWMON_LOG`` names that file; this module only reads it.
The limits are the project's rule "healthy hardware before development": GREEN lets work start (at most two
agents, one Unity or browser run at a time), YELLOW starts nothing new, RED pauses agents after their current step.
"""

from __future__ import annotations

import csv
import os
import time
from pathlib import Path

LOG_ENV = "HVGAME_HWMON_LOG"
"""Environment variable with the path of the monitor's CSV log (set it in your shell, never in the repo)."""

LIMITS = {
    "green": "CPU (rolling average) below 70 % and RAM below 80 %: work may start, at most two agents",
    "yellow": "CPU 70-85 % or RAM 80-88 %: start nothing new, let running steps finish",
    "red": "CPU above 85 % or RAM above 88 %: pause agents after their current command",
}
STALE_SECONDS = 120
"""A log not written for this long means the monitor is not running."""
HISTORY = 40
"""How many recent samples the dashboard gets (for a small trend)."""


def classify(cpu_avg: float, ram: float) -> str:
    """The state for a rolling CPU average and the RAM use, both in percent."""
    if cpu_avg > 85 or ram > 88:
        return "RED"
    if cpu_avg >= 70 or ram >= 80:
        return "YELLOW"
    return "GREEN"


def _number(text: str | None) -> float | None:
    try:
        return float(text) if text not in (None, "") else None
    except ValueError:
        return None


def read_health(log: Path | None, now: float | None = None) -> dict:
    """The health summary for the dashboard from the monitor log ``log`` (``None`` or missing: not available).

    Returns ``available``, and when available ``latest`` (time, cpu, cpu_avg, ram, state), ``history`` (the last
    ``HISTORY`` samples), ``stale`` (no sample for ``STALE_SECONDS``) and ``limits``. The state is recomputed from the
    numbers with ``classify`` so a log row can never claim a better state than its values.
    """
    summary: dict = {"available": False, "limits": LIMITS, "env": LOG_ENV}
    if log is None or not log.is_file():
        summary["reason"] = f"no monitor log: set {LOG_ENV} to the CSV the load monitor writes"
        return summary
    rows = []
    with log.open(newline="", encoding="ascii", errors="replace") as handle:
        for row in csv.DictReader(handle):
            cpu, avg, ram = _number(row.get("cpu")), _number(row.get("cpu_avg")), _number(row.get("ram"))
            if cpu is None or avg is None or ram is None:
                continue
            rows.append(
                {"time": row.get("time", ""), "cpu": cpu, "cpu_avg": avg, "ram": ram, "state": classify(avg, ram)}
            )
    if not rows:
        summary["reason"] = "the monitor log has no samples yet"
        return summary
    age = (time.time() if now is None else now) - log.stat().st_mtime
    summary.update(
        available=True,
        latest=rows[-1],
        history=rows[-HISTORY:],
        stale=age > STALE_SECONDS,
        age_seconds=round(max(age, 0)),
    )
    return summary


def health_from_env(now: float | None = None) -> dict:
    """``read_health`` for the log named by ``HVGAME_HWMON_LOG``."""
    path = os.environ.get(LOG_ENV)
    return read_health(Path(path) if path else None, now)
