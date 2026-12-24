"""Engine code stripping keeps the collider classes GameObject.CreatePrimitive adds natively (T-259); the greybox
material is an asset, so its URP shader is in the player build (T-260).

The WebGL player logged "Can't add component because class 'CapsuleCollider' doesn't exist!" because
CreatePrimitive adds its collider in native code, which the stripper cannot see.
"""

import re
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "unity" / "Assets"
COLLIDER = {
    "Cube": "BoxCollider",
    "Sphere": "SphereCollider",
    "Capsule": "CapsuleCollider",
    "Cylinder": "CapsuleCollider",
}


def _preserved() -> set[str]:
    tree = ET.parse(ASSETS / "link.xml")
    return {t.get("fullname", "").removeprefix("UnityEngine.") for t in tree.iter("type")}


def test_link_xml_sits_in_assets_with_a_meta() -> None:
    assert (ASSETS / "link.xml").is_file()
    assert (ASSETS / "link.xml.meta").is_file()


def test_every_primitive_collider_used_in_code_is_preserved() -> None:
    used = set()
    for cs in (ASSETS / "Scripts").rglob("*.cs"):
        used |= set(re.findall(r"PrimitiveType\.(\w+)", cs.read_text(encoding="utf-8")))
    assert used, "no CreatePrimitive found: update this test"
    missing = {COLLIDER[p] for p in used if p in COLLIDER} - _preserved()
    assert not missing, f"add to unity/Assets/link.xml: {sorted(missing)}"
    assert {"MeshFilter", "MeshRenderer"} <= _preserved()


# T-260: the WebGL player drew every primitive in error magenta. In a player build CreatePrimitive assigns the
# built-in Default-Material, which URP cannot draw, so the greybox material is a real asset in Resources (always in
# the build, with its shader and keyword variants), copied per colour by SiteBuilder.MaterialFor.
GREYBOX = ASSETS / "Resources" / "Greybox.mat"
# Shader guids of URP 17.7.0 (com.unity.render-pipelines.universal/Shaders/<name>.shader.meta).
URP_SHADERS = {
    "8d2bb70cbf9db8d4da26e15b26e74248": "Simple Lit",
    "933532a4fcc9baf4fa0491de14d08ed7": "Lit",
    "650dd9526735d5b46b79224bc6e94025": "Unlit",
}


def _guid(meta: Path) -> str:
    match = re.search(r"^guid: ([0-9a-f]{32})$", meta.read_text(encoding="utf-8"), re.M)
    assert match, meta
    return match.group(1)


def test_greybox_material_is_an_asset_with_a_meta() -> None:
    assert GREYBOX.is_file()
    meta = GREYBOX.with_name(GREYBOX.name + ".meta")
    assert meta.is_file()
    assert "mainObjectFileID: 2100000" in meta.read_text(encoding="utf-8")
    assert (ASSETS / "Resources.meta").is_file(), "the Resources folder needs its .meta"
    guids = [_guid(m) for m in ASSETS.rglob("*.meta")]
    assert guids.count(_guid(meta)) == 1, "the material's guid must be unique"


def test_greybox_material_uses_a_urp_shader() -> None:
    text = GREYBOX.read_text(encoding="utf-8")
    assert text.startswith("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!21 &2100000\nMaterial:\n")
    assert "  m_Name: Greybox\n" in text
    shader = re.search(r"^  m_Shader: \{fileID: 4800000, guid: ([0-9a-f]{32}), type: 3\}$", text, re.M)
    assert shader, "m_Shader must reference a shader asset (fileID 4800000)"
    assert shader.group(1) in URP_SHADERS, f"not a URP shader guid: {shader.group(1)}"
    # White, so the per-colour copies show their colour unchanged.
    assert "- _BaseColor: {r: 1, g: 1, b: 1, a: 1}" in text


def test_no_script_relies_on_the_primitive_default_material() -> None:
    builder = (ASSETS / "Scripts" / "Site" / "SiteBuilder.cs").read_text(encoding="utf-8")
    assert 'GreyboxResource = "Greybox"' in builder
    assert "Resources.Load<Material>(GreyboxResource)" in builder
    for cs in (ASSETS / "Scripts").rglob("*.cs"):
        code = cs.read_text(encoding="utf-8")
        # Reading a renderer's material into a variable or field is how the default leaked in (a primitive probe).
        assert not re.search(r"=\s*[\w.]+\.GetComponent<(Mesh)?Renderer>\(\)\.sharedMaterial\s*;", code), cs.name
        if "CreatePrimitive" in code:
            assert "MaterialFor(" in code and ".sharedMaterial = " in code, (
                f"{cs.name}: every primitive must get a SiteBuilder.MaterialFor material"
            )
