package com.dolvyx.proxilience.vpn

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.content.Context
import android.content.Intent
import android.net.VpnService
import android.os.Build
import android.os.ParcelFileDescriptor

/**
 * VpnService stub — wires Flutter MethodChannel to a future libbox session.
 * Does not establish a real TUN yet; establishes the Android surface for M1+.
 */
class ProxilienceVpnService : VpnService() {
  private var tun: ParcelFileDescriptor? = null

  override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
    when (intent?.action) {
      ACTION_STOP -> {
        stopTunnel()
        stopSelf()
        return START_NOT_STICKY
      }
      else -> {
        val config = intent?.getStringExtra(EXTRA_CONFIG) ?: ""
        startStub(config)
      }
    }
    return START_STICKY
  }

  private fun startStub(config: String) {
    ensureNotification()
    // Placeholder builder — real libbox will own the FD.
    try {
      if (tun == null) {
        tun = Builder()
          .setSession("Proxilience")
          .addAddress("10.0.0.2", 32)
          .addDnsServer("1.1.1.1")
          .addRoute("0.0.0.0", 0)
          .establish()
      }
      isRunning = true
      lastMessage = if (config.isBlank()) {
        "VpnService stub up (empty config)"
      } else {
        "VpnService stub up (config ${config.length} chars) — libbox TBD"
      }
    } catch (e: Exception) {
      lastMessage = "VpnService stub error: ${e.message}"
      isRunning = false
    }
  }

  private fun stopTunnel() {
    tun?.close()
    tun = null
    isRunning = false
    lastMessage = "stopped"
  }

  private fun ensureNotification() {
    val channelId = "proxilience_vpn"
    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
      val nm = getSystemService(NotificationManager::class.java)
      nm.createNotificationChannel(
        NotificationChannel(channelId, "Proxilience VPN", NotificationManager.IMPORTANCE_LOW)
      )
      val notification = Notification.Builder(this, channelId)
        .setContentTitle("Proxilience")
        .setContentText(lastMessage)
        .setSmallIcon(android.R.drawable.ic_lock_lock)
        .build()
      startForeground(1, notification)
    }
  }

  override fun onDestroy() {
    stopTunnel()
    super.onDestroy()
  }

  companion object {
    const val ACTION_STOP = "com.dolvyx.proxilience.VPN_STOP"
    const val EXTRA_CONFIG = "config"
    @JvmStatic var isRunning: Boolean = false
    @JvmStatic var lastMessage: String = "idle"

    fun requestStart(context: Context, config: String) {
      val i = Intent(context, ProxilienceVpnService::class.java)
      i.putExtra(EXTRA_CONFIG, config)
      if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
        context.startForegroundService(i)
      } else {
        context.startService(i)
      }
    }

    fun requestStop(context: Context) {
      val i = Intent(context, ProxilienceVpnService::class.java)
      i.action = ACTION_STOP
      context.startService(i)
    }
  }
}
