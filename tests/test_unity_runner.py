"""scripts/unity.py: Editor discovery, arguments, NUnit parsing, exit codes, with a fake Editor.

The real batchmode run takes minutes and needs a licensed Editor, so it is opt-in: HVGAME_UNITY_TESTS=1.
"""

import importlib.util
import itertools
import json
import os
import sys
import textwrap
from pathlib import Path

import pytest

SCRIPTS = Path(__file__).parents[1] / "scripts"
_SPEC = importlib.util.spec_from_file_location("unity_runner", SCRIPTS / "unity.py")
unity = importlib.util.module_from_spec(_SPEC)
sys.modules["unity_runner"] = unity
_SPEC.loader.exec_module(unity)

NUNIT_PASS = """<?xml version="1.0" encoding="utf-8"?>
<test-run id="2" testcasecount="3" result="Passed" total="3" passed="2" failed="0" skipped="1">
  <test-suite type="Assembly" name="HvGame.Tests.EditMode.dll">
    <test-case name="A" fullname="HvGame.Tests.T.A" result="Passed" />
    <test-case name="B" fullname="HvGame.Tests.T.B" result="Passed" />
    <test-case name="C" fullname="HvGame.Tests.T.C" result="Skipped" label="Ignored" />
  </test-suite>
</test-run>
"""

NUNIT_FAIL = """<?xml version="1.0" encoding="utf-8"?>
<test-run id="2" result="Failed" total="2" passed="1" failed="1" skipped="0">
  <test-suite type="Assembly" name="HvGame.Tests.PlayMode.dll">
    <test-case name="Ok" fullname="HvGame.Tests.P.Ok" result="Passed" />
    <test-case name="Bad" fullname="HvGame.Tests.P.Bad" result="Failed">
      <failure><message><![CDATA[  Expected: 5
  But was:  4
]]></message></failure>
    </test-case>
  </test-suite>
</test-run>
"""

# A fake Editor: reads -testResults/-logFile from its arguments and writes the canned files the test asks for.
FAKE_EDITOR = textwrap.dedent(
    """
    import sys, time
    from pathlib import Path
    args = sys.argv[1:]
    def value(flag):
        return args[args.index(flag) + 1] if flag in args else None
    mode = Path(__file__).with_name("mode.txt").read_text()
    log = "Loading project\\nAssets/X.cs(1,1): error CS1002: ; expected\\nLICENSE secret\\n"
    Path(value("-logFile")).write_text(log)
    if mode == "sleep":
        time.sleep(60)
    if mode != "noresults":
        xml = Path(__file__).with_name("results.xml").read_text()
        Path(value("-testResults")).write_text(xml)
    sys.exit(0 if mode == "pass" else 2)
    """
)


@pytest.fixture
def fake(tmp_path):
    """Build a Context around the fake Editor; ``fake(mode, xml)`` sets what it does."""
    editor = tmp_path / "fake_unity.py"
    editor.write_text(FAKE_EDITOR, encoding="utf-8")
    exported = []

    def make(mode: str, xml: str = NUNIT_PASS, timeout: float = 60):
        (tmp_path / "mode.txt").write_text(mode, encoding="utf-8")
        (tmp_path / "results.xml").write_text(xml, encoding="utf-8")
        ctx = unity.Context(
            editor=[sys.executable, str(editor)],
            project=tmp_path / "project",
            logs=tmp_path / "Logs",
            timeout=timeout,
            run=unity.run_unity,
            export=lambda: exported.append(True),
        )
        return ctx, exported

    return make


def test_test_command_arguments(tmp_path):
    command = unity.test_command(["Unity.exe"], tmp_path / "unity", "playmode", tmp_path / "r.xml", tmp_path / "p.log")
    assert command[0] == "Unity.exe"
    for flag in ("-batchmode", "-nographics", "-runTests"):
        assert flag in command
    assert "-quit" not in command  # -runTests quits by itself; -quit would skip the run
    pairs = dict(itertools.pairwise(command))
    assert pairs["-projectPath"] == str(tmp_path / "unity")
    assert pairs["-buildTarget"] == "WebGL"
    assert pairs["-testPlatform"] == "PlayMode"
    assert pairs["-testResults"] == str(tmp_path / "r.xml")
    assert pairs["-logFile"] == str(tmp_path / "p.log")


def test_parse_results_counts_and_failures(tmp_path):
    path = tmp_path / "r.xml"
    path.write_text(NUNIT_PASS, encoding="utf-8")
    summary = unity.parse_results(path, "editmode")
    assert (summary.passed, summary.failed, summary.skipped, summary.failures) == (2, 0, 1, [])
    path.write_text(NUNIT_FAIL, encoding="utf-8")
    summary = unity.parse_results(path, "playmode")
    assert (summary.passed, summary.failed) == (1, 1)
    assert summary.failures == [("HvGame.Tests.P.Bad", "Expected: 5")]
    assert summary.line() == "playmode: 1 passed, 1 failed, 0 skipped"


def test_parse_results_bad_xml(tmp_path):
    path = tmp_path / "r.xml"
    path.write_text("<test-run", encoding="utf-8")
    with pytest.raises(unity.RunnerError) as error:
        unity.parse_results(path, "editmode")
    assert error.value.code == unity.UNITY_ERROR


def test_all_pass_exits_zero(fake, capsys):
    ctx, exported = fake("pass")
    assert unity.command_test(ctx, "all") == unity.OK
    out = capsys.readouterr().out
    assert exported == [True]  # the pool is exported before Unity starts
    assert "editmode: 2 passed, 0 failed, 1 skipped" in out
    assert "playmode: 2 passed, 0 failed, 1 skipped" in out
    assert "All Unity tests passed." in out
    assert (ctx.logs / "results-editmode.xml").is_file() and (ctx.logs / "results-playmode.xml").is_file()


def test_failing_test_exits_one_and_names_it(fake, capsys):
    ctx, _ = fake("fail", NUNIT_FAIL)
    assert unity.command_test(ctx, "playmode") == unity.FAILED
    out = capsys.readouterr().out
    assert "FAILED HvGame.Tests.P.Bad: Expected: 5" in out
    assert "1 test(s) failed." in out


def test_no_results_prints_compiler_errors_only(fake, capsys):
    ctx, _ = fake("noresults")
    with pytest.raises(unity.RunnerError) as error:
        unity.command_test(ctx, "editmode")
    assert error.value.code == unity.UNITY_ERROR
    message = str(error.value)
    assert "error CS1002" in message
    assert "LICENSE" not in message and "secret" not in message


def test_stale_results_are_not_reused(fake):
    ctx, _ = fake("noresults")
    ctx.logs.mkdir(parents=True)
    (ctx.logs / "results-editmode.xml").write_text(NUNIT_PASS, encoding="utf-8")
    with pytest.raises(unity.RunnerError):
        unity.command_test(ctx, "editmode")


def test_timeout_stops_the_editor(fake):
    ctx, _ = fake("sleep", timeout=2)
    with pytest.raises(unity.RunnerError) as error:
        unity.command_test(ctx, "editmode")
    assert error.value.code == unity.TIMEOUT
    assert "HVGAME_UNITY_TIMEOUT_S" in str(error.value)


def test_no_tests_is_an_error(fake):
    ctx, _ = fake("pass", '<test-run total="0" passed="0" failed="0" skipped="0"></test-run>')
    assert unity.command_test(ctx, "editmode") == unity.UNITY_ERROR


@pytest.mark.parametrize(("text", "expected"), [("", unity.DEFAULT_TIMEOUT_S), ("90", 90.0), ("2.5", 2.5)])
def test_timeout_seconds(text, expected):
    assert unity.timeout_seconds({"HVGAME_UNITY_TIMEOUT_S": text}) == expected


@pytest.mark.parametrize("text", ["abc", "0", "-5"])
def test_timeout_seconds_rejects_bad_values(text):
    with pytest.raises(unity.RunnerError) as error:
        unity.timeout_seconds({"HVGAME_UNITY_TIMEOUT_S": text})
    assert error.value.code == unity.USAGE


def _project(tmp_path, version="6000.7.1f1"):
    project = tmp_path / "unity"
    (project / "ProjectSettings").mkdir(parents=True)
    (project / "ProjectSettings" / "ProjectVersion.txt").write_text(
        f"m_EditorVersion: {version}\nm_EditorVersionWithRevision: {version} (abc)\n", encoding="utf-8"
    )
    return project


def _install(root, version="6000.7.1f1"):
    exe = root / version / "Editor" / "Unity.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("", encoding="utf-8")
    return exe


def test_find_editor_env_first(tmp_path):
    exe = tmp_path / "MyUnity.exe"
    exe.write_text("", encoding="utf-8")
    assert unity.find_editor({"HVGAME_UNITY": str(exe)}, _project(tmp_path), roots=[]) == exe


def test_find_editor_env_must_exist(tmp_path):
    with pytest.raises(unity.RunnerError) as error:
        unity.find_editor({"HVGAME_UNITY": str(tmp_path / "none.exe")}, _project(tmp_path), roots=[])
    assert error.value.code == unity.NO_EDITOR


def test_find_editor_project_version_in_roots(tmp_path):
    roots = [tmp_path / "a", tmp_path / "b"]
    _install(roots[1], "6000.9.0f1")  # another version is never used: it would upgrade the project
    exe = _install(roots[1])
    assert unity.find_editor({}, _project(tmp_path), roots=roots, cli=lambda v: None) == exe


def test_find_editor_falls_back_to_cli(tmp_path):
    exe = tmp_path / "cli" / "Unity.exe"
    asked = []
    found = unity.find_editor({}, _project(tmp_path), roots=[], cli=lambda v: asked.append(v) or exe)
    assert (found, asked) == (exe, ["6000.7.1f1"])


def test_find_editor_missing(tmp_path):
    with pytest.raises(unity.RunnerError) as error:
        unity.find_editor({}, _project(tmp_path), roots=[tmp_path], cli=lambda v: None)
    assert error.value.code == unity.NO_EDITOR
    assert "6000.7.1f1" in str(error.value) and "HVGAME_UNITY" in str(error.value)


def test_cli_editor_reads_json(tmp_path, monkeypatch):
    folder = tmp_path / "6000.7.1f1"
    exe = _install(tmp_path)

    class Done:
        stdout = json.dumps({"success": True, "data": {"version": "6000.7.1f1", "path": str(folder)}})

    monkeypatch.setattr(unity.subprocess, "run", lambda *a, **k: Done())
    assert unity.cli_editor("6000.7.1f1", which=lambda name: "unity") == exe
    assert unity.cli_editor("6000.7.1f1", which=lambda name: None) is None


def test_project_locked(tmp_path):
    project = tmp_path / "unity"
    assert not unity.project_locked(project)
    lock = project / "Temp" / "UnityLockfile"
    lock.parent.mkdir(parents=True)
    lock.write_text("", encoding="utf-8")
    assert not unity.project_locked(project)  # a stale file from a crash does not block


def test_main_missing_editor(monkeypatch, capsys):
    monkeypatch.setattr(unity, "editor_roots", lambda env: [])
    monkeypatch.setattr(unity, "cli_editor", lambda version: None)
    assert unity.main(["test"], env={}) == unity.NO_EDITOR
    assert "not found" in capsys.readouterr().err


def test_main_locked_project(monkeypatch, tmp_path, capsys):
    exe = tmp_path / "Unity.exe"
    exe.write_text("", encoding="utf-8")
    monkeypatch.setattr(unity, "project_locked", lambda project: True)
    assert unity.main(["test"], env={"HVGAME_UNITY": str(exe)}) == unity.LOCKED
    assert "open in another Unity Editor" in capsys.readouterr().err


def test_main_runs_with_found_editor(monkeypatch, tmp_path, capsys):
    exe = tmp_path / "Unity.exe"
    exe.write_text("", encoding="utf-8")
    seen = {}

    def fake_command(ctx, platform):
        seen.update(editor=list(ctx.editor), platform=platform, timeout=ctx.timeout)
        return unity.OK

    monkeypatch.setattr(unity, "project_locked", lambda project: False)
    monkeypatch.setattr(unity, "command_test", fake_command)
    env = {"HVGAME_UNITY": str(exe), "HVGAME_UNITY_TIMEOUT_S": "42"}
    assert unity.main(["test", "--platform", "editmode"], env=env) == unity.OK
    assert seen == {"editor": [str(exe)], "platform": "editmode", "timeout": 42.0}


def test_main_bad_platform():
    with pytest.raises(SystemExit) as error:
        unity.main(["test", "--platform", "nope"], env={})
    assert error.value.code == unity.USAGE


@pytest.mark.skipif(os.environ.get("HVGAME_UNITY_TESTS") != "1", reason="real Unity run: set HVGAME_UNITY_TESTS=1")
def test_real_unity_run():
    """Runs the project's tests with the installed Editor (minutes; the first import is the slowest)."""
    assert unity.main(["test"]) == unity.OK
