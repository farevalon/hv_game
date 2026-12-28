"""Built-in load monitor for a Linux PC: CPU, memory and core temperatures for the dashboard's health badge.

The local server (``main.py``) samples ``/proc`` and ``/sys/class/hwmon`` every ``SAMPLE_SECONDS`` in a background
thread and keeps the samples in memory, so no external monitor or log file is needed. A log named by
``HVGAME_HWMON_LOG`` (the Windows laptop's monitor) takes precedence, see ``hv_game.kanban.health``. The PC has
twice the laptop's cores and RAM, so ``PC_LIMITS`` allows more load and agents; the temperature limits are the same.
"""

from __future__ import annotations

import threading
import time
from collections import deque
from pathlib import Path

from hv_game.kanban.health import HARD_TEMP_C, HISTORY, LIMITS, STALE_SECONDS

SAMPLE_SECONDS = 5.0
AVERAGE_SAMPLES = 24
"""Samples in the rolling averages: 2 minutes."""
LOAD_RED_SECONDS = 180
"""CPU above 97 % or RAM above 93 % must last longer than this to be RED."""
TEMP_RED_SECONDS = 60
"""The average temperature must stay at 88 deg C or more for longer than this to be RED."""
RECOVERY_C = 5
"""Every temperature limit is left only this many deg C lower."""
SETTLED_SAMPLES = 6
"""Before this many samples (30 s) a short burst must not count as a 2-minute CPU average above the hard limit."""
RAMP_SECONDS = 180
"""Watch a GREEN computer this long after adding an agent before adding the next one (user rule)."""

PC_LIMITS = LIMITS | {
    "green": "CPU (rolling average) below 90 % and RAM below 90 %: work may start (eight agents below 65 % CPU, 75 % "
    "RAM and 75 \u00b0C; six below 80 % CPU and 80 % RAM; else three, and with RAM 85-90 % only light work, "
    "no browser tests or Unity builds)",
    "more agents": "these numbers are the start: while GREEN, add one agent, watch for 3 minutes, and add the next one "
    "only if it stayed GREEN; a finished agent may be replaced at once; YELLOW adds none, RED pauses agents",
    "yellow": "CPU 90-97 % or RAM 90-93 %: start nothing new, let running steps finish",
    "red": "CPU above 97 % or RAM above 93 % for more than 3 minutes, or CPU above 99 % / RAM above 95 % at once: "
    "pause agents after their current command; back to YELLOW below 90 % CPU and 90 % RAM, to GREEN below 85 % "
    "CPU and 85 % RAM",
}


def cpu_times(stat: str) -> tuple[int, int]:
    """(busy, total) jiffies of all CPUs from the text of ``/proc/stat``; waiting for the disk counts as idle."""
    fields = [int(value) for value in stat.splitlines()[0].split()[1:9]]  # guest time is already part of user
    total = sum(fields)
    return total - fields[3] - fields[4], total


def ram_percent(meminfo: str) -> float:
    """Memory in use in percent from the text of ``/proc/meminfo``; reclaimable cache counts as free."""
    values = {key: int(rest.split()[0]) for key, _, rest in (line.partition(":") for line in meminfo.splitlines())}
    return 100 * (1 - values["MemAvailable"] / values["MemTotal"])


def core_temperatures(hwmon: Path) -> dict[tuple[str, int, str], float]:
    """Each core's temperature in deg C by (chip, core number, label): Intel ``coretemp``, else AMD ``k10temp``.

    A sensor that cannot be read is left out; the others still count. Empty without a known chip.
    """
    for driver, prefix in (("coretemp", "Core "), ("k10temp", "T")):
        found = {}
        for chip in hwmon.glob("hwmon*"):
            try:
                if (chip / "name").read_text().strip() != driver:
                    continue
            except OSError:
                continue
            for label in chip.glob("temp*_label"):
                try:
                    name = label.read_text().strip()
                    if not name.startswith(prefix):
                        continue
                    value = int(label.with_name(label.name.replace("_label", "_input")).read_text()) / 1000
                except (OSError, ValueError):
                    continue
                number = name.removeprefix("Core ")
                found[chip.name, int(number) if number.isdigit() else 0, name] = value
        if found:
            return dict(sorted(found.items()))
    return {}


def boot_clock() -> float:
    """Seconds since the start of the computer, sleep included: setting the wall clock never changes durations."""
    return time.clock_gettime(getattr(time, "CLOCK_BOOTTIME", time.CLOCK_MONOTONIC))


class StateMachine:
    """GREEN, YELLOW or RED with the tolerance times and the recovery margins described in ``PC_LIMITS``."""

    def __init__(self) -> None:
        self.state = "GREEN"
        self.forget_times()

    def forget_times(self) -> None:
        """Restart the tolerance times (after a gap in the samples); the state stays."""
        self._load_since: float | None = None
        self._temp_since: float | None = None
        self._blind_since: float | None = None

    def update(
        self, now: float, cpu: float, ram: float, temp: float | None, temp_avg: float | None, blind: bool = False
    ) -> str:
        """The state for the averages ``cpu`` and ``temp_avg``, the RAM use and the hottest core at ``now`` (s).

        ``blind``: a temperature sensor that worked before gives no value. An unknown temperature is not a low one, so
        the state never improves then, and is at least YELLOW after ``TEMP_RED_SECONDS``.
        """
        hottest, heat = temp or 0.0, temp_avg or 0.0
        overloaded = cpu > 97 or ram > 93
        self._load_since = (self._load_since if self._load_since is not None else now) if overloaded else None
        if heat >= 88:
            self._temp_since = self._temp_since if self._temp_since is not None else now
        elif not blind:
            self._temp_since = None
        self._blind_since = (self._blind_since if self._blind_since is not None else now) if blind else None
        load_red = self._load_since is not None and now - self._load_since > LOAD_RED_SECONDS
        temp_red = self._temp_since is not None and now - self._temp_since > TEMP_RED_SECONDS
        long_blind = self._blind_since is not None and now - self._blind_since > TEMP_RED_SECONDS
        too_hot_to_recover = hottest >= HARD_TEMP_C - RECOVERY_C or heat >= 88 - RECOVERY_C
        if cpu > 99 or ram > 95 or hottest >= HARD_TEMP_C or load_red or temp_red:
            self.state = "RED"
        elif self.state == "RED" and (blind or cpu >= 90 or ram >= 90 or too_hot_to_recover):
            pass  # not recovered yet
        elif cpu >= 90 or ram >= 90 or heat >= 83 or long_blind:
            self.state = "YELLOW"
        elif self.state != "GREEN" and (blind or cpu >= 85 or ram >= 85 or heat >= 83 - RECOVERY_C):
            self.state = "YELLOW"
        else:
            self.state = "GREEN"
        return self.state


class Monitor:
    """Samples this computer in a daemon thread; ``summary`` has the same shape as ``health.read_health``."""

    def __init__(self, proc: Path = Path("/proc"), hwmon: Path = Path("/sys/class/hwmon")) -> None:
        self._proc, self._hwmon = proc, hwmon
        self._machine = StateMachine()
        self._recent: deque[tuple[float, dict[tuple[str, int, str], float]]] = deque(maxlen=AVERAGE_SAMPLES)
        self._history: deque[dict] = deque(maxlen=HISTORY)
        self._sensors: set[tuple[str, int, str]] = set()
        self._last: float | None = None
        self._green_since: float | None = None
        self._error = ""
        self._lock = threading.Lock()
        self._stop = threading.Event()
        self._times = cpu_times((proc / "stat").read_text())

    @classmethod
    def start(cls) -> Monitor | None:
        """Start sampling, or return None where ``/proc`` does not exist (Windows, macOS)."""
        try:
            monitor = cls()
        except (OSError, ValueError, IndexError):
            return None
        threading.Thread(target=monitor._run, name="health-monitor", daemon=True).start()
        return monitor

    def stop(self) -> None:
        self._stop.set()

    def _run(self) -> None:
        delay = 1.0  # the first sample soon, so the badge does not start empty
        while not self._stop.wait(delay):
            delay = SAMPLE_SECONDS
            try:
                self.sample(boot_clock())
            except (OSError, ValueError, KeyError, IndexError) as error:
                self._error = str(error)  # shown until a sample works; old samples go stale

    def sample(self, now: float) -> None:
        """Take one sample at ``now`` (seconds of ``boot_clock``)."""
        if self._last is not None and now - self._last > STALE_SECONDS:  # e.g. sleep: old samples say nothing now
            self._recent.clear()
            self._machine.forget_times()
        busy, total = cpu_times((self._proc / "stat").read_text())
        ram = ram_percent((self._proc / "meminfo").read_text())
        cores = core_temperatures(self._hwmon)
        elapsed = total - self._times[1]
        cpu = min(max(100 * (busy - self._times[0]) / elapsed, 0.0), 100.0) if elapsed > 0 else 0.0
        self._times = busy, total
        self._recent.append((cpu, cores))
        cpu_avg = sum(value for value, _ in self._recent) / len(self._recent)
        row: dict = {"time": time.strftime("%H:%M:%S"), "cpu": cpu, "cpu_avg": cpu_avg, "ram": ram}
        self._sensors |= cores.keys()
        lost = len(self._sensors - cores.keys())
        if cores:
            averages = []
            for core in cores:
                values = [sample[core] for _, sample in self._recent if core in sample]
                averages.append(sum(values) / len(values))
            row.update(temp=max(cores.values()), temp_avg=max(averages), cores_avg=averages)
        if lost:
            row["sensors_lost"] = lost
        row = {k: [round(c, 1) for c in v] if isinstance(v, list) else v for k, v in row.items()}
        row = {k: round(v, 1) if isinstance(v, float) else v for k, v in row.items()}
        cpu_load = cpu_avg if len(self._recent) >= SETTLED_SAMPLES else min(cpu_avg, 97)
        row["state"] = self._machine.update(now, cpu_load, ram, row.get("temp"), row.get("temp_avg"), lost > 0)
        with self._lock:
            if row["state"] != "GREEN":
                self._green_since = None
            elif (
                self._green_since is None or self._last is None or now - self._last > STALE_SECONDS
            ):  # a gap (sleep) was not watched
                self._green_since = now
            self._history.append(row)
            self._last = now

    def summary(self, now: float | None = None) -> dict:
        """The health summary for ``/kanban/health.json``."""
        with self._lock:
            history, last, green_since = list(self._history), self._last, self._green_since
        base = {"available": bool(history), "host": "PC", "limits": PC_LIMITS}
        if not history or last is None:
            return base | {"reason": self._error or "the built-in monitor is taking its first sample"}
        age = max((boot_clock() if now is None else now) - last, 0)
        stale = age > STALE_SECONDS
        return base | {
            "latest": history[-1] | {"state": "UNKNOWN"} if stale else history[-1],
            "history": history,
            "stale": stale,
            "age_seconds": round(age),
            "green_seconds": 0 if green_since is None else round(last - green_since),
            "ramp_seconds": RAMP_SECONDS,
        }
