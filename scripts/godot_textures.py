"""The textures in the Meta Quest package: sizes in the graphics memory and how they are compressed (T-308).

Usage::

    uv run python scripts/godot_textures.py HvGameVR.apk    # the artifact godot-quest-apk of godot-quest.yml

Reads the headers of Godot's imported textures (``.ctex``, format "GST2", ``compressed_texture.cpp``). A texture that
stays compressed in the graphics memory has a format of the Quest's chip (ETC2 or ASTC); one stored as PNG or WebP is
small in the package but takes its full size, 3 or 4 bytes for each pixel, in the memory. Textures that the game paints
while it starts are not in the package.
Exit codes: 0 read; 1 no package or no textures in it.
"""

from __future__ import annotations

import struct
import sys
import zipfile
from pathlib import Path
from typing import NamedTuple

GPU_FORMATS = {
    26: "ETC2 R11",
    28: "ETC2 RG11",
    30: "ETC2 RGB8",
    31: "ETC2 RGBA8",
    32: "ETC2 RGB8 A1",
    33: "ETC2 RA as RG",
    35: "ASTC 4x4",
    37: "ASTC 8x8",
    47: "ASTC 6x6",
}
"""Godot's ``Image.Format`` (4.8, ``image.h``) of what the Quest's chip reads without unpacking."""
PIXEL_BYTES = {0: 1, 1: 2, 2: 1, 3: 2, 4: 3, 5: 4}
"""Bytes of a pixel in the plain formats L8, LA8, R8, RG8, RGB8, RGBA8."""


class Texture(NamedTuple):
    """One imported texture."""

    name: str
    width: int
    height: int
    bytes: int
    """In the graphics memory, with its smaller copies (mipmaps)."""
    compressed: str | None
    """The chip's own format, or None: plain pixels."""


def read(name: str, data: bytes) -> Texture:
    """The texture in the ``.ctex`` file ``data``."""
    if data[:4] != b"GST2":
        raise ValueError(f"{name}: not a texture of Godot 4")
    stored, width, height, mipmaps, form = struct.unpack("<IHHII", data[36:52])
    if stored == 0 and form in GPU_FORMATS:
        return Texture(name, width, height, len(data) - 52, GPU_FORMATS[form])
    pixel = PIXEL_BYTES.get(form)
    if pixel is None:
        raise ValueError(f"{name}: unknown pixel format {form}")
    size = sum(max(1, width >> i) * max(1, height >> i) * pixel for i in range(mipmaps + 1))
    return Texture(name, width, height, size, None)


def textures(package: Path) -> list[Texture]:
    """The textures of the package, the largest first."""
    with zipfile.ZipFile(package) as apk:
        found = [
            read(name.rsplit("/", 1)[-1].rsplit("-", 1)[0], apk.read(name))
            for name in apk.namelist()
            if name.endswith(".ctex")
        ]
    return sorted(found, key=lambda t: (-t.bytes, t.name))


def main(argv: list[str]) -> int:
    if len(argv) != 1 or not Path(argv[0]).is_file():
        print("usage: godot_textures.py <package.apk>", file=sys.stderr)
        return 1
    found = textures(Path(argv[0]))
    for t in found:
        print(
            f"{t.bytes / 1024:7.0f} KiB  {t.width:4} x {t.height:<4}  {t.compressed or 'not compressed':14}  {t.name}"
        )
    packed = [t for t in found if t.compressed]
    mib = 1024 * 1024
    print(
        f"{len(packed)} compressed: {sum(t.bytes for t in packed) / mib:.1f} MiB; "
        f"{len(found) - len(packed)} not: {sum(t.bytes for t in found if not t.compressed) / mib:.1f} MiB"
    )
    return 0 if found else 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
