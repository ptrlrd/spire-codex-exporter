#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

DOTNET="${DOTNET:-dotnet.exe}"

VERSION=$(python3 -c "import json; print(json.load(open('SpireExtractor.json'))['version'])")
echo "Packaging SpireExtractor $VERSION"

"$DOTNET" build SpireExtractor.csproj -c ExportRelease

OUT=.godot/mono/temp/bin/ExportRelease
CONTENT=workshop/content
rm -rf "$CONTENT"
mkdir -p "$CONTENT"
cp SpireExtractor.json "$CONTENT/"
cp third_party/sts2-exporter-LICENSE.txt "$CONTENT/"
cp "$OUT/SpireExtractor.dll" "$CONTENT/"

echo "Staged Workshop content in $CONTENT/. Now run: ModUploader.exe upload -w workshop"
