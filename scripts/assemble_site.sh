#!/usr/bin/env bash
# Add the game and the kanban dashboard to the built docs site, so one static site serves
# docs at /, the game at /play/ and the dashboard at /kanban/.
# Used by .github/workflows/pages.yml and render.yaml; run after `hv-game export` and `mkdocs build`.
set -euo pipefail
cd "$(dirname "$0")/.."
test -f site/index.html || { echo "site/ missing: run mkdocs build first" >&2; exit 1; }
test -f web/data/cases.json || { echo "web/data/cases.json missing: run hv-game export first" >&2; exit 1; }
mkdir -p site/play site/kanban
cp -r web/. site/play/ && rm -rf site/play/kanban
if [ -d web/kanban ]; then cp -r web/kanban/. site/kanban/; fi
cp kanban/board.json site/kanban/board.json
echo "assembled site/: docs /, game /play/, dashboard /kanban/"
