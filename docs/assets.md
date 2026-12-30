# Third-party assets

Open-source 3D models and textures used by the three.js game. They live in `web/assets/` (served with the game,
also at `/play/assets/` on Pages) and are loaded by `web/js/assets.js`. The Unity version can re-fetch the
full-resolution sources from the links below. Licences of code, packages and engines:
[THIRD_PARTY_NOTICES.md](https://github.com/farevalon/hv_game/blob/main/THIRD_PARTY_NOTICES.md).

Rules:

- **Licence**: CC0 1.0 only for models, textures and music in the repository; the letters of the Unity desktop game have the SIL Open Font License 1.1 ([below](#letters-of-the-unity-desktop-game)). CC BY models (e.g. from Sketchfab) may be added later if the
  exact credit line is recorded here and shown in the game's credits screen.
- **Untrusted downloads**: every file was downloaded into a scratch folder, checked (glTF JSON read, no external
  URIs, images opened and re-encoded), and only models and images were copied. No scripts, `.blend`, `.usdc` or
  other files from the archives are included.
- **Size**: every file is under 2 MB (the `check-added-large-files` limit is 2000 KB); textures are at most
  1024 px; the whole `web/assets/` folder is about 3.4 MB.
- **REUSE**: each source has an annotation in `REUSE.toml`; the CC0 text is in `LICENSES/CC0-1.0.txt`.

## Character

| File | Source | Author | Licence | Size | Use |
|---|---|---|---|---|---|
| `web/assets/models/Worker.glb` | [Poly Pizza: Worker](https://poly.pizza/m/Yg2bQZO6Hj) (GLB from `static.poly.pizza/3a5f3056-ffe6-42eb-bd52-122afcbd22b2.glb`) | Quaternius | CC0 1.0 | 1,344,928 B | The player's worker (third person) |

Details (read from the glTF JSON):

- Rigged, 62 joints, 4 skinned meshes (`Worker_Feet`, `Worker_Legs`, `Worker_Body`, `Worker_Head`), 5,240 triangles,
  plain colour materials (no textures), self-contained GLB (no external buffers or images).
- The Godot version rounds this model once at load (`godot/src/Player/WorkerMesh.cs`, about 30,000 triangles near by, the
  model's own number from afar) and paints cloth, face and reflective tape itself (`WorkerPaint.cs`). No further files.
- Wears a yellow hard hat (material `Worker_Yellow` in `Worker_Head`) and an orange vest (`Worker_Vest`,
  `Worker_Yellow` in `Worker_Body`). `player.js` recolours these for the PPE states (insulating helmet white, arc
  suit navy with reflective stripes, unsuitable fleece magenta) and adds the visor, gloves and tool on bone holders.
- Height in the bind pose: about 1.86 m to the top of the hard hat; the game scales it to 1.8 m.
- Animation clips (prefix `CharacterArmature|`) used by the game: `Idle`, `Walk`, `Run`, `Interact`, `Wave`,
  `HitRecieve`, `Death` (mapping in `CLIP_FOR`, `web/js/player.js`). The weapon clips are not used.
- Attachment bones: `Head` (visor), `Wrist.R` (tool, glove), `Wrist.L` (glove), `Chest` (spark and smoke origin);
  three.js drops the dots from the names (`WristR`).

### Unity (version 2)

- `unity/Assets/Resources/Models/Worker.glb` is a byte-identical copy of `web/assets/models/Worker.glb` (same source,
  author and CC0 licence; Git LFS like every Unity binary). It is imported in the Editor by glTFast
  (`com.unity.cloud.gltfast`, pinned in `unity/Packages/manifest.json`), loaded from Resources by
  `PlayerView` (T-265), scaled to 1.8 m and drawn with the project's URP greybox material in each glTF material's
  base colour. `Idle`, `Walk` and `Run` are blended by speed through a PlayableGraph (no Animator Controller
  asset); the other clips are not used yet. If the import is missing, a primitive worker stands in.

## Props

| File | Source | Author | Licence | Size | Use |
|---|---|---|---|---|---|
| `web/assets/props/TrafficCone.glb` | [Poly Pizza: Traffic Cone](https://poly.pizza/m/lAx8JytxGD) | Quaternius | CC0 1.0 | 8,280 B | Cones in the corners of the section (0.5 m) |
| `web/assets/props/Sign_AFrame.glb` | [Poly Pizza: Sign](https://poly.pizza/m/4MSsNFk5fc) | Quaternius | CC0 1.0 | 16,576 B | A-frame warning stand (0.9 m) |
| `web/assets/props/Toolbox.glb` | [Poly Pizza: Toolbox](https://poly.pizza/m/3ImQcIK0Gp) | CreativeTrio | CC0 1.0 | 18,656 B | Toolbox (0.25 m) |

The props come from FBX conversions with large node scales; `placeProp()` scales each to a target height. They
are decoration only (no collision) and stand in the corners, off the route and outside every zone. The Unity client
(version 2, T-278) uses the same three files, copied unchanged to `unity/Assets/Resources/Props/TrafficCone.glb`,
`unity/Assets/Resources/Props/Sign_AFrame.glb` and `unity/Assets/Resources/Props/Toolbox.glb` (Git LFS, same
authors and licence). glTFast imports them in the Editor; `SiteBuilder` places them as scene.js `placeProps`
(`SitePlan.Props`), scales each to its height and draws it with the URP greybox material in each glTF material's
colour (the toolbox keeps its base texture), without colliders. Two ladders
from Poly Pizza ([Ladder](https://poly.pizza/m/h2xOIRr1OP), Quaternius; [Metal Ladder](https://poly.pizza/m/9clpHNZoya),
hat_my_guy; both CC0) were checked but are not used: the game's ladder is built from primitives.

## Textures

Each set is `<Set>_albedo.jpg` (sRGB), `<Set>_normal.jpg` (OpenGL convention) and `<Set>_rm.jpg` (green =
roughness, blue = metalness, the channels three.js reads), 512 px (gravel 1024 px, rm maps half size). UVs are in
metres, so each texture repeats at the tile size below.

| Folder in `web/assets/textures/` | Source | Author | Licence | Size (all maps) | Use in the game | Tile |
|---|---|---|---|---|---|---|
| `Gravel/` | [Poly Haven: Gravel Floor 02](https://polyhaven.com/a/gravel_floor_02) | Dimitrios Savva, Jenelle van Heerden | CC0 1.0 | 1,028,543 B | Ground | 2 m |
| `Concrete/` | [Poly Haven: Concrete Floor 02](https://polyhaven.com/a/concrete_floor_02) | Rob Tuytel | CC0 1.0 | 120,413 B | Walkway, transformer slab, plinth | 2 m |
| `PaintedSteel_Cabinet/` | [Poly Haven: Blue Metal Plate](https://polyhaven.com/a/blue_metal_plate) | Rob Tuytel | CC0 1.0 | 21,255 B | Switchgear and LV cabinets (tinted RAL 7035) | 2.5 m |
| `PaintedSteel_Weathered/` | [Poly Haven: Green Metal Rust](https://polyhaven.com/a/green_metal_rust) | Rob Tuytel | CC0 1.0 | 18,339 B | Transformer tanks and radiators (tinted RAL 7033) | 1 m |
| `GalvanisedSteel/` | [ambientCG: Metal032](https://ambientcg.com/view?id=Metal032) | Lennart Demes (ambientCG) | CC0 1.0 | 9,192 B | Portal, masts, supports, fence posts | 1 m |
| `Fence_ChainLink/` | [ambientCG: Fence006](https://ambientcg.com/view?id=Fence006) | Lennart Demes (ambientCG) | CC0 1.0 | 697,733 B | Perimeter fence (albedo only; alpha = wire) | 0.5 m |
| `HazardStripes/` | [ambientCG: PaintedMetal016](https://ambientcg.com/view?id=PaintedMetal016) | Lennart Demes (ambientCG) | CC0 1.0 | 154,754 B | C01 barrier rail | 1 m |

Changes made to the sources (allowed by CC0): resized and re-encoded; the two `PaintedSteel_*` albedos were
desaturated and flattened to a light grey so that the material colour tints them; roughness and metalness were
packed into the `rm` map; the fence colour and opacity maps were merged into one RGBA PNG. Two further CC0 sets
from the same search (Poly Haven Metal Plate as tread plate, ambientCG PaintedMetal017 as a danger sign) are not
used and were left out.

### Unity (version 2)

The Unity client uses the same CC0 sets (T-264), copied to `unity/Assets/Textures/<Set>/` (Git LFS) with one URP
Simple Lit material per set in `unity/Assets/Resources/Materials/`. Only the albedo and normal maps are copied (URP
Simple Lit has no roughness map; each material takes v1's roughness as a constant); the gravel normal map is
imported at 1024 px like v1's (T-279; it was 512 px). Every textured box has UVs in metres on each face as v1's
`metricUv` (`ShapeMeshes.Box`/`RoundedBox`, T-279), so the materials tile 1 / tile size and each tile shows at its
real size; the smoothness of each material is 1 - v1's roughness, and the dark cabinet parts get `MAT.cabinetDark`'s
own at runtime (`tests/test_unity_stripping.py` compares tile sizes and smoothness with assets.js and scene.js).
URP Simple Lit keeps the normal-map strength at 1 and has no roughness map (docs/future-features.md). The Unity
copy of `Fence_ChainLink_albedo.png` keeps the source's alpha (the wire) and sets every
pixel's colour to v1's wire colour 0xc3c9ce, as v1 uses only the alpha. Authors, sources and licences are the same
as in the table above; `REUSE.toml` annotates the image files in both folders (the `.meta` files are the project's own).

### Unity for the desktop (version 4)

The desktop version uses version 3's sets (next section), copied unchanged to `unity/Assets/Resources/Scene/Textures/` (Git LFS; same
authors and licences). A browser build reduces them to 32 pixels, because version 2 does not use them. The fence's wires, the relief of
conductors, the patches on the ground and the dirt on steel are painted by the game (`SurfacePictures`).

### Letters of the Unity desktop game

`unity/Assets/Resources/Fonts/HvTrainerSans-*.ttf` (T-477) are made from **Open Sans SemiBold**, © 2020 The Open Sans Project Authors
([source](https://github.com/googlefonts/opensans)), SIL Open Font License 1.1, the font of Godot's panels. `scripts/unity_font.py` takes it from the frozen Godot build
(`builds/v3.3.0/game/HvGame.exe`) and writes four files: regular and bold for dark letters, and both again for white letters on a dark fill (`OnDark`). Changes:

- only the characters of European languages are left;
- the symbols of the game (tick, cross, warning sign, no entry, clock, hearts, circles, squares, arrow, flash, information) are our own drawings;
- dark letters are a little stronger, because Unity's way of mixing colours makes them thinner; bold is made as Godot makes it;
- the space between lines is Godot's;
- the name is "HV Trainer Sans". `OFL.txt` beside the files is the licence, and goes into the built game with them.

The files are in plain git, not in Git LFS: `tests/test_unity_font.py` reads them in CI.

### Godot (version 3)

The Godot version has its own sets (T-376) in `godot/textures/<Set>/`, apart from `web/assets/`, so the browser game does
not change. Each has `<Set>_albedo.jpg` (sRGB), `<Set>_normal.jpg` (OpenGL convention) and `<Set>_rough.jpg` (grey, 512 px).
The licence was read on each asset's own page on 2026-12-28. All sets together are 2.8 MB.

| Folder in `godot/textures/` | Source | Author | Licence | Use in the game | Tile |
|---|---|---|---|---|---|
| `Gravel/` | [Poly Haven: gravel_stones](https://polyhaven.com/a/gravel_stones) | Amal Kumar | CC0 1.0 | Ground | 2 m |
| `Walkway/` | [Poly Haven: dirty_concrete](https://polyhaven.com/a/dirty_concrete) | Rob Tuytel | CC0 1.0 | Walkway | 3 m |
| `Concrete/` | [Poly Haven: concrete_floor_worn_001](https://polyhaven.com/a/concrete_floor_worn_001) | Dimitrios Savva, Rico Cilliers | CC0 1.0 | Slabs, plinths | 3 m |
| `PaintedSteel/` | [ambientCG: SurfaceImperfections003](https://ambientcg.com/view?id=SurfaceImperfections003), [013](https://ambientcg.com/view?id=SurfaceImperfections013), [015](https://ambientcg.com/view?id=SurfaceImperfections015), [Metal062B](https://ambientcg.com/view?id=Metal062B); normal map from v1's `PaintedSteel_Cabinet`; colour and roughness evened out to 40 % of their contrast (T-395) | Lennart Demes (ambientCG), Rob Tuytel | CC0 1.0 | Cabinets | 2.5 m |
| `PaintedSteelOutdoor/` | the same ambientCG files; normal map from v1's `PaintedSteel_Weathered` | Lennart Demes (ambientCG), Rob Tuytel | CC0 1.0 | Transformer tanks, radiators | 2 m |
| `GalvanisedSteel/` | [ambientCG: Metal062B](https://ambientcg.com/view?id=Metal062B) for the fine streaks; the zinc crystals are computed | Lennart Demes (ambientCG) | CC0 1.0 | Portal, masts, supports, fence posts | 1 m |

Changes made to the sources (allowed by CC0): resized to at most 1024 px and re-encoded; every albedo scaled to the mean
colour of v1's set for the same surface, so that the light needs no new tuning; large patches flattened in the gravel and
softened in the walkway, because they would show the tile
(T-385: its dark dirt spots too, in all three maps); the steel sets composed from the smear, scratch and blotch maps.

## Trailer

`web/assets/trailer/trailer.mp4` and `poster.jpg` are a recording of the game itself (made with
`scripts/record_trailer.mjs`, see [Development](development.md#trailer)), licensed like the project's own content
(all rights reserved, LicenseRef-Proprietary; see `REUSE.toml` and `LICENSE`). The models and textures it shows are the CC0 assets credited on this page.

The trailer's music is CC0, not part of the project's own content; the audio file itself is not in the repository
(`scripts/record_trailer.mjs` reads it from `TRAILER_MUSIC`):

| Track | Source | Author | Licence | Use |
|---|---|---|---|---|
| Tense Future Loop (`tensefutureloop.ogg`, 59 s) | [OpenGameArt: Tense Future Loop](https://opengameart.org/content/tense-future-loop) | gmason | CC0 1.0 (as stated on the page; [snapshot 2026-12-22](https://web.archive.org/web/20261222124620/https://opengameart.org/content/tense-future-loop)) | First 45 s under the trailer, 1 s fade-in, 2 s fade-out, AAC 80 kbit/s |

## Candidates not included

Sketchfab models need a signed-in account to download, so these were found but not downloaded. They are CC BY
(Sketchfab's "CC Attribution", CC BY 4.0) unless marked; check the licence on the page when downloading and record
the credit line in the form `"<title>" (<url>) by <author> is licensed under CC BY 4.0`.

| Model | Author | URL | Licence (per Sketchfab search API) | Faces |
|---|---|---|---|---|
| Electrical Transformer Substation (FREE) | Andrey.Chegodaev | <https://sketchfab.com/3d-models/2f176ef6ead04fff8459406e1d1ee91c> | CC BY | 327 |
| Old Soviet Transformer Low-Poly | MrUnity (MrUnityCreations) | <https://sketchfab.com/3d-models/13124cf4ef264a2eabe79b92679d6d49> | CC BY | 2,594 |
| Disconnector | GeniusPilot2016 | <https://sketchfab.com/3d-models/04bb5742d3c444de81a7d1651e275f17> | CC BY | 2,364 |
| Electrical Breaker Panel Box – LP model | Nikoleta.Zhecheva | <https://sketchfab.com/3d-models/4b12b4e00fc14f95beb55d7016eaf28d> | CC BY | 4,698 |
| Electrical cabinet | pinokio21 | <https://sketchfab.com/3d-models/e25417f2da1e4308ba4fcd3eda740b33> | CC BY | 124 |
| Fire Extinguisher | Loïc (loichuet1) | <https://sketchfab.com/3d-models/5676b179b3b744c0aaae53a3dcea2300> | CC BY | 2,792 |
| Wooden Cable Drum | Aparicio Silva 3D | <https://sketchfab.com/3d-models/90120b2f0348407b8071577e85766827> | CC BY | 11,570 |
| Village Ladder – Low Poly Medieval | Avramania | <https://sketchfab.com/3d-models/b5ee3e7fbb0049059bf23a6724eebc1b> | CC0 | 268 |

No CC0 fire extinguisher was found on Poly Pizza (only CC BY 3.0 ones).

## Software in the Quest build (Godot, version 3.1)

| Component | Source | Author | Licence | Use |
|---|---|---|---|---|
| Godot OpenXR vendors plugin 5.2.1-stable | [GodotVR/godot_openxr_vendors](https://github.com/GodotVR/godot_openxr_vendors/releases/tag/5.2.1-stable) | Godot XR contributors | MIT; the headset makers' loaders and SDK parts in it keep their own licences (files in the plugin's folder) | Meta's OpenXR loader and the manifest entries for the headsets |

The plugin is not in the repository: `scripts/godot_quest.py prepare` downloads the pinned release in
`godot-quest.yml` and checks its SHA-256. Only the Quest APK contains it, never the desktop builds.
