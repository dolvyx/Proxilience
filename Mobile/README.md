# Proxilience Mobile 5.0.0

Flutter app (`version: 5.0.0+6`) with:

- Shared l10n bridge (`lib/l10n` + `assets/i18n`, generated from `tools/gen_loc.py` keys)
- Android `VpnService` backed by sing-box libbox, exposed on MethodChannel `com.dolvyx.proxilience/tunnel`
- iOS Network Extension stub (`TunnelExtension/PacketTunnelProvider.swift`)

## Build

Flutter SDK is **optional** on contributor machines. If missing, the tree still contains a full manual scaffold.

```bash
cd Mobile
flutter pub get
flutter run
```

### Android

Needs the Android SDK and VPN permission at runtime. The first Android build downloads libbox 1.14.7 and links it into `ProxilienceVpnService`. Start and stop go through that service. A device or emulator is required to bring the tunnel up; the Windows build only packages the app.

To produce installable packages (debug-signed release APK/AAB):

```bash
bash Setup/Android/build.sh
adb install -r Setup/Android/artifacts/app-arm64-v8a-release.apk
```

See `Setup/Android/README.md`. APK binaries are not committed; CI uploads the `setup-android` artifact.

### iOS

Packet Tunnel still cannot carry traffic from this Windows tree. A working Network Extension needs an Apple Developer account, the `packet-tunnel-provider` entitlement, an App Group shared with the Runner, a provisioning profile for `com.dolvyx.proxilience` and the tunnel bundle id, and a signed `NEPacketTunnelProvider` that owns the packet flow. This host has no Apple signing identity or Xcode, so the extension stays a stub: `startTunnel` applies placeholder network settings and does not run libbox. The Runner channel reports that signing and provisioning are required, and it does not claim a packet tunnel is forwarding traffic. See `Mobile/iOS/README.md`.
