# Third-party notices

This project's own code and content are proprietary ([LICENSE](LICENSE)). This page lists the parts made by others. Licences were read on each
part's own licence page on 2026-12-28; what could not be verified says so. `REUSE.toml` has the licence of every file in the repository.

## Unity packages (versions 2 and 4)

The packages are **not in this repository**: `unity/Packages/manifest.json` names them and the Unity Editor fetches them. Parts of them are inside built games.
`tests/test_third_party.py` fails when a package of the manifest is missing here.

| Package | Licence |
|---|---|
| `com.unity.cloud.gltfast` | [Apache 2.0](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.22/license/LICENSE.html) |
| `com.unity.ide.rider` (Editor only) | [MIT](https://docs.unity3d.com/Packages/com.unity.ide.rider@3.1/license/LICENSE.html) |
| `com.unity.ide.visualstudio` (Editor only) | [MIT](https://docs.unity3d.com/Packages/com.unity.ide.visualstudio@2.0/license/LICENSE.html) |
| `com.unity.inputsystem` | [Unity Companion License](https://docs.unity3d.com/Packages/com.unity.inputsystem@6.7/license/LICENSE.html) |
| `com.unity.render-pipelines.universal` | [Unity Companion License](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.7/license/LICENSE.html); contains FXAA 3.11, © NVIDIA, under [its own licence](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.7/license/Third%20Party%20Notices.html) |
| `com.unity.test-framework` (tests only) | [Unity Companion License](https://docs.unity3d.com/Packages/com.unity.test-framework@1.9/license/LICENSE.html) |

These bring further packages (`unity/Packages/packages-lock.json`). Those that can end up in a built game:

| Package | Licence |
|---|---|
| `com.unity.nuget.newtonsoft-json` | [Unity Companion License](https://docs.unity3d.com/Packages/com.unity.nuget.newtonsoft-json@3.2/license/LICENSE.html); the library in it, Newtonsoft.Json, is MIT (below) |
| `com.unity.render-pipelines.core` | [Unity Companion License](https://docs.unity3d.com/Packages/com.unity.render-pipelines.core@17.7/license/LICENSE.html); its [notices](https://docs.unity3d.com/Packages/com.unity.render-pipelines.core@17.7/license/Third%20Party%20Notices.html) name RadeonRays (MIT), Bullet Physics (zlib) and a Sobol sampler (MIT) |
| `com.unity.shadergraph` | [Unity Companion License](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.7/license/LICENSE.html) |
| `com.unity.collections` | [Unity Companion License](https://docs.unity3d.com/Packages/com.unity.collections@6.7/license/LICENSE.html) |
| `com.unity.burst` | **not verified** for version 2.0.0 (no licence page found); [version 1.8](https://docs.unity3d.com/Packages/com.unity.burst@1.8/license/LICENSE.html): source Unity Companion License, the rest Unity Package Distribution License |
| `com.unity.render-pipelines.universal-config`, `com.unity.profiling.core` | **not verified** |

Only the app for the Quest 3 (version 4.1; `scripts/unity_quest.py` adds them in its job; licences read in the packages on 2027-01-01):

| Package | Licence |
|---|---|
| `com.unity.xr.openxr` | [source Unity Companion License, the rest Unity Package Distribution License](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.19/license/LICENSE.html); contains Khronos' OpenXR loader, [Apache-2.0](https://github.com/KhronosGroup/OpenXR-SDK-Source/blob/main/LICENSE). Its notices also name the Oculus OpenXR Mobile SDK (Oculus SDK licence) for the feature *Oculus Quest Support*, which the app does not use |
| `com.unity.xr.management`, and with it `com.unity.xr.core-utils` and `com.unity.xr.legacyinputhelpers` | Unity Companion License |
| `com.unity.xr.mock-hmd` (experimental): only in the job that takes pictures for both eyes (`unity-mock-hmd.yml`), in no game that anybody gets | Unity Companion License |

The [Unity Companion License](https://unity.com/legal/licenses/unity-companion-license) is Unity's own: use and redistribution only together with
content made with Unity. `com.unity.modules.*` are parts of the Unity Engine itself (next section but one).

## Libraries

| Part | Used by | Where | Licence |
|---|---|---|---|
| [three.js](https://github.com/mrdoob/three.js) r170 | version 1 | copy in `web/vendor/three/` | MIT, © the three.js authors ([text](web/vendor/three/LICENSE)) |
| [Newtonsoft.Json](https://github.com/JamesNK/Newtonsoft.Json) 13.0.2 | C# rules, so versions 2, 3 and 4 | fetched at build time, inside built games | MIT, © 2007 James Newton-King |
| [NUnit](https://github.com/nunit/nunit), [NUnit3TestAdapter](https://github.com/nunit/nunit3-vs-adapter), [Microsoft.NET.Test.Sdk](https://github.com/microsoft/vstest) | tests | fetched, never in a game | MIT |
| [gdUnit4Net](https://github.com/godot-gdunit-labs/gdUnit4Net) (`gdUnit4.api`, `gdUnit4.test.adapter`) | tests of version 3 | fetched, never in a game | MIT, © Mike Schulze |

Python packages for the tools and the version 1.1 server are fetched from PyPI (`uv.lock`) and are not listed here.

## Engines inside the built games

| Part | Where | Terms |
|---|---|---|
| Unity Runtime 6000.7.1f1, © Unity Technologies | `builds/v2.0.0/game` (WebGL), `builds/v4.0.0/game` and the zip in `builds/v4.0.1` (Windows) and the desktop players of version 4 (CI artifacts), which also hold the Mono runtime that Unity ships | [Unity Editor Software Terms](https://unity.com/legal/editor-terms-of-service/software), section 2.2: may be distributed only as part of a project. The Editor may not be redistributed. The licences of the third-party code inside the runtime: **not verified** |
| Godot 4.8, © Godot Engine contributors, Juan Linietsky, Ariel Manzur | version 3 (`builds/v3.*` and CI artifacts) | [MIT](https://github.com/godotengine/godot/blob/master/LICENSE.txt); parts of others: Godot's [COPYRIGHT.txt](https://github.com/godotengine/godot/blob/master/COPYRIGHT.txt) |
| .NET runtime, © .NET Foundation and contributors | version 3 | [MIT](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) |
| [Godot OpenXR vendors plugin](https://github.com/GodotVR/godot_openxr_vendors), © Godot XR contributors | version 3.1 (VR app, CI artifacts, `builds/v3.1.0-test1/` and `builds/v3.1.0-test4/`) | [MIT](https://github.com/GodotVR/godot_openxr_vendors/blob/master/LICENSE) |
| [OpenXR loader](https://github.com/KhronosGroup/OpenXR-SDK), © The Khronos Group Inc. | versions 3.1 and 4.1 (VR apps) | [Apache-2.0](https://github.com/KhronosGroup/OpenXR-SDK/blob/main/LICENSE) |
| [AndroidX](https://github.com/androidx/androidx), [Kotlin](https://github.com/JetBrains/kotlin), [kotlinx.coroutines](https://github.com/Kotlin/kotlinx.coroutines) | versions 3.1 and 4.1 (VR apps), brought by the engines | Apache-2.0 (read on 2027-01-02) |
| [libc++](https://github.com/llvm/llvm-project/tree/main/libcxx) (`libc++_shared.so`), © the LLVM Project's contributors | versions 3.1 and 4.1 (VR apps), from the Android NDK | [Apache-2.0 with LLVM Exceptions](godot/quest/licences/libcxx-LICENSE.txt) (read on 2027-01-02) |

The versions made with Unity: *HV Safety Trainer was made with Unity®. Unity is a trademark or registered trademark of Unity Technologies.
Copyright © 2005-2026 Unity Technologies. All rights reserved.*

The frozen builds carry the licence texts in their folder `licences` (3.3.1 and 4.0.1: inside the zip file). For Unity, section 2.2 of its terms wants recipients bound by terms that protect Unity as its
own do: `builds/v4.0.0/licences/README.txt` states them. Nobody with legal training has checked whether that is enough.

## Letters

| Part | Where | Licence |
|---|---|---|
| [Open Sans](https://github.com/googlefonts/opensans) SemiBold, © 2020 The Open Sans Project Authors | version 4: changed and named "HV Trainer Sans", `unity/Assets/Resources/Fonts/` ([changes](docs/assets.md)). Version 3: unchanged, inside Godot | [SIL Open Font License 1.1](LICENSES/OFL-1.1.txt); its text is beside the files and inside the built game |

Open Sans is a trademark of Google. The licence names no reserved font name; the changed files have a name of their own all the same.

## Models, textures and music

All are [CC0 1.0](LICENSES/CC0-1.0.txt): no credit is required, we give it anyway. Sources, files and changes: [docs/assets.md](docs/assets.md).

| What | By |
|---|---|
| Worker, traffic cone, A-frame sign | Quaternius, via Poly Pizza |
| Toolbox | CreativeTrio, via Poly Pizza |
| Textures from Poly Haven | Dimitrios Savva, Jenelle van Heerden, Rob Tuytel, Amal Kumar, Rico Cilliers |
| Textures from ambientCG | Lennart Demes |
| Music of the trailer, "Tense Future Loop" | gmason, via OpenGameArt |
