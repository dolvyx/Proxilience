# Setup / Linux

Linux packages for Proxilience **5.0.0** are staged in `artifacts/` by `stage.sh`. Nothing is committed there.

## Expected artifacts

| File | Notes |
|------|--------|
| `Proxilience_5.0.0_amd64.AppImage` | Portable AppImage |
| `Proxilience_5.0.0_amd64.deb` | Debian/Ubuntu package |
| `.rpm` | Produced when the Tauri bundle emits one |

```bash
bash Setup/Linux/build.sh
bash Setup/Linux/stage.sh
```

Needs a Linux desktop toolchain (webkitgtk, etc. — see Packages workflow). Packages CI builds on `ubuntu-24.04` and uploads `setup-linux`. Windows hosts cannot produce these packages.
