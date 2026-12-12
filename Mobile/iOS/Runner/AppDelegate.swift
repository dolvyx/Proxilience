import Flutter
import UIKit

@main
@objc class AppDelegate: FlutterAppDelegate {
  private let channelName = "com.dolvyx.proxilience/tunnel"
  private var running = false
  private var lastMessage = "ios stub idle"

  override func application(
    _ application: UIApplication,
    didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]?
  ) -> Bool {
    GeneratedPluginRegistrant.register(with: self)
    if let controller = window?.rootViewController as? FlutterViewController {
      let channel = FlutterMethodChannel(
        name: channelName,
        binaryMessenger: controller.binaryMessenger
      )
      channel.setMethodCallHandler { [weak self] call, result in
        guard let self = self else { return }
        switch call.method {
        case "status":
          result(["running": self.running, "message": self.lastMessage])
        case "start":
          // Packet Tunnel cannot start without Apple signing, the packet-tunnel entitlement, and provisioning.
          self.running = false
          self.lastMessage = "iOS Packet Tunnel is blocked until Apple signing and provisioning are available"
          result(FlutterError(code: "ios_signing", message: self.lastMessage, details: nil))
        case "stop":
          self.running = false
          self.lastMessage = "iOS NE stub stopped"
          result(nil)
        default:
          result(FlutterMethodNotImplemented)
        }
      }
    }
    return super.application(application, didFinishLaunchingWithOptions: launchOptions)
  }
}
