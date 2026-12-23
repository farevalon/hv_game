#!/usr/bin/env bash
# Replace the 'coming soon' page at site/unity/ with a Unity WebGL build (the `unity-webgl` artifact of unity.yml).
# Used by .github/workflows/pages.yml after scripts/assemble_site.sh, only when the repository variable
# UNITY_PUBLISH is `true`; usage: assemble_unity.sh <build-dir> (the downloaded artifact: index.html, Build/, ...).
# GitHub Pages serves files as they are, with no Content-Encoding, and `.unityweb` as application/octet-stream. That
# is what the decompression fallback (set by BuildScript.WebGL) expects: its loader decompresses in JavaScript.
set -euo pipefail
cd "$(dirname "$0")/.."
src="${1:?usage: assemble_unity.sh <build-dir>}"
test -f site/index.html || { echo "site/ missing: run mkdocs build and assemble_site.sh first" >&2; exit 1; }
test -f "$src/index.html" || { echo "$src/index.html missing: not a Unity WebGL build" >&2; exit 1; }
test -d "$src/Build" || { echo "$src/Build missing: not a Unity WebGL build" >&2; exit 1; }
# Without the fallback, Brotli/gzip files end in .br/.gz and need a Content-Encoding header Pages cannot send.
if find "$src/Build" -type f \( -name '*.br' -o -name '*.gz' \) | grep -q .; then
  echo "$src/Build has .br/.gz files: build with the decompression fallback (files end in .unityweb)" >&2
  exit 1
fi
rm -rf site/unity
mkdir -p site/unity
cp -r "$src/." site/unity/
echo "assembled site/unity/ from $src"
