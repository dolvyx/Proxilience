# Setup / iOS

iOS packages are staged in `artifacts/` by `stage.sh`. Nothing is committed there.

The Flutter iOS project stays in `Mobile/iOS`. This folder is the distribution drop for the signed package that project produces. Apple signing and the Network Extension entitlement are still required before an `.ipa` can be built.

Expected artifacts:

- `.ipa` from `Mobile/build/ios/ipa`

```bash
bash Setup/iOS/build.sh
bash Setup/iOS/stage.sh
```

An IPA needs macOS, Xcode, and Apple signing. Without a certificate the build stages an unsigned `Runner.app`. The Packages workflow runs that unsigned build on a macOS runner.

Packet Tunnel remains blocked without that signing setup. The unsigned app cannot install the Network Extension, and `PacketTunnelProvider` does not forward packets or start libbox. A device build needs the packet-tunnel-provider entitlement, matching provisioning profiles, and an Apple Developer team.

The script copies an IPA that a previous iOS archive already produced.
