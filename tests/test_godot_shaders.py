"""Names in the Godot game's shader texts (T-459): none may hide a built-in of Godot or an outer name of its own shader.

Godot compiles shaders only when it runs, which it never does on a developer's PC here. A constant called RIM, an
output of every spatial shader, therefore broke the snow only in CI. The lists are those of the Godot 4.8
documentation: "Shader reference" (spatial, sky, canvas_item, particles and fog shaders) and "Built-in functions".
"""

import re
from pathlib import Path

import pytest

ROOT = Path(__file__).parents[1]
SOURCES = sorted((ROOT / "godot" / "src").rglob("*.cs"))

GLOBAL = "TIME PI TAU E CURRENT_RENDERER RENDERER_COMPATIBILITY RENDERER_MOBILE RENDERER_FORWARD_PLUS"
BUILT_INS = {
    "spatial": """OUTPUT_IS_SRGB CLIP_SPACE_FAR IS_MULTIVIEW IN_SHADOW_PASS VIEWPORT_SIZE VIEW_MATRIX INV_VIEW_MATRIX
        MAIN_CAM_INV_VIEW_MATRIX PROJECTION_MATRIX INV_PROJECTION_MATRIX MODEL_MATRIX MODEL_NORMAL_MATRIX
        MODELVIEW_MATRIX MODELVIEW_NORMAL_MATRIX NODE_POSITION_WORLD NODE_POSITION_VIEW
        CAMERA_POSITION_WORLD CAMERA_DIRECTION_WORLD CAMERA_VISIBLE_LAYERS INSTANCE_ID INSTANCE_CUSTOM
        VIEW_INDEX VIEW_MONO_LEFT VIEW_RIGHT EYE_OFFSET VERTEX VERTEX_ID NORMAL TANGENT BINORMAL BITANGENT
        POSITION UV UV2 COLOR ROUGHNESS POINT_SIZE BONE_INDICES BONE_WEIGHTS CUSTOM0 CUSTOM1 CUSTOM2 CUSTOM3
        Z_CLIP_SCALE FRAGCOORD FRONT_FACING VIEW POINT_COORD LIGHT_VERTEX SCREEN_UV DEPTH NORMAL_MAP
        NORMAL_MAP_DEPTH BENT_NORMAL_MAP ALBEDO ALPHA ALPHA_SCISSOR_THRESHOLD ALPHA_HASH_SCALE
        ALPHA_ANTIALIASING_EDGE ALPHA_TEXTURE_COORDINATE PREMUL_ALPHA_FACTOR METALLIC SPECULAR RIM RIM_TINT
        CLEARCOAT CLEARCOAT_ROUGHNESS ANISOTROPY ANISOTROPY_FLOW SSS_STRENGTH SSS_TRANSMITTANCE_COLOR
        SSS_TRANSMITTANCE_DEPTH SSS_TRANSMITTANCE_BOOST BACKLIGHT AO AO_LIGHT_AFFECT EMISSION FOG RADIANCE
        IRRADIANCE STREAMING_LOD LIGHT LIGHT_COLOR SPECULAR_AMOUNT LIGHT_IS_DIRECTIONAL LIGHT_IS_AREA
        LIGHT_AREA_DIFFUSE_MULT LIGHT_AREA_SPECULAR_MULT ATTENUATION DIFFUSE_LIGHT SPECULAR_LIGHT""",
    "sky": """POSITION RADIANCE AT_HALF_RES_PASS AT_QUARTER_RES_PASS AT_CUBEMAP_PASS EYEDIR SCREEN_UV SKY_COORDS
        HALF_RES_COLOR QUARTER_RES_COLOR COLOR ALPHA FOG FRAGCOORD """
    + " ".join(f"LIGHT{i}_{what}" for i in range(4) for what in ("ENABLED", "ENERGY", "DIRECTION", "COLOR", "SIZE")),
    "canvas_item": """MODEL_MATRIX CANVAS_MATRIX SCREEN_MATRIX INSTANCE_ID INSTANCE_CUSTOM AT_LIGHT_PASS
        TEXTURE_PIXEL_SIZE VERTEX
        VERTEX_ID UV COLOR POINT_SIZE CUSTOM0 CUSTOM1 FRAGCOORD SCREEN_PIXEL_SIZE REGION_RECT POINT_COORD
        TEXTURE SPECULAR_SHININESS_TEXTURE SPECULAR_SHININESS SCREEN_UV SCREEN_TEXTURE NORMAL NORMAL_TEXTURE
        NORMAL_MAP NORMAL_MAP_DEPTH SHADOW_VERTEX LIGHT_VERTEX LIGHT LIGHT_COLOR LIGHT_ENERGY LIGHT_POSITION
        LIGHT_DIRECTION LIGHT_IS_DIRECTIONAL SHADOW_MODULATE""",
    "particles": """LIFETIME DELTA NUMBER INDEX EMISSION_TRANSFORM RANDOM_SEED ACTIVE COLOR VELOCITY TRANSFORM
        CUSTOM MASS
        USERDATA1 USERDATA2 USERDATA3 USERDATA4 USERDATA5 USERDATA6 FLAG_EMIT_POSITION FLAG_EMIT_ROT_SCALE
        FLAG_EMIT_VELOCITY FLAG_EMIT_COLOR FLAG_EMIT_CUSTOM EMITTER_VELOCITY INTERPOLATE_TO_END AMOUNT_RATIO
        RESTART RESTART_POSITION RESTART_ROT_SCALE RESTART_VELOCITY RESTART_COLOR RESTART_CUSTOM COLLIDED
        COLLISION_NORMAL COLLISION_DEPTH ATTRACTOR_FORCE emit_subparticle""",
    "fog": "WORLD_POSITION OBJECT_POSITION UVW SIZE SDF ALBEDO DENSITY EMISSION",
}
BUILT_INS = {kind: set((names + " " + GLOBAL).split()) for kind, names in BUILT_INS.items()}
FUNCTIONS = set(
    """abs acos acosh all any asin asinh atan atanh bitCount bitfieldExtract bitfieldInsert bitfieldReverse ceil
        clamp cos cosh cross dFdx dFdxCoarse dFdxFine dFdy dFdyCoarse dFdyFine degrees determinant distance
        dot equal exp exp2 faceforward findLSB findMSB floatBitsToInt floatBitsToUint floor fma fract frexp
        fwidth fwidthCoarse fwidthFine greaterThan greaterThanEqual imulExtended intBitsToFloat inverse
        inversesqrt isinf isnan ldexp length lessThan lessThanEqual log log2 matrixCompMult max min mix mod
        modf normalize not notEqual outerProduct packHalf2x16 packSnorm2x16 packSnorm4x8 packUnorm2x16
        packUnorm4x8 pow radians reflect refract round roundEven sign sin sinh smoothstep sqrt step tan tanh
        texelFetch texture textureGather textureGrad textureLod textureProj textureProjGrad textureProjLod
        textureQueryLevels textureQueryLod textureSize transpose trunc uaddCarry uintBitsToFloat
        umulExtended unpackHalf2x16 unpackSnorm2x16 unpackSnorm4x8 unpackUnorm2x16 unpackUnorm4x8 usubBorrow""".split()
)
STAGES = {"vertex", "fragment", "light", "start", "process", "sky", "fog"}

TYPE = r"(?:void|bool|int|uint|float|[biu]?vec[234]|mat[234]|[iu]?sampler(?:2D|2DArray|3D)|samplerCube(?:Array)?)"
QUALIFIER = r"(?:const|uniform|varying|instance|global|flat|smooth|lowp|mediump|highp|in|out|inout)"
DECLARED = re.compile(
    rf"(?<![\w.])((?:{QUALIFIER}\s+)*){TYPE}(?:\s*\[\s*\w*\s*\])?\s+([A-Za-z_]\w*)\s*(\()?(?=((?:[^;(){{}}]|\([^()]*(?:\([^()]*\)[^()]*)*\))*))"
)


LITERAL = re.compile(r'(\$*)(@?)(\$?)("{3,}|")')
CHAR = re.compile(r"'(?:\\.[^']*|[^'\\])'")
WORD = re.compile(r"[A-Za-z_]\w*")


def literal(text: str, at: int) -> tuple[str, int] | None:
    """The C# string literal that starts at `at` (inserted values as 0.0) and where it ends, or None."""
    start = LITERAL.match(text, at)
    if not start:
        return None
    dollars, raw, quotes = len(start[1] + start[3]), len(start[4]) >= 3, start[4]
    out, i = [], start.end()
    while i < len(text):
        if text.startswith(quotes, i):
            if start[2] and text.startswith('""', i):
                out.append('"')
                i += 2
                continue
            return "".join(out), i + len(quotes)
        if dollars and not raw and text[i : i + 2] in ("{{", "}}"):
            out.append(text[i])
            i += 2
        elif dollars and text.startswith("{" * dollars, i):
            depth = 1
            i += dollars
            while depth:
                inner = literal(text, i)
                if inner:
                    i = inner[1]
                    continue
                depth += {"{": 1, "}": -1}.get(text[i], 0)
                i += 1
            i += dollars - 1
            out.append("0.0")
        elif not raw and not start[2] and text[i] == "\\":
            out.append({"n": "\n", "t": "\t"}.get(text[i + 1], text[i + 1]))
            i += 2
        else:
            out.append(text[i])
            i += 1
    raise AssertionError("a string without an end")


def tokens(text: str):
    """The C# code outside comments: string literals, names and other characters."""
    i = 0
    while i < len(text):
        if text.startswith("//", i):
            i = text.find("\n", i) if "\n" in text[i:] else len(text)
        elif text.startswith("/*", i):
            i = text.index("*/", i) + 2
        elif char := CHAR.match(text, i):
            i = char.end()
        elif found := literal(text, i):
            yield "text", found[0]
            i = found[1]
        elif name := WORD.match(text, i):
            yield "name", name[0]
            i = name.end()
        else:
            if not text[i].isspace():
                yield "other", text[i]
            i += 1


def shaders(source: str) -> list[str]:
    """The shader programs of a C# file. A text with a stage is put together from the string fields named beside it;
    without a shader_type it follows each text of the file that has one, as in `Head + code`."""
    fields: dict[str, list[tuple[str, str]]] = {}
    pieces: list[list[tuple[str, str]]] = [[]]
    others = []
    for kind, value in tokens(source):
        if kind == "other" and value in ";{}":
            pieces.append([])
        else:
            pieces[-1].append((kind, value))
    for piece in pieces:
        for k in range(len(piece) - 2):
            if piece[k] == ("name", "string") and piece[k + 1][0] == "name" and piece[k + 2] == ("other", "="):
                fields[piece[k + 1][1]] = piece[k + 3 :]
                break
        else:
            others.append(piece)

    def whole(piece: list[tuple[str, str]], seen: frozenset = frozenset()) -> str:
        out = []
        for kind, value in piece:
            if kind == "text":
                out.append(value)
            elif kind == "name" and value in fields and value not in seen:
                out.append(whole(fields[value], seen | {value}))
        return "".join(out)

    def has_stage(text: str) -> bool:
        return bool(re.search(r"\bvoid\s+(?:vertex|fragment|sky|start|process|fog)\s*\(", text))

    named = [whole(piece) for piece in fields.values()]
    inline = [whole(piece) for piece in others]
    heads = [t for t in named + inline if "shader_type" in t and not has_stage(t)]
    programs = []
    own = [
        text
        for text, piece in zip(inline, others, strict=True)
        if any(kind == "text" and has_stage(t) for kind, t in piece)
    ]
    for text in named + own:
        if has_stage(text):
            programs += [text] if "shader_type" in text else [head + text for head in heads] or [text]
    return list(dict.fromkeys(programs))


def declarations(code: str) -> list[tuple[int, str, str]]:
    """What a shader declares: the depth of its braces (0: outside functions), its kind and its name."""
    found = []
    for m in DECLARED.finditer(code):
        depth = code.count("{", 0, m.start()) - code.count("}", 0, m.start())
        before = code[: m.start()].rstrip()
        if m[3] and depth == 0 and not before.endswith((",", "(")):
            found.append((0, "function", m[2]))
            continue
        parameter = depth == 0 and before.endswith((",", "("))
        found.append((1 if parameter else depth, "variable", m[2]))
        rest = re.sub(r"\([^()]*\)", "", re.sub(r"\([^()]*\)", "", m[4] or ""))
        if not parameter and not m[3]:  # float a = 1.0, b = 2.0;
            found += [(depth, "variable", name) for name in re.findall(r",\s*([A-Za-z_]\w*)\s*(?:=|,|$)", rest)]
    return found


def clashes(program: str) -> list[str]:
    code = re.sub(r"//[^\n]*|/\*.*?\*/", "", program, flags=re.S)
    kind = re.search(r"shader_type\s+(\w+)", code)
    assert kind, "a shader without its type"
    assert kind[1] in BUILT_INS, kind[1]
    taken, wrong, outer = BUILT_INS[kind[1]] | FUNCTIONS, [], set()
    for depth, what, name in declarations(code):
        if name in taken:
            wrong.append(f"{what} {name} is a built-in name of {kind[1]} shaders")
        if name in outer and name not in STAGES and not name.isupper() | (depth == 0):
            wrong.append(f"{what} {name} is already a uniform, varying, constant or function")
        if depth == 0:
            outer.add(name)
    return wrong


PROGRAMS = [(path, code) for path in SOURCES for code in shaders(path.read_text(encoding="utf-8"))]


def test_every_shader_of_the_game_is_read():
    files = {
        p.name
        for p in SOURCES
        if re.search(r"void (?:vertex|fragment|sky|start|process|fog)\(\)", p.read_text(encoding="utf-8"))
    }
    assert len(files) >= 10
    assert files == {path.name for path, _ in PROGRAMS}
    # The seven texts of the thermographic camera share a head, and so do the four of what falls.
    assert sum(path.name == "HeatView.cs" for path, _ in PROGRAMS) == 7
    assert sum(path.name == "Precipitation.cs" for path, _ in PROGRAMS) == 4
    snow = [code for path, code in PROGRAMS if path.name == "WeatherFilm.cs" and "highest" in code]
    assert len(snow) == 1
    names = {name for _, _, name in declarations(snow[0])}
    assert {"HANGS", "TOLERANT", "patches", "at", "roof", "hangs", "vertex", "fragment"} <= names


@pytest.mark.parametrize("path", sorted({path for path, _ in PROGRAMS}), ids=lambda p: p.stem)
def test_no_name_hides_a_built_in(path):
    wrong = [w for p, code in PROGRAMS if p == path for w in clashes(code)]
    assert not wrong, "\n".join(wrong)


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("const vec2 RIM = vec2(1.0);", "RIM"),
        ("uniform vec4 LIGHT : source_color;", "LIGHT"),
        ("varying float FOG;", "FOG"),
        ("float mix(float a) { return a; }", "mix"),
        ("float f(vec3 VIEW) { return 1.0; }", "VIEW"),
        ("void light() { float DEPTH = 1.0; }", "DEPTH"),
        ("void light() { float a = max(1.0, 2.0), AO = 1.0; }", "AO"),
        ("void light() { for (int UV = 0; UV < 2; UV++) { } }", "UV"),
        ("uniform float rise; void light() { float rise = 1.0; }", "rise"),
    ],
)
def test_a_clash_is_found(line, name):
    good = "shader_type spatial;\nvoid fragment() { vec3 own = vec3(NORMAL.x, 0.0, 1.0); ALBEDO = own; }\n"
    assert clashes(good) == []
    found = clashes(good + line)
    assert len(found) == 1
    assert f" {name} " in found[0]
