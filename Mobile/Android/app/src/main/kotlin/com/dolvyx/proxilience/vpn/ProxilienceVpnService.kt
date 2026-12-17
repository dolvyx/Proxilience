package com.dolvyx.proxilience.vpn

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.net.VpnService
import android.os.Build
import android.util.Log
import io.nekohasekai.libbox.CommandServer
import io.nekohasekai.libbox.CommandServerHandler
import io.nekohasekai.libbox.Libbox
import io.nekohasekai.libbox.OverrideOptions
import io.nekohasekai.libbox.SetupOptions
import io.nekohasekai.libbox.SystemProxyStatus
import java.io.File
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit

/**
 * Android VPN service backed by the sing-box libbox runtime.
 * openTun is owned by libbox through [ProxiliencePlatform].
 */
class ProxilienceVpnService : VpnService(), CommandServerHandler {
  private val worker = Executors.newSingleThreadExecutor()
  private var server: CommandServer? = null
  private var platform: ProxiliencePlatform? = null
  private var lastConfig: String = ""

  override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
    when (intent?.action) {
      ACTION_STOP -> worker.execute {
        stopTunnel("stopped")
        finishStop()
        stopSelf()
      }
      else -> {
        val config = intent?.getStringExtra(EXTRA_CONFIG).orEmpty()
        val bypass = intent?.getStringArrayListExtra(EXTRA_BYPASS) ?: arrayListOf()
        worker.execute { startLibbox(config, bypass) }
      }
    }
    return START_STICKY
  }

  private fun startLibbox(raw: String, bypassHosts: List<String> = emptyList()) {
    try {
      ensureForeground()
      val config =
        if (raw.isBlank() && lastConfig.isNotBlank()) {
          lastConfig
        } else {
          LibboxConfig.toSingBoxJson(raw, bypassHosts)
        }
      lastConfig = config
      File(filesDir, "libbox-config.json").writeText(config)
      prepareRuntime()
      Libbox.checkConfig(config)
      stopServerOnly()
      val nextPlatform = ProxiliencePlatform(this)
      platform = nextPlatform
      val next = Libbox.newCommandServer(this, nextPlatform)
      next.start()
      next.startOrReloadService(config, OverrideOptions())
      server = next
      isRunning = true
      lastMessage = "libbox ${Libbox.version()} running"
      startError = null
    } catch (e: Exception) {
      Log.e(TAG, "libbox start failed", e)
      isRunning = false
      lastMessage = e.message ?: e.javaClass.simpleName
      startError = lastMessage
      stopServerOnly()
      stopForeground(STOP_FOREGROUND_REMOVE)
      stopSelf()
    } finally {
      startLatch?.countDown()
    }
  }

  private fun prepareRuntime() {
    go.Seq.setContext(applicationContext)
    Libbox.touch()
    if (setupDone) return
    val base = File(filesDir, "libbox").apply { mkdirs() }
    val working = File(base, "working").apply { mkdirs() }
    val temp = File(cacheDir, "libbox").apply { mkdirs() }
    val options = SetupOptions()
    options.basePath = base.absolutePath
    options.workingPath = working.absolutePath
    options.tempPath = temp.absolutePath
    options.fixAndroidStack = true
    options.logMaxLines = 300
    options.debug = false
    options.appVersion = "5.0.0"
    options.appMarketingVersion = "5.0.0"
    Libbox.setup(options)
    setupDone = true
  }

  private fun stopTunnel(message: String) {
    stopServerOnly()
    isRunning = false
    lastMessage = message
    try {
      stopForeground(STOP_FOREGROUND_REMOVE)
    } catch (_: Exception) {
    }
  }

  private fun stopServerOnly() {
    try {
      server?.closeService()
    } catch (e: Exception) {
      Log.w(TAG, "closeService: ${e.message}")
    }
    try {
      server?.close()
    } catch (_: Exception) {
    }
    server = null
    platform?.closeTun()
    platform = null
  }

  private fun finishStop() {
    stopLatch?.countDown()
  }

  private fun ensureForeground() {
    val channelId = "proxilience_vpn"
    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
      val manager = getSystemService(NotificationManager::class.java)
      manager.createNotificationChannel(
        NotificationChannel(channelId, "Proxilience VPN", NotificationManager.IMPORTANCE_LOW),
      )
    }
    val builder = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
      Notification.Builder(this, channelId)
    } else {
      @Suppress("DEPRECATION")
      Notification.Builder(this)
    }
    val notification = builder
      .setContentTitle("Proxilience")
      .setContentText("VPN is starting")
      .setSmallIcon(android.R.drawable.ic_lock_lock)
      .setOngoing(true)
      .build()
    if (Build.VERSION.SDK_INT >= 34) {
      startForeground(1, notification, ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE)
    } else {
      startForeground(1, notification)
    }
  }

  override fun serviceStop() {
    worker.execute {
      stopTunnel("stopped by libbox")
      stopSelf()
    }
  }

  override fun serviceReload() {
    worker.execute { startLibbox(lastConfig) }
  }

  override fun getSystemProxyStatus(): SystemProxyStatus {
    val status = SystemProxyStatus()
    status.available = false
    status.enabled = false
    return status
  }

  override fun setSystemProxyEnabled(enabled: Boolean) {}

  override fun writeDebugMessage(message: String) {
    Log.d(TAG, message)
  }

  override fun connectSSHAgent(): Int {
    throw Exception("SSH agent is not available on Android")
  }

  override fun triggerNativeCrash() {
    throw Exception("native crash trigger is disabled")
  }

  override fun onRevoke() {
    worker.execute {
      stopTunnel("VPN permission revoked")
      stopSelf()
    }
    super.onRevoke()
  }

  override fun onDestroy() {
    try {
      worker.submit { stopTunnel("stopped") }.get(8, TimeUnit.SECONDS)
    } catch (_: Exception) {
    }
    worker.shutdownNow()
    super.onDestroy()
  }

  companion object {
    private const val TAG = "ProxilienceVpn"
    const val ACTION_STOP = "com.dolvyx.proxilience.VPN_STOP"
    const val EXTRA_CONFIG = "config"
    const val EXTRA_BYPASS = "bypassHosts"

    @JvmStatic @Volatile var isRunning: Boolean = false
    @JvmStatic @Volatile var lastMessage: String = "idle"

    @Volatile private var setupDone = false
    @Volatile private var startLatch: CountDownLatch? = null
    @Volatile private var stopLatch: CountDownLatch? = null
    @Volatile private var startError: String? = null

    fun requestStart(context: Context, config: String, bypassHosts: ArrayList<String> = arrayListOf()) {
      val intent = Intent(context, ProxilienceVpnService::class.java)
      intent.putExtra(EXTRA_CONFIG, config)
      intent.putStringArrayListExtra(EXTRA_BYPASS, bypassHosts)
      if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
        context.startForegroundService(intent)
      } else {
        context.startService(intent)
      }
    }

    fun requestStop(context: Context) {
      val intent = Intent(context, ProxilienceVpnService::class.java)
      intent.action = ACTION_STOP
      context.startService(intent)
    }

    fun startAndWait(
      context: Context,
      config: String,
      timeoutMs: Long,
      bypassHosts: ArrayList<String> = arrayListOf(),
    ): Pair<Boolean, String> {
      val latch = CountDownLatch(1)
      startLatch = latch
      startError = null
      requestStart(context, config, bypassHosts)
      if (!latch.await(timeoutMs, TimeUnit.MILLISECONDS)) {
        return false to "libbox start timed out"
      }
      val error = startError
      return if (error == null && isRunning) {
        true to lastMessage
      } else {
        false to (error ?: lastMessage)
      }
    }

    fun stopAndWait(context: Context, timeoutMs: Long): Pair<Boolean, String> {
      if (!isRunning && lastMessage == "idle") {
        return true to "stopped"
      }
      val latch = CountDownLatch(1)
      stopLatch = latch
      requestStop(context)
      latch.await(timeoutMs, TimeUnit.MILLISECONDS)
      return (!isRunning) to lastMessage
    }
  }
}
