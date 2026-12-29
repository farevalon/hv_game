"""The Godot project (version 3, ``godot/``): its files and pins, and the smoke check of ``scripts/godot.py``.
Godot itself runs only in CI (``.github/workflows/godot.yml``)."""

import configparser
import importlib.util
import json
import re
import sys
from pathlib import Path

import pytest

ROOT = Path(__file__).parents[1]
GODOT = ROOT / "godot"

_SPEC = importlib.util.spec_from_file_location("godot_ci", ROOT / "scripts" / "godot.py")
godot_ci = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(godot_ci)


def test_project_uses_the_compatibility_renderer_and_the_main_scene():
    text = (GODOT / "project.godot").read_text(encoding="utf-8")
    assert 'renderer/rendering_method="gl_compatibility"' in text
    assert 'renderer/rendering_method.mobile="gl_compatibility"' in text
    assert 'project/assembly_name="HvGame"' in text
    scene = re.search(r'run/main_scene="res://(.+)"', text)[1]
    assert (GODOT / scene).is_file()
    assert 'path="res://src/Main.cs"' in (GODOT / scene).read_text(encoding="utf-8")


def test_csproj_targets_net10_and_references_the_shared_rules():
    text = (GODOT / "HvGame.csproj").read_text(encoding="utf-8")
    assert '<Project Sdk="Godot.NET.Sdk">' in text  # version only in godot/global.json
    assert "<TargetFramework>net10.0</TargetFramework>" in text
    assert '<ProjectReference Include="../rules/HvGame.Rules/HvGame.Rules.csproj" />' in text
    assert '<Compile Remove="tests/**" />' in text  # the test project is not part of the game assembly
    assert "HvGame.csproj" in (GODOT / "HvGame.sln").read_text(encoding="utf-8")


def test_godot_global_json_pins_sdk_10_and_godot_48():
    data = json.loads((GODOT / "global.json").read_text(encoding="utf-8"))
    assert data["sdk"]["version"].startswith("10.0.")
    assert re.fullmatch(r"4\.8\.\d+", data["msbuild-sdks"]["Godot.NET.Sdk"])


def test_test_project_shares_the_rules_tests_trace_replay():
    text = (GODOT / "tests" / "HvGame.Godot.Tests.csproj").read_text(encoding="utf-8")
    assert "<TargetFramework>net10.0</TargetFramework>" in text
    for name in ("Traces.cs", "TraceJson.cs", "RepoData.cs"):
        source = ROOT / "rules" / "HvGame.Rules.Tests" / name
        assert source.is_file()
        assert f'Include="../../rules/HvGame.Rules.Tests/{name}"' in text  # linked, not copied
        assert not (GODOT / "tests" / name).exists()
    assert (GODOT / "tests" / ".gdignore").is_file()  # Godot never imports the test project


def test_generated_and_secret_files_are_ignored():
    lines = (GODOT / ".gitignore").read_text(encoding="utf-8").splitlines()
    for entry in (".godot/", "/data/", "/assets/", "/build/", "export_credentials.cfg", "bin/", "obj/"):
        assert entry in lines, entry


def test_the_desktop_version_is_the_same_everywhere():
    version = re.search(r'^version = "([0-9.]+)"$', (ROOT / "pyproject.toml").read_text(encoding="utf-8"), re.M)[1]
    assert f'config/version="{version}"' in (GODOT / "project.godot").read_text(encoding="utf-8")
    preset = (GODOT / "export_presets.cfg").read_text(encoding="utf-8")
    assert f'application/file_version="{version}.0"' in preset
    assert f'application/product_version="{version}.0"' in preset
    assert f"| {version} | Godot | desktop |" in (ROOT / "docs" / "versions.md").read_text(encoding="utf-8")


def test_windows_preset_has_no_signing_and_ships_the_pool():
    text = (GODOT / "export_presets.cfg").read_text(encoding="utf-8")
    assert 'name="Windows Desktop"' in text
    assert 'platform="Windows Desktop"' in text
    assert "codesign/enable=false" in text
    assert 'include_filter="data/*.json"' in text  # res://data/cases.json is in the .pck
    assert "debug/export_console_wrapper=2" in text  # HvGame.console.exe for the CI smoke test
    assert "Android" not in text  # desktop first (VR/Quest is T-304)


def test_linux_preset_equals_the_windows_one():
    """T-375: the same content in both builds; `build/*` keeps one export's files out of the other's package."""
    presets = configparser.RawConfigParser()
    presets.read(GODOT / "export_presets.cfg", encoding="utf-8")
    windows, linux = dict(presets["preset.0"]), dict(presets["preset.1"])
    assert (linux["name"], linux["platform"]) == ('"Linux"', '"Linux"')
    assert linux["export_path"] == '"build/linux/HvGame.x86_64"'
    assert linux["exclude_filter"] == '"tests/*,build/*"'
    own = {"name", "platform", "export_path"}
    assert {k: v for k, v in linux.items() if k not in own} == {k: v for k, v in windows.items() if k not in own}
    assert not [k for k in presets["preset.1.options"] if k.startswith(("codesign/", "application/"))]


# --- scripts/godot.py smoke ---------------------------------------------------------------------------------------


def test_expected_line_is_the_python_draw():
    assert godot_ci.expected_line(42) == "[Boot] seed 42: C08 C06 C11 C10 C02 + E04"


def test_check_output_accepts_the_same_draw_among_other_lines():
    output = (
        "Godot Engine v4.8.stable.mono\n[Boot] pool: 12 cases, 4 emergencies\n"
        "[Boot] seed 42: C08 C06 C11 C10 C02 + E04\n"
    )
    assert godot_ci.check_output(output) is None
    assert godot_ci.check_output(output.replace("\n", "\r\n")) is None


@pytest.mark.parametrize(
    ("output", "problem"),
    [
        ("Godot Engine v4.8\n[Boot] failed: boom\n", "no '[Boot] seed' line"),
        ("[Boot] seed 42: C06 C08 C11 C10 C02 + E04\n", "differs"),
        ("[Boot] seed 42: C08 C06 C11 C10 C02 + E01\n", "differs"),
    ],
)
def test_check_output_reports_a_missing_or_different_draw(output, problem):
    assert problem in godot_ci.check_output(output)


def _fake_godot(tmp_path, body):
    script = tmp_path / "fake_godot.py"
    script.write_text(body, encoding="utf-8")
    return [sys.executable, str(script)]


def test_smoke_passes_on_the_right_line_and_exit_code(tmp_path, capsys):
    command = _fake_godot(
        tmp_path,
        "print('[Boot] seed 42: C08 C06 C11 C10 C02 + E04')\n"
        "print('[Shutdown] scene freed, 1 nodes and 0 resources left')\n",
    )
    assert godot_ci.main(["smoke", "--", *command, "--", "--smoke"]) == godot_ci.OK
    assert "passed" in capsys.readouterr().out


def test_smoke_fails_on_a_non_zero_exit(tmp_path):
    command = _fake_godot(tmp_path, "print('[Boot] seed 42: C08 C06 C11 C10 C02 + E04')\nraise SystemExit(1)\n")
    assert godot_ci.main(["smoke", "--", *command]) == godot_ci.FAILED


@pytest.mark.parametrize(
    ("end", "problem"),
    [
        ("Fatal error. 0xC0000005", "crash in the log: Fatal error."),
        ("handle_crash: Program crashed with signal 11", "Program crashed"),
        ("", "0 '[Shutdown] scene freed' lines for 1 runs"),
    ],
)
def test_smoke_fails_on_a_crash_while_closing_that_exits_with_0(tmp_path, capsys, end, problem):
    boot = "[Boot] seed 42: C08 C06 C11 C10 C02 + E04"
    command = _fake_godot(tmp_path, f"print({boot!r})\nprint({end!r})\n")
    assert godot_ci.main(["smoke", "--", *command]) == godot_ci.FAILED
    assert problem in capsys.readouterr().err


def test_exit_log_counts_the_runs_and_finds_crashes(tmp_path, capsys):
    log = tmp_path / "log.txt"
    harmless = 'ERROR: Condition "status < 0" is true. Returning: ERR_CANT_OPEN\n'  # no audio device on the runner
    log.write_text((harmless + "[Shutdown] scene freed, 1 nodes and 0 resources left\n") * 2, encoding="utf-8")
    assert godot_ci.main(["exit-log", str(log), "--runs", "2"]) == godot_ci.OK
    assert godot_ci.main(["exit-log", str(log), "--runs", "3"]) == godot_ci.FAILED
    assert "2 '[Shutdown] scene freed' lines for 3 runs" in capsys.readouterr().err
    log.write_text(log.read_text(encoding="utf-8") + "Fatal error.\n", encoding="utf-8")
    assert godot_ci.main(["exit-log", str(log), "--runs", "2"]) == godot_ci.FAILED
    assert godot_ci.main(["exit-log", str(tmp_path / "missing.txt")]) == godot_ci.FAILED


def test_smoke_fails_without_the_line(tmp_path, capsys):
    command = _fake_godot(tmp_path, "import sys\nprint('[Boot] failed', file=sys.stderr)\n")
    assert godot_ci.main(["smoke", "--", *command]) == godot_ci.FAILED
    assert "no '[Boot] seed' line" in capsys.readouterr().err


def test_smoke_times_out(tmp_path, monkeypatch):
    monkeypatch.setenv("HVGAME_GODOT_TIMEOUT_S", "0.5")
    command = _fake_godot(tmp_path, "import time\ntime.sleep(5)\n")
    assert godot_ci.main(["smoke", "--", *command]) == godot_ci.TIMEOUT


def test_smoke_rejects_a_bad_timeout_and_no_command(monkeypatch):
    monkeypatch.setenv("HVGAME_GODOT_TIMEOUT_S", "-1")
    assert godot_ci.main(["smoke", "--", "x"]) == godot_ci.USAGE
    monkeypatch.delenv("HVGAME_GODOT_TIMEOUT_S")
    assert godot_ci.main(["smoke"]) == godot_ci.USAGE


def test_smoke_reports_a_missing_program(tmp_path):
    assert godot_ci.main(["smoke", "--", str(tmp_path / "no-such-godot")]) == godot_ci.FAILED


# --- scripts/godot.py size ----------------------------------------------------------------------------------------


def _build(tmp_path, sizes):
    folder = tmp_path / "windows"
    for name, size in sizes.items():
        (folder / name).parent.mkdir(parents=True, exist_ok=True)
        (folder / name).write_bytes(b"\0" * size)
    return folder


def test_size_within_the_budget(tmp_path, capsys, monkeypatch):
    monkeypatch.setenv("HVGAME_GODOT_MAX_MB", "0.003")
    folder = _build(tmp_path, {"HvGame.exe": 2000, "HvGame.pck": 500, "data_HvGame_windows_x86_64/a.dll": 400})
    assert godot_ci.main(["size", str(folder)]) == godot_ci.OK
    out = capsys.readouterr().out
    assert "0.0 MB" in out and "HvGame.exe" in out and "data_HvGame_windows_x86_64/a.dll" in out


def test_size_above_the_budget_fails(tmp_path, capsys, monkeypatch):
    monkeypatch.setenv("HVGAME_GODOT_MAX_MB", "0.001")
    folder = _build(tmp_path, {"HvGame.exe": 2000})
    assert godot_ci.main(["size", str(folder)]) == godot_ci.TOO_BIG
    assert "above the" in capsys.readouterr().err


def test_size_of_a_missing_or_empty_folder_fails(tmp_path):
    assert godot_ci.main(["size", str(tmp_path / "none")]) == godot_ci.TOO_BIG
    (tmp_path / "empty").mkdir()
    assert godot_ci.main(["size", str(tmp_path / "empty")]) == godot_ci.TOO_BIG


def test_size_budget_default_and_bad_values(monkeypatch, tmp_path):
    assert godot_ci.max_mb({}) == godot_ci.DEFAULT_MAX_MB == 250.0  # ~25 % above the first build (199.0 MB)
    assert godot_ci.max_mb({"HVGAME_GODOT_MAX_MB": "300"}) == 300.0
    monkeypatch.setenv("HVGAME_GODOT_MAX_MB", "0")
    assert godot_ci.main(["size", str(tmp_path)]) == godot_ci.USAGE


# --- scripts/godot.py playthrough (T-301) ---------------------------------------------------------------------------

PLAY_OK = """[Boot] seed 42: C08 C06 C11 C10 C02 + E04
[Play] start screen: seed 42, release v2.0
[Play] walked 3.30 m in 1.5 s with W held, from (0.00, 8.50) to (-2.52, 6.36)
WARNING: a warning is no failure
[Play] report: 100% (pass 80%), passed True, 6 of 6 done, lives 3/3, outages 0, game over False, time up False
[Play] passed
[Shutdown] scene freed, 1 nodes and 0 resources left
"""


def _png_head(width, height):
    return b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR" + width.to_bytes(4, "big") + height.to_bytes(4, "big")


def _shots(tmp_path, names=godot_ci.REQUIRED_SHOTS, size=godot_ci.SHOT_SIZE):
    folder = tmp_path / "shots"
    folder.mkdir(exist_ok=True)
    for name in names:
        (folder / name).write_bytes(_png_head(*size))
    return folder


def test_check_playthrough_accepts_a_full_run(tmp_path):
    assert godot_ci.check_playthrough(PLAY_OK) == []
    assert godot_ci.check_playthrough(PLAY_OK, _shots(tmp_path)) == []


@pytest.mark.parametrize(
    ("output", "problem"),
    [
        (PLAY_OK + 'ERROR: Condition "!f" is true.\n', "error in the log: ERROR: Condition"),
        (PLAY_OK + "SCRIPT ERROR: x\n", "error in the log: SCRIPT ERROR"),
        (PLAY_OK + "Unhandled exception. System.Exception: boom\n", "Unhandled exception"),
        (PLAY_OK + "[Play] FAILED: C01 step 2/3 did not complete\n", "[Play] FAILED"),
        (PLAY_OK.replace("walked 3.30 m", "walked 0.12 m"), "walked 0.12 m with W held, less than 0.3 m"),
        (PLAY_OK.replace("[Play] walked", "[Play] stood"), "no '[Play] walked' line"),
        (PLAY_OK.replace("[Play] report:", "[Play] no report"), "no '[Play] report' line"),
        (PLAY_OK + "Fatal error.\n0xC0000005\n   at Godot.GodotObject.Finalize()\n", "crash in the log: Fatal error."),
        (PLAY_OK + "ERROR: 280 RID allocations of type 'N5GLES34MeshE' were leaked at exit.\n", "were leaked at exit"),
        (PLAY_OK.replace("[Shutdown] scene freed", "[Shutdown] failed"), "0 '[Shutdown] scene freed' lines"),
        (PLAY_OK.replace("[Play] passed\n", ""), "no '[Play] passed' line"),
        (PLAY_OK.replace("passed True", "passed False"), "(not passed)"),
        (PLAY_OK.replace("6 of 6", "5 of 6"), "(5 of 6 stations done)"),
        (PLAY_OK.replace("6 of 6", "0 of 0"), "(0 of 0 stations done)"),
        (PLAY_OK.replace("game over False", "game over True"), "(game over)"),
        (PLAY_OK.replace("time up False", "time up True"), "(time up)"),
        (PLAY_OK.replace(", game over False", ""), "cannot read the report line"),
    ],
)
def test_check_playthrough_reports_errors_no_movement_and_no_report(output, problem):
    assert any(problem in p for p in godot_ci.check_playthrough(output)), godot_ci.check_playthrough(output)


def test_check_playthrough_wants_the_van_in_a_thunderstorm():
    storm = PLAY_OK + "[Play] conditions: weather thunderstorm, free choice\n"
    assert any("van" in problem for problem in godot_ci.check_playthrough(storm))
    assert godot_ci.check_playthrough(storm + "[Play] thunderstorm: waited in the closed van, key 3, Continue\n") == []


def test_check_playthrough_reads_windows_line_ends():
    assert godot_ci.check_playthrough(PLAY_OK.replace("\n", "\r\n")) == []


def test_the_play_through_writes_the_report_line_the_check_reads():
    source = (GODOT / "src" / "Run" / "Playthrough.cs").read_text(encoding="utf-8")
    for part in (
        "passed {report.Passed}, ",
        "{report.Completed} of {game.Cases.Count} done, ",
        "game over {report.GameOver}, time up {report.TimeUp}",
    ):
        assert part in source


def test_the_ci_modes_quit_only_after_freeing_the_scene():
    # T-367: SceneTree.Quit with the world still loaded races .NET's finalizers against the engine's teardown.
    quit_call = re.compile(r"(?<!Shutdown)(?<!Flow\?)\.Quit\(")
    sources = (GODOT / "src").rglob("*.cs")
    assert [p.name for p in sources if quit_call.search(p.read_text(encoding="utf-8"))] == ["Shutdown.cs"]


def test_check_playthrough_needs_the_screenshots(tmp_path):
    shots = _shots(tmp_path, ("01-start.png",))
    (shots / "02-walk.png").write_bytes(b"")
    problems = godot_ci.check_playthrough(PLAY_OK, shots)
    assert any("02-walk.png is missing or empty" in p for p in problems)
    assert any("99-report.png is missing or empty" in p for p in problems)


def test_check_playthrough_needs_screenshots_of_the_project_window_size(tmp_path):
    # T-362: the 1024 pixel wide desktop of the Windows runner cut the window to 1028 x 720.
    project = (GODOT / "project.godot").read_text(encoding="utf-8")
    assert "window/size/viewport_width={}\nwindow/size/viewport_height={}".format(*godot_ci.SHOT_SIZE) in project
    problems = godot_ci.check_playthrough(PLAY_OK, _shots(tmp_path, size=(1028, 720)))
    assert "screenshot 01-start.png is 1028x720, not 1280x720" in problems
    (tmp_path / "shots" / "01-start.png").write_bytes(b"text")
    assert any("01-start.png is not a PNG" in p for p in godot_ci.check_playthrough(PLAY_OK, tmp_path / "shots"))


def test_playthrough_passes_keeps_the_log_and_fails_on_exit_code(tmp_path, capsys):
    shots = _shots(tmp_path)
    command = _fake_godot(tmp_path, f"print({PLAY_OK!r})\n")
    assert godot_ci.main(["playthrough", "--shots", str(shots), "--", *command]) == godot_ci.OK
    assert "[Play] report:" in (shots / "log.txt").read_text(encoding="utf-8")
    assert "passed" in capsys.readouterr().out
    command = _fake_godot(tmp_path, f"print({PLAY_OK!r})\nraise SystemExit(1)\n")
    assert godot_ci.main(["playthrough", "--", *command]) == godot_ci.FAILED
    assert "exited with 1" in capsys.readouterr().err


def test_playthrough_times_out_and_keeps_the_partial_log(tmp_path, monkeypatch):
    monkeypatch.setenv("HVGAME_GODOT_TIMEOUT_S", "1")
    shots = tmp_path / "shots"
    command = _fake_godot(tmp_path, "import sys, time\nprint('[Play] started', flush=True)\ntime.sleep(10)\n")
    assert godot_ci.main(["playthrough", "--shots", str(shots), "--", *command]) == godot_ci.TIMEOUT
    assert (shots / "log.txt").is_file()


def test_playthrough_needs_a_command_and_a_good_timeout(monkeypatch, tmp_path):
    assert godot_ci.main(["playthrough"]) == godot_ci.USAGE
    assert godot_ci.main(["playthrough", "--", str(tmp_path / "no-such-godot")]) == godot_ci.FAILED
    monkeypatch.setenv("HVGAME_GODOT_TIMEOUT_S", "0")
    assert godot_ci.main(["playthrough", "--", "x"]) == godot_ci.USAGE
    monkeypatch.delenv("HVGAME_GODOT_TIMEOUT_S")
    assert godot_ci.timeout_s({}, default=godot_ci.DEFAULT_PLAYTHROUGH_TIMEOUT_S) == 600
