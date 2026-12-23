"""Laptop health for the local dashboard: the latest CPU, memory and temperature from a monitor log.

A load monitor (outside the repository, e.g. a PowerShell script started for a development session) appends one CSV
row per sample: ``time,cpu,cpu_avg,ram,state`` and, when it reads a Core Temp log, ``temp,temp_avg`` (hottest
core, deg C) and ``cores_avg`` (each core's 2-minute average, ``;``-separated). ``HVGAME_HWMON_LOG`` names that file;
this module only reads it. The limits are the project's rule "healthy hardware before development": GREEN lets work
start (at most two agents, one Unity or browser run at a time), YELLOW starts nothing new, RED pauses agents after
their current step. Cores must never reach 95 deg C (user rule), so the temperature limits keep a margin below it.
"""

from __future__ import annotations

import csv
import os
import time
from pathlib import Path

LOG_ENV = "HVGAME_HWMON_LOG"
"""Environment variable with the path of the monitor's CSV log (set it in your shell, never in the repo)."""

LIMITS = {
    "green": "CPU (rolling average) below 80 % and RAM below 85 %: work may start (three agents below 50 % CPU, 70 % "
    "RAM and 75 \u00b0C; two below 65 % CPU and 75 % RAM; else one, and with RAM 80-85 % only light work, no browser "
    "tests or Unity builds)",
    "yellow": "CPU 80-90 % or RAM 85-90 %: start nothing new, let running steps finish",
    "temperature": "hottest core: YELLOW from 83 \u00b0C (2-minute average), RED from 88 \u00b0C average for more "
    "than a minute or 92 \u00b0C on any core at once, so cores stay below 95 \u00b0C; back 5 \u00b0C lower",
    "red": "CPU above 90 % or RAM above 90 % for more than 3 minutes, or CPU above 95 % / RAM above 93 % at once: "
    "pause agents after their current command; back to YELLOW below 85 % CPU and 85 % RAM, to GREEN below 75 % "
    "CPU and 80 % RAM",
}


HARD_TEMP_C = 92
"""Any core at or above this is RED at once: the user's rule is that cores never reach 95 deg C."""
STALE_SECONDS = 120
"""A log not written for this long means the monitor is not running."""
HISTORY = 40
"""How many recent samples the dashboard gets (for a small trend)."""


def classify(cpu_avg: float, ram: float) -> str:
    """The state for a rolling CPU average and the RAM use, both in percent."""
    if cpu_avg > 90 or ram > 90:
        return "RED"
    if cpu_avg >= 80 or ram >= 85:
        return "YELLOW"
    return "GREEN"


def _number(text: str | None) -> float | None:
    try:
        return float(text) if text not in (None, "") else None
    except ValueError:
        return None


def _state(row: dict, cpu_avg: float, ram: float) -> str:
    """The monitor's own state (it applies the tolerance band and the hysteresis), else ``classify``.

    Above the hard limits (CPU 95 %, RAM 93 %) the state is RED whatever the row says, so a log can never hide a
    hard overload.
    """
    logged = (row.get("state") or "").strip().upper()
    if cpu_avg > 95 or ram > 93:
        return "RED"
    return logged if logged in ("GREEN", "YELLOW", "RED") else classify(cpu_avg, ram)


def read_health(log: Path | None, now: float | None = None) -> dict:
    """The health summary for the dashboard from the monitor log ``log`` (``None`` or missing: not available).

    Returns ``available``, and when available ``latest`` (time, cpu, cpu_avg, ram, state), ``history`` (the last
    ``HISTORY`` samples), ``stale`` (no sample for ``STALE_SECONDS``) and ``limits``. The state is the monitor's
    own (with its tolerance band and hysteresis, see ``_state``); rows without one use ``classify``.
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
            sample = {
                "time": row.get("time", ""),
                "cpu": cpu,
                "cpu_avg": avg,
                "ram": ram,
                "state": _state(row, avg, ram),
            }
            temp, temp_avg = _number(row.get("temp")), _number(row.get("temp_avg"))
            if temp is not None:  # the hottest core in deg C, when the monitor reads Core Temp's log
                sample.update(temp=temp, temp_avg=temp_avg if temp_avg is not None else temp)
                cores = [_number(c) for c in (row.get("cores_avg") or "").split(";")]
                if cores and all(c is not None for c in cores):
                    sample["cores_avg"] = cores  # each core's 2-minute average, core 0 first
                if temp >= HARD_TEMP_C:  # never let a logged state hide a hard overheat
                    sample["state"] = "RED"
            rows.append(sample)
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
