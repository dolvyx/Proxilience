# Setup / macOS

macOS installers for Proxilience **5.0.0** are staged in `artifacts/` by `stage.sh`. Nothing is committed there.

## Expected artifacts

| File | Notes |
|------|--------|
| `Proxilience_5.0.0_aarch64.dmg` (or x64) | Tauri DMG — **not notarized** |

```bash
bash Setup/macOS/build.sh
bash Setup/macOS/stage.sh
```

Must run on macOS (Xcode CLT + Node + Rust). Packages CI builds the DMG on `macos-latest` and uploads `setup-macos`. A Windows or Linux host cannot cross-compile this bundle.

Without Apple Developer notarization, Gatekeeper will warn on first open; that is expected for development builds.
