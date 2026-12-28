"""Tool check script: version parsing, one tool with injected which/run, table and exit code."""

import importlib.util
import sys
from pathlib import Path

import pytest

_SPEC = importlib.util.spec_from_file_location("check_tools", Path(__file__).parents[1] / "scripts" / "check_tools.py")
check_tools = importlib.util.module_from_spec(_SPEC)
sys.modules["check_tools"] = check_tools
_SPEC.loader.exec_module(check_tools)


@pytest.mark.parametrize(
    ("text", "expected"),
    [
        ("git version 2.45.1.windows.1", (2, 45, 1)),
        ("uv 0.13.3 (502f93ca6 2026-10-19 x86_64-pc-windows-msvc)", (0, 13, 3)),
        ("Python 3.12.1", (3, 12, 1)),
        ("v24.24.0", (24, 24, 0)),
        ("gh version 2.106.0 (2026-11-25)\nhttps://github.com/cli/cli/releases/tag/v2.106.0", (2, 106, 0)),
        ("tool 1.2", (1, 2)),
        ("git-lfs/3.5.1 (GitHub; windows amd64)", (3, 5, 1)),
        ("6000.7.1f1", (6000, 7, 1)),
        ("no version here", None),
        ("", None),
    ],
)
def test_parse_version(text, expected):
    assert check_tools.parse_version(text) == expected


def test_format_version():
    assert check_tools.format_version((3, 12, 1)) == "3.12.1"
    assert check_tools.format_version(None) == "?"


def _fake(paths: dict[str, str], outputs: dict[str, str]):
    calls = []

    def which(command):
        return paths.get(command)

    def run(command):
        calls.append(list(command))
        return outputs.get(command[0], "")

    return which, run, calls


def test_check_tool_found_and_new_enough():
    tool = check_tools.Tool("python", ("python", "python3"), True, "x", (3, 12))
    which, run, calls = _fake({"python3": "/usr/bin/python3"}, {"/usr/bin/python3": "Python 3.12.4"})
    result = check_tools.check_tool(tool, which, run)
    assert result.found and result.ok and result.status == "ok"
    assert result.version == (3, 12, 4)
    assert calls == [["/usr/bin/python3", "--version"]]  # falls back to the second command name


def test_check_tool_too_old():
    tool = check_tools.Tool("python", ("python",), True, "x", (3, 12))
    which, run, _ = _fake({"python": "py"}, {"py": "Python 3.11.9"})
    result = check_tools.check_tool(tool, which, run)
    assert result.found and not result.ok and result.status == "too old"


def test_check_tool_unknown_version_with_minimum_is_not_ok():
    tool = check_tools.Tool("uv", ("uv",), True, "x", (0, 13))
    which, run, _ = _fake({"uv": "uv"}, {})
    assert check_tools.check_tool(tool, which, run).status == "too old"


def test_check_tool_without_minimum_only_needs_to_exist():
    tool = check_tools.Tool("git", ("git",), True, "x")
    which, run, _ = _fake({"git": "git"}, {})
    assert check_tools.check_tool(tool, which, run).ok


def test_check_tool_missing():
    tool = check_tools.Tool("gh", ("gh",), False, "x")
    which, run, calls = _fake({}, {})
    result = check_tools.check_tool(tool, which, run)
    assert not result.found and result.status == "missing" and result.version is None
    assert calls == []


def test_format_table_lists_every_tool():
    results = [
        check_tools.Result(check_tools.Tool("git", ("git",), True, "version control"), "git", (2, 45, 1)),
        check_tools.Result(check_tools.Tool("gh", ("gh",), False, "GitHub CLI"), None, None),
    ]
    table = check_tools.format_table(results).splitlines()
    assert table[0].split()[:5] == ["Tool", "Needed", "Status", "Version", "Minimum"]
    assert table[1].split()[:5] == ["git", "required", "ok", "2.45.1", "-"]
    assert table[2].split()[:4] == ["gh", "optional", "missing", "-"]


ALL_PRESENT = {
    "git": "git",
    "uv": "uv",
    "python": "python",
    "gh": "gh",
    "node": "node",
    "dotnet": "dotnet",
    "git-lfs": "git-lfs",
    "unity": "unity",
}
OUTPUTS = {
    "git": "git version 2.45.1",
    "uv": "uv 0.13.3",
    "python": "Python 3.12.1",
    "gh": "gh version 2.106.0",
    "node": "v22.11.0",
    "dotnet": "8.0.428 [D:\\dev-tools\\dotnet\\sdk]\n10.0.405 [D:\\dev-tools\\dotnet\\sdk]",
    "git-lfs": "git-lfs/3.5.1 (GitHub; windows amd64; go 1.21.7; git e237bb3a)",
    "unity": "1.4.0",
}


def _main(capsys, paths=ALL_PRESENT, outputs=OUTPUTS, editor_dirs=()):
    which, run, calls = _fake(paths, outputs)
    code = check_tools.main([], which, run, editor_dirs)
    return code, capsys.readouterr().out, calls


def test_main_all_present(capsys):
    code, out, _ = _main(capsys)
    assert code == 0
    assert "All required tools are installed." in out


def test_main_optional_missing_still_passes(capsys):
    paths = {k: v for k, v in ALL_PRESENT.items() if k not in ("gh", "node", "unity")}
    code, out, _ = _main(capsys, paths)
    assert code == 0
    assert "missing" in out


def test_main_required_missing_fails(capsys):
    code, out, _ = _main(capsys, {k: v for k, v in ALL_PRESENT.items() if k != "uv"})
    assert code == 1
    assert "required): uv" in out


def test_main_python_too_old_fails(capsys):
    code, out, _ = _main(capsys, outputs={**OUTPUTS, "python": "Python 3.11.2"})
    assert code == 1
    assert "python" in out.splitlines()[-1]


def test_main_lists_the_version_2_tools(capsys):
    _, out, calls = _main(capsys)
    rows = {line.split("  ")[0].strip(): line.split() for line in out.splitlines()[1:10] if line.strip()}
    assert rows["dotnet"][1:4] == ["required", "ok", "10.0.405"]
    assert rows["git-lfs"][1:4] == ["required", "ok", "3.5.1"]
    assert rows["unity"][1:4] == ["optional", "ok", "1.4.0"]
    assert "unity editor" in out
    assert ["dotnet", "--list-sdks"] in calls  # the SDK list, not the host's --version (which global.json can bend)


def test_dotnet_takes_the_newest_listed_sdk():
    tool = next(t for t in check_tools.TOOLS if t.name == "dotnet")
    listing = "2.1.511 [C:\\Program Files\\dotnet\\sdk]\n10.0.405 [C:\\Program Files\\dotnet\\sdk]\n"
    which, run, _ = _fake({"dotnet": "dotnet"}, {"dotnet": listing})
    result = check_tools.check_tool(tool, which, run)
    assert result.version == (10, 0, 405) and result.ok


def test_dotnet_8_alone_is_too_old():
    # The rules tests and the Godot game target net10.0 (T-291).
    tool = next(t for t in check_tools.TOOLS if t.name == "dotnet")
    which, run, _ = _fake({"dotnet": "dotnet"}, {"dotnet": "8.0.428 [D:\\dev-tools\\dotnet\\sdk]\n"})
    result = check_tools.check_tool(tool, which, run)
    assert result.version == (8, 0, 428) and not result.ok


def test_old_dotnet_first_on_path_is_too_old_with_hint(capsys):
    code, out, _ = _main(capsys, outputs={**OUTPUTS, "dotnet": "2.1.511 [C:\\Program Files\\dotnet\\sdk]"})
    assert code == 1
    assert "dotnet        required  too old  2.1.511" in out
    hint = next(line for line in out.splitlines() if line.startswith("- dotnet"))
    assert "D:\\dev-tools\\dotnet\\dotnet.exe" in hint and "T-202" in hint
    assert "required): dotnet" in out


def test_dotnet_without_sdks_is_too_old():
    tool = next(t for t in check_tools.TOOLS if t.name == "dotnet")
    which, run, _ = _fake({"dotnet": "dotnet"}, {"dotnet": ""})
    assert check_tools.check_tool(tool, which, run).status == "too old"


def test_missing_git_lfs_fails_with_hint(capsys):
    code, out, _ = _main(capsys, {k: v for k, v in ALL_PRESENT.items() if k != "git-lfs"})
    assert code == 1
    assert "git lfs install" in out


def _editor(root, version, webgl=True, exe="Editor/Unity.exe"):
    folder = root / version
    (folder / exe).parent.mkdir(parents=True, exist_ok=True)
    (folder / exe).write_text("")
    if webgl:
        (folder / "Editor" / "Data" / "PlaybackEngines" / "WebGLSupport").mkdir(parents=True)
    return folder


def test_unity_editor_with_webgl_is_ok(tmp_path):
    _editor(tmp_path, "6000.7.1f1")
    result = check_tools.check_unity_editor([tmp_path / "absent", tmp_path])
    assert result.ok and result.version == (6000, 7, 1) and result.status == "ok"
    assert result.path.endswith("Unity.exe")


def test_unity_editor_without_webgl_is_reported(tmp_path):
    _editor(tmp_path, "6000.7.1f1", webgl=False)
    result = check_tools.check_unity_editor([tmp_path])
    assert result.found and not result.ok and result.status == "no WebGL module"


def test_unity_editor_too_old_and_preference(tmp_path):
    _editor(tmp_path, "2022.3.10f1")
    assert check_tools.check_unity_editor([tmp_path]).status == "too old"
    _editor(tmp_path, "6000.8.0f1", webgl=False)
    _editor(tmp_path, "6000.7.1f1")
    result = check_tools.check_unity_editor([tmp_path])
    assert result.version == (6000, 7, 1) and result.ok  # a usable editor wins over a newer one without WebGL


def test_unity_editor_ignores_other_folders_and_reads_macos_layout(tmp_path):
    (tmp_path / "notes").mkdir()
    (tmp_path / "6000.7.0f1").mkdir()  # no executable inside
    mac = tmp_path / "6000.7.1f1"
    (mac / "Unity.app").mkdir(parents=True)
    (mac / "PlaybackEngines" / "WebGLSupport").mkdir(parents=True)
    result = check_tools.check_unity_editor([tmp_path])
    assert result.ok and result.version == (6000, 7, 1)


def test_unity_editor_missing_is_optional(capsys, tmp_path):
    code, out, _ = _main(capsys, editor_dirs=[tmp_path])
    assert code == 0
    assert "unity editor  optional  missing" in out
    assert "--module webgl" in out


def test_editor_roots_honour_the_environment(tmp_path):
    roots = check_tools.editor_roots({"UNITY_EDITORS_DIR": str(tmp_path)})
    assert roots[0] == tmp_path and len(roots) > 1
    assert check_tools.editor_roots({})[0] != tmp_path


def test_run_version_handles_missing_program():
    assert check_tools.run_version(["definitely-not-a-real-program-xyz", "--version"]) == ""


def test_run_version_reads_output():
    assert check_tools.parse_version(check_tools.run_version([sys.executable, "--version"])) >= (3, 12)
