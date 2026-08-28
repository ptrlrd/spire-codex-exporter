#!/usr/bin/env python3
"""Convert the exported PNGs into a web-servable webp set.

Reads the extractor output and writes a mirrored tree of .webp files next to it
(<root>-webp/), which is what should go to R2. Incremental: existing up-to-date
webps are skipped, so re-runs after a partial pass or a game patch only encode
what changed.

animations/ is skipped by default: per-frame webps are wasted work, those
folders are merged into ANIMATED webps by tools/merge_animations.py instead.
audio/ trees are never touched (not images).

Usage:
  python tools/convert_webp.py                          # extractor-out/ -> extractor-out-webp/
  python tools/convert_webp.py --root /path/to/export   # custom output root
  python tools/convert_webp.py --quality 95
  python tools/convert_webp.py --lossless --only card-frames
  python tools/convert_webp.py --include-animations     # per-frame webps too

Needs Pillow (pip install Pillow).
"""

import argparse
import sys
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path

from PIL import Image

DEFAULT_ROOT = "extractor-out"

def encode(src: Path, dst: Path, quality: int, method: int, lossless: bool) -> tuple[Path, bool, str]:
    try:
        dst.parent.mkdir(parents=True, exist_ok=True)
        with Image.open(src) as img:
            img.save(dst, "WEBP", quality=quality, method=method, lossless=lossless)
        return src, True, ""
    except Exception as e:
        return src, False, str(e)

def main() -> int:
    parser = argparse.ArgumentParser(description="Convert exported PNGs to webp")
    parser.add_argument("--root", default=DEFAULT_ROOT, help="extractor output dir")
    parser.add_argument("--out", default=None, help="destination root (default <root>-webp)")
    parser.add_argument("--quality", type=int, default=90, help="webp quality 0..100 (default 90)")
    parser.add_argument("--lossless", action="store_true", help="lossless webp (bigger, pixel-exact)")
    parser.add_argument("--method", type=int, default=4, help="webp effort 0..6 (default 4; 6 is much slower)")
    parser.add_argument("--only", default=None, help="only paths containing this substring")
    parser.add_argument("--include-animations", action="store_true",
                        help="also convert animations/ frame PNGs (normally merged instead)")
    parser.add_argument("--workers", type=int, default=4)
    args = parser.parse_args()

    src_root = Path(args.root)
    dst_root = Path(args.out) if args.out else src_root.with_name(src_root.name + "-webp")
    if not src_root.is_dir():
        sys.exit(f"no output at {src_root}; run the exporter first")

    jobs = []
    skipped = 0
    for png in sorted(src_root.rglob("*.png")):
        rel = png.relative_to(src_root)
        top = rel.parts[0]
        if top in ("audio", "audio-ogg"):
            continue
        if top == "animations" and not args.include_animations:
            continue
        if args.only and args.only not in str(rel):
            continue
        webp = dst_root / rel.with_suffix(".webp")
        if webp.exists() and webp.stat().st_mtime >= png.stat().st_mtime:
            skipped += 1
            continue
        jobs.append((png, webp))
    print(f"{len(jobs)} to encode, {skipped} already up to date", flush=True)
    if not jobs:
        return 0

    done = 0
    errors = 0
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        futures = [pool.submit(encode, png, webp, args.quality, args.method, args.lossless) for png, webp in jobs]
        for future in as_completed(futures):
            src, ok, err = future.result()
            if ok:
                done += 1
            else:
                errors += 1
                print(f"FAILED {src}: {err}", file=sys.stderr)
            if done % 500 == 0 and done:
                print(f"  {done}/{len(jobs)} encoded", flush=True)

    print(f"done: {done} encoded, {skipped} skipped, {errors} failed -> {dst_root}")
    return 1 if errors else 0

if __name__ == "__main__":
    sys.exit(main())
