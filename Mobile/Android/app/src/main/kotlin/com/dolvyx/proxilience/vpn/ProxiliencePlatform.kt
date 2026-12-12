package com.dolvyx.proxilience.vpn

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.content.Context
import android.net.ConnectivityManager
import android.net.LinkProperties
import android.net.Network
import android.net.NetworkCapabilities
import android.net.NetworkRequest
import android.net.VpnService
import android.net.wifi.WifiManager
import android.os.Build
import android.os.ParcelFileDescriptor
import android.util.Log
import io.nekohasekai.libbox.BridgeOptions
import io.nekohasekai.libbox.BridgeSession
import io.nekohasekai.libbox.ConnectionOwner
import io.nekohasekai.libbox.ExchangeContext
import io.nekohasekai.libbox.InterfaceUpdateListener
import io.nekohasekai.libbox.Libbox
import io.nekohasekai.libbox.LocalDNSTransport
import io.nekohasekai.libbox.NeighborUpdateListener
import io.nekohasekai.libbox.NetworkInterface as LibboxInterface
import io.nekohasekai.libbox.NetworkInterfaceIterator
import io.nekohasekai.libbox.Notification as LibboxNotification
import io.nekohasekai.libbox.PlatformInterface
import io.nekohasekai.libbox.PlatformUser
import io.nekohasekai.libbox.RoutePrefix
import io.nekohasekai.libbox.RoutePrefixIterator
import io.nekohasekai.libbox.ShellSession
import io.nekohasekai.libbox.StringIterator
import io.nekohasekai.libbox.TunOptions
import io.nekohasekai.libbox.WIFIState
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.NetworkInterface

internal class ProxiliencePlatform(
  private val service: ProxilienceVpnService,
) : PlatformInterface {
  private var tun: ParcelFileDescriptor? = null
  private var monitorCallback: ConnectivityManager.NetworkCallback? = null
  private var monitorListener: InterfaceUpdateListener? = null
  private val localDns = AndroidLocalDns()

  fun closeTun() {
    try {
      tun?.close()
    } catch (_: Exception) {
    }
    tun = null
  }

  override fun usePlatformAutoDetectInterfaceControl(): Boolean = true

  override fun autoDetectInterfaceControl(fd: Int) {
    if (!service.protect(fd)) {
      throw Exception("VpnService.protect failed for socket $fd")
    }
  }

  override fun openTun(options: TunOptions): Int {
    if (VpnService.prepare(service) != null) {
      throw Exception("VPN permission is missing")
    }
    closeTun()
    val builder = service.Builder()
      .setSession("Proxilience")
      .setMtu(if (options.mtu > 0) options.mtu else 9000)

    var addedAddress = false
    forEachPrefix(options.inet4Address) {
      builder.addAddress(it.address(), it.prefix())
      addedAddress = true
    }
    forEachPrefix(options.inet6Address) {
      try {
        builder.addAddress(it.address(), it.prefix())
        addedAddress = true
      } catch (e: Exception) {
        Log.w(TAG, "IPv6 address rejected: ${e.message}")
      }
    }
    if (!addedAddress) {
      builder.addAddress("172.19.0.1", 30)
    }

    var addedRoute = false
    forEachPrefix(options.inet4RouteAddress) {
      builder.addRoute(it.address(), it.prefix())
      addedRoute = true
    }
    forEachPrefix(options.inet4RouteRange) {
      builder.addRoute(it.address(), it.prefix())
      addedRoute = true
    }
    forEachPrefix(options.inet6RouteAddress) {
      try {
        builder.addRoute(it.address(), it.prefix())
        addedRoute = true
      } catch (e: Exception) {
        Log.w(TAG, "IPv6 route rejected: ${e.message}")
      }
    }
    forEachPrefix(options.inet6RouteRange) {
      try {
        builder.addRoute(it.address(), it.prefix())
        addedRoute = true
      } catch (e: Exception) {
        Log.w(TAG, "IPv6 route range rejected: ${e.message}")
      }
    }
    if (!addedRoute) {
      builder.addRoute("0.0.0.0", 0)
      try {
        builder.addRoute("::", 0)
      } catch (_: Exception) {
      }
    }

    if (Build.VERSION.SDK_INT >= 33) {
      excludeRoutes(builder, options.inet4RouteExcludeAddress)
      excludeRoutes(builder, options.inet6RouteExcludeAddress)
    }

    var addedDns = false
    val dns = options.dnsServerAddress
    if (dns != null) {
      while (dns.hasNext()) {
        val server = dns.next()
        if (server.isNotBlank()) {
          builder.addDnsServer(server)
          addedDns = true
        }
      }
    }
    if (!addedDns) {
      builder.addDnsServer("1.1.1.1")
    }

    addPackages(options.includePackage) { builder.addAllowedApplication(it) }
    addPackages(options.excludePackage) { builder.addDisallowedApplication(it) }

    if (options.isHTTPProxyEnabled && Build.VERSION.SDK_INT >= 29 && options.httpProxyServer.isNotBlank()) {
      builder.setHttpProxy(
        android.net.ProxyInfo.buildDirectProxy(options.httpProxyServer, options.httpProxyServerPort),
      )
    }
    if (Build.VERSION.SDK_INT >= 29) {
      builder.setMetered(false)
    }

    val descriptor = builder.establish() ?: throw Exception("Android refused to establish the VPN interface")
    tun = descriptor
    return descriptor.fd
  }

  override fun startDefaultInterfaceMonitor(listener: InterfaceUpdateListener) {
    closeDefaultInterfaceMonitor(listener)
    monitorListener = listener
    val connectivity = service.getSystemService(ConnectivityManager::class.java)
    val request = NetworkRequest.Builder()
      .addCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET)
      .addCapability(NetworkCapabilities.NET_CAPABILITY_NOT_VPN)
      .build()
    val callback = object : ConnectivityManager.NetworkCallback() {
      override fun onAvailable(network: Network) = publish(connectivity, network)

      override fun onCapabilitiesChanged(network: Network, caps: NetworkCapabilities) = publish(connectivity, network)

      override fun onLinkPropertiesChanged(network: Network, props: LinkProperties) = publish(connectivity, network)

      override fun onLost(network: Network) {
        monitorListener?.updateDefaultInterface("", -1, false, false)
      }
    }
    monitorCallback = callback
    connectivity.registerNetworkCallback(request, callback)
    val active = connectivity.activeNetwork
    if (active != null) {
      publish(connectivity, active)
    }
  }

  override fun closeDefaultInterfaceMonitor(listener: InterfaceUpdateListener) {
    val callback = monitorCallback ?: return
    try {
      service.getSystemService(ConnectivityManager::class.java).unregisterNetworkCallback(callback)
    } catch (_: Exception) {
    }
    monitorCallback = null
    monitorListener = null
  }

  override fun getInterfaces(): NetworkInterfaceIterator {
    val items = mutableListOf<LibboxInterface>()
    val interfaces = NetworkInterface.getNetworkInterfaces() ?: return InterfaceListIterator(items)
    for (nif in interfaces) {
      try {
        if (!nif.isUp) continue
        val item = LibboxInterface()
        item.name = nif.name
        item.index = nif.index
        item.mtu = try {
          nif.mtu
        } catch (_: Exception) {
          1500
        }
        item.type = interfaceType(nif.name)
        item.flags = interfaceFlags(nif)
        val addresses = nif.interfaceAddresses.mapNotNull { addr ->
          val host = addr.address?.hostAddress?.substringBefore("%") ?: return@mapNotNull null
          "$host/${addr.networkPrefixLength}"
        }
        item.addresses = StringListIterator(addresses)
        item.dnsServer = StringListIterator(emptyList())
        item.gateway = StringListIterator(emptyList())
        item.metered = false
        items.add(item)
      } catch (e: Exception) {
        Log.w(TAG, "skip interface ${nif.name}: ${e.message}")
      }
    }
    return InterfaceListIterator(items)
  }

  override fun underNetworkExtension(): Boolean = false

  override fun includeAllNetworks(): Boolean = false

  override fun clearDNSCache() {}

  override fun readWIFIState(): WIFIState {
    return try {
      val wifi = service.applicationContext.getSystemService(Context.WIFI_SERVICE) as WifiManager
      @Suppress("DEPRECATION")
      val info = wifi.connectionInfo
      val ssid = info?.ssid?.trim('"').orEmpty().let { if (it == "<unknown ssid>") "" else it }
      val bssid = info?.bssid.orEmpty()
      Libbox.newWIFIState(ssid, bssid)
    } catch (_: Exception) {
      Libbox.newWIFIState("", "")
    }
  }

  override fun localDNSTransport(): LocalDNSTransport = localDns

  override fun findConnectionOwner(
    ipProtocol: Int,
    sourceAddress: String,
    sourcePort: Int,
    destinationAddress: String,
    destinationPort: Int,
  ): ConnectionOwner {
    if (Build.VERSION.SDK_INT < 29) {
      throw Exception("connection owner lookup requires Android 10")
    }
    val connectivity = service.getSystemService(ConnectivityManager::class.java)
    val uid = connectivity.getConnectionOwnerUid(
      ipProtocol,
      InetSocketAddress(InetAddress.getByName(sourceAddress), sourcePort),
      InetSocketAddress(InetAddress.getByName(destinationAddress), destinationPort),
    )
    if (uid < 0) {
      throw Exception("connection owner not found")
    }
    val packages = service.packageManager.getPackagesForUid(uid)?.toList().orEmpty()
    val owner = ConnectionOwner()
    owner.userId = uid
    owner.userName = packages.firstOrNull() ?: uid.toString()
    owner.processPath = ""
    owner.setAndroidPackageNames(StringListIterator(packages))
    return owner
  }

  override fun sendNotification(notification: LibboxNotification) {
    val manager = service.getSystemService(NotificationManager::class.java)
    if (Build.VERSION.SDK_INT >= 26) {
      manager.createNotificationChannel(
        NotificationChannel(CHANNEL, "Proxilience VPN", NotificationManager.IMPORTANCE_LOW),
      )
    }
    val builder = if (Build.VERSION.SDK_INT >= 26) {
      Notification.Builder(service, CHANNEL)
    } else {
      @Suppress("DEPRECATION")
      Notification.Builder(service)
    }
    val posted = builder
      .setContentTitle(notification.title ?: "Proxilience")
      .setContentText(notification.body ?: "")
      .setSmallIcon(android.R.drawable.ic_lock_lock)
      .setAutoCancel(true)
      .build()
    manager.notify(notification.identifier ?: "libbox", notification.typeID, posted)
  }

  override fun cancelNotification(identifier: String, typeID: Int) {
    service.getSystemService(NotificationManager::class.java).cancel(identifier, typeID)
  }

  override fun startNeighborMonitor(listener: NeighborUpdateListener) {}

  override fun closeNeighborMonitor(listener: NeighborUpdateListener) {}

  override fun registerMyInterface(name: String) {}

  override fun tailscaleHostname(): String = "proxilience"

  override fun usePlatformShell(): Boolean = false

  override fun usePlatformBridge(): Boolean = false

  override fun checkPlatformShell() {
    throw Exception("platform shell is not available on Android")
  }

  override fun lookupUser(name: String): PlatformUser {
    throw Exception("user lookup is not available on Android")
  }

  override fun openShellSession(
    user: PlatformUser,
    command: String,
    environ: StringIterator,
    cwd: String,
    rows: Int,
    cols: Int,
  ): ShellSession {
    throw Exception("shell sessions are not available on Android")
  }

  override fun readSystemSSHHostKey(): String {
    throw Exception("SSH host keys are not available on Android")
  }

  override fun lookupSFTPServer(): String {
    throw Exception("SFTP is not available on Android")
  }

  override fun createBridge(options: BridgeOptions): BridgeSession {
    throw Exception("platform bridge is not available on Android")
  }

  private fun publish(connectivity: ConnectivityManager, network: Network) {
    val listener = monitorListener ?: return
    val capabilities = connectivity.getNetworkCapabilities(network) ?: return
    if (capabilities.hasTransport(NetworkCapabilities.TRANSPORT_VPN)) return
    val properties = connectivity.getLinkProperties(network)
    val name = properties?.interfaceName ?: return
    val index = try {
      NetworkInterface.getByName(name)?.index ?: -1
    } catch (_: Exception) {
      -1
    }
    val expensive = !capabilities.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_METERED)
    val constrained = if (Build.VERSION.SDK_INT >= 28) {
      !capabilities.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_RESTRICTED)
    } else {
      false
    }
    listener.updateDefaultInterface(name, index, expensive, constrained)
    listener.updateNetworkPath(name)
  }

  private fun interfaceType(name: String): Int {
    val lower = name.lowercase()
    return when {
      lower.startsWith("wlan") || lower.startsWith("wifi") || lower.startsWith("ap") -> Libbox.InterfaceTypeWIFI
      lower.startsWith("rmnet") || lower.startsWith("ccmni") || lower.startsWith("pdp") || lower.startsWith("wwan") ->
        Libbox.InterfaceTypeCellular
      lower.startsWith("eth") || lower.startsWith("en") -> Libbox.InterfaceTypeEthernet
      else -> Libbox.InterfaceTypeOther
    }
  }

  private fun interfaceFlags(nif: NetworkInterface): Int {
    var flags = 0
    if (nif.isUp) flags = flags or 1
    if (nif.supportsMulticast()) flags = flags or 16
    if (nif.isLoopback) flags = flags or 4
    if (nif.isPointToPoint) flags = flags or 8
    if (!nif.isLoopback && !nif.isPointToPoint) flags = flags or 2
    return flags
  }

  private fun excludeRoutes(builder: VpnService.Builder, iterator: RoutePrefixIterator?) {
    if (iterator == null || Build.VERSION.SDK_INT < 33) return
    while (iterator.hasNext()) {
      val prefix: RoutePrefix = iterator.next()
      try {
        builder.excludeRoute(
          android.net.IpPrefix(
            android.net.InetAddresses.parseNumericAddress(prefix.address()),
            prefix.prefix(),
          ),
        )
      } catch (e: Exception) {
        Log.w(TAG, "exclude route rejected: ${e.message}")
      }
    }
  }

  private fun forEachPrefix(iterator: RoutePrefixIterator?, block: (RoutePrefix) -> Unit) {
    if (iterator == null) return
    while (iterator.hasNext()) {
      block(iterator.next())
    }
  }

  private fun addPackages(iterator: StringIterator?, apply: (String) -> Unit) {
    if (iterator == null) return
    while (iterator.hasNext()) {
      val name = iterator.next()
      if (name.isBlank()) continue
      try {
        apply(name)
      } catch (e: Exception) {
        Log.w(TAG, "package $name was not applied: ${e.message}")
      }
    }
  }

  companion object {
    private const val TAG = "ProxiliencePlatform"
    private const val CHANNEL = "proxilience_vpn"
  }
}

private class AndroidLocalDns : LocalDNSTransport {
  override fun raw(): Boolean = false

  override fun lookup(ctx: ExchangeContext, network: String, domain: String) {
    try {
      val host = domain.trim().trimEnd('.')
      val addresses = InetAddress.getAllByName(host).mapNotNull { it.hostAddress?.substringBefore("%") }
      if (addresses.isEmpty()) {
        ctx.errorCode(3)
        return
      }
      ctx.success(addresses.joinToString("\n"))
    } catch (_: Exception) {
      ctx.errorCode(2)
    }
  }

  override fun exchange(ctx: ExchangeContext, message: ByteArray) {
    ctx.errorCode(4)
  }
}
