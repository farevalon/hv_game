# Tools to install

What you need depends on what you want to do:

- **Play online**: only a browser with WebGL. Nothing to install.
- **Run the game locally**: Git (or a ZIP download), uv and a browser.
- **Develop**: everything marked *required* below; the optional tools unlock JS tests, pull requests and the cost
  line in the changelog.

| Software | Version | Needed | What it is for |
|---|---|---|---|
| [Git](https://git-scm.com/) | 2.40 or newer | Required (develop) | Get the code, branches, commits, pre-commit hooks |
| [uv](https://docs.astral.sh/uv/) | 0.13 or newer | Required | Installs Python 3.12 and all dependencies from `uv.lock`; runs the game, the content tools and the dev tools (ruff, pytest, pre-commit, reuse) |
| Python | 3.12 | Required (installed by uv) | Runs `main.py`, the `hv-game` CLI, the tests and the scripts. uv downloads it automatically (`.python-version`); a separate install is not needed |
| [GitHub CLI](https://cli.github.com/) (`gh`) | 2.x | Optional | Opening pull requests, checking CI runs; the kanban sync to GitHub Issues |
| [Node.js](https://nodejs.org/) | 18 or newer (CI uses 22) | Optional | Runs the JS logic tests (`node --test tests/js/game.test.mjs`, also from pytest) and `npx ccusage` for the Claude Code token/cost line in the changelog |
| Browser with WebGL | Current Chrome, Edge or Firefox | Required (to play) | Runs the game; needs pointer lock for the mouse |
| [VS Code](https://code.visualstudio.com/) | any | Optional | Editor; the Ruff and Python extensions use the project's settings |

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

## Then

```bash
git clone https://github.com/farevalon/hv_game.git
cd hv_game
uv sync                                   # downloads Python 3.12 if needed, installs the locked dependencies
uv run python scripts/check_tools.py      # checks the tools above
```

`scripts/check_tools.py` looks for Git, uv, Python ≥ 3.12, gh and Node on the `PATH`, prints a table like the one
below and exits with 1 if a required tool is missing or too old:

```text
Tool    Needed    Status  Version  Minimum  Used for
git     required  ok      2.45.1   -        version control
uv      required  ok      0.13.3   0.13     Python, dependencies and dev tools
python  required  ok      3.12.1   3.12     runs the content tools and tests
gh      optional  ok      2.106.0  -        GitHub CLI: pull requests, kanban sync
node    optional  missing -        18       JS logic tests, npx ccusage
```

Continue with [Setup](setup.md).
