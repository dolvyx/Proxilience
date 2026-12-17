package com.dolvyx.proxilience.vpn

import android.util.Base64
import org.json.JSONArray
import org.json.JSONObject
import java.net.URI
import java.net.URLDecoder
import java.nio.charset.StandardCharsets

/**
 * Turns pasted proxy text into a sing-box 1.14 config with a TUN inbound.
 * JSON that already describes a sing-box config is passed through unchanged.
 */
object LibboxConfig {
  @JvmOverloads
  fun toSingBoxJson(raw: String, bypassHosts: List<String> = emptyList()): String {
    val text = raw.trim()
    if (text.isEmpty()) {
      throw IllegalArgumentException("Paste a proxy link, WireGuard config, or sing-box JSON before starting")
    }
    if (text.startsWith("{")) {
      JSONObject(text)
      return text
    }
    if (text.contains("[Interface]") && text.contains("[Peer]")) {
      return wrap(wireGuard(text), bypassHosts)
    }
    val line = text.lineSequence().map { it.trim() }.firstOrNull { it.isNotEmpty() && !it.startsWith("#") }
      ?: throw IllegalArgumentException("No proxy line found")
    val lower = line.lowercase()
    return when {
      lower.startsWith("ss://") -> wrap(Outbound(shadowsocks(line)), bypassHosts)
      lower.startsWith("trojan://") -> wrap(Outbound(trojan(line)), bypassHosts)
      lower.startsWith("vless://") -> wrap(Outbound(vless(line)), bypassHosts)
      lower.startsWith("vmess://") -> wrap(Outbound(vmess(line)), bypassHosts)
      lower.startsWith("http://") ||
        lower.startsWith("https://") ||
        lower.startsWith("socks://") ||
        lower.startsWith("socks5://") ||
        looksLikeEndpoint(line) -> wrap(Outbound(httpOrSocks(line)), bypassHosts)
      else -> throw IllegalArgumentException("Unsupported proxy format. Paste a link or sing-box JSON.")
    }
  }

  private data class Outbound(
    val json: JSONObject,
    val endpoint: JSONObject? = null,
    val dnsServers: List<String> = emptyList(),
  )

  private fun looksLikeEndpoint(line: String): Boolean = line.contains(":") && !line.contains(" ")

  private fun wrap(outbound: Outbound, bypassHosts: List<String> = emptyList()): String {
    val root = JSONObject()
    root.put("log", JSONObject().put("level", "info").put("timestamp", true))
    val dnsServers = JSONArray()
    val remoteDns = outbound.dnsServers.ifEmpty { listOf("8.8.8.8") }
    remoteDns.forEachIndexed { index, server ->
      val tag = if (index == 0) "remote" else "remote-$index"
      dnsServers.put(
        JSONObject()
          .put("type", "tcp")
          .put("tag", tag)
          .put("server", server)
          .put("detour", "proxy"),
      )
    }
    dnsServers.put(JSONObject().put("type", "local").put("tag", "local"))
    val dns = JSONObject()
      .put("servers", dnsServers)
      .put("strategy", "ipv4_only")
      .put("final", "remote")
    val dnsRules = bypassDnsRules(bypassHosts)
    if (dnsRules.length() > 0) {
      dns.put("rules", dnsRules)
    }
    root.put("dns", dns)
    // IPv4-only TUN matches desktop reliability; dual-stack broke when upstream has no IPv6.
    // mixed-in backs platform.http_proxy so system-proxy-aware apps also enter the tunnel.
    val httpProxy = JSONObject()
      .put("enabled", true)
      .put("server", "127.0.0.1")
      .put("server_port", 63728)
    val bypassDomains = platformBypassDomains(bypassHosts)
    if (bypassDomains.length() > 0) {
      httpProxy.put("bypass_domain", bypassDomains)
    }
    root.put(
      "inbounds",
      JSONArray()
        .put(
          JSONObject()
            .put("type", "tun")
            .put("tag", "tun-in")
            .put("address", JSONArray().put("172.19.0.1/30"))
            .put("mtu", 1500)
            .put("dns_mode", "hijack")
            .put("auto_route", true)
            .put("strict_route", true)
            .put("stack", "gvisor")
            .put("platform", JSONObject().put("http_proxy", httpProxy)),
        )
        .put(
          JSONObject()
            .put("type", "mixed")
            .put("tag", "mixed-in")
            .put("listen", "127.0.0.1")
            .put("listen_port", 63728),
        ),
    )
    val outbounds = JSONArray()
    if (outbound.endpoint == null) {
      outbounds.put(outbound.json)
    }
    outbounds.put(JSONObject().put("type", "direct").put("tag", "direct"))
    root.put("outbounds", outbounds)
    if (outbound.endpoint != null) {
      root.put("endpoints", JSONArray().put(outbound.endpoint))
    }
    val routeRules = JSONArray()
      .put(JSONObject().put("action", "sniff"))
      .put(JSONObject().put("protocol", "dns").put("action", "hijack-dns"))
      .put(JSONObject().put("ip_is_private", true).put("outbound", "direct"))
    addProxyHostDirect(routeRules, outbound)
    addBypassRouteRules(routeRules, bypassHosts)
    // HTTP CONNECT cannot carry UDP — same as desktop/legacy.
    if (outbound.endpoint == null && outbound.json.optString("type") == "http") {
      routeRules.put(JSONObject().put("network", "udp").put("outbound", "direct"))
    }
    routeRules.put(JSONObject().put("outbound", "proxy"))
    root.put(
      "route",
      JSONObject()
        .put("auto_detect_interface", true)
        .put("default_domain_resolver", "local")
        .put("rules", routeRules)
        .put("final", "proxy"),
    )
    return root.toString()
  }

  private fun platformBypassDomains(bypassHosts: List<String>): JSONArray {
    val out = JSONArray()
    val seen = linkedSetOf<String>()
    for (raw in bypassHosts) {
      val h = raw.trim()
      if (h.isEmpty() || h.startsWith("#") || looksLikeCidrOrIp(h)) continue
      val value = when {
        h.startsWith("*.") -> h.removePrefix("*.").trimStart('.')
        h.startsWith(".") -> h.trimStart('.')
        else -> h
      }
      if (value.isNotEmpty() && seen.add(value)) out.put(value)
    }
    return out
  }

  private fun bypassDnsRules(bypassHosts: List<String>): JSONArray {
    val domains = JSONArray()
    val suffixes = JSONArray()
    for (raw in bypassHosts) {
      val h = raw.trim()
      if (h.isEmpty() || h.startsWith("#") || looksLikeCidrOrIp(h)) continue
      when {
        h.startsWith("*.") -> {
          val rest = h.removePrefix("*.").trimStart('.')
          if (rest.isNotEmpty()) suffixes.put(rest)
        }
        h.startsWith(".") -> {
          val rest = h.trimStart('.')
          if (rest.isNotEmpty()) suffixes.put(rest)
        }
        else -> {
          domains.put(h)
          suffixes.put(h)
        }
      }
    }
    val rules = JSONArray()
    if (domains.length() > 0) {
      rules.put(JSONObject().put("domain", domains).put("server", "local"))
    }
    if (suffixes.length() > 0) {
      rules.put(JSONObject().put("domain_suffix", suffixes).put("server", "local"))
    }
    return rules
  }

  private fun addBypassRouteRules(routeRules: JSONArray, bypassHosts: List<String>) {
    val domains = JSONArray()
    val suffixes = JSONArray()
    val cidrs = JSONArray()
    for (raw in bypassHosts) {
      val h = raw.trim()
      if (h.isEmpty() || h.startsWith("#")) continue
      if (looksLikeCidrOrIp(h)) {
        cidrs.put(normalizeCidr(h))
        continue
      }
      when {
        h.startsWith("*.") -> {
          val rest = h.removePrefix("*.").trimStart('.')
          if (rest.isNotEmpty()) suffixes.put(rest)
        }
        h.startsWith(".") -> {
          val rest = h.trimStart('.')
          if (rest.isNotEmpty()) suffixes.put(rest)
        }
        else -> {
          domains.put(h)
          suffixes.put(h)
        }
      }
    }
    if (domains.length() > 0) {
      routeRules.put(JSONObject().put("domain", domains).put("outbound", "direct"))
    }
    if (suffixes.length() > 0) {
      routeRules.put(JSONObject().put("domain_suffix", suffixes).put("outbound", "direct"))
    }
    if (cidrs.length() > 0) {
      routeRules.put(JSONObject().put("ip_cidr", cidrs).put("outbound", "direct"))
    }
  }

  private fun looksLikeCidrOrIp(value: String): Boolean {
    val host = value.substringBefore('/')
    return host.matches(Regex("""^\d{1,3}(\.\d{1,3}){3}$""")) || host.contains(':')
  }

  private fun normalizeCidr(value: String): String {
    if (value.contains('/')) return value
    return if (value.contains(':')) "$value/128" else "$value/32"
  }

  private fun addProxyHostDirect(routeRules: JSONArray, outbound: Outbound) {
    val host = when {
      outbound.endpoint != null ->
        outbound.endpoint.optJSONArray("peers")?.optJSONObject(0)?.optString("address").orEmpty()
      else -> outbound.json.optString("server")
    }.trim().removePrefix("[").substringBefore(']')
    if (host.isEmpty()) return
    val ipv4 = host.matches(Regex("""^\d{1,3}(\.\d{1,3}){3}$"""))
    val ipv6 = host.contains(':')
    if (ipv4 || ipv6) {
      val prefix = if (ipv6) 128 else 32
      routeRules.put(JSONObject().put("ip_cidr", JSONArray().put("$host/$prefix")).put("outbound", "direct"))
    } else {
      routeRules.put(JSONObject().put("domain", JSONArray().put(host)).put("outbound", "direct"))
      routeRules.put(JSONObject().put("domain_suffix", JSONArray().put(host)).put("outbound", "direct"))
    }
  }

  private fun httpOrSocks(line: String): JSONObject {
    val lower = line.lowercase()
    val socks = lower.startsWith("socks://") || lower.startsWith("socks5://")
    val withScheme = if (line.contains("://")) line else "http://$line"
    val uri = URI(withScheme)
    val host = uri.host ?: throw IllegalArgumentException("Proxy host is missing")
    val port = when {
      uri.port > 0 -> uri.port
      lower.startsWith("https://") -> 443
      lower.startsWith("http://") -> 80
      socks -> 1080
      else -> 8080
    }
    val outbound = JSONObject().put("tag", "proxy").put("server", host).put("server_port", port)
    if (socks) {
      outbound.put("type", "socks").put("version", "5")
    } else {
      outbound.put("type", "http")
    }
    val user = uri.userInfo
    if (!user.isNullOrEmpty()) {
      val name = decode(user.substringBefore(":"))
      val pass = if (user.contains(":")) decode(user.substringAfter(":")) else ""
      if (name.isNotEmpty()) outbound.put("username", name)
      if (pass.isNotEmpty()) outbound.put("password", pass)
    }
    if (lower.startsWith("https://")) {
      outbound.put("tls", JSONObject().put("enabled", true).put("server_name", host))
    }
    return outbound
  }

  private fun shadowsocks(line: String): JSONObject {
    val body = line.substringAfter("ss://").substringBefore("#")
    val at = body.lastIndexOf('@')
    val method: String
    val password: String
    val host: String
    val port: Int
    if (at >= 0) {
      val user = decode(body.substring(0, at))
      val creds = if (user.contains(":")) user else decodeBase64(user)
      method = creds.substringBefore(":")
      password = creds.substringAfter(":", "")
      val hostPort = splitHostPort(body.substring(at + 1).substringBefore("?"), 8388)
      host = hostPort.first
      port = hostPort.second
    } else {
      val decoded = decodeBase64(body.substringBefore("?"))
      val creds = decoded.substringBefore("@")
      method = creds.substringBefore(":")
      password = creds.substringAfter(":", "")
      val hostPort = splitHostPort(decoded.substringAfter("@"), 8388)
      host = hostPort.first
      port = hostPort.second
    }
    if (method.isEmpty() || host.isEmpty()) {
      throw IllegalArgumentException("Shadowsocks link is missing method or host")
    }
    return JSONObject()
      .put("type", "shadowsocks")
      .put("tag", "proxy")
      .put("server", host)
      .put("server_port", port)
      .put("method", method)
      .put("password", password)
  }

  private fun trojan(line: String): JSONObject {
    val uri = URI(line)
    val host = uri.host ?: throw IllegalArgumentException("Trojan host is missing")
    val password = decode(uri.userInfo ?: "")
    val query = query(uri)
    val outbound = JSONObject()
      .put("type", "trojan")
      .put("tag", "proxy")
      .put("server", host)
      .put("server_port", if (uri.port > 0) uri.port else 443)
      .put("password", password)
      .put("tls", tls(query["sni"] ?: query["peer"] ?: host, query))
    transport(query)?.let { outbound.put("transport", it) }
    return outbound
  }

  private fun vless(line: String): JSONObject {
    val uri = URI(line)
    val host = uri.host ?: throw IllegalArgumentException("VLESS host is missing")
    val uuid = decode(uri.userInfo ?: "")
    val query = query(uri)
    val security = query["security"] ?: "none"
    val outbound = JSONObject()
      .put("type", "vless")
      .put("tag", "proxy")
      .put("server", host)
      .put("server_port", if (uri.port > 0) uri.port else if (security == "none") 80 else 443)
      .put("uuid", uuid)
    query["flow"]?.takeIf { it.isNotEmpty() }?.let { outbound.put("flow", it) }
    if (security == "tls" || security == "reality") {
      outbound.put("tls", tls(query["sni"] ?: host, query, security == "reality"))
    }
    transport(query)?.let { outbound.put("transport", it) }
    return outbound
  }

  private fun vmess(line: String): JSONObject {
    val payload = JSONObject(decodeBase64(line.substringAfter("vmess://").substringBefore("#")))
    val host = payload.optString("add")
    if (host.isEmpty()) throw IllegalArgumentException("VMess host is missing")
    val port = payload.optString("port", "443").toIntOrNull() ?: payload.optInt("port", 443)
    val outbound = JSONObject()
      .put("type", "vmess")
      .put("tag", "proxy")
      .put("server", host)
      .put("server_port", port)
      .put("uuid", payload.optString("id"))
      .put("security", payload.optString("scy", "auto").ifEmpty { "auto" })
      .put("alter_id", payload.optString("aid", "0").toIntOrNull() ?: payload.optInt("aid", 0))
    val tlsOn = payload.optString("tls").equals("tls", ignoreCase = true)
    outbound.put(
      "tls",
      JSONObject()
        .put("enabled", tlsOn)
        .put("server_name", payload.optString("sni").ifEmpty { payload.optString("host").ifEmpty { host } }),
    )
    val net = payload.optString("net")
    if (net == "ws") {
      outbound.put(
        "transport",
        JSONObject()
          .put("type", "ws")
          .put("path", payload.optString("path").ifEmpty { "/" })
          .put("headers", JSONObject().put("Host", payload.optString("host").ifEmpty { host })),
      )
    }
    return outbound
  }

  private fun wireGuard(text: String): Outbound {
    val sections = mutableMapOf<String, MutableMap<String, String>>()
    var current = ""
    for (raw in text.lineSequence()) {
      val line = raw.trim()
      if (line.isEmpty() || line.startsWith("#")) continue
      if (line.startsWith("[") && line.endsWith("]")) {
        current = line.substring(1, line.length - 1)
        sections.getOrPut(current) { mutableMapOf() }
        continue
      }
      val split = line.split("=", limit = 2)
      if (split.size == 2) {
        sections.getOrPut(current) { mutableMapOf() }[split[0].trim()] = split[1].trim()
      }
    }
    val iface = sections["Interface"] ?: throw IllegalArgumentException("WireGuard Interface section is missing")
    val peer = sections["Peer"] ?: throw IllegalArgumentException("WireGuard Peer section is missing")
    val privateKey = iface["PrivateKey"] ?: throw IllegalArgumentException("WireGuard PrivateKey is missing")
    val publicKey = peer["PublicKey"] ?: throw IllegalArgumentException("WireGuard PublicKey is missing")
    val endpoint = peer["Endpoint"] ?: throw IllegalArgumentException("WireGuard Endpoint is missing")
    val (host, port) = splitHostPort(endpoint, 51820)
    val addresses = splitList(iface["Address"]).ifEmpty { listOf("10.0.0.2/32") }
    val allowed = splitList(peer["AllowedIPs"]).ifEmpty { listOf("0.0.0.0/0", "::/0") }
    val dnsServers = splitList(iface["DNS"])
    val peerJson = JSONObject()
      .put("address", host)
      .put("port", port)
      .put("public_key", publicKey)
      .put("allowed_ips", JSONArray(allowed))
      .put("persistent_keepalive_interval", peer["PersistentKeepalive"]?.toIntOrNull() ?: 0)
    peer["PresharedKey"]?.takeIf { it.isNotEmpty() }?.let { peerJson.put("pre_shared_key", it) }
    val endpointJson = JSONObject()
      .put("type", "wireguard")
      .put("tag", "proxy")
      .put("address", JSONArray(addresses))
      .put("private_key", privateKey)
      .put("mtu", 1408)
      .put("peers", JSONArray().put(peerJson))
    return Outbound(JSONObject(), endpointJson, dnsServers)
  }

  private fun tls(serverName: String, query: Map<String, String>, reality: Boolean = false): JSONObject {
    val tls = JSONObject().put("enabled", true).put("server_name", serverName)
    val fingerprint = query["fp"]
    if (!fingerprint.isNullOrEmpty() || reality) {
      tls.put("utls", JSONObject().put("enabled", true).put("fingerprint", fingerprint ?: "chrome"))
    }
    if (reality) {
      val publicKey = query["pbk"] ?: throw IllegalArgumentException("VLESS reality public key is missing")
      tls.put(
        "reality",
        JSONObject()
          .put("enabled", true)
          .put("public_key", publicKey)
          .put("short_id", query["sid"] ?: ""),
      )
    }
    if (query["allowInsecure"] == "1" || query["insecure"] == "1") {
      tls.put("insecure", true)
    }
    return tls
  }

  private fun transport(query: Map<String, String>): JSONObject? {
    return when (query["type"]) {
      "ws" -> JSONObject()
        .put("type", "ws")
        .put("path", query["path"] ?: "/")
        .put("headers", JSONObject().put("Host", query["host"] ?: ""))
      "grpc" -> JSONObject().put("type", "grpc").put("service_name", query["serviceName"] ?: "")
      else -> null
    }
  }

  private fun query(uri: URI): Map<String, String> {
    val raw = uri.rawQuery ?: return emptyMap()
    val out = mutableMapOf<String, String>()
    for (part in raw.split("&")) {
      if (part.isEmpty()) continue
      val key = decode(part.substringBefore("="))
      val value = if (part.contains("=")) decode(part.substringAfter("=")) else ""
      out[key] = value
    }
    return out
  }

  private fun splitHostPort(endpoint: String, defaultPort: Int): Pair<String, Int> {
    val text = endpoint.trim()
    if (text.startsWith("[")) {
      val end = text.indexOf(']')
      if (end < 0) throw IllegalArgumentException("Bad IPv6 endpoint: $endpoint")
      val host = text.substring(1, end)
      val port = if (end + 1 < text.length && text[end + 1] == ':') {
        text.substring(end + 2).substringBefore("?").toInt()
      } else {
        defaultPort
      }
      return host to port
    }
    val colon = text.lastIndexOf(':')
    if (colon > 0 && text.indexOf(':') == colon) {
      val port = text.substring(colon + 1).substringBefore("?").toIntOrNull() ?: defaultPort
      return text.substring(0, colon) to port
    }
    return text.substringBefore("?") to defaultPort
  }

  private fun splitList(value: String?): List<String> {
    if (value.isNullOrBlank()) return emptyList()
    return value.split(",").map { it.trim() }.filter { it.isNotEmpty() }
  }

  private fun decode(value: String): String = URLDecoder.decode(value, StandardCharsets.UTF_8.name())

  private fun decodeBase64(value: String): String {
    val normalized = value.trim().replace('-', '+').replace('_', '/')
    val padded = normalized + "=".repeat((4 - normalized.length % 4) % 4)
    return String(Base64.decode(padded, Base64.DEFAULT), StandardCharsets.UTF_8)
  }
}
