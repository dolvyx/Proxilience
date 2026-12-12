# Setup / macOS

macOS installers are staged in `artifacts/` by `stage.sh`. Nothing is committed there.

Expected artifacts:

- `.dmg` disk image from the Tauri bundle (`target/release/bundle/dmg`)
- `.pkg` installer, when a package build produces one

```bash
bash Setup/macOS/stage.sh
```

The script copies files that a previous macOS build already produced. It does not create a disk image by itself.
