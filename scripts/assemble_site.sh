#!/usr/bin/env bash
# Add the game and the kanban dashboard to the built docs site: docs at /, the game at /play/ and the dashboard
# at /kanban/. Run after `hv-game export` and `mkdocs build`.
#   bash scripts/assemble_site.sh            # Render (render.yaml): full site; the server guards /play/ with keys
#   bash scripts/assemble_site.sh --no-game  # GitHub Pages (pages.yml): docs + dashboard only; /play/ is a page
#                                            # that links to the protected game on Render (PLAY_URL)
# The --no-game switch can also be given as ASSEMBLE_GAME=0.
set -euo pipefail
cd "$(dirname "$0")/.."
PLAY_URL="${PLAY_URL:-https://hv-safety-trainer-app.onrender.com/play/}"
game="${ASSEMBLE_GAME:-1}"
for arg in "$@"; do
  case "$arg" in
    --no-game) game=0 ;;
    *) echo "unknown option: $arg (use --no-game)" >&2; exit 2 ;;
  esac
done
test -f site/index.html || { echo "site/ missing: run mkdocs build first" >&2; exit 1; }
rm -rf site/play site/kanban
mkdir -p site/play site/kanban
if [ "$game" = "1" ]; then
  test -f web/data/cases.json || { echo "web/data/cases.json missing: run hv-game export first" >&2; exit 1; }
  cp -r web/. site/play/ && rm -rf site/play/kanban
else
  cat > site/play/index.html <<EOF
<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>HV Safety Trainer: play</title>
<meta http-equiv="refresh" content="0; url=${PLAY_URL}"><meta name="robots" content="noindex"></head>
<body><p>The game needs a personal access key and runs at <a href="${PLAY_URL}">${PLAY_URL}</a>.</p></body></html>
EOF
fi
if [ -d web/kanban ]; then cp -r web/kanban/. site/kanban/; fi
cp kanban/board.json site/kanban/board.json
if [ "$game" = "1" ]; then
  echo "assembled site/: docs /, game /play/, dashboard /kanban/"
else
  echo "assembled site/: docs /, dashboard /kanban/, /play/ links to ${PLAY_URL} (no game files)"
fi
