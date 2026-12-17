// Hide the extra console window on Windows for both debug and release GUI builds.
#![windows_subsystem = "windows"]

// Proxilience desktop — do not include in forced-proxy rules during dev.
fn main() {
    let args: Vec<String> = std::env::args().collect();

    #[cfg(windows)]
    {
        if args.iter().any(|a| a == "--elevated-child") {
            std::env::set_var("PROXILIENCE_ELEVATED", "1");
        }
        // Release builds request admin for TUN when the setting is on (the default).
        // Debug builds skip this, and --no-elevate opts out.
        if !cfg!(debug_assertions)
            && proxilience_desktop_lib::wants_elevation()
            && !proxilience_desktop_lib::elevation::is_elevated()
            && !args.iter().any(|a| a == "--no-elevate" || a == "--elevated-child")
        {
            if proxilience_desktop_lib::elevation::relaunch_elevated(&args) {
                return;
            }
        }
    }

    proxilience_desktop_lib::run();
}
