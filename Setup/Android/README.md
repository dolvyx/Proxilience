# Setup / Android

Android packages are staged in `artifacts/` by `stage.sh`. Nothing is committed there.

The Flutter Android project stays in `Mobile/Android`. This folder is the distribution drop for the packages that project produces.

Expected artifacts:

- `.apk` from `Mobile/build/app/outputs/flutter-apk` or `Mobile/build/app/outputs/apk`
- `.aab` from `Mobile/build/app/outputs/bundle`

```bash
bash Setup/Android/build.sh
bash Setup/Android/stage.sh
```

The build needs Flutter and an Android SDK. The Packages workflow installs both and uploads `setup-android`.

The script copies packages that a previous Flutter Android build already produced.
