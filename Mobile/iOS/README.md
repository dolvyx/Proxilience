# Mobile / iOS

iOS platform sources for the shared Flutter app in `Mobile/lib`.

- `Runner/AppDelegate.swift` — MethodChannel wiring
- `TunnelExtension/PacketTunnelProvider.swift` — Network Extension stub (Apple signing required)

Flutter tooling looks for `Mobile/ios`. On case-sensitive systems run `Mobile/link-flutter-platforms.sh` so `ios` points here. Windows treats `iOS` and `ios` as the same folder.
