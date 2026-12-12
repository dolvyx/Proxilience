# Proxilience 2.0

Cross-platform smart proxy / tunnel client.

| Surface | Stack | Version |
|---------|-------|---------|
| Desktop (Win / macOS / Linux) | Tauri 2 + SolidJS + Rust | **2.0.0** |
| Mobile (Android / iOS) | Flutter | **2.0.0+3** |
| Shared config | `packages/schema` v2 + `crates/proxilience-*` | **2.0.0** |
| Legacy Windows | WPF in `legacy/windows-wpf/` | **1.6.x** (archive until cutover) |

**[Download releases](https://github.com/dolvyx/Proxilience/releases)** — 2.0 pre-releases / Latest once tagged `v2.0.0`.

## Layout

Shared application code stays shared. OS folders hold only platform-specific native, packaging, or host pieces. The Tauri and Flutter apps are not copied once per OS; `cfg` and platform plugins select the OS modules.

```
Desktop/                 # shared Tauri 2 + SolidJS UI and host
  src/                   # cross-platform UI
  src-tauri/             # shared host; dispatches into OS folders
  Windows/               # UAC elevation + Task Scheduler autostart
  macOS/                 # LaunchAgent autostart
  Linux/                 # XDG autostart entry
Mobile/                  # shared Flutter app (lib, l10n, assets)
  Android/               # VpnService + MethodChannel project
  iOS/                   # Runner + Network Extension stub
  link-flutter-platforms.sh
crates/proxilience-core/
crates/proxilience-engine/
packages/schema/         # proxilience-config.v2.schema.json
packages/i18n/           # shared string export
legacy/windows-wpf/      # frozen 1.6.x
Setup/                   # per-OS installer scripts and package manifests
  Windows/               # MSI / NSIS / Setup.exe staging, scoop, winget
  macOS/                 # dmg / pkg staging
  Linux/                 # AppImage / deb / rpm staging
  Android/               # apk / aab staging (Flutter project stays in Mobile/Android)
  iOS/                   # ipa staging (Flutter project stays in Mobile/iOS)
tools/                   # gen_loc, packaging helpers
```

Flutter tooling looks for lowercase `android/` and `ios/` beside `Mobile/pubspec.yaml`. Windows and default macOS volumes treat `Android`/`android` and `iOS`/`ios` as the same path. On a case-sensitive checkout, run `Mobile/link-flutter-platforms.sh` so those names point at `Android` and `iOS`.

## Desktop (Tauri)

Prerequisites: Rust (rustup), Node 20+, WebView2 (Windows). On Windows, load the MSVC toolchain first:

```powershell
. .\scripts\msvc-env.ps1
cargo build -p proxilience-core -p proxilience-engine
cargo test -p proxilience-core -p proxilience-engine
```

```powershell
cd Desktop
npm install
npm run build
# optional: cargo install tauri-cli --locked
# cargo tauri dev
cargo build -p proxilience-desktop
```

Features in 2.0 desktop host:

- Start / Stop sing-box (auto-download on Win/macOS/Linux)
- Paste / paste-as-profile import (HTTP, SOCKS5, WG, SS, VMess, VLESS, Trojan, Clash)
- Profiles, rules, bypass, diagnostics export
- Autostart (Windows Task Scheduler / macOS LaunchAgent / Linux `.desktop`)
- Config migrate 1.6 → schema v2 on first load

## Mobile (Flutter)

Flutter SDK is optional for contributors. The tree is a **manual scaffold** when `flutter` is missing.

```bash
cd Mobile
# case-sensitive filesystems: bash link-flutter-platforms.sh
flutter pub get   # when Flutter is installed
flutter run
```

- Android: `ProxilienceVpnService` stub + MethodChannel `com.dolvyx.proxilience/tunnel` (libbox TBD)
- iOS: `PacketTunnelProvider` stub — needs Apple Developer signing / Network Extension entitlement

See `Mobile/README.md`.

## Legacy WPF 1.6.x

```powershell
cd legacy\windows-wpf
.\build.ps1
.\build.ps1 -Portable
..\..\Setup\Windows\update-packaging-hashes.ps1   # updates Windows scoop/winget manifests
..\..\Setup\Windows\stage.ps1                    # copies built Windows installers into Setup\Windows\artifacts
```

## CI

GitHub Actions (`.github/workflows/ci.yml`) builds Rust core/engine on Windows/macOS/Linux and checks the desktop host. Release workflow publishes desktop artifacts on `v2.*` tags.

## Feedback

- Bugs: [Issues](https://github.com/dolvyx/Proxilience/issues)
- In-app desktop: **Log → Export** copies a redacted diagnostics blob

## License

Proprietary unless stated otherwise in the repository.
