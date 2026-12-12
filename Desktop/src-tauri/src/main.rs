// Proxilience desktop — do not include in forced-proxy rules during dev.
fn main() {
    let args: Vec<String> = std::env::args().collect();

    #[cfg(windows)]
    {
        if args.iter().any(|a| a == "--elevated-child") {
            std::env::set_var("PROXILIENCE_ELEVATED", "1");
        }
        // Release builds request admin for TUN; skip in debug and when explicitly opted out.
        if !cfg!(debug_assertions)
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