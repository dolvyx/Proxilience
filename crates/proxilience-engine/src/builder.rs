use proxilience_core::{AppConfig, ProxyProtocol, ProxySettings, RuleKind};
use serde_json::{json, Value};

/// Build sing-box JSON config from Proxilience app config.
pub fn build_singbox_config(config: &AppConfig) -> Result<Value, String> {
    validate_proxy(&config.proxy)?;

    let enabled_rules: Vec<_> = config
        .rules
        .iter()
        .filter(|r| r.enabled && !r.path.trim().is_empty())
        .collect();
    let global = config.proxy_all_traffic || enabled_rules.is_empty();

    let outbound = build_proxy_outbound(&config.proxy)?;

    let mut route_rules = vec![
        json!({ "action": "sniff" }),
        json!({ "protocol": "dns", "action": "hijack-dns" }),
        json!({ "ip_is_private": true, "outbound": "direct" }),
        json!({
            "process_name": [
                "Proxilience.exe",
                "proxilience-desktop.exe",
                "proxilience",
                "sing-box",
                "sing-box.exe"
            ],
            "outbound": "direct"
        }),
    ];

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
                    // Folder matching via process_path_regex — escape and prefix
                    let escaped = regex_escape(&rule.path.replace('\\', "/"));
                    route_rules.push(json!({
                        "process_path_regex": [format!("(?i)^{escaped}.*")],
                        "outbound": "proxy"
                    }));
                }
            }
        }
        if !process_names.is_empty() {
            route_rules.push(json!({ "process_name": process_names, "outbound": "proxy" }));
        }
        if !process_paths.is_empty() {
            route_rules.push(json!({ "process_path": process_paths, "outbound": "proxy" }));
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

    Ok(json!({
        "log": { "level": log_level, "timestamp": true },
        "dns": {
            "servers": [
                { "tag": "remote", "address": "8.8.8.8", "detour": "proxy" },
                { "tag": "local", "address": "local" }
            ],
            "strategy": "prefer_ipv4"
        },
        "inbounds": [
            {
                "type": "tun",
                "tag": "tun-in",
                "interface_name": "proxilience",
                "address": ["172.19.0.1/30", "fdfe:dcba:9876::1/126"],
                "auto_route": true,
                "strict_route": true,
                "stack": "mixed",
                "sniff": true
            }
        ],
        "outbounds": [
            outbound,
            { "type": "direct", "tag": "direct" },
            { "type": "block", "tag": "block" }
        ],
        "route": {
            "auto_detect_interface": true,
            "rules": route_rules,
            "final": if global { "proxy" } else { "direct" }
        }
    }))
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
        ProxyProtocol::Http => json!({
            "type": "http",
            "tag": "proxy",
            "server": p.host,
            "server_port": p.port,
            "username": empty_to_null(&p.username),
            "password": empty_to_null(&p.password)
        }),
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
            let local: Vec<String> = p
                .wg_local_address
                .split(',')
                .map(|s| s.trim().to_string())
                .filter(|s| !s.is_empty())
                .collect();
            let allowed: Vec<String> = p
                .wg_allowed_ips
                .split(',')
                .map(|s| s.trim().to_string())
                .filter(|s| !s.is_empty())
                .collect();
            json!({
                "type": "wireguard",
                "tag": "proxy",
                "server": p.host,
                "server_port": p.port,
                "local_address": local,
                "private_key": p.wg_private_key,
                "peer_public_key": p.wg_public_key,
                "pre_shared_key": empty_to_null(&p.wg_preshared_key),
                "allowed_ips": allowed,
                "persistent_keepalive_interval": p.wg_keepalive
            })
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

fn empty_to_null(s: &str) -> Value {
    if s.is_empty() {
        Value::Null
    } else {
        Value::String(s.to_string())
    }
}

fn regex_escape(s: &str) -> String {
    let mut out = String::with_capacity(s.len() * 2);
    for c in s.chars() {
        if matches!(c, '.' | '+' | '*' | '?' | '(' | ')' | '[' | ']' | '{' | '}' | '|' | '\\' | '^' | '$') {
            out.push('\\');
        }
        out.push(c);
    }
    out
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
    }
}
