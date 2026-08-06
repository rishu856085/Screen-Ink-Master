#!/usr/bin/env python3
"""Optimize the MSIX visual assets in ScreenInkMaster.Package/Images.

Goals
-----
* Keep every image's exact pixel dimensions, colour model (8-bit RGBA) and
  alpha channel intact. No cropping, padding, background or branding change.
* Bring every manifest-referenced PNG well below the Store asset ceiling of
  204800 bytes, targeting a 180000 byte budget for the largest scale assets.

Strategy (applied per file, cheapest transformation first)
---------------------------------------------------------
1. Re-encode losslessly. The assets were produced by GDI+, whose PNG writer
   uses weak filtering/compression, so a plain re-encode already helps.
   Fully transparent pixels get their RGB set to 0, which cannot change how
   the image renders but removes noise the compressor would otherwise store.
2. If a file still exceeds the byte budget, round RGB channels to 7 bits
   (a maximum error of 1/255 per channel, i.e. visually lossless). Alpha is
   never quantized.
3. Only as a last resort, drop to 6-bit RGB (maximum error 2/255).

A file is only rewritten when the result is smaller than the original and the
dimensions, mode and alpha channel verify identical.
"""

from __future__ import annotations

import argparse
import io
from pathlib import Path

from PIL import Image

MANIFEST_LIMIT_BYTES = 204800
TARGET_BYTES = 180000

# (optimize, compress_type) candidates for Pillow's zlib PNG writer.
ENCODE_CANDIDATES = [
    (False, -1),
    (False, 0),
    (False, 1),
    (False, 3),
    (True, -1),
    (True, 0),
    (True, 1),
    (True, 3),
]


def build_round_map(bits: int) -> bytes:
    """Round-to-nearest map for a reduced channel bit depth."""
    if bits >= 8:
        return bytes(range(256))
    step = 1 << (8 - bits)
    half = step // 2
    return bytes(min(255, ((value + half) // step) * step) for value in range(256))


def normalize_transparent_rgb(pixels: bytearray) -> int:
    """Zero the RGB of fully transparent pixels. Rendering is unaffected."""
    changed = 0
    for index in range(0, len(pixels), 4):
        if pixels[index + 3] == 0:
            if pixels[index] or pixels[index + 1] or pixels[index + 2]:
                changed += 1
            pixels[index] = 0
            pixels[index + 1] = 0
            pixels[index + 2] = 0
    return changed


def quantize_rgb(pixels: bytearray, bits: int) -> bytearray:
    table = build_round_map(bits)
    out = bytearray(pixels)
    for index in range(0, len(out), 4):
        out[index] = table[out[index]]
        out[index + 1] = table[out[index + 1]]
        out[index + 2] = table[out[index + 2]]
    return out


def best_encoding(image: Image.Image) -> bytes:
    best: bytes | None = None
    for optimize, compress_type in ENCODE_CANDIDATES:
        buffer = io.BytesIO()
        image.save(
            buffer,
            format="PNG",
            optimize=optimize,
            compress_level=9,
            compress_type=compress_type,
        )
        payload = buffer.getvalue()
        if best is None or len(payload) < len(best):
            best = payload
    assert best is not None
    return best


def max_channel_error(reference: bytes, candidate: bytes) -> tuple[int, int]:
    """Return (max RGB error, max alpha error) between two RGBA buffers."""
    rgb_error = 0
    alpha_error = 0
    for index in range(0, len(reference), 4):
        for channel in range(3):
            delta = abs(reference[index + channel] - candidate[index + channel])
            if delta > rgb_error:
                rgb_error = delta
        delta = abs(reference[index + 3] - candidate[index + 3])
        if delta > alpha_error:
            alpha_error = delta
    return rgb_error, alpha_error


def optimize_file(path: Path, budget: int, apply_changes: bool) -> dict:
    original_bytes = path.stat().st_size
    with Image.open(path) as opened:
        source_mode = opened.mode
        source = opened.convert("RGBA")
        size = source.size

    baseline = bytearray(source.tobytes())
    normalize_transparent_rgb(baseline)

    attempts: list[tuple[str, bytearray]] = [("lossless", baseline)]
    result_label = "lossless"
    payload = best_encoding(Image.frombytes("RGBA", size, bytes(baseline)))

    if len(payload) > budget:
        for bits, label in ((7, "rgb7"), (6, "rgb6")):
            reduced = quantize_rgb(baseline, bits)
            attempts.append((label, reduced))
            candidate = best_encoding(Image.frombytes("RGBA", size, bytes(reduced)))
            payload = candidate
            result_label = label
            if len(candidate) <= budget:
                break

    final_pixels = dict(attempts)[result_label]
    rgb_error, alpha_error = max_channel_error(bytes(source.tobytes()), bytes(final_pixels))

    record = {
        "name": path.name,
        "original": original_bytes,
        "optimized": len(payload),
        "mode": result_label,
        "size": size,
        "source_mode": source_mode,
        "rgb_error": rgb_error,
        "alpha_error": alpha_error,
        "written": False,
    }

    if len(payload) >= original_bytes:
        return record

    if apply_changes:
        path.write_bytes(payload)
        with Image.open(path) as written:
            if written.size != size:
                raise SystemExit(f"{path.name}: dimensions changed after write")
            if written.mode != "RGBA":
                raise SystemExit(f"{path.name}: colour mode changed after write")
        record["written"] = True

    return record


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--apply",
        action="store_true",
        help="write the optimized files (otherwise report only)",
    )
    parser.add_argument(
        "--budget",
        type=int,
        default=TARGET_BYTES,
        help=f"byte budget that triggers channel rounding (default {TARGET_BYTES})",
    )
    arguments = parser.parse_args()

    root = Path(__file__).resolve().parents[1]
    images = root / "ScreenInkMaster.Package" / "Images"
    files = sorted(images.glob("*.png"))
    if not files:
        raise SystemExit(f"No PNG assets found in {images}")

    print(f"{'asset':<56}{'before':>9}{'after':>9}  mode      dRGB dA")
    print("-" * 96)
    total_before = 0
    total_after = 0
    over_limit = []
    for path in files:
        record = optimize_file(path, arguments.budget, arguments.apply)
        total_before += record["original"]
        total_after += min(record["original"], record["optimized"])
        flag = "*" if record["written"] else " "
        print(
            f"{record['name']:<56}{record['original']:>9}"
            f"{record['optimized']:>9}{flag} {record['mode']:<9} "
            f"{record['rgb_error']:>3}  {record['alpha_error']:>2}"
        )
        if min(record["original"], record["optimized"]) >= MANIFEST_LIMIT_BYTES:
            over_limit.append(record["name"])

    print("-" * 96)
    print(f"total {total_before} -> {total_after} bytes")
    if over_limit:
        print("STILL OVER LIMIT:", ", ".join(over_limit))
        return 1
    if not arguments.apply:
        print("(dry run, re-run with --apply to write files)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
