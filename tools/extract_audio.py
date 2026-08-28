#!/usr/bin/env python3
"""Decode the game's FMOD audio banks into named wav files.

SFX/music don't need the mod or the engine: the game ships FMOD .bank files
(inside the pck; GDRE extracts them to extraction/*/raw/banks/desktop/) and
vgmstream decodes them directly, keeping each stream's embedded name
(sts2_sfx_VO_spectral_knight_hurt_v1_rr6.wav etc.).

Usage:
  python tools/extract_audio.py --banks PATH
  python tools/extract_audio.py --banks PATH --out PATH
  python tools/extract_audio.py --banks PATH --only sfx

Output (flat per bank, matching the extractor-out layout):
  <out>/audio/sfx/<stream_name>.wav
  <out>/audio/act1_a1/...   ambience/...   temp_sfx/...

Needs vgmstream-cli: bundled at tools/vgmstream/vgmstream-cli (Linux build), or
anything on PATH. Fresh builds: https://github.com/vgmstream/vgmstream/releases
"""

import argparse
import shutil
import subprocess
import sys
from pathlib import Path

DEFAULT_OUT = "extractor-out"
SKIP = {"Master.strings.bank"}

def find_vgmstream() -> str | None:
    bundled = Path(__file__).parent / "vgmstream" / "vgmstream-cli"
    if bundled.is_file():
        return str(bundled)
    return shutil.which("vgmstream-cli")

def main() -> int:
    parser = argparse.ArgumentParser(description="Decode FMOD banks to wav")
    parser.add_argument("--banks", required=True, metavar="PATH", help="GDRE desktop banks directory")
    parser.add_argument("--out", default=DEFAULT_OUT, help="extractor output dir (default: ./extractor-out)")
    parser.add_argument("--only", default=None, help="only banks whose name contains this")
    args = parser.parse_args()

    vgm = find_vgmstream()
    if not vgm:
        sys.exit("vgmstream-cli not found (expected tools/vgmstream/vgmstream-cli or on PATH); "
                 "get it from https://github.com/vgmstream/vgmstream/releases (vgmstream-linux.zip)")

    banks_dir = Path(args.banks)
    if not banks_dir.is_dir():
        sys.exit(f"banks dir not found: {banks_dir} (run the GDRE extraction first)")

    audio_root = Path(args.out) / "audio"
    total = 0
    failed = []
    for bank in sorted(banks_dir.glob("*.bank")):
        if bank.name in SKIP:
            continue
        if args.only and args.only not in bank.name:
            continue
        out_dir = audio_root / bank.stem
        out_dir.mkdir(parents=True, exist_ok=True)
        result = subprocess.run(
            [vgm, "-S", "0", "-o", str(out_dir / "?n.wav"), str(bank)],
            capture_output=True, text=True)
        count = len(list(out_dir.glob("*.wav")))
        if result.returncode != 0 and count == 0:
            failed.append(bank.name)
            print(f"  {bank.name}: FAILED ({result.stderr.strip().splitlines()[-1] if result.stderr else 'no output'})")
            continue
        total += count
        print(f"  {bank.name}: {count} streams -> audio/{bank.stem}/")

    print(f"done: {total} audio files under {audio_root}")
    if failed:
        print(f"failed banks: {', '.join(failed)}")
    return 1 if failed else 0

if __name__ == "__main__":
    sys.exit(main())
