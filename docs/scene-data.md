# Scene data for other engines

`tests/parity/scene.json` holds the scene of version 3 (Godot) as data: the site, the 13 station types, what every step changes, shapes and
looks. The Unreal version (5) and later the native Unity version (4) build their scene from it, so that a seed looks and plays the same without
copying positions by hand (task T-409). The rules themselves have their own fixtures ([development](development.md)).

```bash
uv run python scripts/scene_data.py            # write the file (needs the .NET 10 SDK, never Godot)
uv run python scripts/scene_data.py --check    # fail if it is stale or wrong
uv run python scripts/scene_data.py --schema   # only check its fields and names (no .NET)
```

`godot/scene_export` (C#) reads the game's plan code (`godot/src`, the files of `godot/PureCode.props`) and `cases/pool.yaml`. Never edit
the file by hand: change the game or the pool and write it again. The fields are defined in `src/hv_game/scene_data.py`; a wrong, missing or unknown
field, or a name that points to nothing, is an error. `tests/scene_shapes.py` has the formulas of this page as short Python functions.

## Axes and units

Metres, and the axes of the pool: **x** right, **y** up, **z** towards the gate; right-handed, as in Godot and three.js. A `turn` is a unit
quaternion `[x, y, z, w]`; without `turn` nothing is turned. A thing with `at` and `turn` puts a point `p` of its own frame at `at + turn * p`.

| | Unreal | Unity |
|---|---|---|
| System | centimetres, z up, left-handed ([Epic][ue-axes]) | metres, y up, left-handed |
| Point (x, y, z) | (-z, x, y) * 100 | (x, y, -z) |
| Turn (x, y, z, w) | (z, -x, -y, w) | (-x, -y, z, w) |
| Size [w, h, d] | (d, w, h) * 100 | (w, h, d) |
| Turn of a degrees about up | yaw = -a | y = -a |
| A station's front (+z) | -X | -Z |

Convert `at` and `turn` of everything the same way and leave the order of parents as it is. The file's worked example (`axes.example`, checked
by the tests) is a point of a station in the fourth slot, which looks at 270 degrees:

| | Here | Unreal | Unity |
|---|---|---|---|
| Station | (7.5, 0, -4) | (400, 750, 0) | (7.5, 0, 4) |
| Turn | (0, 0.7071, 0, -0.7071) | (0, 0, -0.7071, -0.7071) | (0, -0.7071, 0, -0.7071) |
| Point in the station | (0.3, 1.1, 0.25) | (-25, 30, 110) | (0.3, 1.1, -0.25) |
| Point in the world | (7.25, 1.1, -3.7) | (370, 725, 110) | (7.25, 1.1, 3.7) |

- **Boxes given as lowest and highest corner** (`box`, `obstacles`): convert both corners, then sort them again per axis, because -z swaps
  which one is lower. Example: (-0.65, 0, -0.55) to (0.65, 0.15, 0.35) becomes in Unreal (-35, -65, 0) to (55, 65, 15).
- **Triangles** in the file are clockwise seen from outside, the side Godot draws ([Godot][godot-winding]). They still look clockwise after the
  conversion, because the handedness changes with it. Unity: keep the order. **Unreal: swap two corners of each triangle**, because
  Unreal counts counter-clockwise as the front ([Chaos API][ue-winding]; for drawn meshes only a [forum answer][ue-winding-forum]). See [Open points](#open-points).
- **Unity version 2 of this project does not convert**: it uses the pool's x and z as they are and so shows the mirror image. Do not mix its
  positions with converted ones.
- The rules always count in the pool's x and z. Convert the player's position back before giving it to them.

## The file

| Key | Content |
|---|---|
| `layout` | the area, the start, the five slots and the kiosk's slot: place, turn and the approach point of each |
| `site` | ground, fence, gate, transformer, portal, route, props, signs, live parts |
| `cables` | cable pieces at the transformer, and the numbers for the trench covers of a run |
| `stations` | each station type once, in its own frame: origin on the ground, front +z |
| `cases` | each case and emergency: its station, thermal data, and what the rules see after each step |
| `casualty` | C10: place, contact point, four poses |
| `surroundings` | trees, bushes, grass, road, buildings, pylons and lines outside the fence |
| `light` | direction to the sun, its colour, the haze |
| `looks`, `shapes` | tables that the `draw` lists name |
| `heat` | what the pieces are to the thermographic camera, named by `draw` lists too |
| `samples` | six shapes with corners, normals and triangles, to test a generator |

A station in the world is its slot's `at` and `turn`; nothing is repeated per slot. The kiosk is the same for all four emergencies. Numbers have
five decimals, turns seven. `format` is 2: since T-445 the drawn pieces have `heat`; a strict reader of format 1 must learn that field.

### Parts

| Field | Meaning |
|---|---|
| `id` | the name; the second part of the same name has ` #2` |
| `at`, `turn` | the middle of the underside; with `centred`, the middle |
| `size` | width, height, depth: the box for rules, collider and aim |
| `group` | the part is in the frame of this group of the station (`groups`: place, `hidden`) and moves and hides with it |
| `hidden` | not shown until an effect shows it; its `obstacle`, `collider` and `aim` count all the same |
| `draw` | what is seen: shape, look, place and turn in the part's frame. No `draw`: never seen, only for rules and camera |
| `obstacle` | the player's footprint cannot enter it; solid parts that hang above a raised hand (the portal's beam) have only a `collider` |
| `collider` | `solid` stops the aim and the camera, `camera_only` only the camera. It has the part's `size` |
| `aim` | what the aim finds and its label: `solid` (blocks the aim), `live`, `target`, `screen`; its box in the part's frame |
| `sign` | text (lines split by `\n`), colour, letter size `font_m`, line distance `line_m`, middle of the text `text_at` |

`details` and `connections` are only drawn: they have no collider and no aim. A connection is shown until the step `until` is done, or only after
the step `after`.

### Rules of a station

- `targets`: point, box and facing in the station's frame, before any step. A target with `aim_radius_m` is a ball for the aim.
- `live`: live parts in the order of the rules' index. `box` is lowest corner, then highest.
- `obstacles`: boxes in the station's frame, before any step.
- `ladders`: foot place and turn when `stored` and when `raised`, where the player stands, and what is drawn.
- `cases.<id>.steps`: after a step, only the `obstacles` and `targets` that changed. `ladder` says that the step goes `up` or `down`.

### Effects

`effects` lists what is seen after a step on `target`; with `nth` only after the nth such step. Each change names a `part` (the first of that
name) or a `group`, and has the new state: `at`, `turn`, `size` (of the aim box), `shown`, `look`, `aim` (false: the aim no longer finds it),
`pose` (of the casualty).

| `special` | |
|---|---|
| `fire_out` | the flames, smoke and light of `fire` go out |
| `thermogram` | the C06 picture appears on the part |
| `save_reading` | C12 stores the reading of the camera |

An emergency with `effect: smoke` shows the group `emergency_smoke` of the kiosk; `overheat` makes the part of `site.overheat` glow. The kiosk's
`alarm_lamp` blinks between its look and the colour `lit` while the emergency runs.

### Looks

| Field | Meaning |
|---|---|
| `colour` | sRGB |
| `tint` | linear RGB to multiply the texture with (may be above 1); without a texture it is the colour |
| `textures`, `tile_m` | files in the repository and the side of one tile in metres |
| `roughness` | 0 to 1, as in Unreal and glTF; Unity's smoothness is 1 - roughness. **With a roughness map use the map alone**: the number is only its mean, for the low quality without maps. Never multiply the two |
| `metallic` | 0 to 1, as in Unreal, Unity and glTF |
| `specular` | Godot's scale, see below |
| `relief` | `stranded` for a rope of wires along the shape, `brushed` for a bar |
| `emission`, `alpha`, `unlit` | glow colour, opacity, drawn without light |
| `wire` | the fence: a mask of `meshes` x `meshes` diamonds per tile that covers the share `cover` |

**Specular:** a surface seen straight on mirrors 0.16 s² of the light in [Godot][godot-f0]. The same share is 2 s² on Unreal's scale (0.5 is 4 %,
[Epic][ue-specular]) and 4 s² as [glTF's `specularFactor`][gltf-specular] (1.0 is 4 %). So 0.5 is 0.5 in Unreal and **1.0 in glTF**, and 0.3 is
0.18 and 0.36. The 0.3 of most looks only makes up for too bright sky reflections in Godot's renderer; start with 4 % in another engine.

**Normal maps** are green-up (OpenGL style), as [Godot][godot-normal] and [Unity][unity-normal] want them: do not flip them in Unity. Unreal wants
green-down: turn on *Flip Green Channel* ([texture][ue-flip]) or *Flip Normal Map Green Channel* ([import][ue-import]).

Textures are laid in metres (position on the surface divided by `tile_m`), not stretched over a part.

### Heat

For the thermographic camera's picture of the whole site ([safety basis](safety-basis.md)). Each piece of a `draw` list has the name of an entry in
the table `heat`; a piece without one is not in the picture (the painted route line).

| Field | Meaning |
|---|---|
| `kind` | the row of version 3's `HeatTable.Rows` (`godot/src/World/HeatTable.cs`): rise over the air, how it mirrors, what the weather does to it. `thermogram` shows C06's own picture |
| `from_m`, `height_m` | the gradient runs from this height over this height. It is measured in the frame that the piece's `at` is written in, not in the piece's own |
| `share` | the part of the rise that a sign or handle takes over from what it is mounted on; without it 1 |
| `coat` | how the sun warms it: `light` or `dark` paint, `metal` |

Trench covers and their joints are `concrete`, props and the buildings outside `unloaded`, conductors of the lines `conductor`, grass and plants `plants`.

### Shapes

Every shape lies around its middle, except `turned`, which stands on its lowest point. Sizes are [w along x, h along y, d along z].

| Type | How to build it |
|---|---|
| `box` | a box |
| `rounded_box` | each face has a grid of 4 x 4 corners at -v, r - v, v - r, v (v: half the size). For each corner: `inner` = the corner limited to +-(v - r), then the point is `inner` + r * unit(corner - inner), and that unit vector is the normal |
| `panel` | back w x h at z = -d/2; front smaller by `bevel` on each side at z = +d/2; no back face |
| `louvre` | wedge: section (y, z) = (-h/2, -d/2), (-h/2, d/2), (h/2, -d/2) along x |
| `cylinder` | upright, `sides` flat sides, first corner at +z |
| `round` | turned from (radius, y), with r = diameter/2, H = height/2, b = `bevel`: (0, -H), (r-b, -H), (r, b-H), (r, H-b), (r-b, H), (0, H). With `waist` k also (r, -0.3H), (rk, -0.2H), (rk, 0.2H), (r, 0.3H) between the third and fourth |
| `turned` | turned from `outline` [radius, y] about y: corner s at (r sin a, y, r cos a), a = 360 s / `sides` |
| `plane` | w x h, seen from +z |
| `polygon` | flat outline [x, y], seen from +z |
| `puff` | a soft round spot of smoke that always faces the camera |

An engine may use smoother shapes of its own, but each must stay inside the part's `size`: what can be touched has to be where it is seen.

### Models

`site.props` and `casualty.model` name .glb files. Their inside is glTF's: metres, y up, right-handed, front +z ([glTF][gltf-axes]), the same axes as
this file. An importer converts a .glb **by its own rule**, not by the table above, so it needs one more turn. To place a prop:

1. Import the file and add the extra turn of the table below, inside the prop's own `turn`.
2. Measure the box around all its meshes. Scale all axes alike until it is `height_m` high.
3. Move it so that the box is centred on the prop's place in both ground axes and stands on the ground.
4. Apply the converted `at` and `turn`.

| Importer | Its rule for (x, y, z) | Extra turn to match this page |
|---|---|---|
| Unity, glTFast 4 and later | (-x, y, z) ([guide][gltfast]) | 180 degrees about up |
| Unreal, Interchange | unverified; we expect (x, z, y) * 100, front to +Y, as [another plugin][vrm] does it | then yaw +90 degrees |

Check it with these. Sizes are width x height x depth in this file's axes after scaling, before `turn`:

| Model | Size | What to look at |
|---|---|---|
| `Sign_AFrame.glb` | 0.50 x 0.90 x 0.46 | the boards face +z and -z. In place (`turn` -45 degrees) one board **faces the middle of the site**, the other the corner; with a wrong quarter turn they stand edge-on |
| `Toolbox.glb` | 0.24 x 0.25 x 0.61 | long side along z |
| `TrafficCone.glb` | 0.53 x 0.50 x 0.53 | upright |
| `Worker.glb` | 1.80 high | the face looks along +z: before any `turn` to **-X in Unreal**, -Z in Unity. This one also shows a half turn too much |

The worker's game code turns it by 180 degrees, because the player and the casualty look along -z in their own frame.

### Trench covers

The covers depend on the run, so only the rule and one example (`cables.example`, seed 42) are in the file. All numbers are in `cables.trench`;
a station's `cables` has the line behind it (`back_z`) and the `entries`. Lay strips in this order; a new strip leaves out what already has a
cover. A *branch* from a to b is a strip of width `branch_w` around the line, half a width longer at both ends.

1. Trunk of width `trunk_w` along z = `trunk_z`: from `slab_x` to `end_x`, then from the western station farthest out (or `-south_x`) to `-slab_x`.
2. For x = -1 and 1: branches (`south_x`, `trunk_z`) to (`south_x`, `mast_z`) to (`mast_x`, `mast_z`), all x with that sign.
3. For each station in the order of the run: start on the trunk at the x of its back line. A station with |x| < `south_x` starts at x = `south_x`
   and the z of its back line, with a branch from the trunk to there. For each entry: a branch along the back line to the entry's x, then one
   to the entry, half a width short.
4. Kiosk: from the trunk, at the x of the back line of the nearest eastern station (none: area/2 - 1), to the z of its entry, then to its back
   line, then as in step 3.

Joints divide each cover into pieces of about 0.75 m. `cover_m` is how far a cover stands out of the ground. `trench_covers` in `tests/scene_shapes.py` is this rule in code.

### Surroundings

Plants are [x, z, height, crown radius]. A wire hangs 4 * `sag_m` * t * (1 - t) below the straight line, t from 0 to 1. A tower's `members`
([x, y, z, x, y, z, thickness]) are in its own frame, with the line along +z. The building and the far houses are meshes with colours in linear RGB.

## What is not in the file

| Missing | Why, and where it is |
|---|---|
| Sky, clouds, grass, leaves, dirt on surfaces, metal relief, fence mask, soft shadows on the ground | painted by code as pictures or shaders; each engine has better means of its own. Code: `godot/src/World` |
| Strength of sun and sky light, exposure | belongs to Godot's renderer; match it by eye |
| Movement of flames, smoke, sparks and the blinking lamp | the file has places, sizes and colours; the movement is in `FireEffect.cs`, `CasualtyEffect.cs`, `WorldRoot.cs` |
| Worker, tools and PPE in the hand | `web/assets/models/Worker.glb` and code. The casualty's poses are for the joints of a simple figure (`casualty.boxes`); `CasualtyRig.cs` puts the worker's bones into them |
| SCADA picture, thermograms | drawn from the rules' view models (`tests/parity/viewmodels.json`) |
| Panels, texts of the user interface, sounds | not part of the scene |

## Open points

No Unreal was available to test this. Checked with Epic's public documentation: axes, units and the switches for green. **Not verified:**

- **Interchange's rule for .glb files.** Epic's public pages do not state it. Import `Worker.glb` first and look where the face points.
- **The front side of drawn triangles.** Epic states counter-clockwise only for its physics meshes. Build one sample box first; if you see
  its inside, do not swap the corners.
- **That Unreal wants green-down.** Epic's pages only say that maps of some other engines have green the other way round ([Epic][ue-skin]). Light a wall
  of `concrete` from above: the upper edges of dents must be dark.

[godot-winding]: https://docs.godotengine.org/en/stable/tutorials/3d/procedural_geometry/arraymesh.html
[godot-normal]: https://docs.godotengine.org/en/stable/tutorials/3d/standard_material_3d.html#normal-map
[godot-f0]: https://github.com/godotengine/godot/blob/master/drivers/gles3/shaders/scene.glsl
[ue-winding]: https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Chaos/FTriangleMesh
[ue-winding-forum]: https://forums.unrealengine.com/t/understanding-vertices-in-procedural-mesh-component/365994
[ue-specular]: https://dev.epicgames.com/documentation/en-us/unreal-engine/physically-based-materials-in-unreal-engine
[ue-flip]: https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/Texture?application_version=5.5
[ue-import]: https://dev.epicgames.com/documentation/unreal-engine/interchange-import-reference-in-unreal-engine
[ue-skin]: https://dev.epicgames.com/documentation/unreal-engine/creating-human-skin-in-unreal-engine
[ue-axes]: https://dev.epicgames.com/documentation/en-us/unreal-engine/coordinate-system-and-spaces-in-unreal-engine
[unity-normal]: https://docs.unity3d.com/Manual/StandardShaderMaterialParameterNormalMap.html
[gltf-axes]: https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#coordinate-system-and-units
[gltf-specular]: https://github.com/KhronosGroup/glTF/blob/main/extensions/2.0/Khronos/KHR_materials_specular/README.md
[gltfast]: https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.7/manual/UpgradeGuides.html
[vrm]: https://github.com/lifelike-and-believable/VMCLiveLink/pull/99/files
