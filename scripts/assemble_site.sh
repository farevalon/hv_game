#!/usr/bin/env bash
# Add the game, the kanban dashboard and the version 2 placeholder to the built docs site, so one static site serves
# docs at /, the game at /play/, the dashboard at /kanban/ and a 'coming soon' page at /unity/.
# pages.yml then replaces /unity/ with the frozen v2.0.0 build (or, with UNITY_PUBLISH, the newest main build) via
# scripts/assemble_unity.sh; render.yaml (suspended) keeps the page.
# Used by .github/workflows/pages.yml and render.yaml; run after `hv-game export` and `mkdocs build`.
set -euo pipefail
cd "$(dirname "$0")/.."
test -f site/index.html || { echo "site/ missing: run mkdocs build first" >&2; exit 1; }
test -f web/data/cases.json || { echo "web/data/cases.json missing: run hv-game export first" >&2; exit 1; }
mkdir -p site/play site/kanban
cp -r web/. site/play/ && rm -rf site/play/kanban
if [ -d web/kanban ]; then cp -r web/kanban/. site/kanban/; fi
cp kanban/board.json site/kanban/board.json
# Version 2 (Unity) goes live only when playable (T-195); until then /unity/ is this small page, no Unity needed.
rm -rf site/unity
mkdir -p site/unity
cat > site/unity/index.html <<'HTML'
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>HV Safety Trainer version 2: coming soon</title>
  <style>
    body { margin: 0; font-family: Lato, "Helvetica Neue", Arial, sans-serif; color: #404040; background: #edf0f2; }
    header { background: #2980b9; padding: 0.8em 1.5em; font-size: 1.2em; }
    header a { color: #fff; text-decoration: none; font-weight: bold; }
    main { max-width: 40em; margin: 2em auto; background: #fcfcfc; padding: 1.5em 2em; box-shadow: 0 0 2px #ccc; }
    h1 { font-family: "Roboto Slab", Georgia, serif; font-size: 1.75em; margin-top: 0; }
    main a { color: #2980b9; }
    ul { line-height: 1.8; }
  </style>
</head>
<body>
  <header><a href="../">HV Safety Trainer</a></header>
  <main>
    <h1>Version 2 (Unity): coming soon</h1>
    <p>The Unity version of the trainer is in development. It will be published here once it is playable.</p>
    <p>Until then:</p>
    <ul>
      <li><a href="../play/">Play the current version</a> (three.js, in the browser)</li>
      <li><a href="../v1/play/">Play version 1</a> (frozen)</li>
      <li><a href="../">Documentation</a></li>
    </ul>
  </main>
</body>
</html>
HTML
echo "assembled site/: docs /, game /play/, dashboard /kanban/, coming-soon page /unity/"
