package com.dolvyx.proxilience

import android.content.Intent
import android.net.VpnService
import com.dolvyx.proxilience.vpn.ProxilienceVpnService
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel

class MainActivity : FlutterActivity() {
  private val channelName = "com.dolvyx.proxilience/tunnel"
  private var pendingStart: MethodChannel.Result? = null
  private var pendingConfig: String = ""
  private var pendingBypass: ArrayList<String> = arrayListOf()

  override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
    super.configureFlutterEngine(flutterEngine)
    MethodChannel(flutterEngine.dartExecutor.binaryMessenger, channelName)
      .setMethodCallHandler { call, result ->
        when (call.method) {
          "status" -> result.success(
            mapOf(
              "running" to ProxilienceVpnService.isRunning,
              "message" to ProxilienceVpnService.lastMessage,
            ),
          )
          "start" -> {
            val config = call.argument<String>("config") ?: ""
            val bypass = ArrayList(
              call.argument<List<String>>("bypassHosts") ?: emptyList(),
            )
            val permission = VpnService.prepare(this)
            if (permission != null) {
              if (pendingStart != null) {
                result.error("vpn_permission", "VPN permission request is already open", null)
                return@setMethodCallHandler
              }
              pendingStart = result
              pendingConfig = config
              pendingBypass = bypass
              startActivityForResult(permission, REQ_VPN)
            } else {
              beginStart(config, bypass, result)
            }
          }
          "stop" -> {
            Thread {
              val outcome = try {
                ProxilienceVpnService.stopAndWait(this, 15000)
              } catch (e: Exception) {
                false to (e.message ?: "stop failed")
              }
              runOnUiThread {
                if (outcome.first) {
                  result.success(mapOf("running" to false, "message" to outcome.second))
                } else {
                  result.error("stop_failed", outcome.second, null)
                }
              }
            }.start()
          }
          else -> result.notImplemented()
        }
      }
  }

  @Deprecated("Deprecated in Java")
  override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
    super.onActivityResult(requestCode, resultCode, data)
    if (requestCode != REQ_VPN) return
    val result = pendingStart
    val config = pendingConfig
    val bypass = pendingBypass
    pendingStart = null
    pendingConfig = ""
    pendingBypass = arrayListOf()
    if (result == null) return
    if (resultCode != RESULT_OK || VpnService.prepare(this) != null) {
      result.error("vpn_permission", "VPN permission was not granted", null)
      return
    }
    beginStart(config, bypass, result)
  }

  private fun beginStart(config: String, bypassHosts: ArrayList<String>, result: MethodChannel.Result) {
    Thread {
      val outcome = try {
        ProxilienceVpnService.startAndWait(this, config, 25000, bypassHosts)
      } catch (e: Exception) {
        false to (e.message ?: "start failed")
      }
      runOnUiThread {
        if (outcome.first) {
          result.success(mapOf("running" to true, "message" to outcome.second))
        } else {
          result.error("start_failed", outcome.second, null)
        }
      }
    }.start()
  }

  companion object {
    private const val REQ_VPN = 7101
  }
}
