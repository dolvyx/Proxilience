use std::path::PathBuf;
use std::process::Command;

use proxilience_core::{AppConfig, ProxyProtocol, ProxyRule, RuleKind};
use proxilience_engine::build_singbox_config;

fn engine_binaries() -> Vec<PathBuf> {
    let mut bins = Vec::new();
    if let Ok(path) = std::env::var("SING_BOX_BIN") {
        bins.push(PathBuf::from(path));
    }
    if let Some(local) = dirs_engine() {
        bins.push(local);
    }
    bins.into_iter().filter(|p| p.is_file()).collect()
}

fn dirs_engine() -> Option<PathBuf> {
    let base = std::env::var_os("LOCALAPPDATA")?;
    Some(PathBuf::from(base).join("Proxilience").join("engine").join("sing-box.exe"))
}

fn check_config(doc: &serde_json::Value) {
    let bins = engine_binaries();
    if bins.is_empty() {
        return;
    }
    let dir = tempfile_dir();
    let path = dir.join("config.json");
    std::fs::write(&path, serde_json::to_vec_pretty(doc).unwrap()).unwrap();
    for bin in bins {
        let output = Command::new(&bin)
            .args(["check", "-c"])
            .arg(&path)
            .output()
            .unwrap_or_else(|e| panic!("failed to run {}: {e}", bin.display()));
        assert!(
            output.status.success(),
            "{} check failed for {}\n{}\n{}",
            bin.display(),
            path.display(),
            String::from_utf8_lossy(&output.stdout),
            String::from_utf8_lossy(&output.stderr)
        );
    }
    let _ = std::fs::remove_dir_all(&dir);
}

fn tempfile_dir() -> PathBuf {
    use std::sync::atomic::{AtomicU64, Ordering};
    static NEXT: AtomicU64 = AtomicU64::new(0);
    let dir = std::env::temp_dir().join(format!(
        "proxilience-singbox-check-{}-{}",
        std::process::id(),
        NEXT.fetch_add(1, Ordering::Relaxed)
    ));
    std::fs::create_dir_all(&dir).unwrap();
    dir
}

#[test]
fn generated_http_config_matches_singbox_114_schema() {
    let mut cfg = AppConfig::default();
    cfg.proxy.host = "127.0.0.1".into();
    cfg.proxy.port = 8080;
    cfg.proxy_all_traffic = true;
    let doc = build_singbox_config(&cfg).unwrap();
    assert_eq!(doc["dns"]["servers"][0]["type"], "tcp");
    assert_eq!(doc["dns"]["final"], "remote");
    assert_eq!(doc["dns"]["servers"][0]["server"], "8.8.8.8");
    assert!(doc["dns"]["servers"][0].get("address").is_none());
    assert_eq!(doc["dns"]["servers"][1]["type"], "local");
    assert!(doc["inbounds"][0].get("sniff").is_none());
    assert!(doc["inbounds"][0].get("interface_name").is_none());
    assert_eq!(doc["inbounds"][0]["mtu"], 1500);
    assert_eq!(doc["inbounds"][0]["strict_route"], true);
    assert_eq!(doc["inbounds"][0]["dns_mode"], "hijack");
    assert_eq!(doc["inbounds"][0]["platform"]["http_proxy"]["enabled"], true);
    assert_eq!(doc["inbounds"][1]["type"], "mixed");
    assert_eq!(doc["dns"]["strategy"], "ipv4_only");
    assert_eq!(doc["route"]["default_domain_resolver"], "local");
    assert!(doc["route"]["rules"]
        .as_array()
        .unwrap()
        .iter()
        .any(|r| r["action"] == "sniff"));
    assert!(doc["route"]["rules"]
        .as_array()
        .unwrap()
        .iter()
        .any(|r| r["network"] == "udp" && r["outbound"] == "direct"));
    assert!(doc["outbounds"]
        .as_array()
        .unwrap()
        .iter()
        .all(|o| o["type"] != "block"));
    check_config(&doc);
}

#[test]
fn generated_bypass_and_local_inbounds_match_singbox_114_schema() {
    let mut cfg = AppConfig::default();
    cfg.proxy.host = "proxy.example.net".into();
    cfg.proxy.port = 8080;
    cfg.proxy_all_traffic = true;
    cfg.bypass_hosts = vec!["example.com".into(), "*.cdn.net".into(), "8.8.4.4".into()];
    let doc = build_singbox_config(&cfg).unwrap();
    let rules = doc["route"]["rules"].as_array().unwrap();
    assert!(rules.iter().any(|r| {
        r.get("domain_suffix")
            .and_then(|v| v.as_array())
            .map(|a| a.iter().any(|d| d == "example.com") && a.iter().any(|d| d == "cdn.net"))
            .unwrap_or(false)
    }));
    assert!(rules.iter().any(|r| {
        r.get("ip_cidr")
            .and_then(|v| v.as_array())
            .map(|a| a.iter().any(|c| c == "8.8.4.4/32"))
            .unwrap_or(false)
    }));
    assert_eq!(doc["inbounds"][1]["type"], "mixed");
    assert_eq!(doc["inbounds"][1]["listen"], "127.0.0.1");
    check_config(&doc);
}

#[test]
fn generated_wireguard_config_matches_singbox_114_schema() {
    let mut cfg = AppConfig::default();
    cfg.proxy.protocol = ProxyProtocol::WireGuard;
    cfg.proxy.host = "1.2.3.4".into();
    cfg.proxy.port = 51820;
    cfg.proxy.wg_private_key = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=".into();
    cfg.proxy.wg_public_key = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=".into();
    cfg.proxy.wg_local_address = "10.0.0.2/32".into();
    cfg.proxy.wg_allowed_ips = "0.0.0.0/0, ::/0".into();
    cfg.proxy_all_traffic = true;
    let doc = build_singbox_config(&cfg).unwrap();
    assert_eq!(doc["endpoints"][0]["peers"][0]["allowed_ips"][0], "0.0.0.0/0");
    check_config(&doc);
}

#[test]
fn generated_folder_rule_config_matches_singbox_114_schema() {
    let mut cfg = AppConfig::default();
    cfg.proxy.host = "127.0.0.1".into();
    cfg.proxy.port = 8080;
    cfg.proxy_all_traffic = false;
    cfg.rules.push(ProxyRule {
        id: "folder".into(),
        kind: RuleKind::Folder,
        path: r"C:\Users\anrus\AppData\Local\Programs\cursor".into(),
        enabled: true,
    });
    let doc = build_singbox_config(&cfg).unwrap();
    let pattern = doc["route"]["rules"]
        .as_array()
        .unwrap()
        .iter()
        .find_map(|r| r.get("process_path_regex"))
        .expect("folder regex")
        .as_array()
        .unwrap()[0]
        .as_str()
        .unwrap()
        .to_string();
    assert!(pattern.contains(r"[\\/]"));
    assert_eq!(doc["dns"]["final"], "local");
    check_config(&doc);
}
