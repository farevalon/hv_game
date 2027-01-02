"""scripts/unity.py: Editor discovery, arguments, NUnit parsing, exit codes, with a fake Editor.

The real batchmode run takes minutes and needs a licensed Editor, so it is opt-in: HVGAME_UNITY_TESTS=1.
"""

import functools
import importlib.util
import itertools
import json
import os
import re
import struct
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
    if mode.startswith("build"):
        if value("-buildTarget") == "StandaloneLinux64":
            assert value("-executeMethod") == "HvGame.Editor.BuildScript.Linux"
            out = Path(value("-projectPath")) / "Builds" / "Linux"
            out.mkdir(parents=True)
            (out / "HvSafetyTrainer.x86_64").write_bytes(b"p" * 2_000_000)
            sys.exit(0)
        assert value("-executeMethod") == "HvGame.Editor.BuildScript.WebGL"
        if mode == "build-fail":
            Path(value("-logFile")).write_text("[BuildScript] WebGL build Failed with 1 error(s)\\nLICENSE secret\\n")
            sys.exit(1)
        out = Path(value("-projectPath")) / "Builds" / "WebGL"
        (out / "Build").mkdir(parents=True, exist_ok=True)
        (out / "index.html").write_bytes(b"x" * 1000)
        (out / "Build" / "WebGL.wasm.unityweb").write_bytes(b"w" * 3_000_000)
        (out / "Build" / "WebGL.data.unityweb").write_bytes(b"d" * 1_500_000)
        sys.exit(0)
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

    def make(mode: str, xml: str = NUNIT_PASS, timeout: float = 60, max_mb: float = 40):
        (tmp_path / "mode.txt").write_text(mode, encoding="utf-8")
        (tmp_path / "results.xml").write_text(xml, encoding="utf-8")
        ctx = unity.Context(
            editor=[sys.executable, str(editor)],
            project=tmp_path / "project",
            logs=tmp_path / "Logs",
            timeout=timeout,
            max_mb=max_mb,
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


def test_build_command_arguments(tmp_path):
    command = unity.build_command(["Unity.exe"], tmp_path / "unity", tmp_path / "b.log")
    pairs = dict(itertools.pairwise(command))
    assert pairs["-executeMethod"] == "HvGame.Editor.BuildScript.WebGL"
    assert pairs["-buildTarget"] == "WebGL"
    assert "-batchmode" in command and "-nographics" in command and "-quit" in command


def test_build_targets_match_the_build_script(tmp_path):
    script = (SCRIPTS.parent / "unity" / "Assets" / "Editor" / "BuildScript.cs").read_text(encoding="utf-8")
    for name, spec in unity.TARGETS.items():
        pairs = dict(itertools.pairwise(unity.build_command(["Unity"], tmp_path, tmp_path / "b.log", name)))
        assert pairs["-buildTarget"] == spec.unity
        assert pairs["-executeMethod"] == spec.method
        assert f"public static void {spec.method.rsplit('.', 1)[1]}() =>" in script
        assert spec.output.removesuffix("/index.html") in script
        assert f"BuildTarget.{spec.unity}" in script


def test_desktop_build_prints_the_player_and_has_no_budget(fake, capsys):
    ctx, exported = fake("build", max_mb=1)
    assert unity.command_build(ctx, "linux") == unity.OK
    assert exported == [True]
    assert "whole folder 2.00 MB" in capsys.readouterr().out
    assert (ctx.logs / "build-linux.log").is_file()


GOOD_RUN = """Mono path[0] = 'x'
[Boot] seed 42, release v2.0: C06 C01 E04 C11 C05 C07
[Boot] not built yet: C06 C11 C05 C07
[Game] run: C06 C01 E04 C11 C05 C07
[Smoke] passed
[Desktop] quit
"""


def test_smoke_accepts_the_python_draw():
    assert unity.check_smoke(GOOD_RUN, 42, "v2.0") == []
    whole = GOOD_RUN.replace("release v2.0: C06 C01 E04 C11 C05 C07", "whole pool: C08 C06 E04 C11 C10 C02")
    assert unity.check_smoke(whole, 42, "") == []


@pytest.mark.parametrize(
    ("old", "new", "problem"),
    [
        ("[Boot] seed 42, release v2.0: C06 C01", "[Boot] seed 42, release v2.0: C01 C06", "differs from Python"),
        ("release v2.0:", "v2.0.0 slice:", "differs from Python"),
        ("[Boot] seed", "[Boot] sd", "no '[Boot] seed' line"),
        ("[Game] run:", "[Game]", "no '[Game] run:' line"),
        ("[Smoke] passed", "[Smoke] FAILED: the route clock stands still", "route clock stands still"),
        ("[Desktop] quit", "NullReferenceException: Object reference not set", "NullReferenceException"),
        ("[Desktop] quit", "Caught fatal signal - signo:11", "fatal signal"),
    ],
)
def test_smoke_finds_problems(old, new, problem):
    assert old in GOOD_RUN
    assert any(problem in p for p in unity.check_smoke(GOOD_RUN.replace(old, new), 42, "v2.0"))


FAKE_PLAYER = """
import os, sys, time
args = sys.argv[1:]
assert "-batchmode" in args and "-nographics" in args and "--smoke" in args and "--seed=42" in args
assert not any(a.startswith("--release") for a in args)
open(args[args.index("-logFile") + 1], "w").write(os.environ["PLAYER_LOG"])
print("on the console")
time.sleep(float(os.environ["PLAYER_SLEEP"]))
sys.exit(int(os.environ["PLAYER_EXIT"]))
"""


@pytest.mark.parametrize(
    ("log", "exit_code", "sleep", "want"),
    [
        (GOOD_RUN, "0", "0", unity.OK),
        (GOOD_RUN, "139", "0", unity.FAILED),
        ("", "0", "0", unity.FAILED),
        (GOOD_RUN, "0", "60", unity.TIMEOUT),
    ],
)
def test_smoke_runs_the_player(tmp_path, monkeypatch, capsys, log, exit_code, sleep, want):
    player = tmp_path / "player.py"
    player.write_text(FAKE_PLAYER, encoding="utf-8")
    for name, value in {"PLAYER_LOG": log, "PLAYER_EXIT": exit_code, "PLAYER_SLEEP": sleep}.items():
        monkeypatch.setenv(name, value)
    timeout = 5 if want == unity.TIMEOUT else 60
    assert unity.command_smoke([sys.executable, str(player)], 42, "v2.0", timeout) == want
    assert log in capsys.readouterr().out


def test_smoke_needs_a_player(tmp_path):
    assert unity.main(["smoke", str(tmp_path / "none")], env={}) == unity.FAILED
    assert unity.main(["smoke", "x"], env={"HVGAME_UNITY_SMOKE_S": "0"}) == unity.USAGE


FAKE_PICTURES = """
import os, struct, sys
args = sys.argv[1:]
assert ("-batchmode" in args) != ("-screen-fullscreen" in args) and "-nographics" not in args
folder = next(a for a in args if a.startswith("--shots="))[8:]
png = b"\\x89PNG\\r\\n\\x1a\\n" + struct.pack(">I4sII", 13, b"IHDR", int(os.environ["WIDTH"]), 1080)
open(os.path.join(folder, os.environ.get("PICTURE", "start.png")), "wb").write(png)
open(args[args.index("-logFile") + 1], "w").write(os.environ["PLAYER_LOG"])
"""


@pytest.mark.parametrize(
    ("window", "width", "shots", "want"),
    [
        (False, "1920", "[Shots] start.png\n[Shots] passed", unity.OK),
        (True, "1920", "[Shots] start.png\n[Shots] passed", unity.OK),
        (False, "1280", "[Shots] start.png\n[Shots] passed", unity.FAILED),
        (False, "1920", "[Shots] start.png\n[Shots] portal.png\n[Shots] passed", unity.FAILED),
        (False, "1920", "[Shots] passed", unity.FAILED),
        (False, "1920", "[Shots] start.png\n[Shots] FAILED: no graphics device", unity.FAILED),
    ],
)
def test_shots_checks_every_picture(tmp_path, monkeypatch, window, width, shots, want):
    player = tmp_path / "player.py"
    player.write_text(FAKE_PICTURES, encoding="utf-8")
    monkeypatch.setenv("PLAYER_LOG", GOOD_RUN.replace("[Smoke] passed", shots))
    monkeypatch.setenv("WIDTH", width)
    folder = tmp_path / "new" / "shots"
    assert unity.command_shots([sys.executable, str(player)], folder, 42, "v2.0", window, 60) == want


@pytest.mark.parametrize(
    ("picture", "width", "want"),
    [
        ("heat-portal.png", 1209, unity.OK),
        ("heat-portal.png", 1920, unity.FAILED),
        ("portal.png", 1209, unity.FAILED),
    ],
)
def test_the_heat_pictures_have_the_shape_of_the_viewfinder(tmp_path, monkeypatch, picture, width, want):
    player = tmp_path / "player.py"
    player.write_text(FAKE_PICTURES, encoding="utf-8")
    monkeypatch.setenv("PLAYER_LOG", GOOD_RUN.replace("[Smoke] passed", f"[Shots] {picture}\n[Shots] passed"))
    monkeypatch.setenv("WIDTH", str(width))
    monkeypatch.setenv("PICTURE", picture)
    assert unity.command_shots([sys.executable, str(player)], tmp_path / "shots", 42, "v2.0", False, 60) == want


def test_shots_waits_for_lines_the_game_logs():
    scripts = SCRIPTS.parent / "unity" / "Assets" / "Scripts" / "Shots"
    source = (scripts / "SceneShots.cs").read_text(encoding="utf-8")
    assert 'PassedLine = "[Shots] passed"' in source and 'FailedPrefix = "[Shots] FAILED: "' in source
    assert 'Option = "--shots="' in source and '$"[Shots] {name}.png"' in source
    plan = (scripts / "ShotPlan.cs").read_text(encoding="utf-8")
    assert "Width = {}, Height = {}".format(*unity.SHOT_SIZE) in plan
    assert "PanelWidth = {}, PanelHeight = {}".format(*unity.PANEL_SHOT_SIZE) in plan
    models = scripts.parent / "Ui" / "Desktop" / "Models"
    finder = (models / "ViewfinderModel.cs").read_text(encoding="utf-8")
    width, height = (int(re.search(rf"const int {name} = (\d+);", finder)[1]) for name in ("Width", "Height"))
    assert "ImageWidth = Width - (int)Math.Round(Width * 0.16)" in finder
    shape = width - round(width * 0.16)
    assert unity.HEAT_SHOT_SIZE == (unity.SHOT_SIZE[1] * shape // height, unity.SHOT_SIZE[1])


GOOD_PLAY = GOOD_RUN.replace(
    "[Smoke] passed",
    """[Play] walked 3.30 m in 1.5 s with W held, from (0.00, 8.50) to (-2.52, 6.36)
[Play] click fallback: summary-continue: the panels have no size; pressed the button directly
[Play] input: 28 steps, 14 by aim and E/X, 0 aim fallbacks, 19 teleports
[Play] report: 100% (pass 80%), passed True, 6 of 6 done, lives 3/3, outages 0, game over False, time up False
[Play] click fallbacks: 1
[Play] passed""",
)

CLICKED = GOOD_PLAY.replace("click fallbacks: 1", "click fallbacks: 0")

FAKE_BOT = """
import os, struct, sys, time
args = sys.argv[1:]
assert "-batchmode" in args and "--seed=42" in args and "--release=v2.0" in args
folder = next(a for a in args if a.startswith("--playthrough="))[14:]
assert ("-nographics" in args) == (not os.environ["PICTURES"])
png = b"\\x89PNG\\r\\n\\x1a\\n" + struct.pack(">I4sII", 13, b"IHDR", int(os.environ["WIDTH"]), 720)
for name in os.environ["PICTURES"].split():
    open(os.path.join(folder, name), "wb").write(png)
open(args[args.index("-logFile") + 1], "w").write(os.environ["PLAYER_LOG"])
time.sleep(float(os.environ["PLAYER_SLEEP"]))
sys.exit(int(os.environ["PLAYER_EXIT"]))
"""


@pytest.fixture
def bot(tmp_path, monkeypatch):
    player = tmp_path / "player.py"
    player.write_text(FAKE_BOT, encoding="utf-8")

    def play(log=GOOD_PLAY, pictures=(), width=1280, exit_code=0, sleep=0, shots=None, timeout=60):
        monkeypatch.setenv("PLAYER_LOG", log)
        monkeypatch.setenv("PICTURES", " ".join(pictures))
        monkeypatch.setenv("WIDTH", str(width))
        monkeypatch.setenv("PLAYER_EXIT", str(exit_code))
        monkeypatch.setenv("PLAYER_SLEEP", str(sleep))
        return unity.command_playthrough([sys.executable, str(player)], shots, 42, "v2.0", timeout)

    return play


@pytest.mark.parametrize(
    ("old", "new", "problem"),
    [
        ("walked 3.30 m", "walked 0.29 m", "walked 0.29 m with W held"),
        ("[Play] walked", "[Play] stood", "no '[Play] walked' line"),
        ("passed True", "passed False", "not passed"),
        ("6 of 6 done", "5 of 6 done", "5 of 6"),
        ("lives 3/3", "lives 2/3", "not one of all lives and no outage"),
        ("outages 0", "outages 1", "not one of all lives and no outage"),
        (", 0 aim fallbacks", ", 40 aim fallbacks", "40 aim fallbacks"),
        ("[Play] input:", "[Play] in:", "counts the aim fallbacks"),
        ("[Play] click fallbacks:", "[Play] clicks:", "counts the click fallbacks"),
        ("game over False", "game over True", "game over"),
        ("[Play] report", "[Play] summary", "no '[Play] report' line"),
        ("[Play] passed", "[Play] stopped", "no '[Play] passed' line"),
        ("[Play] passed", "[Play] FAILED: no button\n[Play] passed", "[Play] FAILED: no button"),
        ("[Play] walked", "NullReferenceException: x\n[Play] walked", "NullReferenceException"),
        ("[Boot] seed 42", "[Boot] seed 41", "differs from Python's"),
    ],
)
def test_playthrough_finds_problems_in_the_log(bot, capsys, old, new, problem):
    assert old in GOOD_PLAY
    assert bot(GOOD_PLAY.replace(old, new)) == unity.FAILED
    assert problem in capsys.readouterr().err


def test_playthrough_without_pictures(bot, capsys):
    assert bot() == unity.OK
    assert "unity playthrough: passed (seed 42, release v2.0)" in capsys.readouterr().out
    assert bot(exit_code=1) == unity.FAILED
    assert bot(sleep=30, timeout=1) == unity.TIMEOUT


def test_playthrough_checks_the_pictures(bot, tmp_path, capsys):
    shots = tmp_path / "new" / "shots"
    every = unity.PLAY_SHOTS
    assert len(every) == 8
    assert bot(shots=shots, pictures=every) == unity.FAILED  # with a graphics card every click must reach its button
    assert "1 click fallbacks" in capsys.readouterr().err
    bot = functools.partial(bot, CLICKED)
    assert bot(shots=shots, pictures=every) == unity.OK
    assert bot(shots=shots, pictures=every, width=640) == unity.FAILED
    assert "01-start.png: 640 x 720" in capsys.readouterr().err
    assert bot(shots=shots, pictures=every[1:]) == unity.FAILED  # the last run's picture does not count
    assert "01-start.png: missing" in capsys.readouterr().err
    named = CLICKED + "[Play] picture 07-task-panel.png\n"
    assert bot.func(named, shots=shots, pictures=every) == unity.FAILED  # said to be saved, but not there
    assert "07-task-panel.png: missing" in capsys.readouterr().err


def test_playthrough_in_the_headset(bot, tmp_path, capsys):
    """T-550: the same checks for the run that ``--headset`` plays, with the pictures of both eyes and of the middle."""
    command = unity.playthrough_command(["game"], tmp_path / "log", None, 7, "", headset=True)
    assert command[-1] == "--headset" and "--headset" not in unity.playthrough_command(["game"], tmp_path, None, 7, "")
    problem = "no '[Play] in the headset' line: the game at a screen was played"
    assert unity.check_playthrough(CLICKED, None, 42, "v2.0", headset=True) == [problem]
    assert unity.check_playthrough(CLICKED + "[Play] in the headset\n", None, 42, "v2.0", headset=True) == []
    assert unity.play_shot_size("01-start.png", headset=False) == unity.PLAY_SHOT_SIZE
    node = (SCRIPTS.parent / "unity/Assets/Scripts/Desktop/HeadsetPlaythrough.cs").read_text(encoding="utf-8")
    both, near = unity.play_shot_size("at-C01.png", headset=True), unity.play_shot_size("at-C01-near.png", headset=True)
    assert both[0] == 2 * both[1] and f"EyePixels = {both[1]}," in node
    assert near[0] == near[1] and f"NearPixels = {near[0]}," in node
    assert 'Option = "--headset"' in node


def test_the_cost_of_a_picture_in_the_headset():
    line = "[Play] cost {}: {} draw calls, {} triangles; counted {} and {}; panels {} and 9000; the worst of 16 views\n"
    good = line.format("C01", 150, 90000, 160, 80000, 60) + line.format("grid-end", 300, 1, 290, 900000, 99)
    assert unity.check_cost(good) == []
    assert unity.check_cost("") != []
    assert "C01: 401 draw calls" in unity.check_cost(line.format("C01", 150, 1, 341, 1, 60))[0]
    assert unity.check_cost(line.format("C01", 1, 1_295_000, 1, 1, 1)) != []
    shadows = "[Play] shadows: {} % of the ground, 117 draw calls, once\n"
    assert unity.check_cost(good + shadows.format("9.4")) == []
    for share in ("0.0", "98.7"):
        assert unity.check_cost(good + shadows.format(share)) == [f"{share} % of the ground lies in shadow"]


def test_what_the_pictures_in_the_headset_show():
    line = (
        "[Play] picture {0}\n[Play] look {0}: {1} eyes, {2} colours, most common {3} %, "
        "the eyes differ in {4} %, 0.8 % not ready\n"
    )
    free = "[Play] free: message and prompt in at-C01\n"
    both, near = (
        line.format("at-C01.png", 2, 5321, "12.3", "40.1"),
        line.format("at-C01-near.png", 1, 1409, "47.0", "0.0"),
    )
    assert unity.check_looks(both + near + free + "[Play] picture sleeves-work.png\n") == []
    assert unity.check_looks(both + near) != []
    assert unity.check_looks("[Play] picture 02-walk.png\n" + free) == ["02-walk.png: nobody looked at it"]
    assert "empty" in unity.check_looks(line.format("a.png", 2, 1, "12.3", "40.1") + free)[0]
    assert "empty" in unity.check_looks(line.format("a-near.png", 1, 900, "98.0", "0.0") + free)[0]
    assert unity.check_looks(line.format("a.png", 2, 900, "9.0", "0.2") + free) == ["a.png: both eyes see the same"]
    assert "not ready" in unity.check_looks(both.replace("0.8 %", "3.6 %") + free)[0]
    covered = "[Play] covered: target by the prompt in at-C02\n"
    assert unity.check_looks(both + free + covered) == ["covered: target by the prompt in at-C02"]


def test_the_pictures_for_both_eyes(tmp_path):
    line = "[Play] eyes {} 1600x800 {}: {} apart at (3, 2), mean {}\n"
    header = struct.pack(">I4sII", 13, b"IHDR", 1600, 800)
    for name in unity.PLAY_SHOTS:
        (tmp_path / name).write_bytes(b"\x89PNG\r\n\x1a\n" + header)
    good = "".join(line.format(name, "SinglePassInstanced", "0.031", "0.412") for name in unity.PLAY_SHOTS)
    assert unity.check_eyes(good, tmp_path) == []
    assert "no headset" in unity.check_eyes("", tmp_path)[0]
    assert unity.check_eyes(good.replace("SinglePassInstanced", "MultiPass", 1), tmp_path) != []
    assert unity.check_eyes(good.replace("0.031", "0.300", 1), tmp_path) != []
    assert unity.check_eyes(good.replace("0.412", "0.001", 1), tmp_path) != []
    assert unity.check_eyes(good.split("\n", 1)[1], tmp_path) == [f"{unity.PLAY_SHOTS[0]}: no picture"]
    command = unity.playthrough_command(["game"], tmp_path / "log", tmp_path, 1, "", headset=True, both_eyes=True)
    assert "-batchmode" not in command and "--headset" in command


def test_a_play_through_in_a_window_of_a_usual_screen(tmp_path):
    """T-557: the panels are laid out at the scale of that window, and a layout without an end fails the run."""
    command = unity.playthrough_command(["game"], tmp_path / "log", None, 42, "", window=(1366, 768))
    assert "-batchmode" not in command and "-nographics" not in command and "--quality=low" in command
    assert (
        command[command.index("-screen-width") + 1] == "1366" and command[command.index("-screen-height") + 1] == "768"
    )
    lists = (
        "[Play] list weather on the start screen: below its field\n"
        "[Play] list resolution on the pause screen: above its field\n"
    )
    line = lists + "[Display] quit: window {}, 3D 752x480 (fixed), quality low; 25.2 fps\n"
    assert unity.check_window(line.format("1366x768"), (1366, 768)) == []
    assert unity.check_window(line.format("752x480"), (1366, 768)) == ["the window was 752 x 480, not 1366 x 768"]
    assert unity.check_window(line.format("1366x768").replace("above", "below"), (1366, 768)) == [
        "no list was opened: above"
    ]
    assert unity.check_window(lists, (1366, 768)) == ["the window was not measured, not 1366 x 768"]
    assert unity.check_window("", None) == []
    assert unity.build_parser().parse_args(["playthrough", "game", "--window", "1366x768"]).window == (1366, 768)
    with pytest.raises(SystemExit):
        unity.build_parser().parse_args(["playthrough", "game", "--window", "large"])
    endless = "Layout update failed to stabilize: the layout of the panel changes in every round"
    assert unity.check_playthrough(f"{CLICKED}{endless}\n", None, 42, "v2.0") == [f"error in the log: {endless}"]


@pytest.mark.parametrize("passed", ["[Smoke] passed", "[Shots] passed", "[Play] passed"])
def test_an_error_the_game_logs_fails_every_scripted_run(tmp_path, passed):
    # Unity writes the text of Debug.LogError as it is; ScriptedErrors.cs repeats it with the prefix.
    text = "[Scene] material Resources/Scene/Surface is missing"
    good = {"[Play] passed": CLICKED}.get(passed, GOOD_RUN.replace("[Smoke] passed", f"[Shots] a.png\n{passed}"))

    def check(log):
        if passed == "[Smoke] passed":
            return unity.check_smoke(log, 42, "v2.0")
        if passed == "[Shots] passed":
            header = struct.pack(">I4sII", 13, b"IHDR", *unity.SHOT_SIZE)
            (tmp_path / "a.png").write_bytes(b"\x89PNG\r\n\x1a\n" + header)
            return unity.check_shots(log, tmp_path, 42, "v2.0")
        return unity.check_playthrough(log, None, 42, "v2.0")

    assert check(good) == []
    log = good.replace(passed, f"{text}\n[Error] {text}\n{passed}")
    assert check(log) == [f"error in the log: [Error] {text}"]


def test_the_game_marks_its_errors_in_scripted_runs():
    scripts = SCRIPTS.parent / "unity" / "Assets" / "Scripts"
    assert 'ErrorPrefix = "[Error] "' in (scripts / "Run" / "ScriptedRun.cs").read_text(encoding="utf-8")
    source = (scripts / "Desktop" / "ScriptedErrors.cs").read_text(encoding="utf-8")
    assert "logMessageReceivedThreaded += Mark" in source and "ScriptedRun.Is(" in source
    assert "Debug.Log(ScriptedRun.ErrorLine(text))" in source
    assert all(f"type == LogType.{kind}" in source for kind in ("Error", "Assert", "Exception"))


def test_a_scripted_player_gets_a_copy_of_the_preferences(tmp_path):
    settings = (SCRIPTS.parent / "unity/ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8")
    assert f"productName: {unity.PRODUCT}\n" in settings
    prefs = tmp_path / ".config" / "unity3d" / "Someone" / unity.PRODUCT / "prefs"
    prefs.parent.mkdir(parents=True)
    prefs.write_text("mine", encoding="utf-8")
    env = unity.own_preferences(tmp_path / "copy", {"HOME": str(tmp_path), "A": "b"}, "linux")
    assert env == {"HOME": str(tmp_path), "A": "b", "XDG_CONFIG_HOME": str(tmp_path / "copy")}
    copy = tmp_path / "copy" / "unity3d" / "Someone" / unity.PRODUCT / "prefs"
    copy.write_text(copy.read_text(encoding="utf-8") + " changed", encoding="utf-8")
    assert (copy.read_text(encoding="utf-8"), prefs.read_text(encoding="utf-8")) == ("mine changed", "mine")
    assert unity.own_preferences(tmp_path / "new", {"A": "b"}, "win32") == {"A": "b"}


@pytest.mark.skipif(not sys.platform.startswith("linux"), reason="the preferences are files only on Linux")
def test_every_scripted_run_uses_the_copy(tmp_path, monkeypatch, capsys):
    monkeypatch.setenv("XDG_CONFIG_HOME", str(tmp_path))
    code = "import os; print('at', os.environ['XDG_CONFIG_HOME'])"
    assert unity.run_player("x", [], lambda log: [sys.executable, "-c", code], 60, lambda output: [], "") == unity.OK
    out = capsys.readouterr().out
    assert "\nat " in f"\n{out}" and f"at {tmp_path}\n" not in out


def test_only_the_settings_store_uses_the_players_preferences():
    # Any other access would go past the store of a scripted run.
    scripts = SCRIPTS.parent / "unity" / "Assets" / "Scripts"
    users = [p.name for p in scripts.rglob("*.cs") if re.search(r"\bPlayerPrefs\.", p.read_text(encoding="utf-8"))]
    assert users == ["DesktopSettings.cs"]
    # The automatic 3D resolution of one run says nothing about the next one (T-501).
    display = (scripts / "Ui" / "Desktop" / "DesktopDisplay.cs").read_text(encoding="utf-8")
    assert not re.search(r"DesktopSettings\.", display)


def test_the_rims_on_the_ground_are_those_of_the_pure_list():
    # SceneRun.Shaded leaves the casualty out (AtmosphereTests); the view must not make a list of its own (T-499).
    scene = SCRIPTS.parent / "unity" / "Assets" / "Scripts" / "Scene"
    atmosphere = (scene / "SceneAtmosphere.cs").read_text(encoding="utf-8")
    assert re.findall(r"ContactRim\.Mesh\(.*", atmosphere) == ["ContactRim.Mesh(run.Shaded());"]


def test_main_playthrough(monkeypatch, tmp_path):
    calls = []
    monkeypatch.setattr(unity, "command_playthrough", lambda *args: calls.append(args) or unity.OK)
    assert unity.main(["playthrough", "p", "--seed", "7", "--release=", "--shots", str(tmp_path)], {}) == unity.OK
    assert unity.main(["playthrough", "p"], {"HVGAME_UNITY_PLAY_S": "5"}) == unity.OK
    assert unity.main(["playthrough", "p", "--headset"], {}) == unity.OK
    assert unity.main(["playthrough", "p", "--window", "1920x1080"], {}) == unity.OK
    player = [str(Path("p").resolve())]
    assert calls == [
        (player, tmp_path, 7, "", unity.DEFAULT_PLAY_TIMEOUT_S, False, False, None),
        (player, None, 42, "v2.0", 5, False, False, None),
        (player, None, 42, "v2.0", unity.DEFAULT_HEADSET_TIMEOUT_S, True, False, None),
        (player, None, 42, "v2.0", unity.DEFAULT_WINDOW_TIMEOUT_S, False, False, (1920, 1080)),
    ]


def test_weather_and_order_reach_the_player(monkeypatch, tmp_path):
    calls = []
    for name in ("smoke", "shots", "playthrough"):
        monkeypatch.setattr(unity, f"command_{name}", lambda player, *_: calls.append(player[1:]) or unity.OK)
    assert unity.main(["smoke", "p", "--weather=snow"], {}) == unity.OK
    assert unity.main(["shots", "p", str(tmp_path), "--weather="], {}) == unity.OK
    assert unity.main(["playthrough", "p", "--weather", "haze", "--order", "free"], {}) == unity.OK
    assert calls == [["--weather=snow"], ["--weather="], ["--weather=haze", "--order=free"]]


def test_pool_views_begin_with_the_first_run_of_the_plan(monkeypatch, tmp_path):
    calls = []
    monkeypatch.setattr(unity, "command_shots", lambda player, *rest: calls.append((player[1:], *rest[:3])) or unity.OK)
    assert unity.main(["shots", "p", str(tmp_path), "--pool-views"], {}) == unity.OK
    assert calls == [(["--pool-views"], tmp_path, 1, "")]
    plan = (unity.PROJECT / "Assets" / "Scripts" / "Shots" / "ShotPlan.cs").read_text(encoding="utf-8")
    runner = (unity.PROJECT / "Assets" / "Scripts" / "Shots" / "SceneShots.cs").read_text(encoding="utf-8")
    assert "PoolSeeds = new long[] { 1," in plan and 'PoolOption = "--pool-views"' in runner


def test_playthrough_waits_for_lines_the_game_logs():
    scripts = SCRIPTS.parent / "unity" / "Assets" / "Scripts"
    node = (scripts / "Desktop" / "DesktopPlaythrough.cs").read_text(encoding="utf-8")
    assert 'PassedLine = "[Play] passed"' in node and 'FailedPrefix = "[Play] FAILED: "' in node
    assert "Width = {}, Height = {}".format(*unity.PLAY_SHOT_SIZE) in node and '$"[Play] picture {name}.png{' in node
    limit = float(node.split("LimitSeconds = ")[1].split("f;")[0])
    assert limit < unity.DEFAULT_PLAY_TIMEOUT_S
    assert float(node.split("WindowLimitSeconds = ")[1].split("f;")[0]) < unity.DEFAULT_WINDOW_TIMEOUT_S
    assert 'PlaythroughOption = "--playthrough"' in (scripts / "Run" / "ScriptedRun.cs").read_text(encoding="utf-8")
    pure = (scripts / "Run" / "Playthrough.cs").read_text(encoding="utf-8")
    assert "[Play] walked {" in pure and "[Play] report: {" in pure
    for name in unity.REQUIRED_SHOTS:
        assert f'"{name.removesuffix(".png")}"' in pure, name


def test_every_scripted_run_is_known_as_one():
    # Such a run stores no settings and looks the same everywhere (ScriptedRun.Is).
    scripts = SCRIPTS.parent / "unity" / "Assets" / "Scripts"
    known = (scripts / "Run" / "ScriptedRun.cs").read_text(encoding="utf-8")
    for file in ("Desktop/DesktopApp.cs", "Ui/Desktop/DesktopBenchmark.cs", "Shots/SceneShots.cs"):
        source = (scripts / file).read_text(encoding="utf-8")
        options = re.findall(r'const string (?:Smoke)?Option = "(--\w+)=?"', source)
        assert options and all(f'"{option}"' in known for option in options), file
    for user in ("DesktopSettings.cs", "DesktopDisplay.cs"):
        assert "ScriptedRun." in (scripts / "Ui" / "Desktop" / user).read_text(encoding="utf-8")


def test_smoke_waits_for_lines_the_game_logs():
    scripts = SCRIPTS.parent / "unity" / "Assets" / "Scripts"
    boot = (scripts / "Boot" / "Boot.cs").read_text(encoding="utf-8")
    assert "[Boot] seed {result.Options!.Seed}, {result.Options.SourceName}: {" in boot
    smoke = (scripts / "Desktop" / "DesktopSmoke.cs").read_text(encoding="utf-8")
    assert 'PassedLine = "[Smoke] passed"' in smoke and 'FailedPrefix = "[Smoke] FAILED: "' in smoke
    app = (scripts / "Desktop" / "DesktopApp.cs").read_text(encoding="utf-8")
    assert 'SmokeOption = "--smoke"' in app
    options = (scripts / "Boot" / "RunOptions.cs").read_text(encoding="utf-8")
    assert f'DefaultRelease = "{unity.DEFAULT_RELEASE}"' in options


def test_build_prints_size_within_budget(fake, capsys):
    ctx, exported = fake("build")
    assert unity.command_build(ctx) == unity.OK
    out = capsys.readouterr().out
    assert exported == [True]
    assert "Build/WebGL.wasm.unityweb" in out
    assert "Download (Build/, compressed): 4.50 MB; whole folder: 4.50 MB" in out
    assert "Within the budget of 40 MB" in out


def test_build_above_budget_fails(fake, capsys):
    ctx, _ = fake("build", max_mb=4)
    assert unity.command_build(ctx) == unity.TOO_LARGE
    assert "above the budget of 4 MB" in capsys.readouterr().err


def test_failed_build_exits_seven_without_licence_lines(fake, capsys):
    ctx, _ = fake("build-fail")
    assert unity.command_build(ctx) == unity.BUILD_FAILED
    err = capsys.readouterr().err
    assert "[BuildScript] WebGL build Failed" in err
    assert "LICENSE" not in err


def test_size_command_checks_an_existing_build(tmp_path, capsys):
    (tmp_path / "Build").mkdir()
    (tmp_path / "Build" / "WebGL.wasm.unityweb").write_bytes(b"w" * 2_000_000)
    assert unity.main(["size", str(tmp_path)], env={}) == unity.OK
    assert "Download (Build/, compressed): 2.00 MB" in capsys.readouterr().out
    assert unity.main(["size", str(tmp_path)], env={"HVGAME_WEBGL_MAX_MB": "1"}) == unity.TOO_LARGE
    assert unity.main(["size", str(tmp_path / "none")], env={}) == unity.BUILD_FAILED


def test_build_size_counts_the_build_folder(tmp_path):
    (tmp_path / "Build").mkdir()
    (tmp_path / "Build" / "a.unityweb").write_bytes(b"1234")
    (tmp_path / "index.html").write_bytes(b"12")
    size = unity.build_size(tmp_path)
    assert (size.download, size.total) == (4, 6)
    assert size.files == (("Build/a.unityweb", 4), ("index.html", 2))


@pytest.mark.parametrize(("text", "expected"), [("", 40.0), ("12.5", 12.5)])
def test_max_megabytes(text, expected):
    assert unity.max_megabytes({"HVGAME_WEBGL_MAX_MB": text}) == expected


@pytest.mark.parametrize("text", ["x", "0"])
def test_max_megabytes_rejects_bad_values(text):
    with pytest.raises(unity.RunnerError) as error:
        unity.max_megabytes({"HVGAME_WEBGL_MAX_MB": text})
    assert error.value.code == unity.USAGE


def test_main_build_uses_the_budget(monkeypatch, tmp_path):
    exe = tmp_path / "Unity.exe"
    exe.write_text("", encoding="utf-8")
    seen = {}
    monkeypatch.setattr(unity, "project_locked", lambda project: False)
    monkeypatch.setattr(unity, "command_build", lambda ctx, target: seen.update(max_mb=ctx.max_mb, timeout=ctx.timeout))
    env = {"HVGAME_UNITY": str(exe), "HVGAME_WEBGL_MAX_MB": "25"}
    assert unity.main(["build"], env=env) is None  # the fake command returns None
    assert seen == {"max_mb": 25.0, "timeout": unity.DEFAULT_BUILD_TIMEOUT_S}  # builds get the longer default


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


def test_project_locked_when_the_editor_holds_the_file(tmp_path, monkeypatch):
    lock = tmp_path / "unity" / "Temp" / "UnityLockfile"
    lock.parent.mkdir(parents=True)
    lock.write_text("", encoding="utf-8")
    real_open = Path.open

    def held(self, *args, **kwargs):
        if self == lock:
            raise PermissionError(13, "The process cannot access the file", str(self))
        return real_open(self, *args, **kwargs)

    monkeypatch.setattr(Path, "open", held)
    assert unity.project_locked(tmp_path / "unity")


def test_ctrl_c_stops_the_editor_and_re_raises(monkeypatch):
    class Process:
        pid = 4242

        def wait(self, timeout=None):
            raise KeyboardInterrupt

    killed = []
    monkeypatch.setattr(unity.subprocess, "Popen", lambda *a, **k: Process())
    monkeypatch.setattr(unity, "kill_tree", lambda process: killed.append(process.pid))
    with pytest.raises(KeyboardInterrupt):
        unity.run_unity(["Unity.exe"], timeout=10)
    assert killed == [4242]


def test_default_platform_is_editmode():
    assert unity.build_parser().parse_args(["test"]).platform == "editmode"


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
