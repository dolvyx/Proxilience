use std::fs;
use std::path::PathBuf;

use proxilience_core::migrate::load_or_migrate;
use proxilience_core::AppConfig;

pub fn config_dir() -> PathBuf {
    dirs::data_local_dir()
        .unwrap_or_else(|| PathBuf::from("."))
        .join("Proxilience")
}

pub fn config_path() -> PathBuf {
    config_dir().join("config.json")
}

pub fn load_config() -> anyhow::Result<AppConfig> {
    let path = config_path();
    if !path.exists() {
        // Try migrate from 1.6 roaming AppData path used by WPF
        let legacy = dirs::config_dir()
            .unwrap_or_else(|| PathBuf::from("."))
            .join("Proxilience")
            .join("config.json");
        if legacy.exists() {
            let json = fs::read_to_string(&legacy)?;
            let cfg = load_or_migrate(&json)?;
            save_config(&cfg)?;
            return Ok(cfg);
        }
        let cfg = AppConfig::default();
        save_config(&cfg)?;
        return Ok(cfg);
    }
    let json = fs::read_to_string(&path)?;
    Ok(load_or_migrate(&json)?)
}

pub fn save_config(cfg: &AppConfig) -> anyhow::Result<()> {
    let dir = config_dir();
    fs::create_dir_all(&dir)?;
    fs::write(config_path(), cfg.to_json_pretty()?)?;
    Ok(())
}
