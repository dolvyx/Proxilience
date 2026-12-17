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
    /// Process/folder routing for this profile (used when not proxying all traffic).
    #[serde(default)]
    pub rules: Vec<ProxyRule>,
    /// Domains / CIDRs that stay direct for this profile.
    #[serde(default)]
    pub bypass_hosts: Vec<BypassEntry>,
    /// When true, all traffic uses the proxy; otherwise only matching rules.
    #[serde(default)]
    pub proxy_all_traffic: bool,
}

impl ProxyProfile {
    pub fn new(name: impl Into<String>, proxy: ProxySettings) -> Self {
        Self {
            id: Uuid::new_v4().simple().to_string(),
            name: name.into(),
            proxy,
            rules: Vec::new(),
            bypass_hosts: Vec::new(),
            // Match mobile + Windscribe-style default: paste a proxy and Start
            // should capture traffic without hunting for a checkbox first.
            proxy_all_traffic: true,
        }
    }

    pub fn has_tunnel_settings(&self) -> bool {
        self.proxy_all_traffic || !self.rules.is_empty() || !self.bypass_hosts.is_empty()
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
            proxy_all_traffic: true,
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
            let mut p = ProxyProfile::new("Default", self.proxy.clone());
            p.rules = self.rules.clone();
            p.bypass_hosts = self.bypass_hosts.clone();
            p.proxy_all_traffic = self.proxy_all_traffic;
            self.active_profile_id = Some(p.id.clone());
            self.profiles.push(p);
        }
        if self.active_profile_id.is_none()
            || !self
                .profiles
                .iter()
                .any(|p| Some(&p.id) == self.active_profile_id.as_ref())
        {
            self.active_profile_id = self.profiles.first().map(|p| p.id.clone());
        }
        // Legacy globals → profiles first, then push any live root edits onto the
        // active profile, then re-project mirrors so runtime always matches active.
        self.promote_global_tunnel_into_profiles();
        self.sync_active_from_root();
        self.sync_from_active();
        self.schema_version = CONFIG_SCHEMA_VERSION;
        self.app_version = crate::APP_VERSION.into();
    }

    /// Lift legacy root-level tunnel settings into profiles that do not yet own them.
    pub fn promote_global_tunnel_into_profiles(&mut self) {
        let any_profile_has_tunnel = self.profiles.iter().any(ProxyProfile::has_tunnel_settings);
        let root_has_tunnel =
            self.proxy_all_traffic || !self.rules.is_empty() || !self.bypass_hosts.is_empty();
        if any_profile_has_tunnel || !root_has_tunnel {
            return;
        }
        for profile in &mut self.profiles {
            profile.rules = self.rules.clone();
            profile.bypass_hosts = self.bypass_hosts.clone();
            profile.proxy_all_traffic = self.proxy_all_traffic;
        }
    }

    /// Project the active profile's proxy + tunnel settings onto the root mirrors.
    pub fn sync_from_active(&mut self) {
        let Some(id) = self.active_profile_id.clone() else {
            return;
        };
        let Some(profile) = self.profiles.iter().find(|p| p.id == id).cloned() else {
            return;
        };
        self.proxy = profile.proxy;
        self.rules = profile.rules;
        self.bypass_hosts = profile.bypass_hosts;
        self.proxy_all_traffic = profile.proxy_all_traffic;
    }

    /// Write root mirrors back onto the active profile.
    pub fn sync_active_from_root(&mut self) {
        let Some(id) = self.active_profile_id.clone() else {
            return;
        };
        if let Some(profile) = self.profiles.iter_mut().find(|p| p.id == id) {
            profile.proxy = self.proxy.clone();
            profile.rules = self.rules.clone();
            profile.bypass_hosts = self.bypass_hosts.clone();
            profile.proxy_all_traffic = self.proxy_all_traffic;
        }
    }

    /// Backward-compatible alias used by desktop IPC.
    pub fn sync_proxy_from_active(&mut self) {
        self.sync_from_active();
    }

    /// Backward-compatible alias used by desktop IPC.
    pub fn sync_active_from_proxy(&mut self) {
        self.sync_active_from_root();
    }

    pub fn active_profile(&self) -> Option<&ProxyProfile> {
        let id = self.active_profile_id.as_ref()?;
        self.profiles.iter().find(|p| &p.id == id)
    }

    pub fn active_profile_mut(&mut self) -> Option<&mut ProxyProfile> {
        let id = self.active_profile_id.clone()?;
        self.profiles.iter_mut().find(|p| p.id == id)
    }

    /// Ensure runtime mirrors match the active profile before engine start / config build.
    pub fn prepare_runtime(&mut self) {
        self.ensure_defaults();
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
