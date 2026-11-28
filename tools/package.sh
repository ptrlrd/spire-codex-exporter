#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

DOTNET="${DOTNET:-dotnet.exe}"

VERSION=$(python3 -c "import json; print(json.load(open('SpireExtractor.json'))['version'])")
echo "Packaging SpireExtractor $VERSION"

"$DOTNET" build SpireExtractor.csproj -c ExportRelease

OUT=.godot/mono/temp/bin/ExportRelease
STAGE=dist/SpireExtractor
rm -rf "$STAGE"
mkdir -p "$STAGE"
cp "$OUT/SpireExtractor.dll" "$STAGE/"
cp SpireExtractor.json "$STAGE/"
cp third_party/sts2-exporter-LICENSE.txt "$STAGE/"

ZIP="dist/SpireExtractor-$VERSION.zip"
rm -f "$ZIP"
python3 - "$ZIP" <<'EOF'
import sys, zipfile, os
with zipfile.ZipFile(sys.argv[1], "w", zipfile.ZIP_DEFLATED) as z:
    for root, _, files in os.walk("dist/SpireExtractor"):
        for f in sorted(files):
            p = os.path.join(root, f)
            z.write(p, os.path.relpath(p, "dist"))
EOF
echo "Wrote $ZIP (extract into <game>/mods/)"
