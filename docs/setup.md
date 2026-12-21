# Setup

Development setup. Players only need the [user guide](user-guide.md); the software is listed with install
commands on [Tools to install](tools.md).

## Requirements

- Git
- [uv](https://docs.astral.sh/uv/) (installs Python 3.12 and the dev tools)
- Optional: Node.js 22 (JS logic tests), GitHub CLI (pull requests), a WebGL browser

Check what is installed:

```bash
uv run python scripts/check_tools.py
```

## Install

```bash
git clone https://github.com/farevalon/hv_game.git
cd hv_game
uv sync                          # Python 3.12 + ruff, pytest, pre-commit, reuse (dev group)
uv run pre-commit install        # pre-commit and commit-msg hooks (Conventional Commits)
```

## Run

```bash
uv run python main.py            # validate cases/pool.yaml, write web/data/cases.json, serve http://localhost:8000/
```

The game in `web/` is static (ES modules, vendored three.js, no build step); `main.py` only exports the case data and
starts a local web server. See [Usage](usage.md) for all commands.

## Secrets

Copy `.env.example` to `.env` (gitignored). The only key is `KANBAN_GITHUB_TOKEN`, a fine-grained GitHub token used
by `uv run python scripts/kanban.py sync` to mirror the kanban board to GitHub Issues. The game and the docs need
no keys, and the token must never be copied into `web/` or `site/`.

## Docs locally

```bash
pip install -r docs/requirements.txt     # in any virtual environment
mkdocs serve                             # http://127.0.0.1:8000/ (stop the game server first, or use -a :8001)
mkdocs build --strict                    # what CI and the Pages workflow run
```

The docs build renders `docs/kanban.md` and `docs/cases.md` itself (`docs/hooks.py`); both are gitignored.
