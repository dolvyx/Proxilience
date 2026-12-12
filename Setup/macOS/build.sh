#!/usr/bin/env bash
# Build the macOS DMG/app bundle on a macOS host, then stage installers.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
if [ "$(uname -s)" != "Darwin" ]; then
  echo "macOS installers must be built on macOS. Use the package workflow." >&2
  exit 1
fi
cd "$repo/Desktop"
npm ci || npm install
npx tauri build --bundles app,dmg
bash "$here/stage.sh"
