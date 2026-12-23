"""Laptop health for the local dashboard: the monitor log reader and the /kanban/health.json route."""

from __future__ import annotations

import os

import pytest

from hv_game.kanban.health import LOG_ENV, STALE_SECONDS, classify, health_from_env, read_health


@pytest.mark.parametrize(
    ("cpu", "ram", "state"),
    [
        (10, 50, "GREEN"),
        (79.9, 84.9, "GREEN"),
        (80, 10, "YELLOW"),
        (10, 85, "YELLOW"),
        (90, 90, "YELLOW"),
        (90.1, 10, "RED"),
        (10, 90.1, "RED"),
        (100, 91, "RED"),
    ],
)
def test_classify_limits(cpu, ram, state):
    assert classify(cpu, ram) == state


def test_missing_log_is_not_available(tmp_path):
    assert read_health(None)["available"] is False
    missing = read_health(tmp_path / "none.csv")
    assert missing["available"] is False and LOG_ENV in missing["reason"]


def test_reads_latest_and_recomputes_state(tmp_path):
    log = tmp_path / "load.csv"
    log.write_text("time,cpu,cpu_avg,ram,state\n12:00:00,20,30,50,GREEN\nbad,row\n12:00:15,99,93,70,YELLOW\n")
    now = log.stat().st_mtime + 5
    health = read_health(log, now)
    assert health["available"] and not health["stale"]
    assert health["latest"] == {"time": "12:00:15", "cpu": 99.0, "cpu_avg": 93.0, "ram": 70.0, "state": "YELLOW"}
    assert len(health["history"]) == 2


def test_stale_log(tmp_path):
    log = tmp_path / "load.csv"
    log.write_text("time,cpu,cpu_avg,ram,state\n12:00:00,20,30,50,GREEN\n")
    assert read_health(log, log.stat().st_mtime + STALE_SECONDS + 1)["stale"] is True


def test_header_only_log(tmp_path):
    log = tmp_path / "load.csv"
    log.write_text("time,cpu,cpu_avg,ram,state\n")
    assert read_health(log)["available"] is False


def test_env_names_the_log(tmp_path, monkeypatch):
    log = tmp_path / "load.csv"
    log.write_text("time,cpu,cpu_avg,ram,state\n12:00:00,20,30,50,GREEN\n")
    monkeypatch.setenv(LOG_ENV, os.fspath(log))
    assert health_from_env()["latest"]["state"] == "GREEN"
    monkeypatch.delenv(LOG_ENV)
    assert health_from_env()["available"] is False


@pytest.mark.parametrize(
    ("row", "state"),
    [
        ("12:00:00,95,93,70,YELLOW", "YELLOW"),  # inside the 90-95 % CPU tolerance: the monitor's state counts
        ("12:00:00,99,96,70,GREEN", "RED"),  # above 95 % CPU is RED whatever the row says
        ("12:00:00,50,60,94,GREEN", "RED"),
        ("12:00:00,50,88,70,RED", "RED"),  # hysteresis: still RED until below 85 %
        ("12:00:00,50,60,70,", "GREEN"),  # no state in the row: classify
        ("12:00:00,50,60,70,BOGUS", "GREEN"),
    ],
)
def test_monitor_state_with_tolerance(tmp_path, row, state):
    log = tmp_path / "load.csv"
    log.write_text("time,cpu,cpu_avg,ram,state\n" + row + "\n")
    assert read_health(log, log.stat().st_mtime)["latest"]["state"] == state


def test_temperature_columns(tmp_path):
    log = tmp_path / "load.csv"
    log.write_text(
        "time,cpu,cpu_avg,ram,state,temp,temp_avg\n12:00:00,20,30,50,YELLOW,86,85\n12:00:15,20,30,50,GREEN,92,88\n"
    )
    health = read_health(log, log.stat().st_mtime)
    assert health["history"][0]["temp_avg"] == 85.0 and health["history"][0]["state"] == "YELLOW"
    assert health["latest"]["state"] == "RED"  # 92 deg C or more is RED whatever the row says
    assert "temperature" in health["limits"]


def test_rows_without_temperature_have_none(tmp_path):
    log = tmp_path / "load.csv"
    log.write_text("time,cpu,cpu_avg,ram,state,temp,temp_avg\n12:00:00,20,30,50,GREEN,,\n")
    assert "temp" not in read_health(log, log.stat().st_mtime)["latest"]


def test_per_core_averages(tmp_path):
    log = tmp_path / "load.csv"
    log.write_text("time,cpu,cpu_avg,ram,state,temp,temp_avg,cores_avg\n12:00:00,20,30,50,GREEN,80,78,76;77;75;78\n")
    assert read_health(log, log.stat().st_mtime)["latest"]["cores_avg"] == [76.0, 77.0, 75.0, 78.0]
