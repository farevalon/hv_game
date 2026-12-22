"""The proprietary license text exists once in content: LICENSE and its REUSE copy must stay identical."""

from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def test_license_copy_matches() -> None:
    license_text = (ROOT / "LICENSE").read_text(encoding="utf-8")
    reuse_copy = (ROOT / "LICENSES" / "LicenseRef-Proprietary.txt").read_text(encoding="utf-8")
    assert license_text.replace("\r\n", "\n") == reuse_copy.replace("\r\n", "\n")
    assert "All rights reserved" in license_text
