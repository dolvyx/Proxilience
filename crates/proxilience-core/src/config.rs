use serde::{Deserialize, Serialize};
use uuid::Uuid;

use crate::protocol::ProxyProtocol;
use crate::CONFIG_SCHEMA_VERSION;

#[derive(Debug, Clone, Serialize, Deserialize, PartialEq, Eq)]
#[serde(rename_all = "camelCase")]
pub enum RuleKind {
    Executable,
    Folder,
}

impl Default for RuleKind {
    fn default() -> Self {
        Self::Executable
    }
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ProxySettings {
    pub protocol: ProxyProtocol,
    pub host: String,
    pub port: u16,
    #[serde(default)]
    pub username: String,
    #[serde(default)]
    pub password: String,
    #[serde(default)]
    pub tls_to_proxy: bool,
    #[serde(default = "default_http_port")]
    pub http_port: u16,
    #[serde(default = "default_socks_port")]
    pub socks_port: u16,
    // WireGuard
    #[serde(default)]
    pub wg_private_key: String,
    #[serde(default)]
    pub wg_public_key: String,
    #[serde(default)]
    pub wg_preshared_key: String,
    #[serde(default)]
    pub wg_local_address: String,
    #[serde(default)]
    pub wg_dns: String,
    #[serde(default = "default_wg_allowed")]
    pub wg_allowed_ips: String,
    #[serde(default = "default_wg_keepalive")]
    pub wg_keepalive: u32,
    // SS / VMess / VLESS / Trojan
    #[serde(default = "default_ss_method")]
    pub ss_method: String,
    #[serde(default)]
    pub uuid: String,
    #[serde(default)]
    pub alter_id: u32,
    #[serde(default = "default_security")]
    pub security: String,
    #[serde(default)]
    pub flow: String,
    #[serde(default = "default_network")]
    pub network: String,
    #[serde(default)]
    pub sni: String,
    #[serde(default = "default_true")]
    pub tls_enabled: bool,
}

fn default_http_port() -> u16 {
    63728
}
fn default_socks_port() -> u16 {
    63729
}
fn default_wg_allowed() -> String {
    "0.0.0.0/0, ::/0".into()
}
fn default_wg_keepalive() -> u32 {
    25
}
fn default_ss_method() -> String {
    "aes-256-gcm".into()
}
fn default_security() -> String {
    "auto".into()
}
fn default_network() -> String {
    "tcp".into()
}
fn default_true() -> bool {
    true
}

impl Default for ProxySettings {
    fn default() -> Self {
        Self {
            protocol: ProxyProtocol::Http,
            host: String::new(),
            port: 8080,
            username: String::new(),
            password: String::new(),
            tls_to_proxy: false,
            http_port: default_http_port(),
            socks_port: default_socks_port(),
            wg_private_key: String::new(),
            wg_public_key: String::new(),
            wg_preshared_key: String::new(),
            wg_local_address: String::new(),
            wg_dns: String::new(),
            wg_allowed_ips: default_wg_allowed(),
            wg_keepalive: default_wg_keepalive(),
            ss_method: default_ss_method(),
            uuid: String::new(),
            alter_id: 0,
            security: default_security(),
            flow: String::new(),
            network: default_network(),
            sni: String::new(),
            tls_enabled: true,
        }
    }
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ProxyProfile {
    pub id: String,
    pub name: String,
    pub proxy: ProxySettings,
}

impl ProxyProfile {
    pub fn new(name: impl Into<String>, proxy: ProxySettings) -> Self {
        Self {
            id: Uuid::new_v4().simple().to_string(),
            name: name.into(),
            proxy,
        }
    }
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ProxyRule {
    pub id: String,
    pub kind: RuleKind,
    pub path: String,
    #[serde(default = "default_true")]
    pub enabled: bool,
}

impl ProxyRule {
    pub fn new(kind: RuleKind, path: impl Into<String>) -> Self {
        Self {
            id: Uuid::new_v4().simple().to_string(),
            kind,
            path: path.into(),
            enabled: true,
        }
    }
}

pub type BypassEntry = String;

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppConfig {
    #[serde(default = "schema_v2")]
    pub schema_version: u32,
    #[serde(default = "app_version")]
    pub app_version: String,
    pub proxy: ProxySettings,
    #[serde(default)]
    pub profiles: Vec<ProxyProfile>,
    #[serde(default)]
    pub active_profile_id: Option<String>,
    #[serde(default)]
    pub rules: Vec<ProxyRule>,
    #[serde(default)]
    pub bypass_hosts: Vec<BypassEntry>,
    #[serde(default)]
    pub proxy_all_traffic: bool,
    #[serde(default = "default_true")]
    pub start_with_os: bool,
    /// Launch elevated. Windows TUN needs administrator rights.
    #[serde(default = "default_true")]
    pub start_elevated: bool,
    /// `system`, `light`, or `dark`. `system` follows the OS appearance.
    #[serde(default = "default_theme")]
    pub ui_theme: String,
    #[serde(default)]
    pub start_proxy_on_launch: bool,
    #[serde(default = "default_true")]
    pub minimize_to_tray: bool,
    #[serde(default = "default_true")]
    pub close_to_tray: bool,
    #[serde(default = "default_true")]
    pub auto_reconnect: bool,
    #[serde(default)]
    pub onboarding_completed: bool,
    #[serde(default = "default_log_level")]
    pub log_level: String,
    #[serde(default = "default_lang")]
    pub ui_language: String,
}

fn schema_v2() -> u32 {
    CONFIG_SCHEMA_VERSION
}
fn app_version() -> String {
    crate::APP_VERSION.into()
}
fn default_log_level() -> String {
    "info".into()
}
fn default_lang() -> String {
    "en".into()
}
fn default_theme() -> String {
    "system".into()
}

impl Default for AppConfig {
    fn default() -> Self {
        let proxy = ProxySettings::default();
        let profile = ProxyProfile::new("Default", proxy.clone());
        let id = profile.id.clone();
        Self {
            schema_version: CONFIG_SCHEMA_VERSION,
            app_version: crate::APP_VERSION.into(),
            proxy,
            active_profile_id: Some(id),
            profiles: vec![profile],
            rules: Vec::new(),
            bypass_hosts: Vec::new(),
            proxy_all_traffic: false,
            start_with_os: true,
            start_elevated: true,
            ui_theme: default_theme(),
            start_proxy_on_launch: false,
            minimize_to_tray: true,
            close_to_tray: true,
            auto_reconnect: true,
            onboarding_completed: false,
            log_level: default_log_level(),
            ui_language: default_lang(),
        }
    }
}

impl AppConfig {
    pub fn ensure_defaults(&mut self) {
        if self.profiles.is_empty() {
            let p = ProxyProfile::new("Default", self.proxy.clone());
            self.active_profile_id = Some(p.id.clone());
            self.profiles.push(p);
        }
        if self.active_profile_id.is_none() {
            self.active_profile_id = self.profiles.first().map(|p| p.id.clone());
        }
        self.schema_version = CONFIG_SCHEMA_VERSION;
        self.app_version = crate::APP_VERSION.into();
    }

    pub fn sync_proxy_from_active(&mut self) {
        if let Some(id) = &self.active_profile_id {
            if let Some(p) = self.profiles.iter().find(|p| &p.id == id) {
                self.proxy = p.proxy.clone();
            }
        }
    }

    pub fn sync_active_from_proxy(&mut self) {
        if let Some(id) = &self.active_profile_id {
            if let Some(p) = self.profiles.iter_mut().find(|p| p.id == *id) {
                p.proxy = self.proxy.clone();
            }
        }
    }

    pub fn to_json_pretty(&self) -> Result<String, serde_json::Error> {
        serde_json::to_string_pretty(self)
    }

    pub fn from_json(json: &str) -> Result<Self, serde_json::Error> {
        let mut cfg: Self = serde_json::from_str(json)?;
        cfg.ensure_defaults();
        Ok(cfg)
    }
}
