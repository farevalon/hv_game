"""Engine code stripping keeps the collider classes GameObject.CreatePrimitive adds natively (T-259).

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
