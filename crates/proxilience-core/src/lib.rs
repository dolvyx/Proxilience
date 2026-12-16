//! Proxilience shared core — config schema v2+, profile-scoped tunnel, import.

pub mod config;
pub mod import;
pub mod migrate;
pub mod protocol;

pub use config::{AppConfig, BypassEntry, ProxyProfile, ProxyRule, ProxySettings, RuleKind};
pub use import::{import_text, ImportError, ImportResult};
pub use migrate::load_or_migrate;
pub use protocol::ProxyProtocol;

pub const APP_VERSION: &str = env!("CARGO_PKG_VERSION");
pub const CONFIG_SCHEMA_VERSION: u32 = 2;
