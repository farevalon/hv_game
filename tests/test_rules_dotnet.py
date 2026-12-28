"""Run the C# rules tests (`dotnet test rules`) when the .NET 10 SDK is available, else skip.

The SDK is found as ``HVGAME_DOTNET`` (a path to ``dotnet``) or ``dotnet`` on the PATH, and must list an SDK >= 10 in
``dotnet --list-sdks`` (an old SDK first on the PATH skips, as ``scripts/check_tools.py`` reports it as too old).
``HVGAME_SKIP_DOTNET=1`` skips on purpose: CI runs the C# tests once, in its own ``rules`` job.
"""

import importlib.util
import os
import shutil
import subprocess
import sys
from pathlib import Path

import pytest

from hv_game.cases.loader import export_pool

ROOT = Path(__file__).resolve().parents[1]
MIN_SDK = (10, 0)  # the tests target net10.0 (T-291)
TIMEOUT_S = 900  # restore + build + tests; the first restore downloads the NuGet packages

if "check_tools" in sys.modules:  # already loaded by tests/test_check_tools.py
    check_tools = sys.modules["check_tools"]
else:
    _SPEC = importlib.util.spec_from_file_location("check_tools", ROOT / "scripts" / "check_tools.py")
    check_tools = importlib.util.module_from_spec(_SPEC)
    sys.modules["check_tools"] = check_tools  # dataclasses look their module up there
    _SPEC.loader.exec_module(check_tools)


def find_dotnet(env: dict[str, str] | None = None, which=shutil.which) -> str | None:
    """The ``dotnet`` to use: ``HVGAME_DOTNET`` if set, else the one on the PATH (None if neither exists)."""
    env = os.environ if env is None else env
    given = env.get("HVGAME_DOTNET", "").strip()
    if given:
        return given if Path(given).is_file() else None
    return which("dotnet")


def newest_sdk(list_sdks_output: str) -> tuple[int, ...] | None:
    """The highest SDK version in ``dotnet --list-sdks`` output (one ``10.0.405 [path]`` per line)."""
    versions = [check_tools.parse_version(line.split("[")[0]) for line in list_sdks_output.splitlines()]
    versions = [v for v in versions if v]
    return max(versions) if versions else None


def skip_reason(env: dict[str, str] | None = None, which=shutil.which, run=check_tools.run_version) -> str | None:
    """Why the C# tests cannot or should not run here, or None to run them."""
    env = os.environ if env is None else env
    if env.get("HVGAME_SKIP_DOTNET", "").strip() not in ("", "0"):
        return "HVGAME_SKIP_DOTNET is set (CI runs the C# tests in the rules job)"
    given = env.get("HVGAME_DOTNET", "").strip()
    if given and not Path(given).is_file():
        return f"HVGAME_DOTNET is set to {given}, which is not a file (point it at the .NET 10 dotnet executable)"
    dotnet = find_dotnet(env, which)
    if dotnet is None:
        return "dotnet not found (install the .NET 10 SDK or set HVGAME_DOTNET to its dotnet)"
    sdk = newest_sdk(run([dotnet, "--list-sdks"]))
    if sdk is None or sdk < MIN_SDK:
        return f"{dotnet} has no .NET SDK >= 10 (newest: {check_tools.format_version(sdk)}); set HVGAME_DOTNET"
    return None


@pytest.mark.parametrize(
    ("env", "on_path", "sdks", "runs"),
    [
        ({}, "/usr/bin/dotnet", "10.0.405 [/usr/share/dotnet/sdk]\n", True),
        ({}, "/usr/bin/dotnet", "8.0.416 [/usr/share/dotnet/sdk]\n", False),
        (
            {},
            "/usr/bin/dotnet",
            "2.1.818 [C:\\Program Files\\dotnet\\sdk]\n8.0.428 [D:\\sdk]\n10.0.100 [D:\\sdk]\n",
            True,
        ),
        ({}, "/usr/bin/dotnet", "2.1.818 [C:\\Program Files\\dotnet\\sdk]\n", False),
        ({}, "/usr/bin/dotnet", "", False),
        ({}, None, "", False),
        ({"HVGAME_SKIP_DOTNET": "1"}, "/usr/bin/dotnet", "10.0.405 [/usr/share/dotnet/sdk]\n", False),
        ({"HVGAME_SKIP_DOTNET": "0"}, "/usr/bin/dotnet", "10.0.405 [/usr/share/dotnet/sdk]\n", True),
        ({"HVGAME_DOTNET": "/no/such/dotnet"}, "/usr/bin/dotnet", "10.0.405 [/usr/share/dotnet/sdk]\n", False),
    ],
)
def test_skip_reason(env, on_path, sdks, runs):
    assert (skip_reason(env, which=lambda _: on_path, run=lambda _: sdks) is None) is runs


def test_a_bad_hvgame_dotnet_is_named_in_the_skip_reason(tmp_path):
    missing = str(tmp_path / "no" / "dotnet.exe")
    reason = skip_reason({"HVGAME_DOTNET": missing}, which=lambda _: "/usr/bin/dotnet", run=lambda _: "10.0.405 [x]")
    assert reason is not None and missing in reason and "HVGAME_DOTNET" in reason


def test_hvgame_dotnet_wins_over_the_path(tmp_path):
    exe = tmp_path / "dotnet.exe"
    exe.write_text("")
    calls = []

    def run(command):
        calls.append(command)
        return ""

    reason = skip_reason({"HVGAME_DOTNET": str(exe)}, which=lambda _: "/old/dotnet", run=run)
    assert calls == [[str(exe), "--list-sdks"]]
    assert reason is not None and str(exe) in reason


def test_rules_dotnet(pool, tmp_path):
    reason = skip_reason()
    if reason:
        pytest.skip(reason)
    env = dict(os.environ)
    env["HVGAME_CASES_JSON"] = str(export_pool(pool, tmp_path / "cases.json"))  # no nested `uv run` export
    env.setdefault("DOTNET_NOLOGO", "1")
    env.setdefault("DOTNET_CLI_TELEMETRY_OPTOUT", "1")
    result = subprocess.run(
        [find_dotnet(), "test", "rules"],
        cwd=ROOT,  # global.json pins the SDK
        env=env,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        timeout=TIMEOUT_S,
        check=False,
    )
    assert result.returncode == 0, result.stdout[-8000:] + result.stderr[-4000:]
