"""The C# rules library as a local Unity package: package.json, asmdef and no UnityEngine use.

These checks need no .NET SDK; `dotnet test rules` runs the C# tests themselves.
"""

import json
import re
from pathlib import Path

ROOT = Path(__file__).parents[1]
PACKAGE = ROOT / "rules" / "HvGame.Rules"


def test_global_json_pins_sdk_8():
    sdk = json.loads((ROOT / "global.json").read_text(encoding="utf-8"))["sdk"]
    assert sdk["version"].startswith("8.0.")
    assert sdk["rollForward"] == "latestFeature"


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
