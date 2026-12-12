// Elevation is Windows-only. macOS/Linux hosts run without a UAC relaunch.

#[cfg(windows)]
#[path = "../../Windows/elevation.rs"]
mod windows_elevation;

#[cfg(windows)]
pub use windows_elevation::{is_elevated, relaunch_elevated};

#[cfg(not(windows))]
pub fn is_elevated() -> bool {
    true
}

#[cfg(not(windows))]
pub fn relaunch_elevated(_args: &[String]) -> bool {
    false
}
