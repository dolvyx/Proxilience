# Setup / iOS

**Honest status for Proxilience 5.0.0:** iOS is a **stub**, not a shippable tunnel client.

| Capability | Status |
|------------|--------|
| Flutter UI shell | Builds on macOS |
| Unsigned `Runner.app` | Staged by CI / `build.sh` |
| Distributable `.ipa` | **Not available** without Apple signing |
| Network Extension / Packet Tunnel | **Not functional** — needs entitlement + provisioning |
| libbox packet forward | **Not wired** in the stub provider |

iOS packages are staged in `artifacts/` by `stage.sh`. Nothing is committed there. Platform source stays in `Mobile/iOS`.

## What you can build today

```bash
# macOS + Xcode + Flutter only
bash Setup/iOS/build.sh
bash Setup/iOS/stage.sh
```

Without a certificate the build stages an unsigned `Runner.app` (and optionally a zip). Packages CI runs that unsigned build on a macOS runner and uploads `setup-ios`.

## What still blocks a real iOS tunnel

1. Apple Developer team + matching provisioning profiles
2. `packet-tunnel-provider` Network Extension entitlement
3. `PacketTunnelProvider` that actually starts libbox and forwards packets (stub today)
4. Signed IPA archive for device install

Do not advertise an iOS App Store or TestFlight build for 5.0.0. Desktop (Win/macOS/Linux) and Android are the supported package paths.
