//! sing-box config generation and process control.

pub mod builder;
pub mod runtime;
pub mod store;
pub mod system_proxy;

pub use builder::{build_singbox_config, folder_process_regex};
pub use runtime::{EngineError, EngineStatus, ProxyEngine};
pub use store::{backup_corrupt_config, config_dir, config_path, load_config, save_config};
