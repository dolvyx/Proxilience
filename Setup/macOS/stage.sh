#!/usr/bin/env bash
# Copy already-built macOS installers into Setup/macOS/artifacts.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
dest="$here/artifacts"
mkdir -p "$dest"

shopt -s nullglob
copied=0
for file in \
  "$repo"/target/release/bundle/dmg/*.dmg \
  "$repo"/target/release/bundle/macos/*.pkg \
  "$repo"/target/release/bundle/*.pkg
do
  cp -f "$file" "$dest/"
  copied=$((copied + 1))
done

if [ "$copied" -eq 0 ]; then
  echo "No macOS installer artifacts found. Build the Tauri dmg or pkg first." >&2
  exit 1
fi
echo "Staged $copied file(s) in $dest"
