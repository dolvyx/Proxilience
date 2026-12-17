use proxilience_core::{AppConfig, ProxyProtocol, ProxySettings, RuleKind};
use serde_json::{json, Value};

/// Build sing-box JSON config from Proxilience app config.
/// Resolves the active profile's proxy + tunnel settings before generating JSON.
pub fn build_singbox_config(config: &AppConfig) -> Result<Value, String> {
    let mut cfg = config.clone();
    cfg.prepare_runtime();
    let config = &cfg;

    validate_proxy(&config.proxy)?;

    let enabled_rules: Vec<_> = config
        .rules
        .iter()
        .filter(|r| r.enabled && !r.path.trim().is_empty())
        .collect();
    // Match legacy 1.6: empty rules fall back to full-tunnel so Start still works.
    let global = config.proxy_all_traffic || enabled_rules.is_empty();

    let proxy_endpoint = build_proxy_endpoint(&config.proxy)?;
    let outbound = if proxy_endpoint.is_some() {
        None
    } else {
        Some(build_proxy_outbound(&config.proxy)?)
    };

    let mut route_rules = vec![
        json!({ "action": "sniff" }),
        json!({ "protocol": "dns", "action": "hijack-dns" }),
        json!({ "ip_is_private": true, "outbound": "direct" }),
    ];
    // Keep the proxy server itself on the physical path so the outbound
    // connection is not captured back into the TUN.
    push_proxy_host_direct(&mut route_rules, &config.proxy);
    route_rules.push(json!({
        "process_name": [
            "Proxilience.exe",
            "proxilience-desktop.exe",
            "proxilience",
            "sing-box",
            "sing-box.exe"
        ],
        "outbound": "direct"
    }));

    push_bypass_route_rules(&mut route_rules, &config.bypass_hosts);

    // HTTP CONNECT cannot carry UDP (QUIC/HTTP3, some DNS). Legacy 1.6 sent UDP
    // direct for HTTP proxies; without this, those flows blackhole through the
    // HTTP outbound and look like a "broken VPN" next to Windscribe.
    if config.proxy.protocol == ProxyProtocol::Http {
        route_rules.push(json!({ "network": "udp", "outbound": "direct" }));
    }

    if !global {
        let mut process_names = Vec::new();
        let mut process_paths = Vec::new();
        for rule in &enabled_rules {
            match rule.kind {
                RuleKind::Executable => {
                    let p = rule.path.replace('\\', "/");
                    if p.contains('/') {
                        process_paths.push(rule.path.clone());
                    } else {
                        process_names.push(rule.path.clone());
                    }
                }
                RuleKind::Folder => {
                    route_rules.push(json!({
                        "process_path_regex": [folder_process_regex(&rule.path)],
                        "outbound": "proxy"
                    }));
                }
            }
        }
        if !process_names.is_empty() {
            route_rules.push(json!({ "process_name": process_names, "outbound": "proxy" }));
        }
        if !process_paths.is_empty() {
            route_rules.push(json!({ "process_path": expand_process_paths(&process_paths), "outbound": "proxy" }));
        }
        route_rules.push(json!({ "outbound": "direct" }));
    } else {
        route_rules.push(json!({ "outbound": "proxy" }));
    }

    let log_level = if config.log_level.trim().is_empty() {
        "info"
    } else {
        config.log_level.as_str()
    };

    let dns = dns_config(global, &enabled_rules, &config.bypass_hosts, &config.proxy);

    // IPv4-only TUN matches legacy 1.6 and avoids flaky dual-stack capture when
    // the upstream proxy does not carry IPv6 (common Windscribe-vs-us gap).
    // Do not pin interface_name — fixed Wintun names fail with "file already exists"
    // after a crash or concurrent VPN.
    let mut tun = json!({
        "type": "tun",
        "tag": "tun-in",
        "address": ["172.19.0.1/30"],
        "mtu": 1500,
        // Explicit 1.14 DNS mode: native interface DNS + port-53 hijack.
        // With strict_route on Windows this also blocks multihomed DNS leaks.
        "dns_mode": "hijack",
        "auto_route": true,
        // Full-tunnel mode uses strict_route like a commercial VPN. Process-rule
        // mode stays non-strict so unrelated apps keep working if routes conflict.
        "strict_route": global,
        "stack": "mixed"
    });
    // libbox / Apple / Android clients honor platform.http_proxy so apps that
    // only speak system HTTP proxy still enter Proxilience (Windscribe-like).
    // Desktop Windows also applies WinINET in ProxyEngine (raw sing-box ignores this).
    if global && config.proxy.http_port != 0 {
        let mut http_proxy = json!({
            "enabled": true,
            "server": "127.0.0.1",
            "server_port": config.proxy.http_port
        });
        let bypass_domains = platform_http_bypass_domains(&config.bypass_hosts);
        if !bypass_domains.is_empty() {
            http_proxy["bypass_domain"] = Value::Array(bypass_domains);
        }
        tun["platform"] = json!({ "http_proxy": http_proxy });
    }
    let mut inbounds = vec![tun];
    push_local_proxy_inbounds(&mut inbounds, &config.proxy);

    let mut doc = json!({
        "log": { "level": log_level, "timestamp": true },
        "dns": dns,
        "inbounds": inbounds,
        "outbounds": outbounds_for(outbound),
        "route": {
            "auto_detect_interface": true,
            "default_domain_resolver": "local",
            "rules": route_rules,
            "final": if global { "proxy" } else { "direct" }
        }
    });
    if let Some(endpoint) = proxy_endpoint {
        doc["endpoints"] = json!([endpoint]);
    }
    Ok(doc)
}

fn push_proxy_host_direct(route_rules: &mut Vec<Value>, proxy: &ProxySettings) {
    let proxy_host = proxy.host.trim();
    if proxy_host.is_empty() {
        return;
    }
    if proxy_host.parse::<std::net::IpAddr>().is_ok() {
        let prefix = if proxy_host.contains(':') { 128 } else { 32 };
        route_rules.push(json!({
            "ip_cidr": [format!("{proxy_host}/{prefix}")],
            "outbound": "direct"
        }));
    } else {
        route_rules.push(json!({ "domain": [proxy_host], "outbound": "direct" }));
        route_rules.push(json!({ "domain_suffix": [proxy_host], "outbound": "direct" }));
    }
}

/// Mirror legacy bypass semantics: bare host → exact + suffix; `.x` / `*.x` → suffix;
/// IP/CIDR → ip_cidr (bare IP gets /32 or /128).
fn push_bypass_route_rules(route_rules: &mut Vec<Value>, bypass_hosts: &[String]) {
    let mut domains = Vec::new();
    let mut suffixes = Vec::new();
    let mut cidrs = Vec::new();

    for host in bypass_hosts {
        let h = host.trim();
        if h.is_empty() || h.starts_with('#') {
            continue;
        }
        if looks_like_cidr_or_ip(h) {
            cidrs.push(normalize_cidr(h));
            continue;
        }
        if let Some(rest) = h.strip_prefix("*.") {
            let rest = rest.trim_start_matches('.');
            if !rest.is_empty() {
                suffixes.push(rest.to_string());
            }
        } else if let Some(rest) = h.strip_prefix('.') {
            if !rest.is_empty() {
                suffixes.push(rest.to_string());
            }
        } else {
            domains.push(h.to_string());
            suffixes.push(h.to_string());
        }
    }

    if !domains.is_empty() {
        route_rules.push(json!({ "domain": domains, "outbound": "direct" }));
    }
    if !suffixes.is_empty() {
        route_rules.push(json!({ "domain_suffix": suffixes, "outbound": "direct" }));
    }
    if !cidrs.is_empty() {
        route_rules.push(json!({ "ip_cidr": cidrs, "outbound": "direct" }));
    }
}

fn looks_like_cidr_or_ip(value: &str) -> bool {
    let host = value.split('/').next().unwrap_or(value);
    host.parse::<std::net::IpAddr>().is_ok()
}

fn normalize_cidr(value: &str) -> String {
    if value.contains('/') {
        return value.to_string();
    }
    if value.contains(':') {
        format!("{value}/128")
    } else {
        format!("{value}/32")
    }
}

fn push_local_proxy_inbounds(inbounds: &mut Vec<Value>, proxy: &ProxySettings) {
    // Mixed (HTTP CONNECT + SOCKS5) on the configured local HTTP port so apps
    // that cannot use TUN still have a loopback proxy — the product already
    // exposes httpPort/socksPort but previously never emitted inbounds for them.
    if proxy.http_port != 0 {
        inbounds.push(json!({
            "type": "mixed",
            "tag": "mixed-in",
            "listen": "127.0.0.1",
            "listen_port": proxy.http_port
        }));
    }
    if proxy.socks_port != 0 && proxy.socks_port != proxy.http_port {
        inbounds.push(json!({
            "type": "socks",
            "tag": "socks-in",
            "listen": "127.0.0.1",
            "listen_port": proxy.socks_port
        }));
    }
}

fn expand_process_paths(paths: &[String]) -> Vec<String> {
    let mut out = Vec::new();
    for path in paths {
        if !out.iter().any(|existing| existing == path) {
            out.push(path.clone());
        }
        let slashed = path.replace('\\', "/");
        if slashed != *path && !out.iter().any(|existing| existing == &slashed) {
            out.push(slashed);
        }
        let back = path.replace('/', "\\");
        if back != *path && !out.iter().any(|existing| existing == &back) {
            out.push(back);
        }
    }
    out
}

fn dns_config(
    global: bool,
    rules: &[&proxilience_core::ProxyRule],
    bypass_hosts: &[String],
    proxy: &ProxySettings,
) -> Value {
    let mut servers = Vec::new();
    // Prefer WireGuard peer DNS when the profile provides it.
    let wg_dns_servers: Vec<String> = proxy
        .wg_dns
        .split(|c: char| c == ',' || c.is_whitespace())
        .map(|s| s.trim().to_string())
        .filter(|s| !s.is_empty())
        .collect();
    if proxy.protocol == ProxyProtocol::WireGuard && !wg_dns_servers.is_empty() {
        for (i, server) in wg_dns_servers.iter().enumerate() {
            let tag = if i == 0 {
                "remote".to_string()
            } else {
                format!("remote-{i}")
            };
            // TCP survives SOCKS/HTTP upstreams that lack UDP associate; WG can
            // carry UDP, but TCP DNS still works and matches the non-WG path.
            servers.push(json!({
                "type": "tcp",
                "tag": tag,
                "server": server,
                "detour": "proxy"
            }));
        }
    } else {
        // TCP survives SOCKS proxies that do not implement UDP associate.
        servers.push(json!({
            "type": "tcp",
            "tag": "remote",
            "server": "8.8.8.8",
            "detour": "proxy"
        }));
    }
    servers.push(json!({ "type": "local", "tag": "local" }));

    let mut dns = json!({
        "servers": servers,
        // IPv4-only TUN: refuse AAAA so dual-stack apps cannot Happy-Eyeballs
        // onto a blackholed IPv6 path (common "VPN connected but sites hang").
        "strategy": "ipv4_only",
        "final": if global { "remote" } else { "local" }
    });

    let mut dns_rules = Vec::new();
    // Bypass hosts must resolve on the physical path or they still "use" the VPN DNS.
    push_bypass_dns_rules(&mut dns_rules, bypass_hosts);

    if !global {
        let mut process_names = Vec::new();
        let mut process_paths = Vec::new();
        for rule in rules {
            match rule.kind {
                RuleKind::Executable => {
                    let p = rule.path.replace('\\', "/");
                    if p.contains('/') {
                        process_paths.push(rule.path.clone());
                    } else {
                        process_names.push(rule.path.clone());
                    }
                }
                RuleKind::Folder => {
                    dns_rules.push(json!({
                        "process_path_regex": [folder_process_regex(&rule.path)],
                        "server": "remote"
                    }));
                }
            }
        }
        if !process_names.is_empty() {
            dns_rules.push(json!({ "process_name": process_names, "server": "remote" }));
        }
        if !process_paths.is_empty() {
            dns_rules.push(json!({
                "process_path": expand_process_paths(&process_paths),
                "server": "remote"
            }));
        }
    }

    if !dns_rules.is_empty() {
        dns["rules"] = Value::Array(dns_rules);
    }
    dns
}

fn push_bypass_dns_rules(dns_rules: &mut Vec<Value>, bypass_hosts: &[String]) {
    let mut domains = Vec::new();
    let mut suffixes = Vec::new();
    for host in bypass_hosts {
        let h = host.trim();
        if h.is_empty() || h.starts_with('#') || looks_like_cidr_or_ip(h) {
            continue;
        }
        if let Some(rest) = h.strip_prefix("*.") {
            let rest = rest.trim_start_matches('.');
            if !rest.is_empty() {
                suffixes.push(rest.to_string());
            }
        } else if let Some(rest) = h.strip_prefix('.') {
            if !rest.is_empty() {
                suffixes.push(rest.to_string());
            }
        } else {
            domains.push(h.to_string());
            suffixes.push(h.to_string());
        }
    }
    if !domains.is_empty() {
        dns_rules.push(json!({ "domain": domains, "server": "local" }));
    }
    if !suffixes.is_empty() {
        dns_rules.push(json!({ "domain_suffix": suffixes, "server": "local" }));
    }
}

fn outbounds_for(proxy: Option<Value>) -> Value {
    let mut outbounds = Vec::new();
    if let Some(proxy) = proxy {
        outbounds.push(proxy);
    }
    outbounds.push(json!({ "type": "direct", "tag": "direct" }));
    // Do not emit deprecated `block` outbound — use route action "reject" if needed.
    Value::Array(outbounds)
}

/// Hostnames for tun.platform.http_proxy.bypass_domain (Apple/libbox) and WinINET.
fn platform_http_bypass_domains(bypass_hosts: &[String]) -> Vec<Value> {
    let mut out = Vec::new();
    for host in bypass_hosts {
        let h = host.trim();
        if h.is_empty() || h.starts_with('#') || looks_like_cidr_or_ip(h) {
            continue;
        }
        if let Some(rest) = h.strip_prefix("*.") {
            let rest = rest.trim_start_matches('.');
            if !rest.is_empty() {
                out.push(Value::String(rest.to_string()));
            }
        } else if let Some(rest) = h.strip_prefix('.') {
            if !rest.is_empty() {
                out.push(Value::String(rest.to_string()));
            }
        } else {
            out.push(Value::String(h.to_string()));
        }
    }
    out.sort_by(|a, b| a.as_str().cmp(&b.as_str()));
    out.dedup();
    out
}

fn validate_proxy(p: &ProxySettings) -> Result<(), String> {
    match p.protocol {
        ProxyProtocol::WireGuard => {
            if p.wg_private_key.is_empty() || p.wg_public_key.is_empty() || p.host.is_empty() {
                return Err("WireGuard requires keys and endpoint host".into());
            }
        }
        _ => {
            if p.host.trim().is_empty() || p.port == 0 {
                return Err("proxy host and port required".into());
            }
        }
    }
    Ok(())
}

fn build_proxy_outbound(p: &ProxySettings) -> Result<Value, String> {
    Ok(match p.protocol {
        ProxyProtocol::Http => {
            let mut outbound = json!({
                "type": "http",
                "tag": "proxy",
                "server": p.host,
                "server_port": p.port,
                "username": empty_to_null(&p.username),
                "password": empty_to_null(&p.password)
            });
            if p.tls_to_proxy {
                outbound["tls"] = json!({
                    "enabled": true,
                    "server_name": if p.sni.is_empty() { p.host.clone() } else { p.sni.clone() }
                });
            }
            outbound
        }
        ProxyProtocol::Socks5 => json!({
            "type": "socks",
            "tag": "proxy",
            "server": p.host,
            "server_port": p.port,
            "version": "5",
            "username": empty_to_null(&p.username),
            "password": empty_to_null(&p.password)
        }),
        ProxyProtocol::WireGuard => {
            return Err("WireGuard is emitted as a sing-box endpoint".into());
        }
        ProxyProtocol::Shadowsocks => json!({
            "type": "shadowsocks",
            "tag": "proxy",
            "server": p.host,
            "server_port": p.port,
            "method": p.ss_method,
            "password": p.password
        }),
        ProxyProtocol::Vmess => json!({
            "type": "vmess",
            "tag": "proxy",
            "server": p.host,
            "server_port": p.port,
            "uuid": p.uuid,
            "security": p.security,
            "alter_id": p.alter_id,
            "tls": if p.tls_enabled { json!({ "enabled": true, "server_name": p.sni }) } else { json!({ "enabled": false }) }
        }),
        ProxyProtocol::Vless => json!({
            "type": "vless",
            "tag": "proxy",
            "server": p.host,
            "server_port": p.port,
            "uuid": p.uuid,
            "flow": empty_to_null(&p.flow),
            "tls": { "enabled": p.tls_enabled, "server_name": p.sni }
        }),
        ProxyProtocol::Trojan => json!({
            "type": "trojan",
            "tag": "proxy",
            "server": p.host,
            "server_port": p.port,
            "password": p.password,
            "tls": { "enabled": true, "server_name": if p.sni.is_empty() { &p.host } else { &p.sni } }
        }),
    })
}

fn build_proxy_endpoint(p: &ProxySettings) -> Result<Option<Value>, String> {
    if p.protocol != ProxyProtocol::WireGuard {
        return Ok(None);
    }
    let mut local: Vec<String> = p
        .wg_local_address
        .split(',')
        .map(|s| s.trim().to_string())
        .filter(|s| !s.is_empty())
        .collect();
    if local.is_empty() {
        local.push("10.0.0.2/32".into());
    }
    let mut allowed: Vec<String> = p
        .wg_allowed_ips
        .split(',')
        .map(|s| s.trim().to_string())
        .filter(|s| !s.is_empty())
        .collect();
    if allowed.is_empty() {
        allowed.push("0.0.0.0/0".into());
        allowed.push("::/0".into());
    }
    let mut peer = json!({
        "address": p.host,
        "port": p.port,
        "public_key": p.wg_public_key,
        "allowed_ips": allowed,
        "persistent_keepalive_interval": p.wg_keepalive
    });
    if !p.wg_preshared_key.is_empty() {
        peer["pre_shared_key"] = Value::String(p.wg_preshared_key.clone());
    }
    Ok(Some(json!({
        "type": "wireguard",
        "tag": "proxy",
        "address": local,
        "private_key": p.wg_private_key,
        "mtu": 1408,
        "peers": [peer]
    })))
}

/// Match a folder and the executables under it on Windows and POSIX paths.
pub fn folder_process_regex(path: &str) -> String {
    let trimmed = path.trim().trim_end_matches(['\\', '/']);
    let mut escaped = String::with_capacity(trimmed.len() * 2);
    for c in trimmed.chars() {
        if c == '\\' || c == '/' {
            escaped.push_str(r"[\\/]");
        } else {
            if matches!(
                c,
                '.' | '+' | '*' | '?' | '(' | ')' | '[' | ']' | '{' | '}' | '|' | '^' | '$'
            ) {
                escaped.push('\\');
            }
            escaped.push(c);
        }
    }
    format!(r"(?i)^{escaped}[\\/].+\.exe$")
}

fn empty_to_null(s: &str) -> Value {
    if s.is_empty() {
        Value::Null
    } else {
        Value::String(s.to_string())
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use proxilience_core::AppConfig;

    #[test]
    fn global_mode_has_tun_and_proxy_final() {
        let mut cfg = AppConfig::default();
        cfg.proxy.host = "127.0.0.1".into();
        cfg.proxy.port = 8080;
        cfg.proxy_all_traffic = true;
        let doc = build_singbox_config(&cfg).unwrap();
        assert_eq!(doc["inbounds"][0]["type"], "tun");
        assert_eq!(doc["route"]["final"], "proxy");
        assert_eq!(doc["dns"]["servers"][0]["type"], "tcp");
        assert_eq!(doc["dns"]["final"], "remote");
        assert_eq!(doc["inbounds"][0]["strict_route"], true);
        assert_eq!(doc["inbounds"][0]["mtu"], 1500);
        assert_eq!(doc["inbounds"][0]["dns_mode"], "hijack");
        assert_eq!(doc["inbounds"][0]["platform"]["http_proxy"]["enabled"], true);
        assert_eq!(
            doc["inbounds"][0]["platform"]["http_proxy"]["server_port"],
            cfg.proxy.http_port
        );
        assert!(doc["inbounds"][0].get("interface_name").is_none());
        assert_eq!(doc["inbounds"][0]["address"].as_array().unwrap().len(), 1);
        assert_eq!(doc["dns"]["servers"][1]["type"], "local");
        assert_eq!(doc["dns"]["strategy"], "ipv4_only");
        assert!(doc["inbounds"][0].get("sniff").is_none());
        assert_eq!(doc["route"]["default_domain_resolver"], "local");
        assert_eq!(doc["inbounds"][1]["type"], "mixed");
        assert_eq!(doc["inbounds"][1]["listen_port"], cfg.proxy.http_port);
        assert_eq!(doc["inbounds"][2]["type"], "socks");
        assert_eq!(doc["inbounds"][2]["listen_port"], cfg.proxy.socks_port);
        assert!(
            doc["outbounds"]
                .as_array()
                .unwrap()
                .iter()
                .all(|o| o["type"] != "block"),
            "deprecated block outbound must not be emitted"
        );
    }

    #[test]
    fn http_proxy_sends_udp_direct() {
        let mut cfg = AppConfig::default();
        cfg.proxy.host = "10.0.0.1".into();
        cfg.proxy.port = 8080;
        cfg.proxy.protocol = ProxyProtocol::Http;
        cfg.proxy_all_traffic = true;
        let doc = build_singbox_config(&cfg).unwrap();
        let rules = doc["route"]["rules"].as_array().unwrap();
        assert!(
            rules.iter().any(|r| r["network"] == "udp" && r["outbound"] == "direct"),
            "HTTP proxies must not blackhole UDP"
        );
    }

    #[test]
    fn socks_proxy_does_not_force_udp_direct() {
        let mut cfg = AppConfig::default();
        cfg.proxy.host = "10.0.0.1".into();
        cfg.proxy.port = 1080;
        cfg.proxy.protocol = ProxyProtocol::Socks5;
        cfg.proxy_all_traffic = true;
        let doc = build_singbox_config(&cfg).unwrap();
        let rules = doc["route"]["rules"].as_array().unwrap();
        assert!(!rules.iter().any(|r| r["network"] == "udp"));
    }

    #[test]
    fn bypass_bare_host_matches_subdomains() {
        let mut cfg = AppConfig::default();
        cfg.proxy.host = "10.0.0.1".into();
        cfg.proxy.port = 8080;
        cfg.proxy_all_traffic = true;
        cfg.bypass_hosts = vec![
            "example.com".into(),
            "*.cdn.net".into(),
            ".corp.local".into(),
            "1.2.3.4".into(),
        ];
        let doc = build_singbox_config(&cfg).unwrap();
        let rules = doc["route"]["rules"].as_array().unwrap();
        let domain_rule = rules
            .iter()
            .find(|r| r.get("domain").is_some())
            .expect("exact domain bypass");
        assert!(domain_rule["domain"]
            .as_array()
            .unwrap()
            .iter()
            .any(|d| d == "example.com"));
        let suffix_rule = rules
            .iter()
            .find(|r| r.get("domain_suffix").is_some())
            .expect("suffix bypass");
        let suffixes = suffix_rule["domain_suffix"].as_array().unwrap();
        assert!(suffixes.iter().any(|d| d == "example.com"));
        assert!(suffixes.iter().any(|d| d == "cdn.net"));
        assert!(suffixes.iter().any(|d| d == "corp.local"));
        let cidr_rule = rules
            .iter()
            .find(|r| {
                r.get("ip_cidr")
                    .and_then(|v| v.as_array())
                    .map(|a| a.iter().any(|c| c == "1.2.3.4/32"))
                    .unwrap_or(false)
            })
            .expect("cidr bypass");
        assert_eq!(cidr_rule["outbound"], "direct");
        let dns_rules = doc["dns"]["rules"].as_array().unwrap();
        assert!(dns_rules.iter().any(|r| r.get("domain_suffix").is_some() && r["server"] == "local"));
        let bypass_domains = doc["inbounds"][0]["platform"]["http_proxy"]["bypass_domain"]
            .as_array()
            .expect("platform http_proxy bypass_domain");
        assert!(bypass_domains.iter().any(|d| d == "example.com"));
        assert!(bypass_domains.iter().any(|d| d == "cdn.net"));
        assert!(bypass_domains.iter().any(|d| d == "corp.local"));
    }

    #[test]
    fn new_profile_defaults_to_full_tunnel() {
        let cfg = AppConfig::default();
        assert!(cfg.proxy_all_traffic);
        assert!(cfg.active_profile().unwrap().proxy_all_traffic);
    }

    #[test]
    fn wireguard_uses_endpoint_peers_allowed_ips_and_wg_dns() {
        let mut cfg = AppConfig::default();
        cfg.proxy.protocol = proxilience_core::ProxyProtocol::WireGuard;
        cfg.proxy.host = "1.2.3.4".into();
        cfg.proxy.port = 51820;
        cfg.proxy.wg_private_key = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=".into();
        cfg.proxy.wg_public_key = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=".into();
        cfg.proxy.wg_local_address = "10.0.0.2/32".into();
        cfg.proxy.wg_allowed_ips = "0.0.0.0/0, ::/0".into();
        cfg.proxy.wg_dns = "1.1.1.1, 1.0.0.1".into();
        cfg.proxy_all_traffic = true;
        let doc = build_singbox_config(&cfg).unwrap();
        assert!(doc["outbounds"]
            .as_array()
            .unwrap()
            .iter()
            .all(|o| o.get("allowed_ips").is_none() && o["type"] != "wireguard"));
        let endpoint = &doc["endpoints"][0];
        assert_eq!(endpoint["type"], "wireguard");
        assert_eq!(endpoint["tag"], "proxy");
        assert_eq!(endpoint["address"][0], "10.0.0.2/32");
        assert_eq!(endpoint["peers"][0]["public_key"], cfg.proxy.wg_public_key);
        assert_eq!(endpoint["peers"][0]["allowed_ips"][0], "0.0.0.0/0");
        assert_eq!(endpoint["peers"][0]["address"], "1.2.3.4");
        assert_eq!(endpoint["peers"][0]["port"], 51820);
        assert!(endpoint.get("allowed_ips").is_none());
        assert!(endpoint.get("peer_public_key").is_none());
        assert!(endpoint.get("local_address").is_none());
        assert_eq!(doc["dns"]["servers"][0]["server"], "1.1.1.1");
        assert_eq!(doc["dns"]["servers"][1]["server"], "1.0.0.1");
        assert_eq!(doc["dns"]["servers"][0]["detour"], "proxy");
    }

    #[test]
    fn process_mode_keeps_strict_route_false() {
        let mut cfg = AppConfig::default();
        cfg.proxy.host = "10.0.0.1".into();
        cfg.proxy.port = 8080;
        cfg.proxy_all_traffic = false;
        cfg.rules.push(proxilience_core::ProxyRule {
            id: "exe".into(),
            kind: RuleKind::Executable,
            path: "chrome.exe".into(),
            enabled: true,
        });
        let doc = build_singbox_config(&cfg).unwrap();
        assert_eq!(doc["inbounds"][0]["strict_route"], false);
        assert_eq!(doc["route"]["final"], "direct");
        assert_eq!(doc["dns"]["final"], "local");
    }

    #[test]
    fn folder_rule_matches_windows_backslashes() {
        let pattern = folder_process_regex(r"C:\Users\anrus\AppData\Local\Programs\cursor");
        assert!(pattern.contains(r"[\\/]"));
        assert!(!pattern.contains("C:/Users"));
        let re = regex_lite_match(&pattern, r"C:\Users\anrus\AppData\Local\Programs\cursor\Cursor.exe");
        assert!(re, "pattern {pattern} should match a backslash process path");
        assert!(regex_lite_match(
            &pattern,
            "C:/Users/anrus/AppData/Local/Programs/cursor/Cursor.exe"
        ));
        assert!(!regex_lite_match(
            &pattern,
            r"C:\Users\anrus\AppData\Local\Programs\cursor"
        ));
    }

    /// Minimal matcher for the folder pattern shape used above, so the test does not need a regex crate.
    fn regex_lite_match(pattern: &str, path: &str) -> bool {
        let re = regex_engine(pattern);
        re(path)
    }

    fn regex_engine(pattern: &str) -> impl Fn(&str) -> bool {
        let pattern = pattern.to_string();
        move |path: &str| match_folder(&pattern, path)
    }

    fn match_folder(pattern: &str, path: &str) -> bool {
        // The generated pattern is (?i)^ + escaped segments joined by [\\/] + [\\/].+\.exe$
        let body = pattern
            .strip_prefix("(?i)^")
            .and_then(|s| s.strip_suffix(r"[\\/].+\.exe$"))
            .expect("folder pattern shape");
        let path_lower = path.to_ascii_lowercase();
        let mut expected = String::new();
        let mut chars = body.chars().peekable();
        let mut parts: Vec<String> = Vec::new();
        while let Some(c) = chars.next() {
            if c == '[' {
                // consume [\\/]
                let mut class = String::new();
                for n in chars.by_ref() {
                    if n == ']' {
                        break;
                    }
                    class.push(n);
                }
                parts.push(expected.clone());
                expected.clear();
                let _ = class;
            } else if c == '\\' {
                if let Some(n) = chars.next() {
                    expected.push(n.to_ascii_lowercase());
                }
            } else {
                expected.push(c.to_ascii_lowercase());
            }
        }
        parts.push(expected);
        let mut rest = path_lower.as_str();
        for (i, part) in parts.iter().enumerate() {
            if !rest.starts_with(part) {
                return false;
            }
            rest = &rest[part.len()..];
            if i + 1 < parts.len() {
                let Some(sep) = rest.chars().next() else {
                    return false;
                };
                if sep != '\\' && sep != '/' {
                    return false;
                }
                rest = &rest[sep.len_utf8()..];
            }
        }
        let Some(sep) = rest.chars().next() else {
            return false;
        };
        if sep != '\\' && sep != '/' {
            return false;
        }
        rest = &rest[sep.len_utf8()..];
        let Some(dot) = rest.rfind('.') else {
            return false;
        };
        let name = &rest[..dot];
        !name.is_empty() && !name.contains('\\') && !name.contains('/') && rest[dot..].eq_ignore_ascii_case(".exe")
    }
}
