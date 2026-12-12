#!/usr/bin/env bash
# Copy already-built Linux packages into Setup/Linux/artifacts.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
dest="$here/artifacts"
mkdir -p "$dest"

shopt -s nullglob
copied=0
for file in \
  "$repo"/target/release/bundle/appimage/*.AppImage \
  "$repo"/target/release/bundle/deb/*.deb \
  "$repo"/target/release/bundle/rpm/*.rpm
do
  cp -f "$file" "$dest/"
  copied=$((copied + 1))
done

if [ "$copied" -eq 0 ]; then
  echo "No Linux package artifacts found. Build the Tauri AppImage, deb, or rpm first." >&2
  exit 1
fi
echo "Staged $copied file(s) in $dest"
