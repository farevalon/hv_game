"""The Godot project (version 3, ``godot/``): its files and pins, and the smoke check of ``scripts/godot.py``.
Godot itself runs only in CI (``.github/workflows/godot.yml``)."""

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


def test_windows_preset_has_no_signing_and_ships_the_pool():
    text = (GODOT / "export_presets.cfg").read_text(encoding="utf-8")
    assert 'name="Windows Desktop"' in text
    assert 'platform="Windows Desktop"' in text
    assert "codesign/enable=false" in text
    assert 'include_filter="data/*.json"' in text  # res://data/cases.json is in the .pck
    assert "debug/export_console_wrapper=2" in text  # HvGame.console.exe for the CI smoke test
    assert "Android" not in text  # desktop first (VR/Quest is T-304)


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
    command = _fake_godot(tmp_path, "print('[Boot] seed 42: C08 C06 C11 C10 C02 + E04')\n")
    assert godot_ci.main(["smoke", "--", *command, "--", "--smoke"]) == godot_ci.OK
    assert "passed" in capsys.readouterr().out


def test_smoke_fails_on_a_non_zero_exit(tmp_path):
    command = _fake_godot(tmp_path, "print('[Boot] seed 42: C08 C06 C11 C10 C02 + E04')\nraise SystemExit(1)\n")
    assert godot_ci.main(["smoke", "--", *command]) == godot_ci.FAILED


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
