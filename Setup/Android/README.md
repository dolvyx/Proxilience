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

The first Gradle build downloads sing-box libbox 1.14.7 (`libbox.aar`, about 114 MB) into `Mobile/Android/app/libs/` and verifies its SHA-256. That file is not committed. The APK and AAB include the native `libbox.so` libraries for the packaged ABIs.

The script copies packages that a previous Flutter Android build already produced.
