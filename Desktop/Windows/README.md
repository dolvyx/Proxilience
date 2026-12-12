# Desktop / Windows

Windows-only host code for the shared Tauri app:

- `elevation.rs` — UAC check and relaunch of Proxilience only
- `autostart.rs` — Task Scheduler login task (`schtasks`, highest privileges)

Shared UI, Tauri host, and sing-box lifecycle stay in `Desktop/src`, `Desktop/src-tauri`, and `crates/`.
