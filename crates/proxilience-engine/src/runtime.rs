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
use crate::system_proxy;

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
    owned_pid: Arc<Mutex<Option<u32>>>,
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
            owned_pid: Arc::new(Mutex::new(None)),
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
            .user_agent("Proxilience/5.0")
            .build()
            .map_err(|e| EngineError::Message(e.to_string()))?;
        // Pin the stable 1.14 line used by the builder (dns_mode, endpoints).
        // GitHub "latest" currently points at 1.15 betas and would break check/run.
        const PINNED_TAG: &str = "1.14.9";
        let release: serde_json::Value = client
            .get(format!(
                "https://api.github.com/repos/SagerNet/sing-box/releases/tags/v{PINNED_TAG}"
            ))
            .send()
            .await
            .map_err(|e| EngineError::Message(e.to_string()))?
            .json()
            .await
            .map_err(|e| EngineError::Message(e.to_string()))?;
        let tag = release
            .get("tag_name")
            .and_then(|v| v.as_str())
            .unwrap_or(PINNED_TAG)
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
        // Drop a stale system proxy from a previous crashed session before we
        // claim the mixed inbound again.
        system_proxy::restore(&self.runtime_dir);
        let exe = self.ensure_engine().await?;
        let doc = build_singbox_config(config).map_err(EngineError::Message)?;
        let cfg_path = self.config_path();
        std::fs::write(&cfg_path, serde_json::to_vec_pretty(&doc)?)?;

        self.stop_owned_leftover().await;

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

        let pid = child.id();
        *self.owned_pid.lock().await = pid;
        if let Some(pid) = pid {
            let _ = std::fs::write(self.pid_path(), pid.to_string());
        }
        *self.child.lock().await = Some(child);
        tokio::time::sleep(std::time::Duration::from_millis(800)).await;
        let st = self.status().await;
        if !st.running {
            self.clear_ownership().await;
            system_proxy::restore(&self.runtime_dir);
            let tail = self.recent_logs(20).await.join("\n");
            return Err(EngineError::Message(format!(
                "sing-box exited early\n{tail}"
            )));
        }
        // Raw sing-box.exe does not apply tun.platform.http_proxy — set WinINET
        // ourselves so browsers/apps that only follow the system proxy still work.
        // Process-rule mode stays off so unrelated apps are not forced through mixed.
        let enabled_rules = config
            .rules
            .iter()
            .filter(|r| r.enabled && !r.path.trim().is_empty())
            .count();
        let global = config.proxy_all_traffic || enabled_rules == 0;
        if global {
            if let Err(err) = system_proxy::apply_loopback_http_proxy(
                &self.runtime_dir,
                config.proxy.http_port,
                &config.bypass_hosts,
            ) {
                let _ = self.stop().await;
                return Err(EngineError::Message(format!(
                    "system proxy apply failed: {err}"
                )));
            }
        }
        Ok(())
    }

    pub async fn stop(&self) -> Result<(), EngineError> {
        let mut guard = self.child.lock().await;
        let owned = *self.owned_pid.lock().await;
        if let Some(mut child) = guard.take() {
            let pid = child.id().or(owned);
            let _ = child.kill().await;
            let _ = child.wait().await;
            if let Some(pid) = pid {
                stop_owned_pid(pid, &self.executable_path());
            }
        } else if let Some(pid) = owned {
            stop_owned_pid(pid, &self.executable_path());
        }
        drop(guard);
        self.clear_ownership().await;
        system_proxy::restore(&self.runtime_dir);
        Ok(())
    }

    fn pid_path(&self) -> PathBuf {
        self.runtime_dir.join("engine.pid")
    }

    async fn clear_ownership(&self) {
        *self.owned_pid.lock().await = None;
        let _ = std::fs::remove_file(self.pid_path());
    }

    async fn stop_owned_leftover(&self) {
        let Ok(text) = std::fs::read_to_string(self.pid_path()) else {
            // Still drop an in-memory pid from a failed prior start.
            *self.owned_pid.lock().await = None;
            return;
        };
        let Ok(pid) = text.trim().parse::<u32>() else {
            self.clear_ownership().await;
            return;
        };
        // Always attempt stop: a previous early-exit left owned_pid == pid and
        // used to skip cleanup, stranding Wintun / the pid file.
        stop_owned_pid(pid, &self.executable_path());
        self.clear_ownership().await;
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

/// Stop one process previously started by this engine, and only when its image path matches.
fn stop_owned_pid(pid: u32, expected_exe: &Path) {
    if pid == 0 || pid == std::process::id() {
        return;
    }
    let Some(actual) = process_image_path(pid) else {
        return;
    };
    if !same_executable(&actual, expected_exe) {
        return;
    }
    #[cfg(windows)]
    {
        let _ = std::process::Command::new("taskkill")
            .args(["/F", "/PID", &pid.to_string()])
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .status();
    }
    #[cfg(not(windows))]
    {
        let _ = std::process::Command::new("kill")
            .args(["-TERM", &pid.to_string()])
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .status();
    }
}

fn same_executable(actual: &Path, expected: &Path) -> bool {
    let actual = std::fs::canonicalize(actual).unwrap_or_else(|_| actual.to_path_buf());
    let expected = std::fs::canonicalize(expected).unwrap_or_else(|_| expected.to_path_buf());
    if cfg!(windows) {
        actual
            .to_string_lossy()
            .eq_ignore_ascii_case(&expected.to_string_lossy())
    } else {
        actual == expected
    }
}

fn process_image_path(pid: u32) -> Option<PathBuf> {
    #[cfg(windows)]
    {
        process_image_path_windows(pid)
    }
    #[cfg(not(windows))]
    {
        std::fs::read_link(format!("/proc/{pid}/exe")).ok()
    }
}

#[cfg(windows)]
fn process_image_path_windows(pid: u32) -> Option<PathBuf> {
    use std::os::windows::ffi::OsStringExt;
    const PROCESS_QUERY_LIMITED_INFORMATION: u32 = 0x1000;
    #[link(name = "kernel32")]
    extern "system" {
        fn OpenProcess(access: u32, inherit: i32, pid: u32) -> *mut std::ffi::c_void;
        fn QueryFullProcessImageNameW(
            process: *mut std::ffi::c_void,
            flags: u32,
            name: *mut u16,
            size: *mut u32,
        ) -> i32;
        fn CloseHandle(handle: *mut std::ffi::c_void) -> i32;
    }
    unsafe {
        let handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, pid);
        if handle.is_null() {
            return None;
        }
        let mut buf = vec![0u16; 1024];
        let mut size = buf.len() as u32;
        let ok = QueryFullProcessImageNameW(handle, 0, buf.as_mut_ptr(), &mut size);
        CloseHandle(handle);
        if ok == 0 || size == 0 {
            return None;
        }
        let os = std::ffi::OsString::from_wide(&buf[..size as usize]);
        Some(PathBuf::from(os))
    }
}

#[cfg(test)]
mod process_tests {
    use super::*;

    #[test]
    fn unrelated_process_is_not_stopped() {
        let mut child = std::process::Command::new(if cfg!(windows) { "cmd" } else { "sleep" })
            .args(if cfg!(windows) {
                vec!["/C", "ping -n 20 127.0.0.1 >NUL"]
            } else {
                vec!["20"]
            })
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .spawn()
            .expect("spawn helper process");
        let pid = child.id();
        stop_owned_pid(pid, Path::new(if cfg!(windows) {
            r"C:\definitely-not-this-engine\sing-box.exe"
        } else {
            "/definitely-not-this-engine/sing-box"
        }));
        let still = child.try_wait().expect("wait status");
        let _ = child.kill();
        let _ = child.wait();
        assert!(still.is_none(), "helper process {pid} must survive a mismatched image check");
    }
}
