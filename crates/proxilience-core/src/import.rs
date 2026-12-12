use std::collections::HashMap;

use base64::{engine::general_purpose, Engine as _};
use thiserror::Error;
use url::Url;

use crate::config::ProxySettings;
use crate::protocol::ProxyProtocol;

#[derive(Debug, Error)]
pub enum ImportError {
    #[error("clipboard / text is empty")]
    Empty,
    #[error("unsupported proxy format")]
    Unsupported,
    #[error("invalid endpoint: {0}")]
    Invalid(String),
    #[error("parse error: {0}")]
    Parse(String),
}

#[derive(Debug, Clone)]
pub struct ImportResult {
    pub settings: ProxySettings,
    pub summary: String,
}

pub fn import_text(raw: &str) -> Result<ImportResult, ImportError> {
    let text = raw.trim();
    if text.is_empty() {
        return Err(ImportError::Empty);
    }

    if text.contains("[Interface]") && text.contains("[Peer]") {
        return import_wireguard_conf(text);
    }

    if text.contains("proxies:") && (text.contains("type:") || text.contains("- {")) {
        return import_clash_yaml(text);
    }

    let line = first_meaningful_line(text);
    let lower = line.to_ascii_lowercase();
    if lower.starts_with("ss://") {
        return import_shadowsocks_uri(&line);
    }
    if lower.starts_with("vmess://") {
        return import_vmess_uri(&line);
    }
    if lower.starts_with("vless://") {
        return import_vless_uri(&line);
    }
    if lower.starts_with("trojan://") {
        return import_trojan_uri(&line);
    }
    if lower.starts_with("http://")
        || lower.starts_with("https://")
        || lower.starts_with("socks://")
        || lower.starts_with("socks5://")
        || looks_like_endpoint(&line)
    {
        return import_http_socks(&line);
    }

    Err(ImportError::Unsupported)
}

fn first_meaningful_line(text: &str) -> String {
    text.lines()
        .map(str::trim)
        .find(|l| !l.is_empty() && !l.starts_with('#'))
        .unwrap_or(text)
        .to_string()
}

fn looks_like_endpoint(line: &str) -> bool {
    line.contains(':') && !line.contains(' ')
}

fn import_http_socks(line: &str) -> Result<ImportResult, ImportError> {
    let mut settings = ProxySettings::default();
    let lower = line.to_ascii_lowercase();
    if lower.starts_with("socks5://") || lower.starts_with("socks://") {
        settings.protocol = ProxyProtocol::Socks5;
    } else {
        settings.protocol = ProxyProtocol::Http;
    }
    normalize_endpoint(&mut settings, line)?;
    if line.to_ascii_lowercase().starts_with("https://") {
        settings.tls_to_proxy = true;
    }
    let summary = format!("{} {}:{}", settings.protocol, settings.host, settings.port);
    Ok(ImportResult { settings, summary })
}

fn normalize_endpoint(settings: &mut ProxySettings, raw: &str) -> Result<(), ImportError> {
    let trimmed = raw.trim();
    let with_scheme = if trimmed.contains("://") {
        trimmed.to_string()
    } else {
        let scheme = match settings.protocol {
            ProxyProtocol::Socks5 => "socks5",
            _ => "http",
        };
        format!("{scheme}://{trimmed}")
    };

    let url = Url::parse(&with_scheme).map_err(|e| ImportError::Invalid(e.to_string()))?;
    let host = url
        .host_str()
        .ok_or_else(|| ImportError::Invalid("missing host".into()))?
        .to_string();
    let port = match url.port() {
        Some(port) => port,
        None => url.port_or_known_default().unwrap_or(match settings.protocol {
            ProxyProtocol::Socks5 => 1080,
            _ => 8080,
        }),
    };
    let user = url.username();
    if !user.is_empty() {
        settings.username = urlencoding_decode(user);
    }
    if let Some(pass) = url.password() {
        settings.password = urlencoding_decode(pass);
    }
    settings.host = host;
    settings.port = port;
    if settings.host.is_empty() || settings.port == 0 {
        return Err(ImportError::Invalid("host/port required".into()));
    }
    Ok(())
}

fn urlencoding_decode(s: &str) -> String {
    percent_encoding_decode(s)
}

fn percent_encoding_decode(s: &str) -> String {
    let bytes = s.as_bytes();
    let mut out = Vec::with_capacity(bytes.len());
    let mut i = 0;
    while i < bytes.len() {
        if bytes[i] == b'%' && i + 2 < bytes.len() {
            if let (Some(h), Some(l)) = (from_hex(bytes[i + 1]), from_hex(bytes[i + 2])) {
                out.push((h << 4) | l);
                i += 3;
                continue;
            }
        }
        out.push(bytes[i]);
        i += 1;
    }
    String::from_utf8_lossy(&out).into_owned()
}

fn from_hex(b: u8) -> Option<u8> {
    match b {
        b'0'..=b'9' => Some(b - b'0'),
        b'a'..=b'f' => Some(b - b'a' + 10),
        b'A'..=b'F' => Some(b - b'A' + 10),
        _ => None,
    }
}

fn import_wireguard_conf(text: &str) -> Result<ImportResult, ImportError> {
    let map = parse_ini_sections(text);
    let iface = map.get("Interface").cloned().unwrap_or_default();
    let peer = map.get("Peer").cloned().unwrap_or_default();

    let priv_key = iface
        .get("PrivateKey")
        .cloned()
        .filter(|s| !s.is_empty())
        .ok_or_else(|| ImportError::Invalid("WireGuard PrivateKey missing".into()))?;
    let pub_key = peer
        .get("PublicKey")
        .cloned()
        .filter(|s| !s.is_empty())
        .ok_or_else(|| ImportError::Invalid("WireGuard PublicKey missing".into()))?;
    let endpoint = peer
        .get("Endpoint")
        .cloned()
        .ok_or_else(|| ImportError::Invalid("WireGuard Endpoint missing".into()))?;

    let (host, port) = split_host_port(&endpoint)?;
    let mut settings = ProxySettings {
        protocol: ProxyProtocol::WireGuard,
        host,
        port,
        wg_private_key: priv_key,
        wg_public_key: pub_key,
        wg_preshared_key: peer.get("PresharedKey").cloned().unwrap_or_default(),
        wg_local_address: iface.get("Address").cloned().unwrap_or_default(),
        wg_dns: iface.get("DNS").cloned().unwrap_or_default(),
        wg_allowed_ips: peer
            .get("AllowedIPs")
            .cloned()
            .unwrap_or_else(|| "0.0.0.0/0, ::/0".into()),
        ..ProxySettings::default()
    };
    if let Some(ka) = peer.get("PersistentKeepalive") {
        if let Ok(v) = ka.parse() {
            settings.wg_keepalive = v;
        }
    }

    let summary = format!("WireGuard {}:{}", settings.host, settings.port);
    Ok(ImportResult { settings, summary })
}

fn split_host_port(endpoint: &str) -> Result<(String, u16), ImportError> {
    if let Some((h, p)) = endpoint.rsplit_once(':') {
        let port: u16 = p
            .parse()
            .map_err(|_| ImportError::Invalid(format!("bad endpoint port: {endpoint}")))?;
        let host = h.trim_matches(|c| c == '[' || c == ']').to_string();
        Ok((host, port))
    } else {
        Err(ImportError::Invalid(format!("bad endpoint: {endpoint}")))
    }
}

fn parse_ini_sections(text: &str) -> HashMap<String, HashMap<String, String>> {
    let mut out: HashMap<String, HashMap<String, String>> = HashMap::new();
    let mut current = String::new();
    for line in text.lines() {
        let line = line.trim();
        if line.is_empty() || line.starts_with('#') {
            continue;
        }
        if line.starts_with('[') && line.ends_with(']') {
            current = line[1..line.len() - 1].to_string();
            out.entry(current.clone()).or_default();
            continue;
        }
        if let Some((k, v)) = line.split_once('=') {
            if let Some(section) = out.get_mut(&current) {
                section.insert(k.trim().to_string(), v.trim().to_string());
            }
        }
    }
    out
}

fn import_shadowsocks_uri(uri: &str) -> Result<ImportResult, ImportError> {
    // ss://METHOD:PASSWORD@HOST:PORT or ss://base64
    let rest = uri.trim_start_matches(|c: char| !c.is_ascii_alphanumeric());
    let without = rest
        .strip_prefix("ss://")
        .or_else(|| rest.strip_prefix("SS://"))
        .unwrap_or(rest);
    let (main, _tag) = without.split_once('#').unwrap_or((without, ""));
    let decoded = if main.contains('@') {
        main.to_string()
    } else {
        let pad = match main.len() % 4 {
            2 => "==",
            3 => "=",
            _ => "",
        };
        let raw = general_purpose::STANDARD
            .decode(format!("{main}{pad}"))
            .or_else(|_| general_purpose::URL_SAFE_NO_PAD.decode(main.as_bytes()))
            .map_err(|e| ImportError::Parse(e.to_string()))?;
        String::from_utf8(raw).map_err(|e| ImportError::Parse(e.to_string()))?
    };

    let url = Url::parse(&format!("ss://{decoded}"))
        .or_else(|_| Url::parse(&format!("ss://{main}")))
        .map_err(|e| ImportError::Parse(e.to_string()))?;

    let mut settings = ProxySettings {
        protocol: ProxyProtocol::Shadowsocks,
        host: url.host_str().unwrap_or("").into(),
        port: url.port().unwrap_or(8388),
        password: url.password().unwrap_or("").into(),
        ss_method: url.username().to_string(),
        ..ProxySettings::default()
    };
    if settings.ss_method.contains(':') {
        // METHOD:PASSWORD in userinfo without standard split
        if let Some((method, pass)) = url.username().split_once(':') {
            settings.ss_method = method.into();
            settings.password = pass.into();
        }
    }
    if settings.host.is_empty() {
        return Err(ImportError::Invalid("ss host missing".into()));
    }
    let summary = format!("Shadowsocks {}:{}", settings.host, settings.port);
    Ok(ImportResult { settings, summary })
}

fn import_vmess_uri(uri: &str) -> Result<ImportResult, ImportError> {
    let b64 = uri
        .trim()
        .trim_start_matches("vmess://")
        .trim_start_matches("VMESS://");
    let pad = match b64.len() % 4 {
        2 => "==",
        3 => "=",
        _ => "",
    };
    let raw = general_purpose::STANDARD
        .decode(format!("{b64}{pad}"))
        .map_err(|e| ImportError::Parse(e.to_string()))?;
    let json: serde_json::Value =
        serde_json::from_slice(&raw).map_err(|e| ImportError::Parse(e.to_string()))?;
    let host = json
        .get("add")
        .and_then(|v| v.as_str())
        .unwrap_or("")
        .to_string();
    let port = json
        .get("port")
        .and_then(|v| v.as_u64().or_else(|| v.as_str().and_then(|s| s.parse().ok())))
        .unwrap_or(443) as u16;
    let uuid = json
        .get("id")
        .and_then(|v| v.as_str())
        .unwrap_or("")
        .to_string();
    let settings = ProxySettings {
        protocol: ProxyProtocol::Vmess,
        host: host.clone(),
        port,
        uuid,
        alter_id: json.get("aid").and_then(|v| v.as_u64()).unwrap_or(0) as u32,
        security: json
            .get("scy")
            .and_then(|v| v.as_str())
            .unwrap_or("auto")
            .into(),
        network: json
            .get("net")
            .and_then(|v| v.as_str())
            .unwrap_or("tcp")
            .into(),
        sni: json
            .get("sni")
            .or_else(|| json.get("host"))
            .and_then(|v| v.as_str())
            .unwrap_or("")
            .into(),
        tls_enabled: json
            .get("tls")
            .and_then(|v| v.as_str())
            .map(|s| s.eq_ignore_ascii_case("tls"))
            .unwrap_or(true),
        ..ProxySettings::default()
    };
    if host.is_empty() {
        return Err(ImportError::Invalid("vmess host missing".into()));
    }
    Ok(ImportResult {
        settings,
        summary: format!("VMess {host}:{port}"),
    })
}

fn import_vless_uri(uri: &str) -> Result<ImportResult, ImportError> {
    let url = Url::parse(uri).map_err(|e| ImportError::Parse(e.to_string()))?;
    let host = url.host_str().unwrap_or("").to_string();
    let port = url.port().unwrap_or(443);
    let uuid = percent_encoding_decode(url.username());
    let mut settings = ProxySettings {
        protocol: ProxyProtocol::Vless,
        host: host.clone(),
        port,
        uuid,
        flow: url.query_pairs().find(|(k, _)| k == "flow").map(|(_, v)| v.into_owned()).unwrap_or_default(),
        security: url
            .query_pairs()
            .find(|(k, _)| k == "security")
            .map(|(_, v)| v.into_owned())
            .unwrap_or_else(|| "tls".into()),
        network: url
            .query_pairs()
            .find(|(k, _)| k == "type")
            .map(|(_, v)| v.into_owned())
            .unwrap_or_else(|| "tcp".into()),
        sni: url
            .query_pairs()
            .find(|(k, _)| k == "sni")
            .map(|(_, v)| v.into_owned())
            .unwrap_or_default(),
        tls_enabled: true,
        ..ProxySettings::default()
    };
    settings.tls_enabled = settings.security.eq_ignore_ascii_case("tls")
        || settings.security.eq_ignore_ascii_case("reality");
    if host.is_empty() {
        return Err(ImportError::Invalid("vless host missing".into()));
    }
    Ok(ImportResult {
        settings,
        summary: format!("VLESS {host}:{port}"),
    })
}

fn import_trojan_uri(uri: &str) -> Result<ImportResult, ImportError> {
    let url = Url::parse(uri).map_err(|e| ImportError::Parse(e.to_string()))?;
    let host = url.host_str().unwrap_or("").to_string();
    let port = url.port().unwrap_or(443);
    let password = url.username().to_string();
    let settings = ProxySettings {
        protocol: ProxyProtocol::Trojan,
        host: host.clone(),
        port,
        password: percent_encoding_decode(&password),
        sni: url
            .query_pairs()
            .find(|(k, _)| k == "sni")
            .map(|(_, v)| v.into_owned())
            .unwrap_or_else(|| host.clone()),
        tls_enabled: true,
        ..ProxySettings::default()
    };
    if host.is_empty() {
        return Err(ImportError::Invalid("trojan host missing".into()));
    }
    Ok(ImportResult {
        settings,
        summary: format!("Trojan {host}:{port}"),
    })
}

fn import_clash_yaml(text: &str) -> Result<ImportResult, ImportError> {
    // Minimal first-proxy extractor without full YAML crate — enough for `- { name:.., type:..}`
    for line in text.lines() {
        let l = line.trim();
        if !(l.starts_with('-') && l.contains("type:")) {
            continue;
        }
        let fields = parse_clash_inline(l.trim_start_matches('-').trim());
        if let Some(r) = clash_fields_to_settings(&fields) {
            return Ok(r);
        }
    }
    Err(ImportError::Unsupported)
}

fn parse_clash_inline(s: &str) -> HashMap<String, String> {
    let mut map = HashMap::new();
    let body = s.trim().trim_start_matches('{').trim_end_matches('}');
    for part in body.split(',') {
        if let Some((k, v)) = part.split_once(':') {
            map.insert(
                k.trim().to_string(),
                v.trim().trim_matches('"').trim_matches('\'').to_string(),
            );
        }
    }
    map
}

fn clash_fields_to_settings(f: &HashMap<String, String>) -> Option<ImportResult> {
    let ty = f.get("type")?.to_ascii_lowercase();
    let host = f.get("server")?.clone();
    let port: u16 = f.get("port")?.parse().ok()?;
    let settings = match ty.as_str() {
        "ss" | "shadowsocks" => ProxySettings {
            protocol: ProxyProtocol::Shadowsocks,
            host: host.clone(),
            port,
            password: f.get("password").cloned().unwrap_or_default(),
            ss_method: f.get("cipher").cloned().unwrap_or_else(|| "aes-256-gcm".into()),
            ..ProxySettings::default()
        },
        "socks5" | "socks" => ProxySettings {
            protocol: ProxyProtocol::Socks5,
            host: host.clone(),
            port,
            username: f.get("username").cloned().unwrap_or_default(),
            password: f.get("password").cloned().unwrap_or_default(),
            ..ProxySettings::default()
        },
        "http" | "https" => ProxySettings {
            protocol: ProxyProtocol::Http,
            host: host.clone(),
            port,
            username: f.get("username").cloned().unwrap_or_default(),
            password: f.get("password").cloned().unwrap_or_default(),
            tls_to_proxy: ty == "https",
            ..ProxySettings::default()
        },
        "trojan" => ProxySettings {
            protocol: ProxyProtocol::Trojan,
            host: host.clone(),
            port,
            password: f.get("password").cloned().unwrap_or_default(),
            sni: f.get("sni").cloned().unwrap_or_else(|| host.clone()),
            ..ProxySettings::default()
        },
        "vmess" => ProxySettings {
            protocol: ProxyProtocol::Vmess,
            host: host.clone(),
            port,
            uuid: f.get("uuid").cloned().unwrap_or_default(),
            alter_id: f.get("alterId").and_then(|s| s.parse().ok()).unwrap_or(0),
            ..ProxySettings::default()
        },
        "vless" => ProxySettings {
            protocol: ProxyProtocol::Vless,
            host: host.clone(),
            port,
            uuid: f.get("uuid").cloned().unwrap_or_default(),
            ..ProxySettings::default()
        },
        "wireguard" | "wg" => ProxySettings {
            protocol: ProxyProtocol::WireGuard,
            host: host.clone(),
            port,
            wg_private_key: f.get("private-key").or_else(|| f.get("private_key")).cloned().unwrap_or_default(),
            wg_public_key: f.get("public-key").or_else(|| f.get("public_key")).cloned().unwrap_or_default(),
            ..ProxySettings::default()
        },
        _ => return None,
    };
    Some(ImportResult {
        summary: format!("{ty} {host}:{port}"),
        settings,
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn scheme_default_ports_are_kept() {
        let http = import_text("http://example.com:80").unwrap();
        assert_eq!(http.settings.port, 80);
        assert!(!http.settings.tls_to_proxy);
        let https = import_text("https://example.com:443").unwrap();
        assert_eq!(https.settings.protocol, ProxyProtocol::Http);
        assert_eq!(https.settings.port, 443);
        assert!(https.settings.tls_to_proxy);
        let https_custom = import_text("https://example.com:8443").unwrap();
        assert_eq!(https_custom.settings.port, 8443);
        assert!(https_custom.settings.tls_to_proxy);
    }

    #[test]
    fn socks_uri() {
        let r = import_text("socks5://127.0.0.1:1080").unwrap();
        assert_eq!(r.settings.protocol, ProxyProtocol::Socks5);
        assert_eq!(r.settings.port, 1080);
    }

    #[test]
    fn wg_conf() {
        let conf = r#"
[Interface]
PrivateKey = AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAEE=
Address = 10.0.0.2/32
DNS = 1.1.1.1

[Peer]
PublicKey = BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBEE=
Endpoint = 1.2.3.4:51820
AllowedIPs = 0.0.0.0/0
"#;
        let r = import_text(conf).unwrap();
        assert_eq!(r.settings.protocol, ProxyProtocol::WireGuard);
        assert_eq!(r.settings.host, "1.2.3.4");
        assert_eq!(r.settings.port, 51820);
    }
}
