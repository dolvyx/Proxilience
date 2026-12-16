use proxilience_core::import::import_text;
use proxilience_core::migrate::load_or_migrate;
use proxilience_core::ProxyProtocol;

#[test]
fn import_socks5_endpoint() {
    let r = import_text("socks5://127.0.0.1:1080").unwrap();
    assert_eq!(r.settings.protocol, ProxyProtocol::Socks5);
    assert_eq!(r.settings.host, "127.0.0.1");
    assert_eq!(r.settings.port, 1080);
}

#[test]
fn import_http_with_auth() {
    let r = import_text("http://user:pass@example.com:8080").unwrap();
    assert_eq!(r.settings.protocol, ProxyProtocol::Http);
    assert_eq!(r.settings.host, "example.com");
    assert_eq!(r.settings.port, 8080);
    assert_eq!(r.settings.username, "user");
    assert_eq!(r.settings.password, "pass");
}

#[test]
fn migrate_legacy_1_6_json() {
    let json = r#"{
      "proxy": { "protocol": "socks5", "host": "10.0.0.1", "port": 9050 },
      "profiles": [],
      "rules": [{ "id": "a", "kind": "executable", "path": "chrome.exe", "enabled": true }],
      "bypassHosts": ["localhost"],
      "proxyAllTraffic": true,
      "startWithWindows": true,
      "uiLanguage": "ru"
    }"#;
    let cfg = load_or_migrate(json).unwrap();
    assert_eq!(cfg.schema_version, 2);
    assert_eq!(cfg.proxy.protocol, ProxyProtocol::Socks5);
    assert_eq!(cfg.proxy.host, "10.0.0.1");
    assert!(cfg.proxy_all_traffic);
    assert!(cfg.start_with_os);
    assert_eq!(cfg.ui_language, "ru");
    assert_eq!(cfg.rules.len(), 1);
    assert_eq!(cfg.bypass_hosts, vec!["localhost".to_string()]);
    let active = cfg.active_profile().expect("active profile");
    assert_eq!(active.rules.len(), 1);
    assert_eq!(active.bypass_hosts, vec!["localhost".to_string()]);
    assert!(active.proxy_all_traffic);
}

#[test]
fn v2_roundtrip() {
    let cfg = proxilience_core::AppConfig::default();
    let json = cfg.to_json_pretty().unwrap();
    let again = load_or_migrate(&json).unwrap();
    assert_eq!(again.schema_version, 2);
    assert!(!again.profiles.is_empty());
}
