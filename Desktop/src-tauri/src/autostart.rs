/// OS login autostart. Platform implementations live under Desktop/{Windows,macOS,Linux}.

#[cfg(windows)]
#[path = "../../Windows/autostart.rs"]
mod platform;

#[cfg(target_os = "macos")]
#[path = "../../macOS/autostart.rs"]
mod platform;

#[cfg(target_os = "linux")]
#[path = "../../Linux/autostart.rs"]
mod platform;

pub fn set_enabled(enabled: bool) -> Result<(), String> {
    set_enabled_with(enabled, true)
}

pub fn set_enabled_with(enabled: bool, elevated: bool) -> Result<(), String> {
    #[cfg(any(windows, target_os = "macos", target_os = "linux"))]
    {
        return platform::set_enabled_with(enabled, elevated);
    }
    #[cfg(not(any(windows, target_os = "macos", target_os = "linux")))]
    {
        let _ = enabled;
        Err("autostart not supported on this OS".into())
    }
}
