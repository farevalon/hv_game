# Tools to install

What you need depends on what you want to do:

- **Play online**: only a browser with WebGL. Nothing to install.
- **Run the game locally**: Git (or a ZIP download), uv and a browser.
- **Develop**: everything marked *required* below; the optional tools unlock JS tests, pull requests and the cost
  line in the changelog.
- **Develop version 2 (Unity)**: also the .NET 10 SDK and Git LFS (required), and the Unity CLI and Unity Editor
  6000.7.1f1 with the WebGL module (optional until you work in `unity/`). See [Version 2 (Unity)](#version-2-unity).

| Software | Version | Needed | What it is for |
|---|---|---|---|
| [Git](https://git-scm.com/) | 2.28 or newer | Required (develop) | Get the code, branches, commits, pre-commit hooks |
| [uv](https://docs.astral.sh/uv/) | 0.13 or newer | Required | Installs Python 3.12 and all dependencies from `uv.lock`; runs the game, the content tools and the dev tools (ruff, pytest, pre-commit, reuse) |
| Python | 3.12 | Required (installed by uv) | Runs `main.py`, the `hv-game` CLI, the tests and the scripts. uv downloads it automatically (`.python-version`); a separate install is not needed |
| [GitHub CLI](https://cli.github.com/) (`gh`) | 2.x | Optional | Opening pull requests, checking CI runs; the kanban sync to GitHub Issues |
| [Node.js](https://nodejs.org/) | 18 or newer (CI uses 22) | Optional | Runs the JS logic tests (`node --test tests/js/game.test.mjs`, also from pytest) and `npx ccusage` for the Claude Code token/cost line in the changelog |
| Browser with WebGL | Current Chrome, Edge or Firefox | Required (to play) | Runs the game; needs pointer lock for the mouse |
| [VS Code](https://code.visualstudio.com/) | any | Optional | Editor; the Ruff and Python extensions use the project's settings |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 10.0 (pinned by `global.json` and `godot/global.json`) | Required (versions 2 and 3) | Builds and tests the C# rules library in `rules/` (`dotnet test rules`) and builds the Godot game in `godot/` (`dotnet build`, `dotnet test`; Godot itself runs only in CI) |
| [Git LFS](https://git-lfs.com/) | 3.x | Required (version 2) | Stores the Unity binaries under `unity/` (textures, models, audio) |
| [Unity CLI](https://unity.com/) (`unity`) or Unity Hub | CLI 1.4 or newer | Optional (version 2) | Installs the Unity Editor and its modules from the command line |
| Unity Editor | 6000.7.1f1 (Unity 6 LTS) with the WebGL module | Optional (version 2) | Opens and builds the Unity project (`unity/`); not needed for the rules library |

The dev tools come with `uv sync` (dependency group `dev` in `pyproject.toml`), at the locked versions:
ruff (lint and format), pytest and pytest-cov (tests), pre-commit (the same checks as CI) and reuse (licence
headers). The docs tools (MkDocs and plugins) are pinned in `docs/requirements.txt`.

## Install on Windows (winget)

Open PowerShell or Windows Terminal:

```powershell
winget install --id Git.Git -e
winget install --id astral-sh.uv -e
winget install --id GitHub.cli -e            # optional
winget install --id OpenJS.NodeJS.LTS -e     # optional
winget install --id Microsoft.VisualStudioCode -e   # optional
```

Close and reopen the terminal so the new commands are on the `PATH`.

## Install on macOS

With [Homebrew](https://brew.sh/):

```bash
brew install git uv
brew install gh node            # optional
brew install --cask visual-studio-code   # optional
```

## Install on Linux

```bash
sudo apt install git            # Debian/Ubuntu; use dnf/pacman on other distributions
curl -LsSf https://astral.sh/uv/install.sh | sh
# optional: GitHub CLI (https://github.com/cli/cli#installation) and Node.js LTS (https://nodejs.org/ or your package manager)
```

uv also installs on macOS with the same `curl` command.

### Without sudo, or with the repository on a FAT drive

The maintainer's Linux PC (Ubuntu 20.04) keeps all tools in the home folder: uv, gh, Node.js, Git LFS and .NET unpacked
from their official downloads, with the programs linked in `~/.local/bin` (which must be on the `PATH`).

**FAT or exFAT drive.** Such a drive has no symbolic links, so `uv sync` stops with *failed to symlink file ...
Operation not permitted*. `findmnt -T .` shows the type (`vfat`, `exfat`). Keep the Python environment in the home
folder; set this in every terminal you use for this project (not in `~/.bashrc`: it would apply to all uv projects):

```bash
export UV_PROJECT_ENVIRONMENT=$HOME/.local/venvs/hv-game UV_LINK_MODE=copy
uv sync
uv run python scripts/check_tools.py      # does not check the version of Git, see below
```

If the drive is also mounted `noexec`, Git hooks do not run from it: run `uv run pre-commit run --all-files` before
each commit and keep to Conventional Commits yourself (the commit-msg hook is skipped too). Two files under `.agents/skills` and `.claude/skills` are symbolic links that such a drive holds as plain
text; if the end-of-file hook changes them, restore them with `git checkout -- <file>`. A clone on a Linux file system
(ext4) needs none of this.

**Old Git.** Ubuntu 20.04 has Git 2.25; `tests/test_kanban_live.py` needs 2.28 or newer (`init.defaultBranch`). Without
sudo, micromamba ([install it first](https://mamba.readthedocs.io/en/latest/installation/micromamba-installation.html))
puts a current Git next to the system's:

```bash
micromamba create -p ~/.local/opt/git -c conda-forge git
export PATH=$HOME/.local/opt/git/bin:$PATH      # for this terminal
```

## Then

```bash
git clone https://github.com/farevalon/hv_game.git
cd hv_game
uv sync                                   # downloads Python 3.12 if needed, installs the locked dependencies
uv run python scripts/check_tools.py      # checks the tools above
```

`scripts/check_tools.py` looks for Git, uv, Python ≥ 3.12, gh, Node, the .NET SDK ≥ 10.0, Git LFS and the Unity CLI
on the `PATH`, and for the Unity Editor 6000.7 with the WebGL module in the usual install folders. It prints a table
like the one below, hints for each missing or too old tool, and exits with 1 if a required tool is missing or too
old. The Unity tools are optional: they are reported but never fail the check.

```text
Tool          Needed    Status   Version   Minimum  Used for
git           required  ok       2.45.1    -        version control
uv            required  ok       0.13.3    0.13     Python, dependencies and dev tools
python        required  ok       3.12.15   3.12     runs the content tools and tests
gh            optional  ok       2.106.0   -        GitHub CLI: pull requests, kanban sync
node          optional  ok       24.24.0   18       JS logic tests, npx ccusage
dotnet        required  too old  2.1.511   10.0     versions 2-3: .NET SDK for the C# rules tests and Godot (newest SDK listed)
git-lfs       required  ok       3.5.1     3.0      version 2: Unity binaries under unity/ are stored in Git LFS
unity         optional  ok       1.4.0     -        version 2: Unity CLI (installs editors and modules)
unity editor  optional  ok       6000.7.1  6000.7   version 2: Unity Editor 6000.7.1f1 (6 LTS) with the WebGL module
```

The .NET row shows the newest SDK that the `dotnet` found on the `PATH` lists (`dotnet --list-sdks`), so a too old
`dotnet` first on the `PATH` shows as *too old* even when .NET 10 is installed elsewhere (see the trap below).

## Version 2 (Unity)

Version 2 adds a C# rules library (`rules/`, built with the .NET 10 SDK since T-291; no Unity needed) and, later, a Unity
project (`unity/`, Unity 6000.7.1f1 LTS with the WebGL module; its binaries in Git LFS).

Windows (winget):

```powershell
winget install --id Microsoft.DotNet.SDK.10 -e
winget install --id GitHub.GitLFS -e        # also part of Git for Windows
git lfs install                             # once per user: registers the LFS filters
# optional, for unity/: the Unity CLI (or Unity Hub), then the Editor with the WebGL module
unity install 6000.7.1f1 --module webgl --accept-eula
```

macOS: the .NET 10 SDK installer from dotnet.microsoft.com, `brew install git-lfs`,
`git lfs install`. Linux: Microsoft's packages or the `dotnet-install.sh` script (`--channel 10.0`), and
`git-lfs` from your package manager. The Unity Editor comes from the Unity CLI or Unity Hub on every system.

`global.json` in the repository root pins the SDK to 10.0.x (`rollForward: latestFeature`), so a newer 10.0 feature
band is fine; another major version is not used.

### Installing on another drive

Everything can live outside `C:`. On the maintainer's PC everything is on `D:`:

| What | Where |
|---|---|
| .NET SDK 10.0.405 (and the older 8.0.428) | `D:\dev-tools\dotnet` (installed with `dotnet-install.ps1 -Channel 10.0 -InstallDir D:\dev-tools\dotnet`, side by side) |
| .NET CLI home, NuGet package cache | `DOTNET_CLI_HOME=D:\dev-tools\dotnet-home`, `NUGET_PACKAGES=D:\dev-tools\nuget\packages` |
| Unity Editor 6000.7.1f1 (+ WebGL) | `D:\UnityEditors\6000.7.1f1` (`unity install-path` sets the folder) |

`check_tools.py` searches `D:\UnityEditors`, `C:\Program Files\Unity\Hub\Editor`, `/Applications/Unity/Hub/Editor`
and `~/Unity/Hub/Editor`; set `UNITY_EDITORS_DIR` to the folder that holds the version folders if yours is elsewhere.
Also useful: `DOTNET_CLI_TELEMETRY_OPTOUT=1` and `DOTNET_NOLOGO=1`.

### The PATH trap: an old `dotnet` first

On Windows the machine `PATH` comes before the user `PATH`. If an old SDK is installed in `C:\Program Files\dotnet`
(for example 2.1), a new shell finds that `dotnet` first even after you installed .NET 10 elsewhere and added it to
your user `PATH`. Then `dotnet --version` prints 2.1 (or, inside this repository, an error that the SDK requested by
`global.json` was not found) and `dotnet test rules` fails. `check_tools.py` reports it as *too old* with a hint.

Fixes, from quickest to cleanest:

1. Call the right one by its full path: `D:\dev-tools\dotnet\dotnet.exe test rules` (the agents do this).
2. Put its folder first for the session: `$env:PATH = "D:\dev-tools\dotnet;$env:PATH"` (PowerShell) or
   `export PATH="/d/dev-tools/dotnet:$PATH"` (Git Bash).
3. Permanently (task T-202, needs admin): uninstall the old SDK, or move `D:\dev-tools\dotnet` before
   `C:\Program Files\dotnet` in the machine `PATH`.

Continue with [Setup](setup.md).
