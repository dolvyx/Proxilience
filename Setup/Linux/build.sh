#!/usr/bin/env bash
# Build Linux AppImage and deb packages on Linux, then stage them.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
if [ "$(uname -s)" != "Linux" ]; then
  echo "Linux packages must be built on Linux. Use the package workflow." >&2
  exit 1
fi
cd "$repo/Desktop"
npm ci || npm install
npx tauri build --bundles appimage,deb
bash "$here/stage.sh"
