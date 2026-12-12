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
