# Proxilience Mobile 2.0.0

Flutter app (`version: 2.0.0+3`) with:

- Shared l10n bridge (`lib/l10n` + `assets/i18n`, generated from `tools/gen_loc.py` keys)
- Android `VpnService` stub + MethodChannel `com.dolvyx.proxilience/tunnel`
- iOS Network Extension stub (`TunnelExtension/PacketTunnelProvider.swift`)

## Build

Flutter SDK is **optional** on contributor machines. If missing, the tree still contains a full manual scaffold.

```bash
cd apps/mobile
flutter pub get
flutter run
```

### Android

Needs Android SDK + accept VPN permission at runtime. `ProxilienceVpnService` is a stub until libbox is linked.

### iOS

Requires Apple Developer account, Network Extension entitlement, and provisioning for `com.dolvyx.proxilience` / Packet Tunnel. The stub compiles in Xcode once Flutter generates the Runner project (`flutter create .` if regenerating).
