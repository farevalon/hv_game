"""unity/Assets/Scripts/SceneData (T-414): an assembly without Unity types, compiled and tested by `dotnet test rules`.

These checks need no .NET SDK; tests/test_rules_dotnet.py runs the C# tests.
"""

import json
import re
from pathlib import Path

ROOT = Path(__file__).parents[1]
FOLDER = ROOT / "unity" / "Assets" / "Scripts" / "SceneData"


def test_the_assembly_has_no_engine_references():
    asmdef = json.loads((FOLDER / "HvGame.SceneData.asmdef").read_text(encoding="utf-8"))
    assert asmdef["noEngineReferences"] is True
    assert asmdef["references"] == ["HvGame.Rules"]
    assert asmdef["precompiledReferences"] == ["Newtonsoft.Json.dll"]
    assert "-warnaserror+:CS8632" in (FOLDER / "csc.rsp").read_text(encoding="utf-8").split()
    for path in FOLDER.glob("*.cs"):
        text = path.read_text(encoding="utf-8")
        assert text.startswith("#nullable enable"), path  # Unity reads no Directory.Build.props
        assert "UnityEngine" not in text, path


def test_every_file_has_its_own_guid():
    files = [FOLDER, *(p for p in FOLDER.iterdir() if p.suffix != ".meta")]
    guids = [
        re.search(r"^guid: ([0-9a-f]{32})$", Path(f"{p}.meta").read_text(encoding="utf-8"), re.M)[1] for p in files
    ]
    all_guids = [
        m[1]
        for p in (ROOT / "unity" / "Assets").rglob("*.meta")
        if (m := re.search(r"^guid: ([0-9a-f]{32})", p.read_text(encoding="utf-8"), re.M))
    ]
    assert all(all_guids.count(g) == 1 for g in guids)


def test_dotnet_compiles_the_files_of_the_unity_project_as_unity_does():
    project = (ROOT / "rules" / "HvGame.SceneData" / "HvGame.SceneData.csproj").read_text(encoding="utf-8")
    assert "../../unity/Assets/Scripts/SceneData/**/*.cs" in project
    assert "<LangVersion>9.0</LangVersion>" in project and "netstandard2.1" in project
    solution = (ROOT / "rules" / "HvGame.Rules.sln").read_text(encoding="utf-8-sig")
    assert "HvGame.SceneData.Tests.csproj" in solution  # so `dotnet test rules` runs them, here and in CI
