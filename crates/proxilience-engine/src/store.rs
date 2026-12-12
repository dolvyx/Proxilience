use std::fs;
use std::path::{Path, PathBuf};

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
    load_config_from(&config_path(), true)
}

/// Load a config file. Corrupt content is backed up and returned as an error.
/// The original file is left in place.
pub fn load_config_from(path: &Path, migrate_legacy: bool) -> anyhow::Result<AppConfig> {
    if !path.exists() {
        if migrate_legacy {
            let legacy = dirs::config_dir()
                .unwrap_or_else(|| PathBuf::from("."))
                .join("Proxilience")
                .join("config.json");
            if legacy.exists() {
                let json = fs::read_to_string(&legacy)?;
                let cfg = load_or_migrate(&json).map_err(|e| anyhow::anyhow!(e))?;
                save_config(&cfg)?;
                return Ok(cfg);
            }
        }
        let cfg = AppConfig::default();
        if path == config_path() {
            save_config(&cfg)?;
        }
        return Ok(cfg);
    }
    let json = fs::read_to_string(path)?;
    match load_or_migrate(&json) {
        Ok(cfg) => Ok(cfg),
        Err(err) => {
            let _ = backup_corrupt_config(path);
            Err(anyhow::anyhow!(
                "config is unreadable and was left unchanged: {err}"
            ))
        }
    }
}

pub fn backup_corrupt_config(path: &Path) -> std::io::Result<PathBuf> {
    let backup = path.with_extension("json.corrupt.bak");
    fs::copy(path, &backup)?;
    Ok(backup)
}

pub fn save_config(cfg: &AppConfig) -> anyhow::Result<()> {
    let dir = config_dir();
    fs::create_dir_all(&dir)?;
    fs::write(config_path(), cfg.to_json_pretty()?)?;
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn corrupt_config_is_backed_up_and_not_replaced() {
        let dir = tempfile::tempdir().unwrap();
        let path = dir.path().join("config.json");
        fs::write(&path, "{ this is not json").unwrap();
        let err = load_config_from(&path, false).unwrap_err();
        assert!(err.to_string().contains("unreadable"));
        assert_eq!(fs::read_to_string(&path).unwrap(), "{ this is not json");
        let backup = path.with_extension("json.corrupt.bak");
        assert_eq!(fs::read_to_string(backup).unwrap(), "{ this is not json");
    }

    #[test]
    fn bom_prefixed_config_loads() {
        let dir = tempfile::tempdir().unwrap();
        let path = dir.path().join("config.json");
        let cfg = AppConfig::default();
        fs::write(&path, format!("\u{feff}{}", cfg.to_json_pretty().unwrap())).unwrap();
        let loaded = load_config_from(&path, false).unwrap();
        assert_eq!(loaded.schema_version, 2);
    }
}
