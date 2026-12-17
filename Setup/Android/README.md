# Setup / Android

Android packages for Proxilience **5.0.0** (`pubspec` `5.0.0+6`) are staged in `artifacts/` by `stage.sh`. Nothing is committed there — APK/AAB binaries are gitignored (same policy as Windows/macOS/Linux under `Setup/**/artifacts/`).

The Flutter Android project stays in `Mobile/Android`. This folder is the distribution drop for the packages that project produces.

## Expected artifacts

After a successful build:

| File | Notes |
|------|--------|
| `app-release.apk` | Universal release APK (all packaged ABIs), debug-signed |
| `proxilience-<version>-release.apk` | Same APK, versioned copy from `pubspec.yaml` |
| `app-armeabi-v7a-release.apk` / `app-arm64-v8a-release.apk` / `app-x86_64-release.apk` | Per-ABI APKs (smaller sideload) |
| `app-release.aab` / `proxilience-<version>-release.aab` | Play Store bundle |

Release builds use the Android **debug** signing key until a Play upload keystore is configured. That is enough for `adb install` and local testing; it is not a Play Store production signature.

## Build

Needs Flutter **3.50+** (CI uses stable) and an Android SDK (`ANDROID_HOME` or `ANDROID_SDK_ROOT`).

```bash
bash Setup/Android/build.sh
# or, if the APK/AAB already exists under Mobile/build:
bash Setup/Android/stage.sh
```

The first Gradle build downloads sing-box libbox 1.14.7 (`libbox.aar`, about 114 MB) into `Mobile/Android/app/libs/` and verifies its SHA-256. That file is not committed. The APK and AAB include the native `libbox.so` libraries for the packaged ABIs.

The Packages workflow (`.github/workflows/packages.yml`) installs Flutter + the Android SDK, runs `Setup/Android/build.sh`, and uploads the `setup-android` artifact.

## Install (device or emulator)

1. Enable USB debugging (or start an emulator).
2. Prefer the ABI that matches the device. Most phones are `arm64-v8a`:

```bash
adb install -r Setup/Android/artifacts/app-arm64-v8a-release.apk
# or the universal package:
adb install -r Setup/Android/artifacts/app-release.apk
# or the versioned copy:
adb install -r Setup/Android/artifacts/proxilience-5.0.0-release.apk
```

3. On first launch, Android will prompt for VPN permission when the tunnel starts. Grant it for libbox/`VpnService` to open the TUN.
4. Because the package is debug-signed, Android may warn that it is an unknown/debug app. That is expected until a release keystore is added.

### Download without a local build

- **CI (preferred for 5.0.0):** open the Packages workflow run for this branch/PR → download the `setup-android` artifact → use `proxilience-5.0.0-release.apk` or the matching ABI APK.
- Older prerelease `v2.0.0-dev.packages` may still hold earlier debug-signed APKs; prefer the Packages artifact from the 5.0 branch/PR.

Do not commit APK/AAB binaries into git.
