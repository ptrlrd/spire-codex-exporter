#!/usr/bin/env python3
"""Compress the extracted wav audio into a web-servable ogg set.

Reads the masters from extractor-out/audio/ (written by extract_audio.py) and
writes a mirrored tree of .ogg files to extractor-out/audio-ogg/, which is what
should go to R2. Incremental: existing up-to-date oggs are skipped, so re-runs
after a partial pass or a game patch only encode what changed.

Usage:
  python tools/compress_audio.py                 # audio/ -> audio-ogg/, q4 (~128kbps VBR)
  python tools/compress_audio.py --quality 6     # higher quality
  python tools/compress_audio.py --only sfx      # just banks matching a substring
  python tools/compress_audio.py --workers 4

Needs ffmpeg with libvorbis (stock Debian/Ubuntu ffmpeg has it).
"""

import argparse
import shutil
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path

DEFAULT_ROOT = "extractor-out"

def encode(ffmpeg: str, src: Path, dst: Path, quality: int) -> tuple[Path, bool, str]:
    dst.parent.mkdir(parents=True, exist_ok=True)
    result = subprocess.run(
        [ffmpeg, "-y", "-loglevel", "error", "-i", str(src),
         "-c:a", "libvorbis", "-q:a", str(quality), str(dst)],
        capture_output=True, text=True)
    return src, result.returncode == 0, result.stderr.strip()

def main() -> int:
    parser = argparse.ArgumentParser(description="Compress extracted audio to ogg")
    parser.add_argument("--root", default=DEFAULT_ROOT, help="extractor-out dir")
    parser.add_argument("--quality", type=int, default=4, help="libvorbis -q:a, 0..10 (default 4, ~128kbps)")
    parser.add_argument("--only", default=None, help="only bank folders whose name contains this")
    parser.add_argument("--workers", type=int, default=4)
    args = parser.parse_args()

    ffmpeg = shutil.which("ffmpeg")
    if not ffmpeg:
        sys.exit("ffmpeg not found on PATH (apt install ffmpeg)")

    src_root = Path(args.root) / "audio"
    dst_root = Path(args.root) / "audio-ogg"
    if not src_root.is_dir():
        sys.exit(f"no masters at {src_root}; run tools/extract_audio.py first")

    jobs = []
    skipped = 0
    for wav in sorted(src_root.rglob("*.wav")):
        if args.only and args.only not in wav.parent.name:
            continue
        ogg = dst_root / wav.relative_to(src_root).with_suffix(".ogg")
        if ogg.exists() and ogg.stat().st_mtime >= wav.stat().st_mtime:
            skipped += 1
            continue
        jobs.append((wav, ogg))
    print(f"{len(jobs)} to encode, {skipped} already up to date")
    if not jobs:
        return 0

    done = 0
    errors = 0
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        futures = [pool.submit(encode, ffmpeg, wav, ogg, args.quality) for wav, ogg in jobs]
        for future in as_completed(futures):
            src, ok, err = future.result()
            if ok:
                done += 1
            else:
                errors += 1
                print(f"FAILED {src.name}: {err}", file=sys.stderr)
            if done % 250 == 0 and done:
                print(f"  {done}/{len(jobs)} encoded")

    print(f"done: {done} encoded, {skipped} skipped, {errors} failed -> {dst_root}")
    return 1 if errors else 0

if __name__ == "__main__":
    sys.exit(main())
