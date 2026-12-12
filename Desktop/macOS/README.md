# Desktop / macOS

macOS-only host code:

- `autostart.rs` — LaunchAgent plist under `~/Library/LaunchAgents`

Shared UI and Tauri host stay in `Desktop/src` and `Desktop/src-tauri`. Elevation is not used on macOS.
