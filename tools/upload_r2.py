#!/usr/bin/env python3
"""Upload the mod's extractor-out folder to the R2 image bucket.

Uses the same env var style as the spire-codex backend (boto3, S3-compatible API):

  R2_ACCESS_KEY_ID      access key
  R2_SECRET_ACCESS_KEY  secret
  R2_ENDPOINT           https://<account>.r2.cloudflarestorage.com
  R2_IMAGES_BUCKET      target bucket (falls back to R2_BUCKET)

Usage:
  python tools/upload_r2.py                          # sync default export dir under extracted/
  python tools/upload_r2.py --dir /path/to/extractor-out --prefix extracted/
  python tools/upload_r2.py --dry-run                # show what would upload
  python tools/upload_r2.py --force                  # re-upload even when sizes match

Incremental: lists existing objects once and skips files whose size already matches.
Size matching is cheap and good enough for generated PNGs; use --force after a game
patch if you suspect same-size regenerations.
"""

import argparse
import mimetypes
import os
import sys
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path

try:
    import boto3
except ImportError:
    sys.exit("boto3 required: pip install boto3")

DEFAULT_DIRS = [
    "extractor-out",
    "/mnt/c/Program Files (x86)/Steam/steamapps/common/Slay the Spire 2/extractor-out",
    r"C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2\extractor-out",
]

CONTENT_TYPES = {
    ".png": "image/png",
    ".webp": "image/webp",
    ".jpg": "image/jpeg",
    ".json": "application/json",
}

def find_default_dir() -> str | None:
    for d in DEFAULT_DIRS:
        if os.path.isdir(d):
            return d
    return None

def main() -> int:
    parser = argparse.ArgumentParser(description="Sync extractor-out to R2")
    parser.add_argument("--dir", default=None, help="export dir (default: ./extractor-out or game install)")
    parser.add_argument("--prefix", default="extracted/", help="key prefix in the bucket (default: extracted/)")
    parser.add_argument("--bucket", default=None, help="override bucket (default: $R2_IMAGES_BUCKET or $R2_BUCKET)")
    parser.add_argument("--workers", type=int, default=8)
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--force", action="store_true", help="upload even when the remote size matches")
    args = parser.parse_args()

    src = args.dir or find_default_dir()
    if not src or not os.path.isdir(src):
        sys.exit(f"export dir not found (looked at {args.dir or DEFAULT_DIRS}); run the mod's Extract first")
    src_path = Path(src)

    bucket = args.bucket or os.environ.get("R2_IMAGES_BUCKET") or os.environ.get("R2_BUCKET")
    key_id = os.environ.get("R2_ACCESS_KEY_ID")
    secret = os.environ.get("R2_SECRET_ACCESS_KEY")
    endpoint = os.environ.get("R2_ENDPOINT")
    if not all([bucket, key_id, secret, endpoint]):
        sys.exit("missing config: need R2_ACCESS_KEY_ID, R2_SECRET_ACCESS_KEY, R2_ENDPOINT and a bucket "
                 "(R2_IMAGES_BUCKET / R2_BUCKET / --bucket)")

    prefix = args.prefix if args.prefix.endswith("/") or not args.prefix else args.prefix + "/"

    s3 = boto3.client(
        "s3",
        aws_access_key_id=key_id,
        aws_secret_access_key=secret,
        endpoint_url=endpoint,
        region_name="auto",
    )

    local = {}
    for p in sorted(src_path.rglob("*")):
        if p.is_file():
            local[prefix + p.relative_to(src_path).as_posix()] = p
    if not local:
        sys.exit(f"nothing to upload in {src}")
    print(f"{len(local)} local files under {src}")

    print(f"listing existing objects in {bucket}/{prefix} ...")
    remote = {}
    for page in s3.get_paginator("list_objects_v2").paginate(Bucket=bucket, Prefix=prefix):
        for obj in page.get("Contents", []):
            remote[obj["Key"]] = obj["Size"]

    todo = {
        key: path for key, path in local.items()
        if args.force or remote.get(key) != path.stat().st_size
    }
    skipped = len(local) - len(todo)
    print(f"{len(todo)} to upload, {skipped} unchanged (size match)")
    if args.dry_run:
        for key in sorted(todo):
            print(f"  would upload {key}")
        return 0
    if not todo:
        return 0

    def upload(key: str, path: Path) -> str:
        content_type = CONTENT_TYPES.get(path.suffix.lower()) or mimetypes.guess_type(path.name)[0] or "application/octet-stream"
        s3.upload_file(str(path), bucket, key, ExtraArgs={"ContentType": content_type})
        return key

    done = 0
    errors = 0
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        futures = {pool.submit(upload, key, path): key for key, path in todo.items()}
        for future in as_completed(futures):
            try:
                future.result()
                done += 1
            except Exception as e:
                errors += 1
                print(f"FAILED {futures[future]}: {e}", file=sys.stderr)
            if done % 250 == 0 and done:
                print(f"  {done}/{len(todo)} uploaded")

    print(f"done: {done} uploaded, {skipped} skipped, {errors} failed")
    return 1 if errors else 0

if __name__ == "__main__":
    sys.exit(main())
