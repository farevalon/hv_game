"""The C# rules library as a local Unity package: package.json, asmdef and no UnityEngine use.

These checks need no .NET SDK; `dotnet test rules` runs the C# tests themselves.
"""

import json
import re
from pathlib import Path

ROOT = Path(__file__).parents[1]
PACKAGE = ROOT / "rules" / "HvGame.Rules"


def test_global_json_pins_sdk_10():
    sdk = json.loads((ROOT / "global.json").read_text(encoding="utf-8"))["sdk"]
    assert sdk["version"].startswith("10.0.")  # T-291
    assert sdk["rollForward"] == "latestFeature"


def test_tests_target_net10_and_the_library_stays_netstandard21():
    tests = (ROOT / "rules" / "HvGame.Rules.Tests" / "HvGame.Rules.Tests.csproj").read_text(encoding="utf-8")
    assert "<TargetFramework>net10.0</TargetFramework>" in tests
    library = (PACKAGE / "HvGame.Rules.csproj").read_text(encoding="utf-8")
    assert "<TargetFramework>netstandard2.1</TargetFramework>" in library  # Unity compiles the same sources


def test_package_json_is_a_valid_upm_manifest():
    manifest = json.loads((PACKAGE / "package.json").read_text(encoding="utf-8"))
    assert re.fullmatch(r"com(\.[a-z0-9-]+){2,}", manifest["name"])  # reverse domain, lower case
    assert re.fullmatch(r"\d+\.\d+\.\d+", manifest["version"])
    assert manifest["unity"] == "6000.7"
    assert manifest["displayName"] and manifest["description"]


def test_asmdef_has_no_engine_references():
    asmdef = json.loads((PACKAGE / "Runtime" / "HvGame.Rules.asmdef").read_text(encoding="utf-8"))
    assert asmdef["name"] == "HvGame.Rules"
    assert asmdef["noEngineReferences"] is True
    assert not [ref for ref in asmdef["references"] if "Unity" in ref]


def test_newtonsoft_comes_from_unitys_package():
    # The library reads the pool with Newtonsoft.Json: NuGet for dotnet, Unity's package inside Unity.
    manifest = json.loads((PACKAGE / "package.json").read_text(encoding="utf-8"))
    asmdef = json.loads((PACKAGE / "Runtime" / "HvGame.Rules.asmdef").read_text(encoding="utf-8"))
    assert "com.unity.nuget.newtonsoft-json" in manifest["dependencies"]
    assert asmdef["overrideReferences"] is True
    assert asmdef["precompiledReferences"] == ["Newtonsoft.Json.dll"]
    csproj = (PACKAGE / "HvGame.Rules.csproj").read_text(encoding="utf-8")
    # com.unity.nuget.newtonsoft-json 3.2.2 (built into Editor 6000.7.1f1) ships Newtonsoft.Json 13.0.2
    # (source in the csproj comment).
    assert manifest["dependencies"]["com.unity.nuget.newtonsoft-json"] == "3.2.2"
    assert '<PackageReference Include="Newtonsoft.Json" Version="13.0.2" />' in csproj


def test_sources_do_not_use_unity():
    sources = list((ROOT / "rules").rglob("*.cs"))
    assert sources
    for path in sources:
        if ".build" in path.parts:
            continue
        assert "UnityEngine" not in path.read_text(encoding="utf-8"), path


def test_build_output_is_kept_out_of_the_package():
    props = (ROOT / "rules" / "Directory.Build.props").read_text(encoding="utf-8")
    assert ".build/bin/" in props and ".build/obj/" in props
    assert "rules/.build/" in (ROOT / ".gitignore").read_text(encoding="utf-8")


def test_runtime_sources_enable_nullable_themselves():
    # Unity does not read rules/Directory.Build.props: without the directive the `?` annotations warn (CS8632).
    for path in (PACKAGE / "Runtime").glob("*.cs"):
        assert path.read_text(encoding="utf-8").startswith("#nullable enable"), path


def test_unity_makes_missing_nullable_an_error():
    # Unity reads csc.rsp beside the asmdef: CS8632 (a `?` annotation outside a nullable context) fails the compile.
    assert "-warnaserror+:CS8632" in (PACKAGE / "Runtime" / "csc.rsp").read_text(encoding="utf-8").split()


def test_unity_project_links_the_rules_package():
    unity = ROOT / "unity"
    manifest = json.loads((unity / "Packages" / "manifest.json").read_text(encoding="utf-8"))
    assert manifest["dependencies"]["com.hvgame.rules"] == "file:../../rules/HvGame.Rules"
    assert (unity / "Packages" / "packages-lock.json").is_file()
    assert "com.unity.collab-proxy" not in manifest["dependencies"]
    build = (unity / "ProjectSettings" / "EditorBuildSettings.asset").read_text(encoding="utf-8")
    # Boot first (the start screen), then the Game scene Start loads (T-251).
    scenes = [line.split("path: ", 1)[1].strip() for line in build.splitlines() if "path: " in line]
    assert scenes == ["Assets/Scenes/Boot.unity", "Assets/Scenes/Game.unity"]
    settings = (unity / "ProjectSettings" / "ProjectSettings.asset").read_text(encoding="utf-8")
    assert "activeInputHandler: 1" in settings  # Input System Package only
    assert "m_ActiveColorSpace: 1" in settings  # linear
    assert "m_SerializationMode: 2" in (unity / "ProjectSettings" / "EditorSettings.asset").read_text(encoding="utf-8")


def test_webgl_default_quality_level_is_not_excluded_for_webgl():
    # Unity skips a quality level whose excludedTargetPlatforms lists the build target; WebGL's default must apply.
    text = (ROOT / "unity" / "ProjectSettings" / "QualitySettings.asset").read_text(encoding="utf-8")
    block = text.split("m_QualitySettings:", 1)[1].split("\n  m_", 1)[0]
    levels = re.split(r"\n  - serializedVersion: \d+\n", block)[1:]
    default = int(re.search(r"\n    WebGL: (\d+)", text).group(1))
    level = levels[default]
    excluded = re.search(r"excludedTargetPlatforms:\n((?:    - .*\n)*)", level + "\n").group(1)
    names = [line.strip()[2:] for line in excluded.splitlines()]
    assert "WebGL" not in names
    assert "Android" not in names and "iPhone" not in names  # mobile tier of version 3 (T-176)


def test_unity_player_identity():
    settings = (ROOT / "unity" / "ProjectSettings" / "ProjectSettings.asset").read_text(encoding="utf-8")
    assert "  productName: HV Safety Trainer\n" in settings
    assert "  companyName: Fernando Arevalo Navas\n" in settings
