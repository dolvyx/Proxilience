#!/usr/bin/env bash
# Build an unsigned iOS archive on macOS. A distributable IPA still needs Apple signing.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
if [ "$(uname -s)" != "Darwin" ]; then
  echo "iOS packages must be built on macOS with Xcode." >&2
  exit 1
fi
if ! command -v flutter >/dev/null 2>&1; then
  echo "flutter is not on PATH" >&2
  exit 1
fi
cd "$repo/Mobile"
bash link-flutter-platforms.sh || true
flutter pub get
flutter create --platforms=ios --project-name proxilience .
flutter build ios --release --no-codesign
mkdir -p "$here/artifacts"
# Stage the unsigned Runner.app when present. An IPA is produced only after signing.
app="$(find build/ios -name 'Runner.app' -type d | head -n 1 || true)"
if [ -z "$app" ]; then
  echo "Runner.app was not produced" >&2
  exit 1
fi
rm -rf "$here/artifacts/Runner.app"
cp -R "$app" "$here/artifacts/Runner.app"
echo "Staged unsigned Runner.app in $here/artifacts"
