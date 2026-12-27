#!/usr/bin/env bash
# Put a Unity WebGL build at site/<target>/ (default site/unity/, replacing assemble_site.sh's 'coming soon' page).
# Used by .github/workflows/pages.yml after scripts/assemble_site.sh: with the frozen build builds/v2.0.0/game at
# /v2/unity/ and /unity/ (T-196), and, while the repository variable UNITY_PUBLISH is `true`, with the newest
# `unity-webgl` artifact of unity.yml at /unity/; usage: assemble_unity.sh <build-dir> [target] (index.html, Build/).
# GitHub Pages serves files as they are, without Content-Encoding (`.unityweb` too, whatever its MIME type). That is
# what the decompression fallback (set by BuildScript.WebGL) expects: its loader decompresses in JavaScript.
set -euo pipefail
cd "$(dirname "$0")/.."
src="${1:?usage: assemble_unity.sh <build-dir> [target]}"
target="${2-unity}"
# The target is replaced with rm -rf "site/$target": only a relative folder inside site/ (no "..", ".", "" or "/x").
case "/$target/" in
  //|//*|*/../*|*/./*)
    echo "target '$target' must be a relative folder inside site/, e.g. unity or v2/unity" >&2
    exit 1
    ;;
esac
test -f site/index.html || { echo "site/ missing: run mkdocs build and assemble_site.sh first" >&2; exit 1; }
test -f "$src/index.html" || { echo "$src/index.html missing: not a Unity WebGL build" >&2; exit 1; }
test -d "$src/Build" || { echo "$src/Build missing: not a Unity WebGL build" >&2; exit 1; }
# Without the fallback, Brotli/gzip files end in .br/.gz and need a Content-Encoding header Pages cannot send.
if find "$src/Build" -type f \( -name '*.br' -o -name '*.gz' \) | grep -q .; then
  echo "$src/Build has .br/.gz files: build with the decompression fallback (files end in .unityweb)" >&2
  exit 1
fi
rm -rf "site/$target"
mkdir -p "site/$target"
cp -r "$src/." "site/$target/"
echo "assembled site/$target/ from $src"
