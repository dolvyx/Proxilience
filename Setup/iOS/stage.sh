#!/usr/bin/env bash
# Copy an already-built iOS package into Setup/iOS/artifacts.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
dest="$here/artifacts"
mkdir -p "$dest"

shopt -s nullglob
copied=0
for file in "$repo"/Mobile/build/ios/ipa/*.ipa; do
  cp -f "$file" "$dest/"
  copied=$((copied + 1))
done

if [ "$copied" -eq 0 ]; then
  echo "No iOS package artifacts found. Build the signed IPA first." >&2
  exit 1
fi
echo "Staged $copied file(s) in $dest"
