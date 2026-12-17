# Setup

Installer and package staging for each OS. Source trees stay under `Desktop/`, `Mobile/`, and `legacy/windows-wpf/`. Built packages are copied here by the scripts in each folder. Generated binaries are gitignored; this tree holds scripts and manifests only.

| Folder | Artifact that lands here |
|--------|--------------------------|
| `Windows/` | MSI, NSIS `*-setup.exe`, `Proxilience.Setup.exe`, portable zip, host `.exe` |
| `macOS/` | `.dmg`, `.pkg` |
| `Linux/` | `.AppImage`, `.deb`, `.rpm` |
| `Android/` | `.apk`, `.aab` produced from the Flutter project in `Mobile/Android` |
| `iOS/` | `.ipa` produced from the Flutter project in `Mobile/iOS` |

Android and iOS platform source stays in `Mobile/`. `Setup/Android` and `Setup/iOS` are the distribution drop folders for those packages.

Built packages are copied into `Setup/<OS>/artifacts/`. Those folders are gitignored.

Windows MSI and NSIS installers, and Android APK and AAB packages, can be built on Windows when the matching toolchain is present. The macOS DMG, the Linux AppImage and deb, and the unsigned iOS `Runner.app` are built by `.github/workflows/packages.yml` on runners for those systems. A Windows host cannot cross-compile the macOS or Linux bundles, and an IPA still needs macOS, Xcode, and Apple signing.

Windows installers stay unsigned until an Authenticode certificate is configured. The macOS DMG is not notarized. Android release packages from the Flutter template are signed with the debug key — install with `adb install -r Setup/Android/artifacts/app-release.apk` (or the per-ABI / versioned copies). See `Setup/Android/README.md`.
