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


ALL_PRESENT = {"git": "git", "uv": "uv", "python": "python", "gh": "gh", "node": "node"}
OUTPUTS = {
    "git": "git version 2.45.1",
    "uv": "uv 0.13.3",
    "python": "Python 3.12.1",
    "gh": "gh version 2.106.0",
    "node": "v22.11.0",
}


def test_main_all_present(capsys):
    which, run, _ = _fake(ALL_PRESENT, OUTPUTS)
    assert check_tools.main([], which, run) == 0
    assert "All required tools are installed." in capsys.readouterr().out


def test_main_optional_missing_still_passes(capsys):
    paths = {k: v for k, v in ALL_PRESENT.items() if k not in ("gh", "node")}
    which, run, _ = _fake(paths, OUTPUTS)
    assert check_tools.main([], which, run) == 0
    assert "missing" in capsys.readouterr().out


def test_main_required_missing_fails(capsys):
    paths = {k: v for k, v in ALL_PRESENT.items() if k != "uv"}
    which, run, _ = _fake(paths, OUTPUTS)
    assert check_tools.main([], which, run) == 1
    assert "required): uv" in capsys.readouterr().out


def test_main_python_too_old_fails(capsys):
    which, run, _ = _fake(ALL_PRESENT, {**OUTPUTS, "python": "Python 3.11.2"})
    assert check_tools.main([], which, run) == 1
    assert "python" in capsys.readouterr().out.splitlines()[-1]


def test_run_version_handles_missing_program():
    assert check_tools.run_version(["definitely-not-a-real-program-xyz", "--version"]) == ""


def test_run_version_reads_output():
    assert check_tools.parse_version(check_tools.run_version([sys.executable, "--version"])) >= (3, 12)
