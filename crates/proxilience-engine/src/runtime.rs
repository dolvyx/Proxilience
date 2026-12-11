use std::path::{Path, PathBuf};
use std::process::Stdio;
use std::sync::Arc;

use proxilience_core::AppConfig;
use serde::Serialize;
use thiserror::Error;
use tokio::io::{AsyncBufReadExt, BufReader};
use tokio::process::{Child, Command};
use tokio::sync::{Mutex, RwLock};

use crate::builder::build_singbox_config;
use crate::store::config_dir;

#[derive(Debug, Error)]
pub enum EngineError {
    #[error("{0}")]
    Message(String),
    #[error(transparent)]
    Io(#[from] std::io::Error),
    #[error(transparent)]
    Json(#[from] serde_json::Error),
    #[error(transparent)]
    Any(#[from] anyhow::Error),
}

#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct EngineStatus {
    pub running: bool,
    pub engine_path: String,
    pub config_path: String,
    pub version: String,
}

pub struct ProxyEngine {
    child: Arc<Mutex<Option<Child>>>,
    runtime_dir: PathBuf,
    log_lines: Arc<RwLock<Vec<String>>>,
}

impl Default for ProxyEngine {
    fn default() -> Self {
        Self::new()
    }
}

impl ProxyEngine {
    pub fn new() -> Self {
        let runtime_dir = config_dir().join("runtime");
        let _ = std::fs::create_dir_all(&runtime_dir);
        Self {
            child: Arc::new(Mutex::new(None)),
            runtime_dir,
            log_lines: Arc::new(RwLock::new(Vec::new())),
        }
    }

    pub fn engine_dir(&self) -> PathBuf {
        config_dir().join("engine")
    }

    pub fn executable_path(&self) -> PathBuf {
        let name = if cfg!(windows) {
            "sing-box.exe"
        } else {
            "sing-box"
        };
        self.engine_dir().join(name)
    }

    pub fn config_path(&self) -> PathBuf {
        self.runtime_dir.join("config.json")
    }

    pub async fn status(&self) -> EngineStatus {
        let running = {
            let mut guard = self.child.lock().await;
            if let Some(child) = guard.as_mut() {
                match child.try_wait() {
                    Ok(Some(_)) => {
                        *guard = None;
                        false
                    }
                    Ok(None) => true,
                    Err(_) => false,
                }
            } else {
                false
            }
        };
        EngineStatus {
            running,
            engine_path: self.executable_path().display().to_string(),
            config_path: self.config_path().display().to_string(),
            version: proxilience_core::APP_VERSION.into(),
        }
    }

    pub async fn ensure_engine(&self) -> Result<PathBuf, EngineError> {
        let exe = self.executable_path();
        if exe.exists() {
            return Ok(exe);
        }
        self.download_singbox().await?;
        if !exe.exists() {
            return Err(EngineError::Message(
                "sing-box missing after download".into(),
            ));
        }
        Ok(exe)
    }

    async fn download_singbox(&self) -> Result<(), EngineError> {
        let dir = self.engine_dir();
        std::fs::create_dir_all(&dir)?;
        let client = reqwest::Client::builder()
            .user_agent("Proxilience/2.0")
            .build()
            .map_err(|e| EngineError::Message(e.to_string()))?;
        let release: serde_json::Value = client
            .get("https://api.github.com/repos/SagerNet/sing-box/releases/latest")
            .send()
            .await
            .map_err(|e| EngineError::Message(e.to_string()))?
            .json()
            .await
            .map_err(|e| EngineError::Message(e.to_string()))?;
        let tag = release
            .get("tag_name")
            .and_then(|v| v.as_str())
            .unwrap_or("v1.11.0")
            .trim_start_matches('v');
        let asset_name = if cfg!(target_os = "windows") {
            format!("sing-box-{tag}-windows-amd64.zip")
        } else if cfg!(target_os = "macos") {
            if cfg!(target_arch = "aarch64") {
                format!("sing-box-{tag}-darwin-arm64.tar.gz")
            } else {
                format!("sing-box-{tag}-darwin-amd64.tar.gz")
            }
        } else {
            format!("sing-box-{tag}-linux-amd64.tar.gz")
        };
        let url = release["assets"]
            .as_array()
            .and_then(|arr| {
                arr.iter().find_map(|a| {
                    let name = a.get("name")?.as_str()?;
                    if name == asset_name {
                        a.get("browser_download_url")?.as_str()
                    } else {
                        None
                    }
                })
            })
            .ok_or_else(|| EngineError::Message(format!("asset not found: {asset_name}")))?;

        let bytes = client
            .get(url)
            .send()
            .await
            .map_err(|e| EngineError::Message(e.to_string()))?
            .bytes()
            .await
            .map_err(|e| EngineError::Message(e.to_string()))?;

        let tmp = dir.join("sing-box-download.bin");
        std::fs::write(&tmp, &bytes)?;

        if asset_name.ends_with(".zip") {
            extract_zip(&tmp, &dir)?;
        } else {
            // tar.gz — shell out for portability in MVP
            let status = std::process::Command::new("tar")
                .args(["-xzf", tmp.to_str().unwrap_or(""), "-C", dir.to_str().unwrap_or(".")])
                .status()?;
            if !status.success() {
                return Err(EngineError::Message("tar extract failed".into()));
            }
        }
        let _ = std::fs::remove_file(&tmp);

        // Flatten nested folder
        if let Ok(entries) = std::fs::read_dir(&dir) {
            for entry in entries.flatten() {
                let p = entry.path();
                if p.is_dir() {
                    let nested = p.join(if cfg!(windows) {
                        "sing-box.exe"
                    } else {
                        "sing-box"
                    });
                    if nested.exists() {
                        let dest = self.executable_path();
                        std::fs::copy(&nested, &dest)?;
                        #[cfg(unix)]
                        {
                            use std::os::unix::fs::PermissionsExt;
                            let mut perms = std::fs::metadata(&dest)?.permissions();
                            perms.set_mode(0o755);
                            std::fs::set_permissions(&dest, perms)?;
                        }
                    }
                    // wintun on windows
                    let wintun = p.join("wintun.dll");
                    if wintun.exists() {
                        let _ = std::fs::copy(&wintun, dir.join("wintun.dll"));
                    }
                }
            }
        }
        Ok(())
    }

    pub async fn start(&self, config: &AppConfig) -> Result<(), EngineError> {
        {
            let st = self.status().await;
            if st.running {
                return Err(EngineError::Message("already running".into()));
            }
        }
        let exe = self.ensure_engine().await?;
        let doc = build_singbox_config(config).map_err(EngineError::Message)?;
        let cfg_path = self.config_path();
        std::fs::write(&cfg_path, serde_json::to_vec_pretty(&doc)?)?;

        kill_orphan_singbox();

        let mut cmd = Command::new(&exe);
        cmd.arg("run")
            .arg("-c")
            .arg(&cfg_path)
            .arg("-D")
            .arg(self.engine_dir())
            .current_dir(self.engine_dir())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped())
            .kill_on_drop(true);

        let mut child = cmd.spawn()?;
        if let Some(stdout) = child.stdout.take() {
            let logs = self.log_lines.clone();
            tokio::spawn(async move {
                let mut lines = BufReader::new(stdout).lines();
                while let Ok(Some(line)) = lines.next_line().await {
                    let mut g = logs.write().await;
                    g.push(line);
                    let len = g.len();
                    if len > 500 {
                        g.drain(0..len - 400);
                    }
                }
            });
        }
        if let Some(stderr) = child.stderr.take() {
            let logs = self.log_lines.clone();
            tokio::spawn(async move {
                let mut lines = BufReader::new(stderr).lines();
                while let Ok(Some(line)) = lines.next_line().await {
                    let mut g = logs.write().await;
                    g.push(line);
                    let len = g.len();
                    if len > 500 {
                        g.drain(0..len - 400);
                    }
                }
            });
        }

        *self.child.lock().await = Some(child);
        tokio::time::sleep(std::time::Duration::from_millis(800)).await;
        let st = self.status().await;
        if !st.running {
            let tail = self.recent_logs(20).await.join("\n");
            return Err(EngineError::Message(format!(
                "sing-box exited early\n{tail}"
            )));
        }
        Ok(())
    }

    pub async fn stop(&self) -> Result<(), EngineError> {
        let mut guard = self.child.lock().await;
        if let Some(mut child) = guard.take() {
            let _ = child.kill().await;
            let _ = child.wait().await;
        }
        kill_orphan_singbox();
        Ok(())
    }

    pub async fn recent_logs(&self, n: usize) -> Vec<String> {
        let g = self.log_lines.read().await;
        g.iter().rev().take(n).cloned().collect::<Vec<_>>().into_iter().rev().collect()
    }
}

fn extract_zip(zip_path: &Path, dest: &Path) -> Result<(), EngineError> {
    let file = std::fs::File::open(zip_path)?;
    let mut archive = zip::ZipArchive::new(file).map_err(|e| EngineError::Message(e.to_string()))?;
    for i in 0..archive.len() {
        let mut file = archive
            .by_index(i)
            .map_err(|e| EngineError::Message(e.to_string()))?;
        let outpath = match file.enclosed_name() {
            Some(p) => dest.join(p),
            None => continue,
        };
        if file.name().ends_with('/') {
            std::fs::create_dir_all(&outpath)?;
        } else {
            if let Some(parent) = outpath.parent() {
                std::fs::create_dir_all(parent)?;
            }
            let mut outfile = std::fs::File::create(&outpath)?;
            std::io::copy(&mut file, &mut outfile)?;
        }
    }
    Ok(())
}

fn kill_orphan_singbox() {
    #[cfg(windows)]
    {
        let _ = std::process::Command::new("taskkill")
            .args(["/F", "/IM", "sing-box.exe"])
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .status();
    }
    #[cfg(not(windows))]
    {
        let _ = std::process::Command::new("pkill")
            .args(["-f", "sing-box"])
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .status();
    }
}
