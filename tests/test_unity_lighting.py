"""The Unity slice's sky, fog, lights and sounds follow version 1 (T-266), checked without Unity.

`SceneLighting.cs` must carry scene.js's colours, sun position and fog distances; Game.unity turns linear fog on
(automatic fog stripping then keeps the variant in the WebGL build); URP-Web's shadows stay small for WebGL; the
sounds are generated in code, so no audio file enters the build; GameRunner adds the AudioDirector in one line.
"""

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
UNITY = ROOT / "unity"
SCENE_JS = (ROOT / "web" / "js" / "scene.js").read_text(encoding="utf-8")
AUDIO_JS = (ROOT / "web" / "js" / "audio.js").read_text(encoding="utf-8")
LIGHTING = (UNITY / "Assets" / "Scripts" / "Run" / "SceneLighting.cs").read_text(encoding="utf-8")
AUDIO = UNITY / "Assets" / "Scripts" / "Audio"


def _color32(hex_rgb: str) -> str:
    r, g, b = (hex_rgb[i : i + 2].upper() for i in (0, 2, 4))
    return f"new Color32(0x{r}, 0x{g}, 0x{b}, 0xFF)"


def _create_scene() -> str:
    start = SCENE_JS.index("export function createScene()")
    return SCENE_JS[start : SCENE_JS.index("\n}\n", start)]


def test_colours_match_scene_js() -> None:
    body = _create_scene()
    background = re.search(r"scene\.background = new THREE\.Color\(0x(\w{6})\)", body).group(1)
    fog_colour, fog_start, fog_end = re.search(r"new THREE\.Fog\(0x(\w{6}), (\d+), (\d+)\)", body).groups()
    sky, ground = re.search(r"HemisphereLight\(0x(\w{6}), 0x(\w{6}),", body).groups()
    sun = re.search(r"DirectionalLight\(0x(\w{6}),", body).group(1)
    assert fog_colour == background
    assert f"Sky = {_color32(background)}" in LIGHTING
    assert f"HemisphereSky = {_color32(sky)}" in LIGHTING
    assert f"HemisphereGround = {_color32(ground)}" in LIGHTING
    assert f"SunColour = {_color32(sun)}" in LIGHTING
    assert f"FogStart = {fog_start}f" in LIGHTING
    assert f"FogEnd = {fog_end}f" in LIGHTING


def test_sun_position_matches_scene_js() -> None:
    x, y, z = re.search(r"sun\.position\.set\((\d+), (\d+), (\d+)\)", _create_scene()).groups()
    assert f"SunPosition = new Vector3({x}f, {y}f, {z}f)" in LIGHTING


def test_game_scene_uses_linear_fog_like_v1() -> None:
    text = (UNITY / "Assets" / "Scenes" / "Game.unity").read_text(encoding="utf-8")
    assert re.search(r"^  m_Fog: 1\s*$", text, re.M)
    assert re.search(r"^  m_FogMode: 1\s*$", text, re.M), "1 = Linear"
    assert re.search(r"^  m_LinearFogStart: 14\s*$", text, re.M)
    assert re.search(r"^  m_LinearFogEnd: 32\s*$", text, re.M)


def test_urp_web_shadows_fit_webgl() -> None:
    text = (UNITY / "Assets" / "Settings" / "URP-Web.asset").read_text(encoding="utf-8")

    def value(name: str) -> float:
        return float(re.search(rf"^  {name}: ([\d.]+)\s*$", text, re.M).group(1))

    assert value("m_ShadowDistance") <= 32, "beyond the fog end nothing is visible"
    assert value("m_ShadowCascadeCount") <= 2
    assert value("m_MainLightShadowmapResolution") <= 2048, "v1's SHADOW_MAP_SIZE"
    assert value("m_SoftShadowsSupported") == 1


def test_sounds_are_generated_not_files() -> None:
    audio_ext = {".wav", ".ogg", ".mp3", ".aif", ".aiff", ".flac", ".m4a"}
    files = [p for p in (UNITY / "Assets").rglob("*") if p.suffix.lower() in audio_ext]
    assert not files, f"T-266 generates sounds in code: {files}"
    for name in ("SoundSynth.cs", "SoundBank.cs", "AudioDirector.cs"):
        assert (AUDIO / name).is_file()
        assert (AUDIO / f"{name}.meta").is_file()
    assert (UNITY / "Assets" / "Scripts" / "Audio.meta").is_file()
    assert "AudioClip.Create" in (AUDIO / "AudioDirector.cs").read_text(encoding="utf-8")


def test_sound_names_and_storage_key_match_audio_js() -> None:
    bank = (AUDIO / "SoundBank.cs").read_text(encoding="utf-8")
    start = AUDIO_JS.index("export const sounds = {")
    names = re.findall(r"^  (\w+):", AUDIO_JS[start : AUDIO_JS.index("\n};", start)], re.M)
    listed = re.search(r"Names = new\[\]\s*\{([^}]*)\}", bank).group(1)
    assert sorted(names) == sorted(re.findall(r'"(\w+)"', listed))
    key = re.search(r'SOUND_STORAGE_KEY = "([^"]+)"', AUDIO_JS).group(1)
    assert f'StorageKey = "{key}"' in bank


def test_game_runner_adds_the_audio_director() -> None:
    runner = (UNITY / "Assets" / "Scripts" / "Run" / "GameRunner.cs").read_text(encoding="utf-8")
    assert runner.count("AudioDirector.AddTo(this);") == 1
    assert "SceneLighting.Apply(" in runner
