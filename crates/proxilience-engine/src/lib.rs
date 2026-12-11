//! sing-box config generation and process control.

pub mod builder;
pub mod runtime;
pub mod store;

pub use builder::build_singbox_config;
pub use runtime::{EngineError, EngineStatus, ProxyEngine};
pub use store::{config_dir, load_config, save_config};
