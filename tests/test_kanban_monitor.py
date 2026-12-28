"""The built-in Linux load monitor behind the dashboard's health badge."""

from __future__ import annotations

import pytest

from hv_game.kanban.health import LIMITS, STALE_SECONDS
from hv_game.kanban.monitor import PC_LIMITS, Monitor, StateMachine, core_temperatures, cpu_times, ram_percent


def _write(root, busy, idle, available=75, temps=(50, 60)):
    (root / "stat").write_text(f"cpu  {busy} 0 0 {idle} 0 0 0 0 0 0\ncpu0 1 2 3 4\n")
    (root / "meminfo").write_text(f"MemTotal: 100 kB\nMemAvailable: {available} kB\nHugePages_Total: 0\n")
    chip = root / "hwmon" / "hwmon2"
    chip.mkdir(parents=True, exist_ok=True)
    (chip / "name").write_text("coretemp\n")
    (chip / "temp1_label").write_text("Package id 0\n")
    (chip / "temp1_input").write_text("99000\n")
    for core, temp in enumerate(temps):
        (chip / f"temp{core + 2}_label").write_text(f"Core {core}\n")
        (chip / f"temp{core + 2}_input").write_text(f"{temp * 1000}\n")


def test_parsers(tmp_path):
    _write(tmp_path, 10, 90)
    assert cpu_times("cpu  10 0 5 80 5 0 0 0 7 0\n") == (15, 100)  # iowait is idle, guest not counted twice
    assert ram_percent((tmp_path / "meminfo").read_text()) == pytest.approx(25)
    assert list(core_temperatures(tmp_path / "hwmon").values()) == [50, 60]  # the package sensor is not a core
    assert core_temperatures(tmp_path / "none") == {}


def test_monitor_samples_and_averages(tmp_path):
    _write(tmp_path, 0, 0)
    monitor = Monitor(tmp_path, tmp_path / "hwmon")
    assert monitor.summary()["available"] is False
    _write(tmp_path, 20, 80, temps=(50, 60))
    monitor.sample(1000)
    _write(tmp_path, 60, 140, temps=(60, 64))
    monitor.sample(1005)
    health = monitor.summary(1006)
    latest = health["latest"]
    assert (latest["cpu"], latest["cpu_avg"], latest["ram"]) == (40, 30, 25)
    assert (latest["temp"], latest["temp_avg"], latest["cores_avg"]) == (64, 62, [55, 62])
    assert latest["state"] == "GREEN" and len(health["history"]) == 2
    assert health["host"] == "PC" and not health["stale"]
    stale = monitor.summary(1006 + STALE_SECONDS)
    assert stale["stale"] is True and stale["latest"]["state"] == "UNKNOWN"  # an old GREEN allows nothing


def test_green_time_restarts_after_yellow_and_after_a_gap(tmp_path):
    _write(tmp_path, 0, 0)
    monitor = Monitor(tmp_path, tmp_path / "hwmon")

    def green_seconds(now, available):
        _write(tmp_path, 0, now, available=available)
        monitor.sample(now)
        return monitor.summary(now)["green_seconds"]

    samples = [(1000, 75), (1100, 75), (1180, 75), (1185, 8), (1190, 75), (1200, 75), (2000, 75)]
    assert [green_seconds(*sample) for sample in samples] == [0, 100, 180, 0, 0, 10, 0]
    assert monitor.summary(2000)["ramp_seconds"] == 180


def test_the_temperature_limit_is_the_laptops():
    assert PC_LIMITS["temperature"] == LIMITS["temperature"]
    assert set(PC_LIMITS) - set(LIMITS) == {"more agents"}


@pytest.mark.parametrize(
    ("load", "state"),
    [
        ((89, 89, 82, 82), "GREEN"),
        ((90, 10, 50, 50), "YELLOW"),
        ((10, 90, 50, 50), "YELLOW"),
        ((10, 10, 84, 83), "YELLOW"),
        ((99.5, 10, 50, 50), "RED"),
        ((10, 95.5, 50, 50), "RED"),
        ((10, 10, 92, 60), "RED"),
        ((10, 10, None, None), "GREEN"),
    ],
)
def test_state_at_once(load, state):
    assert StateMachine().update(0, *load) == state


def test_tolerance_times():
    load, heat = StateMachine(), StateMachine()
    assert [load.update(t, 98, 50, 50, 50) for t in (0, 180, 181)] == ["YELLOW", "YELLOW", "RED"]
    assert [heat.update(t, 50, 50, 89, 88) for t in (0, 60, 61)] == ["YELLOW", "YELLOW", "RED"]


def test_recovery_needs_a_margin():
    machine = StateMachine()
    states = [machine.update(t, cpu, 50, 50, 50) for t, cpu in enumerate((99.5, 91, 89, 86, 84, 89))]
    assert states == ["RED", "RED", "YELLOW", "YELLOW", "GREEN", "GREEN"]


def test_a_hot_core_keeps_red_until_five_degrees_lower():
    machine = StateMachine()
    states = [machine.update(t, 10, 10, hottest, 60) for t, hottest in enumerate((92, 91, 87, 86.9))]
    assert states == ["RED", "RED", "RED", "GREEN"]


def test_a_lost_sensor_never_improves_the_state():
    red, green = StateMachine(), StateMachine()
    assert red.update(0, 10, 10, 93, 90) == "RED"
    assert [red.update(t, 10, 10, None, None, blind=True) for t in (5, 500)] == ["RED", "RED"]
    assert red.update(505, 10, 10, 50, 50) == "GREEN"
    states = [green.update(t, 10, 10, None, None, blind=True) for t in (0, 60, 61)]
    assert states == ["GREEN", "GREEN", "YELLOW"]  # a glitch is tolerated, a lasting loss is not


@pytest.mark.parametrize("broken", [0, 1, 2, 3])
def test_one_unreadable_core_does_not_hide_the_others(tmp_path, broken):
    temps = [50, 60, 70, 93]
    _write(tmp_path, 0, 0, temps=temps)
    monitor = Monitor(tmp_path, tmp_path / "hwmon")
    monitor.sample(1000)
    (tmp_path / "hwmon" / "hwmon2" / f"temp{broken + 2}_input").write_text("")
    readings = list(core_temperatures(tmp_path / "hwmon").values())
    assert readings == [temp for core, temp in enumerate(temps) if core != broken]
    monitor.sample(1005)
    latest = monitor.summary(1005)["latest"]
    assert latest["state"] == "RED" and latest["sensors_lost"] == 1


def test_a_gap_forgets_old_samples_and_a_start_burst_is_not_red(tmp_path):
    _write(tmp_path, 0, 0)
    monitor = Monitor(tmp_path, tmp_path / "hwmon")
    _write(tmp_path, 100, 0)
    monitor.sample(1000)
    assert monitor.summary(1000)["latest"]["state"] == "YELLOW"  # one busy second is not a 2-minute average
    _write(tmp_path, 101, 99)
    monitor.sample(9000)
    latest = monitor.summary(9000)["latest"]
    assert (latest["cpu_avg"], latest["state"]) == (1, "GREEN")


def test_the_thread_samples_with_the_boot_clock(tmp_path, monkeypatch):
    _write(tmp_path, 0, 0)
    monitor = Monitor(tmp_path, tmp_path / "hwmon")
    monkeypatch.setattr("hv_game.kanban.monitor.boot_clock", lambda: 5000.0)
    waits = iter([False, True])
    monkeypatch.setattr(monitor._stop, "wait", lambda delay: next(waits))
    monitor._run()
    assert monitor.summary(5010)["age_seconds"] == 10


def test_a_lost_sensor_keeps_the_heat_timer_and_yellow():
    hot, warm = StateMachine(), StateMachine()
    hot.update(0, 10, 10, 89, 88)
    hot.update(30, 10, 10, None, None, blind=True)
    assert hot.update(61, 10, 10, 89, 88) == "RED"
    assert warm.update(0, 10, 10, 84, 83) == "YELLOW"
    assert warm.update(5, 10, 10, None, None, blind=True) == "YELLOW"


def test_a_gap_restarts_the_tolerance_times(tmp_path):
    _write(tmp_path, 0, 0, available=6)
    monitor = Monitor(tmp_path, tmp_path / "hwmon")
    monitor.sample(1000)
    monitor.sample(9000)  # 94 % RAM twice, but nobody watched the hours between
    assert monitor.summary(9000)["latest"]["state"] == "YELLOW"
