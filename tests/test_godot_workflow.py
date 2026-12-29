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
    for job in ("godot-test", "godot-export"):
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


def test_data_and_assets_come_first(flow):
    for job in ("godot-test", "godot-export"):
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
    for job in ("godot-test", "godot-export"):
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
    views = next(run for run in runs(flow, "godot-test") if "--storm-views" in run)
    checked = re.search(r"for name in ([\w -]+);", views).group(1).split()
    code = (ROOT / "godot" / "src" / "StormViews.cs").read_text(encoding="utf-8")
    assert re.findall(r'await Look\("([\w-]+)"', code) == checked
    assert "SHADER" in views


def test_ci_shows_every_weather(flow):
    # T-434: the same view in each weather, and a shader error fails the step.
    run = next(run for run in runs(flow, "godot-test") if "--weather=$weather" in run)
    shown = re.search(r"for weather in ([\w ]+);", run).group(1).split()
    assert shown == [weather.id for weather in load_pool(POOL_PATH).weather]
    assert run.count("--heat-views") == 1  # T-444: the thermographic camera in each of them
    assert (
        "for view in volcano-near ground ash-tops ash-worker ash-falls ash-stopped;" in run
        and "weather-volcanic_ash-$view.png" in run
    )  # T-456
    assert "--seed=3 --weather=volcanic_ash" in "".join(runs(flow, "godot-test"))
    assert "SHADER" in run and f"--runs {len(shown)} " in run


def test_ci_plays_and_shows_the_stations_outside_release_v20(flow):
    # T-297: whole-pool seeds cover every case the v2.0 play-through cannot draw; the pictures show each as first case.
    pool = load_pool(POOL_PATH)
    outside = {case.id for case in pool.cases} - set(pool.releases["v2.0"].cases)

    def seeds(needle: str) -> list[int]:
        run = next(run for run in runs(flow, "godot-test") if "--release= " in run and needle in run)
        return [int(seed) for seed in re.search(r"for seed in ([\d ]+);", run).group(1).split()]

    assert outside <= {case.id for seed in seeds("--playthrough=") for case in select_run(pool, seed, None)[0]}
    assert outside == {select_run(pool, seed, None)[0][0].id for seed in seeds("--screenshot=")}


def test_ci_shows_the_looks_of_t372(flow):
    # The pictures the views save must be the ones the workflow checks; C10 and C09 (a ladder) need their own seeds.
    site, stations = (next(r for r in runs(flow, "godot-test") if needle in r) for needle in ("--sign-views", "$views"))
    assert "--look-views" in site and "--fall-views" in site
    pool = load_pool(POOL_PATH)
    for flag, case in (("--fall-views", "C09"), ("--look-views", "C10")):
        seed = int(re.search(rf'"\$seed" = (\d+) \]; then views="{flag}[ "]', stations).group(1))
        assert select_run(pool, seed, None)[0][0].id == case
    seed = int(re.search(r'"\$seed" = (\d+) \]; then views="--burn-views[ "]', stations).group(1))  # T-378
    assert "C11" in [case.id for case in select_run(pool, seed, None)[0]]
    code = (ROOT / "godot" / "src" / "MainViews.cs").read_text(encoding="utf-8")
    code += (ROOT / "godot" / "src" / "Main.cs").read_text(encoding="utf-8")
    for name in ("kiosk", "fallen-first-person", "fall-ladder", "outage", "burning-first-person"):
        assert f'"{name}"' in code or f'"-{name}.png"' in code, name


def test_ci_shows_the_heat_of_stations_people_and_fire(flow):
    # T-444: the thermographic camera's picture of C12, C11, C10 and C02 in runs of the whole pool.
    stations = next(r for r in runs(flow, "godot-test") if "$views" in r)
    pool = load_pool(POOL_PATH)
    seeds = [int(s) for s in re.findall(r'"\$seed" = (\d+) \]; then views="[^"]*--heat-views', stations)]
    shown = re.findall(r"\b(\d+)-heat-(C\d+)", stations)
    assert {case for _, case in shown} == {"C12", "C11", "C10", "C02"}
    for seed, case in shown:
        assert int(seed) in seeds and case in [c.id for c in select_run(pool, int(seed), None)[0]]


def test_ci_shows_how_the_switches_are_connected(flow):
    # T-386: C07 in the v2.0 run, C02 (closed and open), C10 and C12 in runs of the whole pool.
    site, stations = (next(r for r in runs(flow, "godot-test") if needle in r) for needle in ("--sign-views", "$views"))
    pool = load_pool(POOL_PATH)
    assert "--connection-views" in site and "site-connect-C07.png" in site
    assert "C07" in [case.id for case in select_run(pool, 42, "v2.0")[0]]
    seeds = [int(s) for s in re.findall(r'"\$seed" = (\d+) \]; then views="[^"]*--connection-views', stations)]
    for seed, case, name in re.findall(r"pool-(\d+)-connect-(C\d+)([\w-]*)\.png", stations):
        assert int(seed) in seeds, name
        assert case in [c.id for c in select_run(pool, int(seed), None)[0]]
    for name in ("C02-open", "C10", "C12-back"):
        assert f"-connect-{name}.png" in stations
