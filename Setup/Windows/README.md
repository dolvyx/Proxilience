# Setup / Windows

Windows installers and packages are staged in `artifacts/` (created by the scripts, not committed).

Expected artifacts:

- MSI from the Tauri bundle (`target/release/bundle/msi`)
- NSIS setup executable (`*-setup.exe` under `target/release/bundle/nsis`)
- `Proxilience.Setup.exe` and `Proxilience-<version>-win-x64.zip` from the legacy WPF installer build
- `proxilience-desktop.exe`, the unpacked desktop host, when a release build exists

`scoop/` and `winget/` are the package-manager manifests moved from the legacy packaging folder. They still describe the 1.6.3 Windows release until a 2.0 package is published.

```powershell
# Build Desktop 2.0 MSI and NSIS installers, then stage them.
.\Setup\Windows\build.ps1

# Build the legacy installer, then copy whatever Windows packages already exist.
.\Setup\Windows\build-legacy.ps1
.\Setup\Windows\stage.ps1

# After .\build.ps1 -Portable on the legacy tree, refresh manifest hashes:
.\Setup\Windows\update-packaging-hashes.ps1
```

The WPF installer project itself stays in `legacy/windows-wpf/src/Proxilience.Setup` because it is application source for the 1.6 setup UI. `build-legacy.ps1` calls that build and then stages the result.
