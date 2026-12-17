# Setup / Windows

Windows installers and packages for Proxilience **5.0.0** are staged in `artifacts/` (created by the scripts, not committed).

## Expected artifacts

After `build.ps1` (or Packages CI `setup-windows`):

| File | Notes |
|------|--------|
| `Proxilience_5.0.0_x64-setup.exe` | Tauri NSIS installer (primary sideload path) |
| `Proxilience_5.0.0_x64_en-US.msi` | Tauri MSI |
| `proxilience-desktop.exe` | Unpacked desktop host, when present |
| `Proxilience.Setup.exe` / `Proxilience-<version>-win-x64.zip` | Legacy WPF 1.6 packaging only — do not use for 5.0 |

`scoop/` and `winget/` still describe the live **1.6.3** Windows release. Leave them alone until a 5.0 package is published to GitHub Releases; do not retarget them at development NSIS builds.

## Build

Requires Windows, MSVC, Node 22+, Rust stable, and the Desktop toolchain.

```powershell
# Build Desktop 5.0 MSI + NSIS, then stage into artifacts/
.\Setup\Windows\build.ps1

# Stage whatever Windows packages already exist (no rebuild):
.\Setup\Windows\stage.ps1

# Legacy 1.6 installer only (optional; leave live 1.6 alone on user machines):
.\Setup\Windows\build-legacy.ps1
```

Packages CI (`.github/workflows/packages.yml`) runs `build.ps1` on `windows-latest` and uploads the `setup-windows` artifact. Cloud Linux agents cannot produce these binaries; download the CI artifact instead.

The desktop host uses `#![windows_subsystem = "windows"]` so release and debug GUI builds do **not** open a companion console.
