#!/usr/bin/env python3
"""Merge exported animation frame PNGs into looping animated webps.

Walks <root>/animations/ for folders of numbered frames (000.png, 001.png, ...)
and writes one animated .webp per folder into <root>/animations-webp/, keeping
the tree shape (the frame folder becomes the file):

  animations/cards/apotheosis/000..009.png      -> animations-webp/cards/apotheosis.webp
  animations/monsters/vantom/idle_loop/NNN.png  -> animations-webp/monsters/vantom/idle_loop.webp
  animations/monsters/byrdpip/<skin>/<anim>/    -> animations-webp/monsters/byrdpip/<skin>/<anim>.webp

The frame rate comes from the exporter's own manifest.json (cards: 10fps,
creatures: 20fps), found by walking up from each frame folder; --fps only
overrides folders with no manifest. Incremental: an existing webp newer than
its frames is skipped.

Usage:
  python tools/merge_animations.py
  python tools/merge_animations.py --root /path/to/export
  python tools/merge_animations.py --only cards --lossless
  python tools/merge_animations.py --quality 95 --workers 8

Needs Pillow (pip install Pillow).
"""

import argparse
import json
import sys
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path

from PIL import Image, ImageChops

DEFAULT_ROOT = "extractor-out"

def manifest_fps(frame_dir: Path, stop: Path, fallback: float) -> float:
    """The exporter drops manifest.json next to (or above) each animation set."""
    node = frame_dir
    while True:
        manifest = node / "manifest.json"
        if manifest.is_file():
            try:
                fps = json.loads(manifest.read_text()).get("fps")
                if fps:
                    return float(fps)
            except (json.JSONDecodeError, OSError):
                pass
        if node == stop:
            return fallback
        node = node.parent

def union_bbox(images: list[Image.Image], alpha_threshold: int) -> tuple[int, int, int, int] | None:
    """Smallest box containing every frame's VISIBLE content: pixels at or above
    the alpha threshold. Particle effects (form auras) trail off through
    single-digit alpha for hundreds of px; thresholding crops to what a viewer
    actually sees instead of the sub-visible smoke tail.

    Opaque sequences (the form vfx loops bake the site's page color as backdrop,
    so additive glow composites correctly) have alpha 255 everywhere; for those,
    content is whatever differs from the backdrop color, sampled at the corner."""
    opaque = images[0].getchannel("A").getextrema()[0] >= 254
    backdrop = Image.new("RGBA", images[0].size, images[0].getpixel((0, 0))) if opaque else None
    box = None
    for img in images:
        if opaque:
            mask = ImageChops.difference(img, backdrop).convert("L")
            mask = mask.point(lambda v: 255 if v >= max(4, alpha_threshold // 2) else 0)
        else:
            mask = img.getchannel("A")
            if alpha_threshold > 1:
                mask = mask.point(lambda v: 255 if v >= alpha_threshold else 0)
        b = mask.getbbox()
        if b is None:
            continue
        box = b if box is None else (
            min(box[0], b[0]), min(box[1], b[1]), max(box[2], b[2]), max(box[3], b[3]))
    return box

def merge(frames: list[Path], dst: Path, fps: float, quality: int, method: int,
          lossless: bool, crop: bool, margin: int, alpha_threshold: int) -> tuple[Path, bool, str]:
    try:
        dst.parent.mkdir(parents=True, exist_ok=True)
        images = [Image.open(f).convert("RGBA") for f in frames]
        if crop and (box := union_bbox(images, alpha_threshold)) is not None:
            box = (max(0, box[0] - margin), max(0, box[1] - margin),
                   min(images[0].width, box[2] + margin), min(images[0].height, box[3] + margin))
            images = [img.crop(box) for img in images]
        images[0].save(
            dst, "WEBP", save_all=True, append_images=images[1:],
            duration=round(1000 / fps), loop=0, quality=quality, method=method, lossless=lossless)
        for img in images:
            img.close()
        return dst, True, ""
    except Exception as e:
        return dst, False, str(e)

def main() -> int:
    parser = argparse.ArgumentParser(description="Merge animation frames into animated webps")
    parser.add_argument("--root", default=DEFAULT_ROOT, help="extractor output dir")
    parser.add_argument("--fps", type=float, default=20.0, help="fallback fps when no manifest.json is found")
    parser.add_argument("--quality", type=int, default=90, help="webp quality 0..100 (default 90)")
    parser.add_argument("--lossless", action="store_true", help="lossless webp (bigger, pixel-exact)")
    parser.add_argument("--method", type=int, default=4, help="webp effort 0..6 (default 4; 6 is much slower)")
    parser.add_argument("--only", default=None, help="only paths containing this substring")
    parser.add_argument("--no-crop", action="store_true",
                        help="keep the full exporter canvas instead of cropping to content")
    parser.add_argument("--crop-margin", type=int, default=16, help="padding kept around cropped content")
    parser.add_argument("--alpha-threshold", type=int, default=16,
                        help="alpha (0..255) a pixel needs to count as content when cropping (default 16)")
    parser.add_argument("--workers", type=int, default=4)
    args = parser.parse_args()

    src_root = Path(args.root) / "animations"
    dst_root = Path(args.root) / "animations-webp"
    if not src_root.is_dir():
        sys.exit(f"no animations at {src_root}; run the exporter with animation frames on")

    jobs = []
    skipped = 0
    for frame_dir in sorted(d for d in src_root.rglob("*") if d.is_dir()):
        frames = sorted(f for f in frame_dir.glob("*.png") if f.stem.isdigit())
        if not frames:
            continue
        rel = frame_dir.relative_to(src_root)
        if args.only and args.only not in str(rel):
            continue
        dst = (dst_root / rel).with_suffix(".webp")
        newest = max(f.stat().st_mtime for f in frames)
        if dst.exists() and dst.stat().st_mtime >= newest:
            skipped += 1
            continue
        fps = manifest_fps(frame_dir, src_root, args.fps)
        jobs.append((frames, dst, fps))
    print(f"{len(jobs)} to merge, {skipped} already up to date", flush=True)
    if not jobs:
        return 0

    done = 0
    errors = 0
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        futures = [pool.submit(merge, frames, dst, fps, args.quality, args.method, args.lossless,
                               not args.no_crop, args.crop_margin, args.alpha_threshold)
                   for frames, dst, fps in jobs]
        for future in as_completed(futures):
            dst, ok, err = future.result()
            if ok:
                done += 1
            else:
                errors += 1
                print(f"FAILED {dst}: {err}", file=sys.stderr)
            if done % 100 == 0 and done:
                print(f"  {done}/{len(jobs)} merged", flush=True)

    print(f"done: {done} merged, {skipped} skipped, {errors} failed -> {dst_root}")
    return 1 if errors else 0

if __name__ == "__main__":
    sys.exit(main())
