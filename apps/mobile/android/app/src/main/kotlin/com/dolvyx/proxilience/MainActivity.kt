package com.dolvyx.proxilience

import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel
import com.dolvyx.proxilience.vpn.ProxilienceVpnService

class MainActivity : FlutterActivity() {
  private val channelName = "com.dolvyx.proxilience/tunnel"

  override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
    super.configureFlutterEngine(flutterEngine)
    MethodChannel(flutterEngine.dartExecutor.binaryMessenger, channelName)
      .setMethodCallHandler { call, result ->
        when (call.method) {
          "status" -> result.success(
            mapOf(
              "running" to ProxilienceVpnService.isRunning,
              "message" to ProxilienceVpnService.lastMessage
            )
          )
          "start" -> {
            val config = call.argument<String>("config") ?: ""
            ProxilienceVpnService.requestStart(this, config)
            result.success(null)
          }
          "stop" -> {
            ProxilienceVpnService.requestStop(this)
            result.success(null)
          }
          else -> result.notImplemented()
        }
      }
  }
}
