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
    let proxy_host = config.proxy.host.trim();
    if !proxy_host.is_empty() {
        if proxy_host.parse::<std::net::IpAddr>().is_ok() {
            let prefix = if proxy_host.contains(':') { 128 } else { 32 };
            route_rules.push(json!({ "ip_cidr": [format!("{proxy_host}/{prefix}")], "outbound": "direct" }));
        } else {
            route_rules.push(json!({ "domain": [proxy_host], "outbound": "direct" }));
        }
    }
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

    for host in &config.bypass_hosts {
        let h = host.trim();
        if h.is_empty() {
            continue;
        }
        if h.contains('/') || h.chars().all(|c| c.is_ascii_digit() || c == '.' || c == ':') {
            route_rules.push(json!({ "ip_cidr": [h], "outbound": "direct" }));
        } else if let Some(rest) = h.strip_prefix('.') {
            route_rules.push(json!({ "domain_suffix": [rest], "outbound": "direct" }));
        } else {
            route_rules.push(json!({ "domain": [h], "outbound": "direct" }));
        }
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

    let dns = dns_config(global, &enabled_rules);

    let mut doc = json!({
        "log": { "level": log_level, "timestamp": true },
        "dns": dns,
        "inbounds": [
            {
                "type": "tun",
                "tag": "tun-in",
                "interface_name": "proxilience",
                "address": ["172.19.0.1/30", "fdfe:dcba:9876::1/126"],
                "auto_route": true,
                // strict_route blackholes traffic when another VPN already owns
                // the default route, which leaves the machine with a half-working network.
                "strict_route": false,
                "stack": "mixed"
            }
        ],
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

fn dns_config(global: bool, rules: &[&proxilience_core::ProxyRule]) -> Value {
    let mut dns = json!({
        "servers": [
            // TCP survives SOCKS proxies that do not implement UDP associate.
            { "type": "tcp", "tag": "remote", "server": "8.8.8.8", "detour": "proxy" },
            { "type": "local", "tag": "local" }
        ],
        "strategy": "prefer_ipv4",
        "final": if global { "remote" } else { "local" }
    });
    if global {
        return dns;
    }
    let mut dns_rules = Vec::new();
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
        dns_rules.push(json!({ "process_path": expand_process_paths(&process_paths), "server": "remote" }));
    }
    dns["rules"] = Value::Array(dns_rules);
    dns
}

fn outbounds_for(proxy: Option<Value>) -> Value {
    let mut outbounds = Vec::new();
    if let Some(proxy) = proxy {
        outbounds.push(proxy);
    }
    outbounds.push(json!({ "type": "direct", "tag": "direct" }));
    outbounds.push(json!({ "type": "block", "tag": "block" }));
    Value::Array(outbounds)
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
        assert_eq!(doc["inbounds"][0]["strict_route"], false);
        assert_eq!(doc["dns"]["servers"][1]["type"], "local");
        assert!(doc["inbounds"][0].get("sniff").is_none());
        assert_eq!(doc["route"]["default_domain_resolver"], "local");
    }

    #[test]
    fn wireguard_uses_endpoint_peers_allowed_ips() {
        let mut cfg = AppConfig::default();
        cfg.proxy.protocol = proxilience_core::ProxyProtocol::WireGuard;
        cfg.proxy.host = "1.2.3.4".into();
        cfg.proxy.port = 51820;
        cfg.proxy.wg_private_key = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=".into();
        cfg.proxy.wg_public_key = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=".into();
        cfg.proxy.wg_local_address = "10.0.0.2/32".into();
        cfg.proxy.wg_allowed_ips = "0.0.0.0/0, ::/0".into();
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
