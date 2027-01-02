"""The desktop workflow of version 4 (unity-desktop.yml, T-410): triggers, pins, secrets, artifacts, smoke test."""

import re
from pathlib import Path

import pytest
import yaml

from hv_game.cases.generator import select_run
from hv_game.cases.loader import POOL_PATH, load_pool

ROOT = Path(__file__).parents[1]
WORKFLOWS = ROOT / ".github" / "workflows"
TEXT = (WORKFLOWS / "unity-desktop.yml").read_text(encoding="utf-8")


def load(name: str) -> dict:
    data = yaml.safe_load((WORKFLOWS / name).read_text(encoding="utf-8"))
    data["on"] = data.pop(True, data.get("on"))  # YAML 1.1 reads the key `on` as True
    return data


@pytest.fixture(scope="module")
def flow() -> dict:
    return load("unity-desktop.yml")


@pytest.fixture(scope="module")
def steps(flow) -> list[dict]:
    assert set(flow["jobs"]) == {"unity-desktop", "unity-smoke-windows", "unity-window-linux", "unity-headset-pictures"}
    return flow["jobs"]["unity-desktop"]["steps"]


def index(steps, text):
    found = [i for i, step in enumerate(steps) if text in step.get("run", "") + step.get("name", "")]
    assert found, text
    return found[0]


def test_triggers_and_permissions(flow):
    assert set(flow["on"]) == {"push", "pull_request", "workflow_dispatch"}  # never pull_request_target
    assert flow["on"]["push"]["branches"] == ["main"]
    paths = flow["on"]["push"]["paths"]
    assert paths == flow["on"]["pull_request"]["paths"]
    for path in (
        "unity/**",
        "rules/**",
        "cases/**",
        "tests/parity/scene.json",
        "scripts/unity.py",
        ".github/workflows/unity-desktop.yml",
    ):
        assert path in paths
    webgl = load("unity.yml")["on"]
    assert all("tests/parity/scene.json" in webgl[event]["paths"] for event in ("push", "pull_request"))
    assert flow["permissions"] == {"contents": "read"}
    assert "head.repo.full_name == github.repository" in flow["jobs"]["unity-desktop"]["if"]


def test_pages_and_the_webgl_workflow_do_not_depend_on_it(flow):
    # Pages waits for the workflow named "Unity"; this one has another name and no WebGL build.
    assert flow["name"] == "Unity desktop"
    assert load("pages.yml")["on"]["workflow_run"]["workflows"] == ["Unity"]
    assert "unity-webgl" not in TEXT and "BuildScript.WebGL" not in TEXT


def test_pins_match_the_webgl_workflow_and_the_project(flow, steps):
    version = re.search(
        r"m_EditorVersion:\s*(\S+)", (ROOT / "unity/ProjectSettings/ProjectVersion.txt").read_text("utf-8")
    ).group(1)
    assert flow["env"]["UNITY_IMAGE"] == f"unityci/editor:ubuntu-{version}-windows-mono-4.0.0"
    webgl = {
        s["uses"].split("@")[0]: s["uses"] for s in load("unity.yml")["jobs"]["unity-build"]["steps"] if "uses" in s
    }
    for step in steps:
        if "uses" in step:
            assert step["uses"] == webgl[step["uses"].split("@")[0]]


def test_both_players_are_built_after_the_export(steps):
    export = index(steps, "hv-game export --unity")
    builds = [i for i, step in enumerate(steps) if "unity-builder" in step.get("uses", "")]
    assert all(i > export for i in builds)
    assert [(steps[i]["with"]["targetPlatform"], steps[i]["with"]["buildMethod"]) for i in builds] == [
        ("StandaloneLinux64", "HvGame.Editor.BuildScript.Linux"),
        ("StandaloneWindows64", "HvGame.Editor.BuildScript.Windows"),
    ]
    for i in builds:
        assert set(steps[i]["env"]) == {"UNITY_LICENSE", "UNITY_EMAIL", "UNITY_PASSWORD"}
        assert steps[i]["with"]["cliVersion"] == "v0.1.85"
        assert steps[i]["with"]["customImage"] == "${{ env.UNITY_IMAGE }}"


def test_artifacts_are_kept_seven_days_and_survive_a_failed_smoke_test(steps):
    uploads = {s["with"]["name"]: (i, s["with"]) for i, s in enumerate(steps) if "upload-artifact" in s.get("uses", "")}
    assert set(uploads) == {"unity-linux", "unity-windows"}
    smoke = index(steps, "scripts/unity.py smoke")
    for i, options in uploads.values():
        assert options["retention-days"] == 7 and options["if-no-files-found"] == "error"
        assert i < smoke
    pack = steps[index(steps, "tar -czf")]["run"]  # upload-artifact drops the execute permission
    assert "chmod +x unity/Builds/Linux/HvSafetyTrainer.x86_64" in pack
    assert uploads["unity-linux"][1]["path"] in pack
    windows = uploads["unity-windows"][1]["path"].split()
    assert windows[0] == "unity/Builds/Windows"
    for folder in ("*_BackUpThisFolder_*", "*_BurstDebugInformation_*"):  # Unity's debug data, not to be passed on
        assert f"--exclude='{folder}'" in pack
        assert f"!unity/Builds/Windows/{folder}/**" in windows


def test_the_linux_player_is_started_with_the_release_and_the_whole_pool(steps):
    runs = [step["run"] for step in steps if "scripts/unity.py smoke" in step.get("run", "")]
    assert len(runs) == 2
    assert all("unity/Builds/Linux/HvSafetyTrainer.x86_64" in run for run in runs)
    assert "--release" not in runs[0] and runs[1].endswith("--release=")


def test_the_linux_player_plays_every_case_to_its_report(steps):
    # T-419: seed 42 of the release, then seeds of the whole pool; together they show all 12 cases and 4 emergencies.
    at = index(steps, "scripts/unity.py playthrough")
    assert at > index(steps, "scripts/unity.py smoke")
    run = steps[at]["run"]
    assert "--shots" not in run  # no graphics card on the runner
    pool = load_pool(POOL_PATH)
    plays = re.findall(r"playthrough \S+ --seed (\d+)( --release=)?$", run, re.M)
    assert plays[0] == ("42", "") and len(plays) == 4 and all(whole for _, whole in plays[1:])
    drawn = [select_run(pool, int(seed), None if whole else "v2.0") for seed, whole in plays]
    assert {case.id for cases, _ in drawn for case in cases} == {case.id for case in pool.cases}
    assert {emergency.id for _, emergency in drawn} == {emergency.id for emergency in pool.emergencies}
    limit = int(re.search(r"^DEFAULT_PLAY_TIMEOUT_S = (\d+)", (ROOT / "scripts/unity.py").read_text("utf-8"), re.M)[1])
    assert len(plays) * limit < steps[at]["timeout-minutes"] * 60 <= 25 * 60  # a run that hangs is named, not cut off


def test_the_linux_player_is_played_in_a_window_at_full_hd(flow):
    # T-557, T-560: only a window lays the panels out at a fractional scale, where a panel can fail to come to rest.
    job = flow["jobs"]["unity-window-linux"]
    assert job["needs"] == "unity-desktop" and "secrets." not in str(job)
    run = next(step["run"] for step in job["steps"] if "scripts/unity.py playthrough" in step.get("run", ""))
    assert "-screen 0 1920x1080x24" in run and "--window 1920x1080" in run
    assert {play["weather"] for play in job["strategy"]["matrix"]["include"]} <= {
        w.id for w in load_pool(POOL_PATH).weather
    }
    limit = re.search(r"^DEFAULT_WINDOW_TIMEOUT_S = (\d+)", (ROOT / "scripts/unity.py").read_text("utf-8"), re.M)[1]
    assert int(limit) < job["timeout-minutes"] * 60  # a run that hangs is named, not cut off


def test_every_station_is_shown_as_in_the_headset(flow, steps):
    # T-550: played by the stand-in for the headset, without pictures on Linux and with them on Windows.
    assert "--headset --seed 42 --release=" in steps[index(steps, "in the headset")]["run"]
    job = flow["jobs"]["unity-headset-pictures"]
    assert job["runs-on"] == "windows-latest" and job["needs"] == "unity-desktop" and "secrets." not in str(job)
    assert any("--headset --shots" in step.get("run", "") for step in job["steps"])
    pool = load_pool(POOL_PATH)
    drawn = [select_run(pool, seed, None) for seed in (run["seed"] for run in job["strategy"]["matrix"]["include"])]
    assert {case.id for cases, _ in drawn for case in cases} == {case.id for case in pool.cases}
    assert {emergency.id for _, emergency in drawn} == {emergency.id for emergency in pool.emergencies}
    weather = {run["weather"] for run in job["strategy"]["matrix"]["include"]}
    assert (
        {"snow", "volcanic_ash"} <= weather <= {w.id for w in pool.weather}
    )  # a film on the equipment: most draw calls


def test_the_linux_player_plays_a_wet_day_in_free_choice(steps):
    # T-446: with a question of the weather on the way, and another weather on the guided route.
    step = next(s for s in steps if "--order free" in s.get("run", ""))
    plays = re.findall(r"^--seed (\d+)( --release=)? --weather (\w+) --order (\w+)$", step["run"], re.M)
    assert [(weather, order) for _, _, weather, order in plays] == [
        ("heavy_rain", "free"),
        ("snow", "guided"),
        ("thunderstorm", "guided"),  # T-450: the van, in both orders
        ("thunderstorm", "free"),
        ("volcanic_ash", "guided"),  # T-457
    ]
    pool = load_pool(POOL_PATH)
    for seed, whole, name, _ in (plays[0], plays[4]):
        weather = next(w for w in pool.weather if w.id == name)
        cases = {case.id for case in select_run(pool, int(seed), None if whole else "v2.0")[0]}
        assert any(cases & set(question.cases) for question in weather.questions)
    at_once = int(re.search(r"xargs -P (\d+)", step["run"])[1])
    limit = int(re.search(r"^DEFAULT_PLAY_TIMEOUT_S = (\d+)", (ROOT / "scripts/unity.py").read_text("utf-8"), re.M)[1])
    assert -(-len(plays) // at_once) * limit < step["timeout-minutes"] * 60 <= 15 * 60


def test_secrets_are_never_printed():
    for line in TEXT.splitlines():
        if re.search(r"\b(echo|printf|cat)\b", line):
            assert "UNITY_" not in line.replace("Unity secrets not set:$missing", ""), line
    assert "set -x" not in TEXT


def test_desktop_players_start_in_full_screen_at_the_screens_resolution():
    settings = (ROOT / "unity/ProjectSettings/ProjectSettings.asset").read_text("utf-8")
    for line in ("fullscreenMode: 1", "defaultIsNativeResolution: 1", "resizableWindow: 1", "runInBackground: 0"):
        assert re.search(rf"^  {line}$", settings, re.M), line
    keys = (ROOT / "unity/Assets/Input/HvGame.inputactions").read_text("utf-8")
    assert '"path": "<Keyboard>/f11"' in keys


def test_the_windows_player_is_started_and_played_on_windows(flow):
    # T-504: the frozen folder of version 4 holds the Windows game, so a machine must have started it.
    job = flow["jobs"]["unity-smoke-windows"]
    assert job["runs-on"] == "windows-latest" and job["needs"] == "unity-desktop"
    runs = [step.get("run", "") for step in job["steps"]]
    player = "unity-windows/HvSafetyTrainer.exe"
    for command in ("smoke", "playthrough", "shots"):
        assert any(run.startswith(f"uv run python scripts/unity.py {command} {player}") for run in runs), command
    assert any("playthrough" in run and "--shots" in run for run in runs)
    assert "secrets." not in str(job)  # no Unity licence is needed to play
