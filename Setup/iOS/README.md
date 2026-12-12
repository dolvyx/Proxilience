# Setup / iOS

iOS packages are staged in `artifacts/` by `stage.sh`. Nothing is committed there.

The Flutter iOS project stays in `Mobile/iOS`. This folder is the distribution drop for the signed package that project produces. Apple signing and the Network Extension entitlement are still required before an `.ipa` can be built.

Expected artifacts:

- `.ipa` from `Mobile/build/ios/ipa`

```bash
bash Setup/iOS/stage.sh
```

The script copies an IPA that a previous iOS archive already produced.
