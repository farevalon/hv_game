"""THIRD_PARTY_NOTICES.md names every Unity package, and licence files stay out of the repository (T-424)."""

import json
import re
from pathlib import Path

ROOT = Path(__file__).parents[1]
OWN = "com.hvgame.rules"


def test_every_unity_package_is_named():
    manifest = json.loads((ROOT / "unity" / "Packages" / "manifest.json").read_text(encoding="utf-8"))
    packages = [p for p in manifest["dependencies"] if p != OWN and not p.startswith("com.unity.modules.")]
    assert packages
    # The package must head a table row with its licence, not only be mentioned.
    rows = re.findall(r"^\| `([^`]+)`[^|]*\| \S", (ROOT / "THIRD_PARTY_NOTICES.md").read_text(encoding="utf-8"), re.M)
    missing = [p for p in packages if p not in rows]
    assert not missing, f"add these packages with their licence to THIRD_PARTY_NOTICES.md: {missing}"


def test_the_notices_are_linked():
    for page in ("README.md", "docs/assets.md"):
        assert "THIRD_PARTY_NOTICES.md" in (ROOT / page).read_text(encoding="utf-8"), page


def test_unity_licence_files_are_ignored():
    lines = (ROOT / ".gitignore").read_text(encoding="utf-8").splitlines()
    assert "*.ulf" in lines and "*.alf" in lines
