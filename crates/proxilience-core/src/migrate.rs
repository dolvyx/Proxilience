//! Migrate Proxilience 1.6 WPF `config.json` into schema v2.

use serde_json::Value;

use crate::config::{AppConfig, ProxyProfile, ProxyRule, ProxySettings, RuleKind};
use crate::protocol::ProxyProtocol;
use crate::CONFIG_SCHEMA_VERSION;

/// Load either v2 config or legacy 1.6 JSON and return a normalized v2 `AppConfig`.
pub fn load_or_migrate(json: &str) -> Result<AppConfig, String> {
    let json = json.strip_prefix('\u{feff}').unwrap_or(json);
    let value: Value = serde_json::from_str(json).map_err(|e| e.to_string())?;
    if !value.is_object() {
        return Err("config root must be a JSON object".into());
    }
    if value
        .get("schemaVersion")
        .and_then(|v| v.as_u64())
        .unwrap_or(0)
        >= CONFIG_SCHEMA_VERSION as u64
    {
        return AppConfig::from_json(json).map_err(|e| e.to_string());
    }
    migrate_legacy_value(&value)
}

fn migrate_legacy_value(v: &Value) -> Result<AppConfig, String> {
    let mut cfg = AppConfig::default();
    if let Some(proxy) = v.get("proxy") {
        cfg.proxy = map_proxy(proxy);
    }
    if let Some(arr) = v.get("profiles").and_then(|x| x.as_array()) {
        cfg.profiles.clear();
        for p in arr {
            let name = p
                .get("name")
                .and_then(|x| x.as_str())
                .unwrap_or("Profile")
                .to_string();
            let id = p
                .get("id")
                .and_then(|x| x.as_str())
                .map(str::to_string)
                .unwrap_or_else(|| uuid::Uuid::new_v4().simple().to_string());
            let proxy = p.get("proxy").map(map_proxy).unwrap_or_default();
            let mut profile = ProxyProfile::new(name, proxy);
            profile.id = id;
            if let Some(arr) = p.get("rules").and_then(|x| x.as_array()) {
                profile.rules = map_rules(arr);
            }
            if let Some(arr) = p.get("bypassHosts").and_then(|x| x.as_array()) {
                profile.bypass_hosts = arr
                    .iter()
                    .filter_map(|x| x.as_str().map(str::to_string))
                    .collect();
            }
            profile.proxy_all_traffic = p
                .get("proxyAllTraffic")
                .and_then(|x| x.as_bool())
                .unwrap_or(false);
            cfg.profiles.push(profile);
        }
    }
    if let Some(id) = v.get("activeProfileId").and_then(|x| x.as_str()) {
        cfg.active_profile_id = Some(id.to_string());
    }
    if let Some(arr) = v.get("rules").and_then(|x| x.as_array()) {
        cfg.rules = map_rules(arr);
    }
    if let Some(arr) = v.get("bypassHosts").and_then(|x| x.as_array()) {
        cfg.bypass_hosts = arr
            .iter()
            .filter_map(|x| x.as_str().map(str::to_string))
            .collect();
    }
    cfg.proxy_all_traffic = v
        .get("proxyAllTraffic")
        .and_then(|x| x.as_bool())
        .unwrap_or(false);
    // 1.6 used startWithWindows
    cfg.start_with_os = v
        .get("startWithWindows")
        .or_else(|| v.get("startWithOs"))
        .and_then(|x| x.as_bool())
        .unwrap_or(false);
    cfg.start_proxy_on_launch = v
        .get("startProxyOnLaunch")
        .and_then(|x| x.as_bool())
        .unwrap_or(false);
    cfg.minimize_to_tray = v
        .get("minimizeToTray")
        .and_then(|x| x.as_bool())
        .unwrap_or(true);
    cfg.close_to_tray = v
        .get("closeToTray")
        .and_then(|x| x.as_bool())
        .unwrap_or(true);
    cfg.auto_reconnect = v
        .get("autoReconnect")
        .and_then(|x| x.as_bool())
        .unwrap_or(true);
    cfg.onboarding_completed = v
        .get("onboardingCompleted")
        .and_then(|x| x.as_bool())
        .unwrap_or(false);
    cfg.log_level = v
        .get("logLevel")
        .and_then(|x| x.as_str())
        .unwrap_or("info")
        .to_string();
    cfg.ui_language = v
        .get("uiLanguage")
        .and_then(|x| x.as_str())
        .unwrap_or("en")
        .to_string();
    cfg.ensure_defaults();
    Ok(cfg)
}

fn map_rules(arr: &[Value]) -> Vec<ProxyRule> {
    arr.iter()
        .filter_map(|r| {
            let path = r.get("path")?.as_str()?.to_string();
            let kind = match r.get("kind").and_then(|x| x.as_str()).unwrap_or("executable") {
                "folder" | "Folder" => RuleKind::Folder,
                _ => RuleKind::Executable,
            };
            let enabled = r.get("enabled").and_then(|x| x.as_bool()).unwrap_or(true);
            let id = r
                .get("id")
                .and_then(|x| x.as_str())
                .map(str::to_string)
                .unwrap_or_else(|| uuid::Uuid::new_v4().simple().to_string());
            Some(ProxyRule {
                id,
                kind,
                path,
                enabled,
            })
        })
        .collect()
}

fn map_proxy(v: &Value) -> ProxySettings {
    let mut s = ProxySettings::default();
    if let Some(p) = v.get("protocol").and_then(|x| x.as_str()) {
        s.protocol = match p.to_ascii_lowercase().as_str() {
            "socks5" => ProxyProtocol::Socks5,
            "wireguard" => ProxyProtocol::WireGuard,
            "shadowsocks" => ProxyProtocol::Shadowsocks,
            "vmess" => ProxyProtocol::Vmess,
            "vless" => ProxyProtocol::Vless,
            "trojan" => ProxyProtocol::Trojan,
            _ => ProxyProtocol::Http,
        };
    }
    s.host = v.get("host").and_then(|x| x.as_str()).unwrap_or("").into();
    s.port = v.get("port").and_then(|x| x.as_u64()).unwrap_or(8080) as u16;
    s.username = v.get("username").and_then(|x| x.as_str()).unwrap_or("").into();
    s.password = v.get("password").and_then(|x| x.as_str()).unwrap_or("").into();
    s.wg_private_key = v
        .get("wgPrivateKey")
        .and_then(|x| x.as_str())
        .unwrap_or("")
        .into();
    s.wg_public_key = v
        .get("wgPublicKey")
        .and_then(|x| x.as_str())
        .unwrap_or("")
        .into();
    s.wg_preshared_key = v
        .get("wgPresharedKey")
        .and_then(|x| x.as_str())
        .unwrap_or("")
        .into();
    s.wg_local_address = v
        .get("wgLocalAddress")
        .and_then(|x| x.as_str())
        .unwrap_or("")
        .into();
    s.uuid = v.get("uuid").and_then(|x| x.as_str()).unwrap_or("").into();
    s.ss_method = v
        .get("ssMethod")
        .and_then(|x| x.as_str())
        .unwrap_or("aes-256-gcm")
        .into();
    s.sni = v.get("sni").and_then(|x| x.as_str()).unwrap_or("").into();
    s
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn legacy_v1_maps_flags() {
        let legacy = r#"{
            "proxy": { "protocol": "socks5", "host": "10.0.0.1", "port": 1080 },
            "proxyAllTraffic": true,
            "startWithWindows": true,
            "uiLanguage": "ru"
        }"#;
        let cfg = load_or_migrate(legacy).unwrap();
        assert_eq!(cfg.proxy.host, "10.0.0.1");
        assert!(cfg.proxy_all_traffic);
        assert!(cfg.start_with_os);
        assert_eq!(cfg.ui_language, "ru");
        assert_eq!(cfg.schema_version, CONFIG_SCHEMA_VERSION);
        let active = cfg.active_profile().expect("active profile");
        assert!(active.proxy_all_traffic);
        assert_eq!(active.proxy.host, "10.0.0.1");
    }

    #[test]
    fn v2_global_tunnel_promotes_into_active_profile() {
        let json = r#"{
            "schemaVersion": 2,
            "proxy": { "protocol": "socks5", "host": "1.2.3.4", "port": 1080 },
            "profiles": [{
                "id": "p1",
                "name": "Work",
                "proxy": { "protocol": "socks5", "host": "1.2.3.4", "port": 1080 }
            }],
            "activeProfileId": "p1",
            "rules": [{ "id": "r1", "kind": "executable", "path": "chrome.exe", "enabled": true }],
            "bypassHosts": ["localhost"],
            "proxyAllTraffic": false
        }"#;
        let cfg = load_or_migrate(json).unwrap();
        let active = cfg.active_profile().unwrap();
        assert_eq!(active.rules.len(), 1);
        assert_eq!(active.bypass_hosts, vec!["localhost".to_string()]);
        assert!(!active.proxy_all_traffic);
        assert_eq!(cfg.rules.len(), 1);
    }

    #[test]
    fn non_object_config_is_rejected() {
        for raw in ["null", "[]", "\"text\"", "1", "true", ""] {
            assert!(load_or_migrate(raw).is_err(), "{raw} should be rejected");
        }
    }
}
