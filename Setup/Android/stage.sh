#!/usr/bin/env bash
# Copy already-built Android packages into Setup/Android/artifacts.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
dest="$here/artifacts"
mkdir -p "$dest"

shopt -s nullglob globstar
copied=0
for file in \
  "$repo"/Mobile/build/app/outputs/**/*.apk \
  "$repo"/Mobile/build/app/outputs/**/*.aab
do
  cp -f "$file" "$dest/"
  copied=$((copied + 1))
done

if [ "$copied" -eq 0 ]; then
  echo "No Android package artifacts found. Build the Flutter APK or AAB first." >&2
  exit 1
fi
echo "Staged $copied file(s) in $dest"
