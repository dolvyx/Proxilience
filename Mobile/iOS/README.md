# Mobile / iOS

iOS platform sources for the shared Flutter app in `Mobile/lib`.

- `Runner/AppDelegate.swift` — MethodChannel wiring
- `TunnelExtension/PacketTunnelProvider.swift` — Network Extension stub (Apple signing required)

## Packet Tunnel limits

iOS can route packets only through a Network Extension with the Packet Tunnel provider entitlement. That entitlement is issued with an Apple Developer membership and must be present in the signed app and in the extension profile. The extension also needs a matching bundle identifier, an App Group if the host app shares the tunnel configuration, and `NEPacketTunnelProvider` code that creates the tunnel settings and reads packets.

This repository is built on Windows, which has no Apple signing identity and no Xcode. CI can produce an unsigned `Runner.app`, and that build cannot install a Packet Tunnel or load libbox inside the extension. Until a signed provisioning profile is available, `PacketTunnelProvider` applies placeholder addresses and returns without a packet loop. `AppDelegate` reports that signing and provisioning are still required. Real forwarding stays blocked on Apple signing.

Flutter tooling looks for `Mobile/ios`. On case-sensitive systems run `Mobile/link-flutter-platforms.sh` so `ios` points here. Windows treats `iOS` and `ios` as the same folder.
