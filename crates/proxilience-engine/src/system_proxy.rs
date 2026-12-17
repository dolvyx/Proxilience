//! OS system HTTP proxy helpers.
//!
//! Raw `sing-box run` ignores `tun.platform.http_proxy` (that knob is for libbox /
//! graphical clients). On Windows we mirror Windscribe-style capture by writing
//! WinINET settings to the mixed inbound on Start and restoring them on Stop.

use std::path::Path;

#[cfg(windows)]
#[derive(Debug, Clone, serde::Serialize, serde::Deserialize, Default)]
struct ProxyBackup {
    enabled: bool,
    server: String,
    override_list: String,
}

/// Enable WinINET (or no-op elsewhere) so apps that only honor the system HTTP
/// proxy enter Proxilience via the local mixed inbound.
pub fn apply_loopback_http_proxy(
    runtime_dir: &Path,
    port: u16,
    bypass_hosts: &[String],
) -> Result<(), String> {
    if port == 0 {
        return Ok(());
    }
    #[cfg(windows)]
    {
        return windows::apply(runtime_dir, port, bypass_hosts);
    }
    #[cfg(not(windows))]
    {
        let _ = (runtime_dir, bypass_hosts);
        Ok(())
    }
}

/// Restore previous WinINET settings if we changed them.
pub fn restore(runtime_dir: &Path) {
    #[cfg(windows)]
    {
        windows::restore(runtime_dir);
    }
    #[cfg(not(windows))]
    {
        let _ = runtime_dir;
    }
}

/// Build a WinINET ProxyOverride list from Proxilience bypass hosts.
pub fn proxy_override_list(bypass_hosts: &[String]) -> String {
    let mut parts = vec![
        "<local>".to_string(),
        "localhost".to_string(),
        "127.*".to_string(),
    ];
    for host in bypass_hosts {
        let h = host.trim();
        if h.is_empty() || h.starts_with('#') {
            continue;
        }
        if h.contains('/') {
            // CIDR is not expressible in WinINET ProxyOverride.
            continue;
        }
        if let Some(rest) = h.strip_prefix("*.") {
            let rest = rest.trim_start_matches('.');
            if !rest.is_empty() {
                parts.push(format!("*.{rest}"));
            }
        } else if let Some(rest) = h.strip_prefix('.') {
            if !rest.is_empty() {
                parts.push(format!("*.{rest}"));
            }
        } else if h.parse::<std::net::IpAddr>().is_ok() {
            parts.push(h.to_string());
        } else {
            parts.push(h.to_string());
            parts.push(format!("*.{h}"));
        }
    }
    parts.sort();
    parts.dedup();
    parts.join(";")
}

#[cfg(windows)]
mod windows {
    use super::{proxy_override_list, ProxyBackup};
    use std::ffi::OsStr;
    use std::os::windows::ffi::OsStrExt;
    use std::path::{Path, PathBuf};
    use std::ptr;

    const INTERNET_OPTION_SETTINGS_CHANGED: u32 = 39;
    const INTERNET_OPTION_REFRESH: u32 = 37;
    const KEY_READ: u32 = 0x20019;
    const KEY_WRITE: u32 = 0x20006;
    const KEY_ALL: u32 = KEY_READ | KEY_WRITE;
    const REG_SZ: u32 = 1;
    const REG_DWORD: u32 = 4;
    const HKEY_CURRENT_USER: usize = 0x80000001usize;

    #[link(name = "wininet")]
    extern "system" {
        fn InternetSetOptionW(
            h_internet: *mut std::ffi::c_void,
            option: u32,
            buffer: *mut std::ffi::c_void,
            length: u32,
        ) -> i32;
    }

    #[link(name = "advapi32")]
    extern "system" {
        fn RegOpenKeyExW(
            hkey: usize,
            sub_key: *const u16,
            options: u32,
            sam: u32,
            result: *mut usize,
        ) -> i32;
        fn RegCloseKey(hkey: usize) -> i32;
        fn RegQueryValueExW(
            hkey: usize,
            value_name: *const u16,
            reserved: *mut u32,
            value_type: *mut u32,
            data: *mut u8,
            data_len: *mut u32,
        ) -> i32;
        fn RegSetValueExW(
            hkey: usize,
            value_name: *const u16,
            reserved: u32,
            value_type: u32,
            data: *const u8,
            data_len: u32,
        ) -> i32;
    }

    fn wide(s: &str) -> Vec<u16> {
        OsStr::new(s).encode_wide().chain(std::iter::once(0)).collect()
    }

    fn backup_path(runtime_dir: &Path) -> PathBuf {
        runtime_dir.join("system_proxy_backup.json")
    }

    struct InetKey(usize);

    impl InetKey {
        fn open() -> Result<Self, String> {
            let sub = wide(r"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
            let mut handle = 0usize;
            let status = unsafe {
                RegOpenKeyExW(HKEY_CURRENT_USER, sub.as_ptr(), 0, KEY_ALL, &mut handle)
            };
            if status != 0 || handle == 0 {
                return Err(format!("open WinINET key failed: {status}"));
            }
            Ok(Self(handle))
        }

        fn get_dword(&self, name: &str) -> u32 {
            let wide_name = wide(name);
            let mut ty = 0u32;
            let mut value = 0u32;
            let mut len = 4u32;
            let status = unsafe {
                RegQueryValueExW(
                    self.0,
                    wide_name.as_ptr(),
                    ptr::null_mut(),
                    &mut ty,
                    &mut value as *mut u32 as *mut u8,
                    &mut len,
                )
            };
            if status == 0 && ty == REG_DWORD {
                value
            } else {
                0
            }
        }

        fn get_string(&self, name: &str) -> String {
            let wide_name = wide(name);
            let mut ty = 0u32;
            let mut len = 0u32;
            let status = unsafe {
                RegQueryValueExW(
                    self.0,
                    wide_name.as_ptr(),
                    ptr::null_mut(),
                    &mut ty,
                    ptr::null_mut(),
                    &mut len,
                )
            };
            if status != 0 || len == 0 {
                return String::new();
            }
            let mut buf = vec![0u8; len as usize];
            let status = unsafe {
                RegQueryValueExW(
                    self.0,
                    wide_name.as_ptr(),
                    ptr::null_mut(),
                    &mut ty,
                    buf.as_mut_ptr(),
                    &mut len,
                )
            };
            if status != 0 {
                return String::new();
            }
            let u16s: Vec<u16> = buf
                .chunks_exact(2)
                .map(|c| u16::from_le_bytes([c[0], c[1]]))
                .take_while(|c| *c != 0)
                .collect();
            String::from_utf16_lossy(&u16s)
        }

        fn set_dword(&self, name: &str, value: u32) -> Result<(), String> {
            let wide_name = wide(name);
            let bytes = value.to_le_bytes();
            let status = unsafe {
                RegSetValueExW(
                    self.0,
                    wide_name.as_ptr(),
                    0,
                    REG_DWORD,
                    bytes.as_ptr(),
                    4,
                )
            };
            if status != 0 {
                return Err(format!("set {name} failed: {status}"));
            }
            Ok(())
        }

        fn set_string(&self, name: &str, value: &str) -> Result<(), String> {
            let wide_name = wide(name);
            let data = wide(value);
            let bytes = unsafe {
                std::slice::from_raw_parts(data.as_ptr() as *const u8, data.len() * 2)
            };
            let status = unsafe {
                RegSetValueExW(
                    self.0,
                    wide_name.as_ptr(),
                    0,
                    REG_SZ,
                    bytes.as_ptr(),
                    bytes.len() as u32,
                )
            };
            if status != 0 {
                return Err(format!("set {name} failed: {status}"));
            }
            Ok(())
        }
    }

    impl Drop for InetKey {
        fn drop(&mut self) {
            unsafe {
                RegCloseKey(self.0);
            }
        }
    }

    fn notify_wininet() {
        unsafe {
            InternetSetOptionW(
                ptr::null_mut(),
                INTERNET_OPTION_SETTINGS_CHANGED,
                ptr::null_mut(),
                0,
            );
            InternetSetOptionW(ptr::null_mut(), INTERNET_OPTION_REFRESH, ptr::null_mut(), 0);
        }
    }

    fn read_backup(key: &InetKey) -> ProxyBackup {
        ProxyBackup {
            enabled: key.get_dword("ProxyEnable") != 0,
            server: key.get_string("ProxyServer"),
            override_list: key.get_string("ProxyOverride"),
        }
    }

    fn write_backup(key: &InetKey, backup: &ProxyBackup) -> Result<(), String> {
        key.set_dword("ProxyEnable", if backup.enabled { 1 } else { 0 })?;
        key.set_string("ProxyServer", &backup.server)?;
        key.set_string("ProxyOverride", &backup.override_list)?;
        Ok(())
    }

    pub fn apply(runtime_dir: &Path, port: u16, bypass_hosts: &[String]) -> Result<(), String> {
        let key = InetKey::open()?;
        let previous = read_backup(&key);
        let path = backup_path(runtime_dir);
        if let Some(parent) = path.parent() {
            std::fs::create_dir_all(parent).map_err(|e| e.to_string())?;
        }
        // Only snapshot once per session so Stop restores the user's original.
        if !path.exists() {
            let bytes = serde_json::to_vec_pretty(&previous).map_err(|e| e.to_string())?;
            std::fs::write(&path, bytes).map_err(|e| e.to_string())?;
        }
        let next = ProxyBackup {
            enabled: true,
            server: format!("127.0.0.1:{port}"),
            override_list: proxy_override_list(bypass_hosts),
        };
        write_backup(&key, &next)?;
        notify_wininet();
        Ok(())
    }

    pub fn restore(runtime_dir: &Path) {
        let path = backup_path(runtime_dir);
        let Ok(bytes) = std::fs::read(&path) else {
            return;
        };
        let Ok(backup) = serde_json::from_slice::<ProxyBackup>(&bytes) else {
            let _ = std::fs::remove_file(&path);
            return;
        };
        if let Ok(key) = InetKey::open() {
            let _ = write_backup(&key, &backup);
            notify_wininet();
        }
        let _ = std::fs::remove_file(&path);
    }
}

#[cfg(test)]
mod tests {
    use super::proxy_override_list;

    #[test]
    fn override_expands_bare_domains() {
        let value = proxy_override_list(&["example.com".into(), "*.cdn.net".into()]);
        assert!(value.contains("example.com"));
        assert!(value.contains("*.example.com"));
        assert!(value.contains("*.cdn.net"));
        assert!(value.contains("<local>"));
    }
}
