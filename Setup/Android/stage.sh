#!/usr/bin/env bash
# Copy already-built Android packages into Setup/Android/artifacts.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
dest="$here/artifacts"
mkdir -p "$dest"

version="$(
  awk '
    /^version:/ {
      v=$2
      sub(/\+.*/, "", v)
      print v
      exit
    }
  ' "$repo/Mobile/pubspec.yaml"
)"
if [ -z "$version" ]; then
  version="0.0.0"
fi

shopt -s nullglob globstar
copied=0
for file in \
  "$repo"/Mobile/build/app/outputs/**/*.apk \
  "$repo"/Mobile/build/app/outputs/**/*.aab
do
  base="$(basename "$file")"
  # Skip intermediates / duplicate trees; keep Flutter and Gradle release outputs.
  case "$file" in
    */intermediates/*) continue ;;
  esac
  cp -f "$file" "$dest/$base"
  copied=$((copied + 1))

  # Versioned aliases for the primary universal APK/AAB.
  case "$base" in
    app-release.apk)
      cp -f "$file" "$dest/proxilience-${version}-release.apk"
      copied=$((copied + 1))
      ;;
    app-release.aab)
      cp -f "$file" "$dest/proxilience-${version}-release.aab"
      copied=$((copied + 1))
      ;;
  esac
done

if [ "$copied" -eq 0 ]; then
  echo "No Android package artifacts found. Build the Flutter APK or AAB first." >&2
  exit 1
fi
echo "Staged $copied file(s) in $dest (version $version)"
