#!/usr/bin/env bash
# Add a frozen game version to the built site: export the case data of a checked-out tag and copy its game
# to site/<name>/play/, with site/<name>/ pointing back to the documentation.
# Used by .github/workflows/pages.yml after scripts/assemble_site.sh; usage: assemble_frozen.sh <checkout> <name>
# (e.g. frozen/v1 v1). The checkout is the tag's own source, so its game and data never change with main.
set -euo pipefail
cd "$(dirname "$0")/.."
src="${1:?usage: assemble_frozen.sh <checkout> <name>}"
name="${2:?usage: assemble_frozen.sh <checkout> <name>}"
test -f site/index.html || { echo "site/ missing: run mkdocs build and assemble_site.sh first" >&2; exit 1; }
test -f "$src/web/index.html" || { echo "$src/web/index.html missing: check out the tag first" >&2; exit 1; }
(cd "$src" && uv sync --locked --no-dev && uv run --no-dev hv-game export)
mkdir -p "site/$name/play"
cp -r "$src/web/." "site/$name/play/" && rm -rf "site/$name/play/kanban"
cat > "site/$name/index.html" <<HTML
<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>HV Safety Trainer $name</title></head>
<body><p>Frozen version: play it at <a href="play/">$name/play/</a> · <a href="../">Documentation</a></p></body></html>
HTML
echo "assembled site/$name/play/ from $src"
