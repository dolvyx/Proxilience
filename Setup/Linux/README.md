# Setup / Linux

Linux packages are staged in `artifacts/` by `stage.sh`. Nothing is committed there.

Expected artifacts:

- `.AppImage` from `target/release/bundle/appimage`
- `.deb` from `target/release/bundle/deb`
- `.rpm` from `target/release/bundle/rpm`

```bash
bash Setup/Linux/build.sh
bash Setup/Linux/stage.sh
```

AppImage and deb packages are built on Linux. The Packages workflow does that on Ubuntu and uploads `setup-linux`.

The script copies packages that a previous Linux bundle build already produced.
