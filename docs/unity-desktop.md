# Unity for the desktop (version 4)

The native desktop version is built from the same project as version 2, `unity/`. What it has to reach is in [Desktop target](desktop-target.md).
Version 2 itself is frozen (tag `v2.0.0`, `builds/v2.0.0/`) and does not change.

## What may be committed

The repository is public. Commit only our own files and files that anyone may redistribute.

| Commit | Never commit |
|---|---|
| our scripts, scenes, shaders, settings and their `.meta` files | anything from the Unity Asset Store, free or paid |
| CC0 models, textures and sounds, credited in [Third-party assets](assets.md) and `REUSE.toml` | files of the Unity Editor or of its packages, DLLs of others |
| the names of packages in `unity/Packages/manifest.json` | `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/` |
| | licence files (`*.ulf`, `*.alf`), passwords, tokens, certificates |

A new package also needs a line with its licence in
[THIRD_PARTY_NOTICES.md](https://github.com/farevalon/hv_game/blob/main/THIRD_PARTY_NOTICES.md); a test checks it. Large binary files under
`unity/` go to [Git LFS](development.md#git-lfs).
