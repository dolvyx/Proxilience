import NetworkExtension

/// Network Extension stub for Proxilience 2.0.
/// Packet Tunnel forwarding stays blocked until Apple Developer signing,
/// the packet-tunnel-provider entitlement, and a provisioning profile exist.
/// This provider does not load libbox and does not read or write tunnel packets.
class PacketTunnelProvider: NEPacketTunnelProvider {
  override func startTunnel(options: [String: NSObject]?, completionHandler: @escaping (Error?) -> Void) {
    let settings = NEPacketTunnelNetworkSettings(tunnelRemoteAddress: "127.0.0.1")
    settings.ipv4Settings = NEIPv4Settings(addresses: ["10.0.0.2"], subnetMasks: ["255.255.255.255"])
    settings.ipv4Settings?.includedRoutes = [NEIPv4Route.default()]
    // Match the desktop resolver choice. The packet loop is still a stub until signing exists.
    settings.dnsSettings = NEDNSSettings(servers: ["8.8.8.8"])
    settings.mtu = 9000
    setTunnelNetworkSettings(settings) { error in
      // Stub: no packet loop yet. Wire libbox here once signing is available.
      completionHandler(error)
    }
  }

  override func stopTunnel(with reason: NEProviderStopReason, completionHandler: @escaping () -> Void) {
    completionHandler()
  }
}
