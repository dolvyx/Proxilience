#!/usr/bin/env bash
# Build release APK (universal + per-ABI) and AAB when Flutter and the Android SDK are installed.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
if ! command -v flutter >/dev/null 2>&1; then
  echo "flutter is not on PATH" >&2
  exit 1
fi
if [ -z "${ANDROID_HOME:-${ANDROID_SDK_ROOT:-}}" ]; then
  echo "ANDROID_HOME or ANDROID_SDK_ROOT must point at an Android SDK" >&2
  exit 1
fi
cd "$repo/Mobile"
bash link-flutter-platforms.sh || true
flutter pub get
# Fill generated Gradle/Xcode files the manual scaffold does not commit.
flutter create --platforms=android --project-name proxilience .
# The scaffold's older Groovy files pin AGP below current Flutter's minimum.
rm -f android/settings.gradle android/app/build.gradle Android/settings.gradle Android/app/build.gradle
# Universal APK (convenient one-shot adb install; includes all ABIs + libbox).
flutter build apk --release
# Per-ABI APKs for smaller sideload on a matching device/emulator.
flutter build apk --release --split-per-abi
flutter build appbundle --release
bash "$here/stage.sh"
