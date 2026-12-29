"""The Godot workflow (godot.yml, version 3): triggers, path filters, pins, the export, size check and artifact."""

import json
import re
from pathlib import Path

import pytest
import yaml

from hv_game.cases.generator import select_run
from hv_game.cases.loader import POOL_PATH, load_pool

ROOT = Path(__file__).parents[1]
WORKFLOW = ROOT / ".github" / "workflows" / "godot.yml"


@pytest.fixture(scope="module")
def flow() -> dict:
    data = yaml.safe_load(WORKFLOW.read_text(encoding="utf-8"))
    data["on"] = data.pop(True, data.get("on"))  # YAML 1.1 reads the key `on` as True
    return data


def steps(flow, job):
    return flow["jobs"][job]["steps"]


def uses(flow, job):
    return [step["uses"] for step in steps(flow, job) if "uses" in step]


def runs(flow, job):
    return [step.get("run", "") for step in steps(flow, job)]


def pictures(flow) -> dict[str, tuple[str, str, set[str]]]:
    """Every run of godot-pictures: name -> (screen, user arguments, all views its part checks)."""
    found = {}
    for part in flow["jobs"]["godot-pictures"]["strategy"]["matrix"]["include"]:
        assert set(part) == {"part", "runs", "files"}
        names = []
        for line in part["runs"].splitlines():
            name, screen, args = line.split(maxsplit=2)
            assert name not in found, name
            names.append(name)
            found[name] = (screen, args + " ", {f for f in part["files"].split() if f.startswith(f"{name}-")})
        # Each file belongs to a run of the same part.
        assert all(any(f.startswith(f"{name}-") for name in names) for f in part["files"].split()), part["part"]
    return found


def cases_of(args: str) -> list[str]:
    seed = int(re.search(r"--seed=(\d+) ", args).group(1))
    return [case.id for case in select_run(load_pool(POOL_PATH), seed, None if "--release= " in args else "v2.0")[0]]


def test_triggers_and_path_filters(flow):
    on = flow["on"]
    assert set(on) == {"push", "pull_request", "workflow_dispatch"}  # never pull_request_target
    assert on["push"]["branches"] == ["main"]
    assert on["push"]["paths"] == on["pull_request"]["paths"]
    for path in (
        "godot/**",
        "rules/**",
        "cases/**",
        "tests/parity/**",
        "src/hv_game/**",  # hv-game export --godot
        "web/assets/**",  # scripts/godot_assets.py
        "scripts/godot.py",
        "scripts/godot_assets.py",
        ".github/workflows/godot.yml",
    ):
        assert path in on["push"]["paths"], path


def test_job_names_are_fixed(flow):
    # The names go into the branch ruleset later; renaming a required job blocks merging.
    assert {job: spec["name"] for job, spec in flow["jobs"].items()} == {
        "godot-test": "godot-test",
        "godot-pictures": "godot-pictures (${{ matrix.part }})",
        "godot-export": "godot-export",
        "godot-smoke-windows": "godot-smoke-windows",
    }
    assert flow["permissions"] == {"contents": "read"}


def test_actions_have_version_tags_and_the_godot_setup_an_exact_version(flow):
    # Major tags (actions/*, astral-sh/setup-uv@v5) follow the repo's other workflows; the Godot installer, which
    # decides the editor and templates, is pinned to an exact version.
    for job in flow["jobs"]:
        for ref in uses(flow, job):
            assert re.search(r"@v\d+(\.\d+)*$", ref), ref
            if ref.startswith("chickensoft-games/"):
                assert re.search(r"@v\d+\.\d+\.\d+$", ref), f"Godot setup without an exact version: {ref}"
    assert "chickensoft-games/setup-godot@v2.5.0" in uses(flow, "godot-test")
    assert "chickensoft-games/setup-godot@v2.5.0" in uses(flow, "godot-export")


def test_godot_version_matches_the_project(flow):
    sdk = json.loads((ROOT / "godot" / "global.json").read_text(encoding="utf-8"))["msbuild-sdks"]["Godot.NET.Sdk"]
    assert flow["env"]["GODOT_VERSION"] == sdk
    for job in ("godot-test", "godot-pictures", "godot-export"):
        setup = next(step for step in steps(flow, job) if "setup-godot" in step.get("uses", ""))
        assert setup["with"]["version"] == "${{ env.GODOT_VERSION }}"
        assert setup["with"]["use-dotnet"] is True
        assert setup["with"]["cache"] is True
        assert not setup["with"]["path"].startswith("godot")  # the action's default ./godot is the project
        dotnet = next(step for step in steps(flow, job) if "setup-dotnet" in step.get("uses", ""))
        assert dotnet["with"]["global-json-file"] == "godot/global.json"


def test_templates_only_where_the_build_is_exported(flow):
    def templates(job):
        return next(s for s in steps(flow, job) if "setup-godot" in s.get("uses", ""))["with"]["include-templates"]

    assert templates("godot-export") is True
    assert templates("godot-test") is False
    assert templates("godot-pictures") is False


def test_data_and_assets_come_first(flow):
    for job in ("godot-test", "godot-pictures", "godot-export"):
        commands = runs(flow, job)
        export = commands.index("uv run hv-game export --godot")
        assets = commands.index("uv run python scripts/godot_assets.py")
        godot = next(i for i, step in enumerate(steps(flow, job)) if "setup-godot" in step.get("uses", ""))
        assert export < godot and assets < godot


def test_tests_and_smoke(flow):
    test = steps(flow, "godot-test")
    pure = next(step for step in test if step.get("run") == "dotnet test tests")
    assert pure["working-directory"] == "godot"
    assert "uv run python scripts/godot.py smoke -- godot --headless --path godot -- --smoke" in runs(
        flow, "godot-test"
    )
    runtime = next(step for step in test if "runtime_tests/ci.runsettings" in step.get("run", ""))
    assert runtime["working-directory"] == "godot"
    assert not {"if", "continue-on-error"} & (
        set(runtime) | set(flow["jobs"]["godot-test"])
    )  # a failed test fails the job
    assert "GODOT_BIN=" in runtime["run"] and "dotnet test HvGame.csproj" in runtime["run"]
    smoke = flow["jobs"]["godot-smoke-windows"]
    assert smoke["needs"] == "godot-export" and smoke["runs-on"] == "windows-latest"
    assert any("HvGame.console.exe --headless -- --smoke" in run for run in runs(flow, "godot-smoke-windows"))


def test_export_size_check_and_artifact(flow):
    commands = runs(flow, "godot-export")
    export = next(i for i, run in enumerate(commands) if '--export-release "Windows Desktop"' in run)
    size = commands.index("uv run python scripts/godot.py size godot/build/windows")
    upload = next(i for i, step in enumerate(steps(flow, "godot-export")) if "upload-artifact" in step.get("uses", ""))
    assert export < size < upload
    artifact = steps(flow, "godot-export")[upload]["with"]
    assert artifact["name"] == "godot-windows"
    assert artifact["path"] == "godot/build/windows"
    assert artifact["retention-days"] == 30
    assert artifact["if-no-files-found"] == "error"


def test_linux_export_starts_and_is_uploaded(flow):
    """T-375: the Linux player is exported, checked for size, started, then uploaded."""
    found = steps(flow, "godot-export")

    def at(text):
        return next(i for i, step in enumerate(found) if text in step.get("run", ""))

    upload = next(i for i, step in enumerate(found) if step.get("with", {}).get("name") == "godot-linux")
    smoke = at("scripts/godot.py smoke -- godot/build/linux/HvGame.x86_64 --headless -- --smoke")
    assert at('--export-release "Linux"') == at("scripts/godot.py size godot/build/linux") < smoke < upload
    assert found[upload]["with"]["path"] == "godot/build/linux"
    assert found[upload]["with"]["if-no-files-found"] == "error"


def test_caches(flow):
    for job in ("godot-test", "godot-pictures", "godot-export"):
        caches = [step["with"]["path"] for step in steps(flow, job) if "actions/cache" in step.get("uses", "")]
        assert caches == [".nuget/packages"]
    assert flow["env"]["NUGET_PACKAGES"] == "${{ github.workspace }}/.nuget/packages"


def test_no_android_or_secrets_before_t304():
    text = WORKFLOW.read_text(encoding="utf-8")
    assert "secrets." not in text
    assert "android" not in text.lower().replace("no android/quest jobs before t-304", "")


def test_windows_play_through_after_the_smoke_with_screenshots(flow):
    # T-301: the exported player plays the run to the report; scripts/godot.py checks the log and the screenshots.
    job = steps(flow, "godot-smoke-windows")
    commands = runs(flow, "godot-smoke-windows")
    download = next(i for i, step in enumerate(job) if "download-artifact" in step.get("uses", ""))
    smoke = next(i for i, run in enumerate(commands) if "--smoke" in run)
    play = next(i for i, run in enumerate(commands) if "scripts/godot.py playthrough" in run)
    assert download < smoke < play
    run = commands[play]
    assert "--shots godot-playthrough" in run
    assert "godot-windows/HvGame.console.exe" in run and "--headless" not in run  # rendered, for the screenshots
    assert '--playthrough="$GITHUB_WORKSPACE/godot-playthrough"' in run
    assert job[play]["shell"] == "bash"
    upload = next(i for i, step in enumerate(job) if "upload-artifact" in step.get("uses", ""))
    assert upload > play
    assert job[upload]["if"] == "always()"
    assert job[upload]["with"]["name"] == "godot-playthrough"
    assert job[upload]["with"]["path"] == "godot-playthrough"
    assert flow["jobs"]["godot-smoke-windows"]["timeout-minutes"] >= 30
    # The same run headless on Linux in godot-test (no screenshots), before the Windows job.
    assert any(
        "scripts/godot.py playthrough -- godot --headless --path godot -- --playthrough=" in run
        for run in runs(flow, "godot-test")
    )


def test_ci_plays_a_wet_day_in_free_choice(flow):
    # T-434, T-442: headless on Linux and rendered on Windows, with a weather question on the way.
    pool = load_pool(POOL_PATH)
    for job in ("godot-test", "godot-smoke-windows"):
        plays = [line for run in runs(flow, job) for line in run.replace("\\\n", " ").splitlines()]
        free = [
            line for line in plays if "--playthrough=" in line and "--order=free" in line and "thunderstorm" not in line
        ]
        assert len(free) == 1, job
        seed = int(re.search(r"--seed=(\d+)", free[0]).group(1))
        weather = next(w for w in pool.weather if f"--weather={w.id} " in free[0])
        cases = {case.id for case in select_run(pool, seed, "v2.0")[0]}
        assert any(cases & set(question.cases) for question in weather.questions), weather.id
    assert "godot-playthrough/rain-free" in "".join(runs(flow, "godot-smoke-windows"))


def test_ci_plays_and_shows_the_thunderstorm(flow):
    # T-449: both orders headless, the guided one also rendered; the views save exactly the pictures the step checks.
    linux = next(run for run in runs(flow, "godot-test") if "--weather=thunderstorm" in run and "--playthrough=" in run)
    assert "for order in guided free" in linux and "--order=$order" in linux
    windows = next(run for run in runs(flow, "godot-smoke-windows") if "--weather=thunderstorm" in run)
    assert "--order=guided" in windows and "--shots godot-playthrough/storm" in windows
    _, args, files = pictures(flow)["storm"]
    assert "--weather=thunderstorm --storm-views " in args
    code = (ROOT / "godot" / "src" / "StormViews.cs").read_text(encoding="utf-8")
    assert {f"storm-storm-{name}" for name in re.findall(r'await Look\("([\w-]+)"', code)} == files


def test_the_pictures_run_in_parts_and_none_is_lost(flow):
    job = flow["jobs"]["godot-pictures"]
    assert job["strategy"]["fail-fast"] is False
    assert (
        "needs" not in job and "continue-on-error" not in job
    )  # also after a failed test: they help to find the cause
    parts = job["strategy"]["matrix"]["include"]
    assert len({part["part"] for part in parts}) == len(parts)
    take = next(step for step in steps(flow, "godot-pictures") if "--screenshot=" in step.get("run", ""))
    assert take["shell"] == "bash"  # pipefail
    assert take["env"] == {"RUNS": "${{ matrix.runs }}", "FILES": "${{ matrix.files }}"}
    limit = int(re.search(r"timeout -k \d+ (\d+) godot", take["run"]).group(1))
    longest = max(len(part["runs"].splitlines()) for part in parts)
    assert longest * limit / 60 + 10 <= job["timeout-minutes"]  # the job never ends before the runs' own limits
    for check in ("SHADER", "scripts/godot.py exit-log", "[World", 'test -s "$out/$file.png"', 'exit "$failed"'):
        assert check.replace("[World", r"\[World\]") in take["run"], check
    upload = steps(flow, "godot-pictures")[-1]
    assert upload["if"] == "always()" and upload["with"]["name"] == "godot-screenshots-${{ matrix.part }}"
    assert not any("xvfb" in run for run in runs(flow, "godot-test"))


def test_ci_shows_every_weather(flow):
    # T-434: the same view in each weather, with the volcano (T-451).
    shown = {name.removeprefix("weather-"): run for name, run in pictures(flow).items() if name.startswith("weather-")}
    assert set(shown) == {weather.id for weather in load_pool(POOL_PATH).weather}
    for weather, (_, args, files) in shown.items():
        assert f"--seed=42 --weather={weather} --volcano-view " in args
        assert f"weather-{weather}-volcano" in files
        assert ("--heat-views" in args) == (f"weather-{weather}-heat-transformer" in files)
    # T-444: the camera's picture behind the rain's veil and with the erupting volcano; the stations show the rest.
    assert {weather for weather, (_, args, _) in shown.items() if "--heat-views" in args} == {
        "heavy_rain",
        "volcanic_ash",
    }
    ash = {"volcano-near", "ground", "ash-tops", "ash-worker", "ash-falls", "ash-stopped"}  # T-456
    assert {f"weather-volcanic_ash-{view}" for view in ash} <= shown["volcanic_ash"][2]
    snow = {"snow-tops", "snow-portal", "snow-gate", "snow-kiosk", "snow-falls", "snow-stopped"}  # T-459
    assert {f"weather-snow-{view}" for view in snow} <= shown["snow"][2]
    assert {"weather-extreme_heat-shimmer", "weather-extreme_heat-shimmer-off"} <= shown["extreme_heat"][2]
    assert "--seed=3 --weather=volcanic_ash" in "".join(runs(flow, "godot-test"))


def test_ci_shows_the_workers_mood(flow):
    # T-470: the list on the start screen, and every gesture picture that the views take in the weathers with a mood.
    taken = {name: files for name, (_, args, files) in pictures(flow).items() if "--mood-views " in args}
    assert {name.removeprefix("weather-") for name in taken} == {"heavy_rain", "snow", "extreme_heat", "volcanic_ash"}
    shown = {file.split("-mood-")[1] for files in taken.values() for file in files if "-mood-" in file}
    code = (ROOT / "godot" / "src" / "MoodViews.cs").read_text(encoding="utf-8")
    assert shown == set(re.findall(r'(?:Both|Shot|Gesture)\((?:[^;\n]*, )?"([\w-]+)"\)', code))
    _, args, files = pictures(flow)["weather-normal"]
    assert "--mood-list " in args and "weather-normal-mood-list" in files


def test_ci_shows_the_texts_in_full_hd(flow):
    # T-398: C09 has the longest briefing.
    screen, args, files = pictures(flow)["full-hd"]
    assert screen == "1920x1080" and "--text-views" in args and cases_of(args)[0] == "C09"
    assert files == {f"full-hd-text-{name}" for name in ("danger", "warning", "question", "answer", "summary")}


def test_ci_plays_and_shows_the_stations_outside_release_v20(flow):
    # T-297: whole-pool seeds cover every case the v2.0 play-through cannot draw; the pictures show each as first case.
    pool = load_pool(POOL_PATH)
    outside = {case.id for case in pool.cases} - set(pool.releases["v2.0"].cases)

    run = next(run for run in runs(flow, "godot-test") if "--release= " in run and "for seed in" in run)
    seeds = [int(seed) for seed in re.search(r"for seed in ([\d ]+);", run).group(1).split()]
    assert outside <= {case.id for seed in seeds for case in select_run(pool, seed, None)[0]}
    assert outside == {cases_of(args)[0] for name, (_, args, _) in pictures(flow).items() if name.startswith("pool-")}
    for name, (_, args, _) in pictures(flow).items():
        assert not name.startswith("pool-") or f"--release= --seed={name.removeprefix('pool-')} " in args


def test_ci_shows_the_looks_of_t372(flow):
    # The pictures the views save must be the ones the workflow checks; C10 and C09 (a ladder) need their own seeds.
    taken = pictures(flow)
    for flag in ("--sign-views", "--look-views", "--fall-views", "--connection-views"):
        assert flag in taken["site"][1]
    assert {"site-kiosk", "site-fallen-first-person", "site-outage", "site-tool-change-third"} <= taken["site"][2]
    assert {"site-surroundings-station", "site-sign-fence-east"} <= taken["site"][2]
    assert "--fall-views" in taken["pool-2"][1] and cases_of(taken["pool-2"][1])[0] == "C09"
    assert "pool-2-fall-ladder" in taken["pool-2"][2]
    assert "--look-views" in taken["pool-20"][1] and cases_of(taken["pool-20"][1])[0] == "C10"
    assert "pool-20-casualty-recovery" in taken["pool-20"][2]
    assert "--burn-views" in taken["pool-9"][1] and "C11" in cases_of(taken["pool-9"][1])  # T-378
    assert "pool-9-burning-first-person" in taken["pool-9"][2]
    code = (ROOT / "godot" / "src" / "MainViews.cs").read_text(encoding="utf-8")
    code += (ROOT / "godot" / "src" / "Main.cs").read_text(encoding="utf-8")
    for name in ("kiosk", "fallen-first-person", "fall-ladder", "outage", "burning-first-person"):
        assert f'"{name}"' in code or f'"-{name}.png"' in code, name


def test_ci_shows_the_heat_of_stations_people_and_fire(flow):
    # T-444: the thermographic camera's picture of C12, C11, C10 and C02 in runs of the whole pool.
    shown = set()
    for name, (_, args, files) in pictures(flow).items():
        cases = {case for file in files for case in re.findall(r"^pool-\d+-heat-(C\d+)$", file)}
        assert not cases or ("--heat-views" in args and cases <= set(cases_of(args))), name
        shown |= cases
    assert shown == {"C12", "C11", "C10", "C02"}
    assert "pool-4-heat-screen-transformer" in pictures(flow)["pool-4"][2]


def test_ci_shows_how_the_switches_are_connected(flow):
    # T-386: C07 in the v2.0 run, C02 (closed and open), C10 and C12 in runs of the whole pool.
    shown = set()
    for name, (_, args, files) in pictures(flow).items():
        for case, view in (found for file in files for found in re.findall(r"-connect-(C\d+)([\w-]*)$", file)):
            drawn = cases_of(args) if "--seed=" in args else cases_of("--seed=42 ")
            assert "--connection-views" in args and case in drawn, name
            shown.add(case + view)
    assert shown == {"C07", "C02-open", "C10", "C12-back"}
