"""Engine code stripping keeps the collider classes GameObject.CreatePrimitive adds natively (T-259); the greybox
material is an asset, so its URP shader is in the player build (T-260).

The WebGL player logged "Can't add component because class 'CapsuleCollider' doesn't exist!" because
CreatePrimitive adds its collider in native code, which the stripper cannot see.
"""

import hashlib
import json
import re
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path

import pytest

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


# T-264: v1's CC0 texture sets on the greybox. One URP Simple Lit material per set in Resources/Materials (so the
# materials, their textures and keyword variants are always in the player build), textures in Assets/Textures with
# hand-written TextureImporter metas kept within the WebGL size budget.
MATERIALS = ASSETS / "Resources" / "Materials"
TEXTURES = ASSETS / "Textures"
SURFACE_CS = ASSETS / "Scripts" / "Site" / "Surface.cs"


def _materials() -> list[Path]:
    found = sorted(MATERIALS.glob("*.mat"))
    assert found, "no material assets in Resources/Materials"
    return found


def _texture_metas() -> list[Path]:
    return sorted(m for m in TEXTURES.rglob("*.meta") if m.name.lower().endswith((".jpg.meta", ".png.meta")))


def test_every_surface_resource_is_a_material_asset() -> None:
    names = set(re.findall(r'"Materials/(\w+)"', SURFACE_CS.read_text(encoding="utf-8")))
    assert names, "Surfaces.Resource names no material: update this test"
    assert names == {m.stem for m in _materials()}, "Surface.cs and Resources/Materials must name the same sets"
    assert (MATERIALS.parent / "Materials.meta").is_file(), "the Materials folder needs its .meta"


def test_material_assets_have_metas_and_a_urp_shader() -> None:
    all_guids = [_guid(m) for m in ASSETS.rglob("*.meta")]
    for mat in _materials():
        meta = mat.with_name(mat.name + ".meta")
        assert meta.is_file(), meta
        assert "mainObjectFileID: 2100000" in meta.read_text(encoding="utf-8")
        assert all_guids.count(_guid(meta)) == 1, f"{meta.name}: guid not unique"
        text = mat.read_text(encoding="utf-8")
        assert f"  m_Name: {mat.stem}\n" in text
        shader = re.search(r"^  m_Shader: \{fileID: 4800000, guid: ([0-9a-f]{32}), type: 3\}$", text, re.M)
        assert shader and URP_SHADERS.get(shader.group(1)) == "Simple Lit", mat.name


def test_material_textures_resolve_to_files_in_assets_textures() -> None:
    by_guid = {_guid(m): m.with_name(m.name.removesuffix(".meta")) for m in _texture_metas()}
    used = set()
    for mat in _materials():
        text = mat.read_text(encoding="utf-8")
        refs = dict(
            re.findall(r"- (_\w+):\n        m_Texture: \{fileID: 2800000, guid: ([0-9a-f]{32}), type: 3\}", text)
        )
        assert "_BaseMap" in refs, f"{mat.name}: no _BaseMap"
        for prop, guid in refs.items():
            assert guid in by_guid, f"{mat.name} {prop}: guid {guid} is no texture in Assets/Textures"
            assert by_guid[guid].is_file(), by_guid[guid]
            used.add(guid)
        keywords = re.search(r"m_ValidKeywords:((?:\n  - \w+)*|\s*\[\])", text).group(1)
        assert ("_BumpMap" in refs) == ("_NORMALMAP" in keywords), f"{mat.name}: _NORMALMAP keyword vs _BumpMap"
        clip = "- _AlphaClip: 1\n" in text
        assert clip == ("_ALPHATEST_ON" in keywords), f"{mat.name}: _ALPHATEST_ON keyword vs _AlphaClip"
    assert used == set(by_guid), "every imported texture is used by a material (copy only the maps used)"


def test_texture_metas_stay_within_the_webgl_budget() -> None:
    metas = _texture_metas()
    assert metas, "no textures in Assets/Textures"
    all_guids = [_guid(m) for m in ASSETS.rglob("*.meta")]
    for meta in metas:
        text = meta.read_text(encoding="utf-8")
        assert text.startswith("fileFormatVersion: 2\nguid: "), meta.name
        assert "\nTextureImporter:\n" in text, meta.name
        assert all_guids.count(_guid(meta)) == 1, f"{meta.name}: guid not unique"
        sizes = [int(s) for s in re.findall(r"^\s+maxTextureSize: (\d+)$", text, re.M)]
        assert sizes and max(sizes) <= 1024, f"{meta.name}: maxTextureSize {sizes}"
        assert "buildTarget: WebGL" in text, f"{meta.name}: no WebGL platform settings"
        normal = "_normal." in meta.name
        assert (f"  textureType: {1 if normal else 0}\n") in text, f"{meta.name}: textureType"
        assert (f"    sRGBTexture: {0 if normal else 1}\n") in text, f"{meta.name}: sRGB"
        assert "    enableMipMap: 1\n" in text and "    wrapU: 0\n" in text, f"{meta.name}: mipmaps, repeat"
    for folder in [TEXTURES, *(p for p in TEXTURES.rglob("*") if p.is_dir())]:
        assert folder.with_name(folder.name + ".meta").is_file(), f"{folder} needs its .meta"


# T-278: v1's CC0 props, copied to Resources/Props (imported by glTFast like the worker, Git LFS like every Unity
# binary) and placed by SitePlan.Props; drawn with greybox copies, never glTFast's shaders.
PROPS = ASSETS / "Resources" / "Props"
SITE_PLAN_CS = ASSETS / "Scripts" / "Site" / "SitePlan.cs"


def test_props_are_v1_copies_with_metas_in_lfs() -> None:
    glbs = sorted(PROPS.glob("*.glb"))
    assert {g.name for g in glbs} == {"TrafficCone.glb", "Sign_AFrame.glb", "Toolbox.glb"}
    assert (PROPS.parent / "Props.meta").is_file(), "the Props folder needs its .meta"
    all_guids = [_guid(m) for m in ASSETS.rglob("*.meta")]
    for glb in glbs:
        meta = glb.with_name(glb.name + ".meta")
        assert meta.is_file(), meta
        assert all_guids.count(_guid(meta)) == 1, f"{meta.name}: guid not unique"
        attr = subprocess.run(
            ["git", "check-attr", "filter", "--", glb.relative_to(ROOT).as_posix()],
            cwd=ROOT,
            capture_output=True,
            text=True,
            check=True,
        ).stdout
        assert attr.strip().endswith("filter: lfs"), attr
        source = ROOT / "web" / "assets" / "props" / glb.name
        data = glb.read_bytes()
        if not data.startswith(b"version https://git-lfs"):  # CI jobs without LFS see the pointer
            assert data == source.read_bytes(), f"{glb.name} must be v1's file unchanged"


def test_every_prop_is_placed_and_every_placed_prop_exists() -> None:
    placed = set(re.findall(r'new SiteProp\("Props/(\w+)"', SITE_PLAN_CS.read_text(encoding="utf-8")))
    assert placed == {g.stem for g in PROPS.glob("*.glb")}
    reuse = (ROOT / "REUSE.toml").read_text(encoding="utf-8")
    assets_md = (ROOT / "docs" / "assets.md").read_text(encoding="utf-8")
    for name in placed:
        assert f"unity/Assets/Resources/Props/{name}.glb" in reuse, f"REUSE.toml: credit {name}"
        assert f"unity/Assets/Resources/Props/{name}.glb" in assets_md, f"docs/assets.md: list {name}"


# T-279: the Unity surfaces follow v1's numbers. Tile sizes (Surfaces.TileM) equal assets.js TEXTURE_SETS, and each
# material's smoothness is 1 - v1's roughness (scene.js MAT; Simple Lit reads it from _SpecColor.a, so both agree).
WEB_JS = ROOT / "web" / "js"


def _switch(code: str, signature: str) -> dict[str, str]:
    body = code.split(signature, 1)[1].split("};", 1)[0]
    arms = {}
    for left, right in re.findall(r"^\s+(Surface\.[\w. ]+?|_) => (.+?),?$", body, re.M):
        for name in re.findall(r"Surface\.(\w+)", left):
            arms[name] = right.strip()
    return arms


def test_tile_sizes_equal_v1_texture_sets() -> None:
    code = SURFACE_CS.read_text(encoding="utf-8")
    resource = {
        k: v.strip('"').removeprefix("Materials/") for k, v in _switch(code, "Resource(Surface surface)").items()
    }
    tile = {k: float(v) for k, v in _switch(code, "TileM(Surface surface)").items()}
    sets = {
        name: float(t)
        for name, t in re.findall(
            r"^\s+(\w+): \{ tile: ([\d.]+)", (WEB_JS / "assets.js").read_text(encoding="utf-8"), re.M
        )
    }
    textured = {k: v for k, v in resource.items() if v != "null"}
    assert textured, "Surfaces.Resource names no material: update this test"
    for surface, texture_set in textured.items():
        assert surface in tile, f"Surfaces.TileM has no arm for {surface}"
        assert tile[surface] == sets[texture_set], f"{surface}: tile {tile[surface]} m, assets.js {texture_set}"


def _float(text: str, prop: str) -> float:
    match = re.search(rf"^    - {prop}: ([\d.]+)$", text, re.M)
    assert match, prop
    return float(match.group(1))


def test_material_smoothness_is_one_minus_v1_roughness() -> None:
    scene = (WEB_JS / "scene.js").read_text(encoding="utf-8")
    roughness: dict[str, set[float]] = {}
    for name, texture_set, rough in re.findall(r'^\s+(\w+): pbr\("(\w+)", \{[^}]*roughness: ([\d.]+)', scene, re.M):
        if name != "cabinetDark":  # its own roughness: StationPart.Smoothness overrides the asset at runtime
            roughness.setdefault(texture_set, set()).add(float(rough))
    chain = re.search(r"function chainLinkMaterial\(\)[\s\S]*?roughness: ([\d.]+)", scene)
    roughness["Fence_ChainLink"] = {float(chain.group(1))}
    assert 'cabinetDark: pbr("PaintedSteel_Cabinet", { color: 0x3a3f45, roughness: 0.7,' in scene
    for mat in _materials():
        rough = roughness[mat.stem]
        assert len(rough) == 1, f"{mat.stem}: v1 uses several roughness values {rough}"
        expected = round(1 - rough.pop(), 6)
        text = mat.read_text(encoding="utf-8")
        assert _float(text, "_Smoothness") == expected, f"{mat.name}: _Smoothness"
        spec = re.search(r"- _SpecColor: \{r: [\d.]+, g: [\d.]+, b: [\d.]+, a: ([\d.]+)\}", text)
        assert spec and float(spec.group(1)) == expected, f"{mat.name}: _SpecColor.a (Simple Lit's smoothness)"


# T-416: glow, transparency and letters of the desktop's scene data, each with its keywords in an asset (else the
# variant is stripped from the player build).
SCENE_MATERIALS = {"Translucent": {"_SPECULAR_COLOR", "_SURFACE_TYPE_TRANSPARENT"}}
# T-421: what shines in exactly its colours, and the sky, with the project's own shaders.
OWN_MATERIALS = {
    "Glow": "Display",
    "Letters": "Display",
    "Sky": "Sky",
    "Falling": "Falling",
    "Lightning": "Lightning",
    "Puddle": "Puddle",
    "Volcano": "Volcano",
    "Eruption": "Eruption",
    "AshFilm": "AshFilm",
    "SnowFilm": "SnowFilm",
    "LandCover": "LandCover",
    "Shimmer": "Shimmer",
    "GroundShadow": "GroundShadow",
    "Heat": "Heat",
    "HeatSeeThrough": "HeatSeeThrough",
}
# T-421: what light falls on, with Unity's Lit shader: every combination of maps that a graphics level uses.
LIT_MATERIALS = {
    "Surface": {"_DETAIL_MULX2"},
    "SurfaceRelief": {"_DETAIL_MULX2", "_NORMALMAP"},
    "SurfaceGloss": {"_DETAIL_MULX2", "_NORMALMAP", "_METALLICSPECGLOSSMAP"},
    "Plain": set(),
    "Shining": {"_EMISSION"},
    "ShiningRelief": {"_EMISSION", "_NORMALMAP"},
}
SCENE = ASSETS / "Resources" / "Scene"


def test_scene_materials_have_their_keywords() -> None:
    folder = ASSETS / "Scripts" / "Scene"
    code = "".join(
        (folder / f"{n}.cs").read_text(encoding="utf-8")
        for n in ("SceneLooks", "SceneSurfaces", "SceneAtmosphere", "GroundShadow")
    )
    both = SCENE_MATERIALS | LIT_MATERIALS
    assert (
        set(re.findall(r'"Scene/(\w+)"', code))
        == set(both) | set(OWN_MATERIALS)
        == {m.stem for m in SCENE.glob("*.mat")}
    )
    assert set(re.findall(r'"Materials/(\w+)"', code)) <= {m.stem for m in _materials()}
    all_guids = [_guid(m) for m in ASSETS.rglob("*.meta")]
    for name, keywords in both.items():
        mat = SCENE / f"{name}.mat"
        text = mat.read_text(encoding="utf-8")
        assert all_guids.count(_guid(mat.with_name(mat.name + ".meta"))) == 1
        assert f"  m_Name: {name}\n" in text
        shader = re.search(r"^  m_Shader: \{fileID: 4800000, guid: ([0-9a-f]{32}), type: 3\}$", text, re.M)
        assert shader and URP_SHADERS.get(shader.group(1)) == ("Lit" if name in LIT_MATERIALS else "Simple Lit"), name
        found = re.search(r"m_ValidKeywords:(?: \[\]|((?:\n  - \w+)+))", text)
        assert found and set(re.findall(r"\w+", found.group(1) or "")) == keywords, name
        clear = "_SURFACE_TYPE_TRANSPARENT" in keywords
        for line in ("- _Surface: 1\n", "- _ZWrite: 0\n", "m_CustomRenderQueue: 3000\n"):
            assert (line in text) == clear, f"{name}: {line}"


def _lit_keywords(text: str, guids: set[str]) -> set[str]:
    """What URP's validation in the Editor leaves of a Lit material: it sets the keywords from the slots and values,
    not from the list in the file (URP 17.7: BaseShaderGUI, LitGUI and LitDetailGUI, ``SetMaterialKeywords``)."""

    def filled(slot: str) -> bool:
        found = re.search(rf"- {slot}:\n\s+m_Texture: \{{fileID: \d+, guid: (\w+), type: 3\}}", text)
        return found is not None and found.group(1) in guids

    keywords = set()
    if filled("_BumpMap"):
        keywords.add("_NORMALMAP")
    if filled("_MetallicGlossMap"):
        keywords.add("_METALLICSPECGLOSSMAP")
    if filled("_DetailAlbedoMap") or filled("_DetailNormalMap"):
        keywords.add("_DETAIL_MULX2" if _float(text, "_DetailAlbedoMapScale") == 1 else "_DETAIL_SCALED")
    if _float(text, "_Surface") == 1:
        keywords.add("_SURFACE_TYPE_TRANSPARENT")
        if _float(text, "_BlendModePreserveSpecular") == 1:
            keywords.add("_ALPHAPREMULTIPLY_ON")
    flags = int(re.search(r"m_LightmapFlags: (\d+)", text).group(1))
    if flags & 8:  # MaterialGlobalIlluminationFlags.RealtimeDirectEmission
        keywords.add("_EMISSION")
    return keywords


def test_the_editor_keeps_the_keywords_of_the_lit_materials() -> None:
    guids = {_guid(m) for m in (SCENE / "Textures").glob("*.meta")}
    for name, keywords in LIT_MATERIALS.items():
        text = (SCENE / f"{name}.mat").read_text(encoding="utf-8")
        assert _lit_keywords(text, guids) == keywords, f"{name}: a keyword without its texture or flag is lost"
        black = "- _EmissionColor: {r: 0, g: 0, b: 0, a: 1}" in text
        assert black == ("_EMISSION" not in keywords), name
    # The check finds what CI found: a keyword in the list, and nothing in the slot.
    relief = (SCENE / "SurfaceRelief.mat").read_text(encoding="utf-8")
    empty = re.sub(r"(- _BumpMap:\n\s+m_Texture: )\{[^}]*\}", r"\1{fileID: 0}", relief)
    assert "_NORMALMAP" in empty and "_NORMALMAP" not in _lit_keywords(empty, guids)


# T-422: the worker and the tools of the desktop version. Their colours are in the points of the meshes, which of URP's
# lit shaders only "Particles/Lit" shows.
WORKER_SHADER = "b7839dad95683814aa64166edc107ae2"
WORKER_MATERIALS = {
    "Cloth": {"_EMISSION", "_NORMALMAP"},
    "Smooth": {"_EMISSION"},
    "Tool": {"_METALLICSPECGLOSSMAP"},
}


def test_worker_materials_have_their_keywords() -> None:
    folder = ASSETS / "Resources" / "Worker"
    code = (ASSETS / "Scripts" / "Player" / "Worker" / "WorkerMaterials.cs").read_text(encoding="utf-8")
    assert set(re.findall(r'"Worker/(\w+)"', code)) == set(WORKER_MATERIALS) == {m.stem for m in folder.glob("*.mat")}
    assert "Shader.Find" not in code
    all_guids = [_guid(m) for m in ASSETS.rglob("*.meta")]
    for name, keywords in WORKER_MATERIALS.items():
        mat = folder / f"{name}.mat"
        text = mat.read_text(encoding="utf-8")
        assert all_guids.count(_guid(mat.with_name(mat.name + ".meta"))) == 1
        assert f"  m_Name: {name}\n" in text
        assert f"m_Shader: {{fileID: 4800000, guid: {WORKER_SHADER}, type: 3}}" in text
        found = re.search(r"m_ValidKeywords:((?:\n  - \w+)*)", text)
        assert found and set(re.findall(r"\w+", found.group(1))) == keywords, name
        assert _lit_keywords(text, set(all_guids)) == keywords, f"{name}: the Editor would clear a keyword"
    stripper = (ASSETS / "Editor" / "WebWorkerShaders.cs").read_text(encoding="utf-8")
    assert '"Universal Render Pipeline/Particles/Lit"' in stripper and "BuildTarget.WebGL" in stripper


def test_only_a_run_on_the_scene_data_dresses_the_worker() -> None:
    runner = (ASSETS / "Scripts" / "Run" / "GameRunner.cs").read_text(encoding="utf-8")
    assert re.search(r"if \(plan\.Scene != null\)\s*\{[^{}]*WorkerView\.Attach\(", runner), (
        "version 2's worker stays as it is"
    )
    assert runner.count("WorkerView.Attach") == 1


def test_own_shaders_are_assets_with_materials() -> None:
    for name, shader in OWN_MATERIALS.items():
        text = (SCENE / f"{name}.mat").read_text(encoding="utf-8")
        source = ASSETS / "Shaders" / f"{shader}.shader"
        assert f"guid: {_guid(source.with_name(source.name + '.meta'))}, type: 3" in text, name
        assert f'Shader "HvGame/{shader}"' in source.read_text(encoding="utf-8")
    glow, letters = ((SCENE / f"{n}.mat").read_text(encoding="utf-8") for n in ("Glow", "Letters"))
    assert _float(glow, "_ZWrite") == 1 and _float(glow, "_DstBlend") == 0
    assert (
        _float(letters, "_ZWrite") == 0
        and _float(letters, "_DstBlend") == 10
        and "m_CustomRenderQueue: 3000" in letters
    )


PER_EYE = (
    r"GetWorldSpace|GetCameraPositionWS|TransformWorldTo|SampleScene|GetNormalizedScreenSpaceUV|MixFog|UNITY_MATRIX_"
)


def test_own_shaders_draw_for_both_eyes_in_one_pass() -> None:
    # T-550: as the headset does it. Without the first four the right eye sees nothing of it, without the last
    # it gets the left eye's values.
    vertex = ("UNITY_VERTEX_INPUT_INSTANCE_ID", "UNITY_VERTEX_OUTPUT_STEREO")
    vertex += ("UNITY_SETUP_INSTANCE_ID(", "UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(")
    for file in sorted((ASSETS / "Shaders").glob("*.shader")):
        if file.name == "GroundShadow.shader":  # drawn into a picture from above, which belongs to no eye
            continue
        text = file.read_text(encoding="utf-8")
        missing = [macro for macro in vertex if macro not in text]
        assert not missing, f"{file.name}: {missing}"
        name = re.search(r"#pragma fragment (\w+)", text)[1]
        body = text[re.search(rf"\b(half4|float4)\s+{name}\s*\(", text).start() :].split("ENDHLSL")[0]
        if re.search(PER_EYE, body) and file.name != "Display.shader":  # MixFog there has the vertex part's fog
            assert "UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(" in body, file.name


def test_desktop_textures_are_version_3s_and_tiny_in_the_browser() -> None:
    scene = json.loads((ROOT / "tests" / "parity" / "scene.json").read_text(encoding="utf-8"))
    files = {f for look in scene["looks"].values() for f in look.get("textures", {}).values()}
    ours = {Path(f).name: ROOT / f for f in files if f.startswith("godot/")}
    assert ours and set(ours) == {p.name for p in (SCENE / "Textures").glob("*.jpg")}
    for name, source in ours.items():
        copy = SCENE / "Textures" / name
        data = copy.read_bytes()
        digest = hashlib.sha256(source.read_bytes()).hexdigest()
        pointer = re.search(rb"^oid sha256:(\w+)$", data, re.M) if data.startswith(b"version https://git-lfs") else None
        assert (pointer.group(1).decode() if pointer else hashlib.sha256(data).hexdigest()) == digest, name
        meta = copy.with_name(name + ".meta").read_text(encoding="utf-8")
        web = meta.split("buildTarget: WebGL")[1]
        assert "maxTextureSize: 32\n" in web and "overridden: 1\n" in web, f"{name}: version 2 does not use it"
        assert (f"  textureType: {1 if '_normal' in name else 0}\n") in meta, name
        assert (f"    sRGBTexture: {1 if '_albedo' in name else 0}\n") in meta, name
        assert ("  isReadable: 1\n" in meta) == ("_rough" in name), f"{name}: the game packs the roughness"


def test_the_browser_build_leaves_out_the_lit_shader() -> None:
    code = (ASSETS / "Editor" / "WebShaders.cs").read_text(encoding="utf-8")
    assert '"Universal Render Pipeline/Lit"' in code and "BuildTarget.WebGL" in code
    lit = {k for k, v in URP_SHADERS.items() if v == "Lit"}.pop()
    users = {m.stem for m in ASSETS.rglob("*.mat") if lit in m.read_text(encoding="utf-8")}
    assert users == set(LIT_MATERIALS), "only the scene data's materials use Lit"


def test_the_tests_name_the_games_quality_level() -> None:
    """Outside HvGame.Game, ``QualityLevel`` with ``using UnityEngine`` is ambiguous (CS0104, only Unity finds it)."""
    for file in ASSETS.rglob("*.cs"):
        code = file.read_text(encoding="utf-8-sig")
        if re.search(r"(?<!\.)\bQualityLevel\b", code) and re.search(r"^using UnityEngine;", code, re.M):
            assert re.search(r"^namespace HvGame\.Game\b", code, re.M) or "using QualityLevel = " in code, file.name


# T-471: the shaders of snow, ash and hot air repeat numbers of the plans,
# which `dotnet test rules` compares with version 3's.
def test_the_weather_shaders_have_the_numbers_of_their_plans() -> None:
    def numbers(path: Path, names: dict[str, str], pattern: str) -> dict[str, float]:
        text = path.read_text(encoding="utf-8")
        found = {}
        for key, name in names.items():
            match = re.search(pattern.format(name), text)
            assert match, f"{path.name}: {name}"
            parts = [float(p.strip().rstrip("f")) for p in match.group(1).strip("()").split("/")]
            found[key] = parts[0] if len(parts) == 1 else parts[0] / parts[1]
        return found

    in_code, in_shader = r"\b{} = ([\d. /]+)[,;f]", r"#define {} (\(?[\d. /]+\)?)"
    snow = {
        "half": ("HalfM", "HALF_M"),
        "tolerant": ("TolerantM", "TOLERANT_M"),
        "from": ("UpFrom", "UP_FROM"),
        "full": ("UpFull", "UP_FULL"),
        "warm": ("Warm", "WARM"),
        "rim from": ("RimFromM", "HANGS_FROM_M"),
        "rim to": ("RimToM", "HANGS_TO_M"),
    }
    land = {"large": ("LargeM", "LARGE_M"), "small": ("SmallM", "SMALL_M"), "wide": ("WideM", "WIDE_M")}
    air = {
        "layer": ("LayerM", "LAYER_M"),
        "near": ("NearM", "NEAR_M"),
        "far": ("FarM", "FAR_M"),
        "from": ("FromM", "FROM_M"),
        "full": ("FullM", "FULL_M"),
        "ground": ("GroundM", "GROUND_M"),
        "side": ("SideShare", "SIDE_SHARE"),
    }
    data, shaders = ASSETS / "Scripts" / "SceneData", ASSETS / "Shaders"
    plans = (("SnowPlan", "SnowFilm", snow), ("GroundLook", "LandCover", land), ("HeatShimmer", "Shimmer", air))
    for code, shader, both in plans:
        assert numbers(data / f"{code}.cs", {k: v[0] for k, v in both.items()}, in_code) == numbers(
            shaders / f"{shader}.shader", {k: v[1] for k, v in both.items()}, in_shader
        )


# T-471: the shimmering air draws the copy of the picture. Half the size would make the far ground soft.
@pytest.mark.parametrize("level", ["High", "Medium"])
def test_the_shimmer_gets_a_picture_of_full_size(level: str) -> None:
    asset = (ASSETS / "Settings" / f"URP-Desktop-{level}.asset").read_text(encoding="utf-8")
    assert "\n  m_OpaqueDownsampling: 0\n" in asset
