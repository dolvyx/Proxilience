# Setup

Installer and package staging for each OS (Proxilience **5.0.0**). Source trees stay under `Desktop/`, `Mobile/`, and `legacy/windows-wpf/`. Built packages are copied here by the scripts in each folder. Generated binaries are gitignored; this tree holds scripts and manifests only.

| Folder | Artifact that lands here | How to build |
|--------|--------------------------|--------------|
| `Windows/` | MSI, NSIS `Proxilience_5.0.0_x64-setup.exe`, portable zip, host `.exe` | `Setup/Windows/build.ps1` on Windows, or Packages CI `setup-windows` |
| `macOS/` | `.dmg` (unsigned / not notarized) | `Setup/macOS/build.sh` on macOS, or Packages CI `setup-macos` |
| `Linux/` | `.AppImage`, `.deb` | `Setup/Linux/build.sh` on Linux, or Packages CI `setup-linux` |
| `Android/` | `.apk`, `.aab` from `Mobile/Android` | `Setup/Android/build.sh`, or Packages CI `setup-android` |
| `iOS/` | unsigned `Runner.app` zip only (no shippable IPA yet) | `Setup/iOS/build.sh` on macOS — see iOS README for stub limits |

Android and iOS platform source stays in `Mobile/`. `Setup/Android` and `Setup/iOS` are the distribution drop folders for those packages.

Built packages are copied into `Setup/<OS>/artifacts/`. Those folders are gitignored.

Cross-compile limits: a Linux/macOS cloud agent cannot produce Windows NSIS/MSI (needs Windows + MSVC). A Windows host cannot produce the macOS DMG or Linux AppImage/deb. An iOS IPA still needs macOS, Xcode, Apple signing, and Network Extension entitlements.

Signing status for 5.0.0 development builds:

- Windows: unsigned until Authenticode is configured
- macOS: not notarized
- Android: debug-signed (sideload / `adb install` only)
- iOS: stub — unsigned `Runner.app`; Packet Tunnel / libbox not functional without NE entitlements
