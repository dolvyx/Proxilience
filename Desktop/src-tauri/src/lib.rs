mod autostart;

pub mod elevation;

use std::sync::{Arc, Mutex};

use proxilience_core::{import_text, AppConfig, ProxyProfile, ProxyRule, ProxySettings, RuleKind};
use proxilience_engine::{backup_corrupt_config, config_path, load_config, save_config, EngineStatus, ProxyEngine};
use tauri::Manager;

struct AppState {
    engine: Arc<ProxyEngine>,
    config: Mutex<AppConfig>,
    log_ui: Mutex<Vec<String>>,
}

#[tauri::command]
fn get_config(state: tauri::State<'_, AppState>) -> Result<AppConfig, String> {
    Ok(state.config.lock().map_err(|e| e.to_string())?.clone())
}

#[tauri::command]
fn save_app_config(cfg: AppConfig, state: tauri::State<'_, AppState>) -> Result<(), String> {
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    *guard = cfg;
    guard.ensure_defaults();
    guard.sync_active_from_root();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(())
}

#[tauri::command]
fn import_clipboard(text: String, state: tauri::State<'_, AppState>) -> Result<String, String> {
    let result = import_text(&text).map_err(|e| e.to_string())?;
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    guard.proxy = result.settings;
    guard.sync_active_from_proxy();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(result.summary)
}

#[tauri::command]
fn paste_as_profile(text: String, state: tauri::State<'_, AppState>) -> Result<String, String> {
    let result = import_text(&text).map_err(|e| e.to_string())?;
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    let name = truncate_profile_name(&result.summary);
    let profile = ProxyProfile::new(name.clone(), result.settings);
    let id = profile.id.clone();
    guard.profiles.push(profile);
    guard.active_profile_id = Some(id);
    guard.sync_proxy_from_active();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(name)
}

#[tauri::command]
async fn engine_start(state: tauri::State<'_, AppState>) -> Result<(), String> {
    let mut cfg = state.config.lock().map_err(|e| e.to_string())?.clone();
    cfg.prepare_runtime();
    if cfg.active_profile().is_none() {
        return Err("select a profile before starting the tunnel".into());
    }
    if cfg!(windows) && !elevation::is_elevated() {
        return Err(
            "administrator elevation required for TUN — enable Start elevated and relaunch"
                .into(),
        );
    }
    if cfg.proxy.host.trim().is_empty() && cfg.proxy.wg_private_key.is_empty() {
        return Err("configure the active profile proxy before starting".into());
    }
    let enabled_rules = cfg.rules.iter().filter(|r| r.enabled && !r.path.trim().is_empty()).count();
    if !cfg.proxy_all_traffic && enabled_rules == 0 {
        return Err("add process rules or enable proxy all traffic on this profile".into());
    }
    state
        .engine
        .start(&cfg)
        .await
        .map_err(|e| e.to_string())?;
    push_log(state, "Engine started".into());
    Ok(())
}

#[tauri::command]
async fn engine_stop(state: tauri::State<'_, AppState>) -> Result<(), String> {
    state.engine.stop().await.map_err(|e| e.to_string())?;
    push_log(state, "Engine stopped".into());
    Ok(())
}

#[tauri::command]
async fn engine_status(state: tauri::State<'_, AppState>) -> Result<EngineStatus, String> {
    Ok(state.engine.status().await)
}

#[tauri::command]
async fn fetch_engine_logs(state: tauri::State<'_, AppState>) -> Result<Vec<String>, String> {
    let engine = state.engine.recent_logs(120).await;
    let mut ui = state.log_ui.lock().map_err(|e| e.to_string())?;
    ui.extend(engine);
    let len = ui.len();
    if len > 500 {
        ui.drain(0..len - 400);
    }
    Ok(ui.clone())
}

#[tauri::command]
fn export_diagnostics(state: tauri::State<'_, AppState>) -> Result<String, String> {
    let cfg = state.config.lock().map_err(|e| e.to_string())?;
    let logs = state.log_ui.lock().map_err(|e| e.to_string())?;
    Ok(format!(
        "Proxilience {}\nOS={}\nElevated={}\nConfig profiles={} rules={}\n--- ui log ---\n{}",
        proxilience_core::APP_VERSION,
        std::env::consts::OS,
        elevation::is_elevated(),
        cfg.profiles.len(),
        cfg.rules.len(),
        logs.join("\n")
    ))
}

#[tauri::command]
fn set_autostart(enabled: bool, state: tauri::State<'_, AppState>) -> Result<(), String> {
    let elevated = state.config.lock().map_err(|e| e.to_string())?.start_elevated;
    autostart::set_enabled_with(enabled, elevated).map_err(|e| e.to_string())?;
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    guard.start_with_os = enabled;
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(())
}

#[tauri::command]
fn set_start_elevated(enabled: bool, state: tauri::State<'_, AppState>) -> Result<(), String> {
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    guard.start_elevated = enabled;
    let start_with_os = guard.start_with_os;
    save_config(&guard).map_err(|e| e.to_string())?;
    drop(guard);
    if start_with_os {
        autostart::set_enabled_with(true, enabled).map_err(|e| e.to_string())?;
    }
    Ok(())
}

#[tauri::command]
fn save_proxy(proxy: ProxySettings, state: tauri::State<'_, AppState>) -> Result<(), String> {
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    guard.proxy = proxy;
    guard.sync_active_from_proxy();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(())
}

#[tauri::command]
fn pick_executable() -> Option<String> {
    let mut dialog = rfd::FileDialog::new().set_title("Choose an executable");
    #[cfg(windows)]
    {
        dialog = dialog.add_filter("Programs", &["exe", "bat", "cmd", "com"]);
    }
    dialog
        .pick_file()
        .map(|path| path.display().to_string())
}

#[tauri::command]
fn pick_folder() -> Option<String> {
    rfd::FileDialog::new()
        .set_title("Choose a folder")
        .pick_folder()
        .map(|path| path.display().to_string())
}

/// OS appearance: `light` or `dark`.
#[tauri::command]
fn system_theme() -> String {
    if os_prefers_light() {
        "light".into()
    } else {
        "dark".into()
    }
}

fn os_prefers_light() -> bool {
    #[cfg(windows)]
    {
        let output = std::process::Command::new("reg")
            .args([
                "query",
                r"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "/v",
                "AppsUseLightTheme",
            ])
            .output();
        if let Ok(output) = output {
            let text = String::from_utf8_lossy(&output.stdout);
            if text.contains("0x1") {
                return true;
            }
            if text.contains("0x0") {
                return false;
            }
        }
        return false;
    }
    #[cfg(target_os = "macos")]
    {
        let output = std::process::Command::new("defaults")
            .args(["read", "-g", "AppleInterfaceStyle"])
            .output();
        if let Ok(output) = output {
            let text = String::from_utf8_lossy(&output.stdout);
            return !text.to_ascii_lowercase().contains("dark");
        }
        return true;
    }
    #[cfg(all(unix, not(target_os = "macos")))]
    {
        let output = std::process::Command::new("gsettings")
            .args(["get", "org.gnome.desktop.interface", "color-scheme"])
            .output();
        if let Ok(output) = output {
            let text = String::from_utf8_lossy(&output.stdout).to_ascii_lowercase();
            if text.contains("prefer-light") {
                return true;
            }
            if text.contains("prefer-dark") {
                return false;
            }
        }
        return false;
    }
    #[cfg(not(any(windows, unix)))]
    {
        false
    }
}

/// Whether the next launch should request administrator rights. Missing config means yes.
pub fn wants_elevation() -> bool {
    match load_config() {
        Ok(cfg) => cfg.start_elevated,
        Err(_) => true,
    }
}

#[tauri::command]
fn set_active_profile(id: String, state: tauri::State<'_, AppState>) -> Result<(), String> {
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    if !guard.profiles.iter().any(|p| p.id == id) {
        return Err("profile not found".into());
    }
    // Persist any pending root edits onto the previous active profile first.
    guard.sync_active_from_root();
    guard.active_profile_id = Some(id);
    guard.sync_from_active();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(())
}

#[tauri::command]
fn create_profile(name: Option<String>, state: tauri::State<'_, AppState>) -> Result<String, String> {
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    guard.sync_active_from_root();
    let label = name
        .map(|n| n.trim().to_string())
        .filter(|n| !n.is_empty())
        .unwrap_or_else(|| format!("Profile {}", guard.profiles.len() + 1));
    let profile = ProxyProfile::new(label.clone(), ProxySettings::default());
    let id = profile.id.clone();
    guard.profiles.push(profile);
    guard.active_profile_id = Some(id.clone());
    guard.sync_from_active();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(id)
}

#[tauri::command]
fn rename_profile(
    id: String,
    name: String,
    state: tauri::State<'_, AppState>,
) -> Result<(), String> {
    let name = name.trim().to_string();
    if name.is_empty() {
        return Err("profile name is required".into());
    }
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    let profile = guard
        .profiles
        .iter_mut()
        .find(|p| p.id == id)
        .ok_or_else(|| "profile not found".to_string())?;
    profile.name = name;
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(())
}

#[tauri::command]
fn delete_profile(id: String, state: tauri::State<'_, AppState>) -> Result<(), String> {
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    if guard.profiles.len() <= 1 {
        return Err("at least one profile is required".into());
    }
    if !guard.profiles.iter().any(|p| p.id == id) {
        return Err("profile not found".into());
    }
    guard.sync_active_from_root();
    guard.profiles.retain(|p| p.id != id);
    if guard.active_profile_id.as_deref() == Some(id.as_str()) {
        guard.active_profile_id = guard.profiles.first().map(|p| p.id.clone());
    }
    guard.sync_from_active();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(())
}

#[tauri::command]
fn add_rule(
    kind: String,
    path: String,
    state: tauri::State<'_, AppState>,
) -> Result<ProxyRule, String> {
    let rule_kind = match kind.to_ascii_lowercase().as_str() {
        "folder" => RuleKind::Folder,
        _ => RuleKind::Executable,
    };
    let rule = ProxyRule::new(rule_kind, path);
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    if guard.active_profile_id.is_none() {
        return Err("select a profile first".into());
    }
    guard.rules.push(rule.clone());
    guard.sync_active_from_root();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(rule)
}

#[tauri::command]
fn remove_rule(id: String, state: tauri::State<'_, AppState>) -> Result<(), String> {
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    guard.rules.retain(|r| r.id != id);
    guard.sync_active_from_root();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(())
}

#[tauri::command]
fn toggle_rule(id: String, enabled: bool, state: tauri::State<'_, AppState>) -> Result<(), String> {
    let mut guard = state.config.lock().map_err(|e| e.to_string())?;
    let rule = guard
        .rules
        .iter_mut()
        .find(|r| r.id == id)
        .ok_or_else(|| "rule not found".to_string())?;
    rule.enabled = enabled;
    guard.sync_active_from_root();
    save_config(&guard).map_err(|e| e.to_string())?;
    Ok(())
}

#[tauri::command]
fn traffic_hint(state: tauri::State<'_, AppState>) -> Result<String, String> {
    let mut cfg = state.config.lock().map_err(|e| e.to_string())?.clone();
    cfg.prepare_runtime();
    if cfg.active_profile_id.is_none() || cfg.profiles.is_empty() {
        return Ok("Create or select a profile first".into());
    }
    if !elevation::is_elevated() {
        return Ok("Need administrator / elevated start for TUN".into());
    }
    if cfg.proxy.host.is_empty() && cfg.proxy.wg_private_key.is_empty() {
        return Ok("Configure tunnel on the selected profile".into());
    }
    let rules = cfg.rules.iter().filter(|r| r.enabled).count();
    if !cfg.proxy_all_traffic && rules == 0 {
        return Ok("Add rules or enable all traffic on this profile".into());
    }
    Ok("Ready — press Start".into())
}

/// Truncate a profile name without splitting a UTF-8 character.
pub fn truncate_profile_name(summary: &str) -> String {
    if summary.len() <= 48 {
        return summary.to_string();
    }
    let mut end = 45.min(summary.len());
    while end > 0 && !summary.is_char_boundary(end) {
        end -= 1;
    }
    format!("{}…", &summary[..end])
}

fn push_log(state: tauri::State<'_, AppState>, line: String) {
    if let Ok(mut ui) = state.log_ui.lock() {
        ui.push(line);
    }
}

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    let args: Vec<String> = std::env::args().collect();
    let quiet = args.iter().any(|a| a == "--quiet");
    let autostart = args.iter().any(|a| a == "--autostart");

    let (mut cfg, load_error) = match load_config() {
        Ok(cfg) => (cfg, None),
        Err(err) => {
            let _ = backup_corrupt_config(&config_path());
            (AppConfig::default(), Some(err.to_string()))
        }
    };
    cfg.ensure_defaults();
    if load_error.is_none() {
        let _ = save_config(&cfg);
    }
    if load_error.is_none() && cfg.start_with_os {
        let _ = autostart::set_enabled_with(true, cfg.start_elevated);
    }

    let start_on_launch = autostart && cfg.start_proxy_on_launch;

    let state = AppState {
        engine: Arc::new(ProxyEngine::new()),
        config: Mutex::new(cfg),
        log_ui: Mutex::new({
            let mut lines = vec![format!("Proxilience {} ready", proxilience_core::APP_VERSION)];
            if let Some(err) = load_error {
                lines.push(format!(
                    "Config was not loaded and the file was left in place: {err}"
                ));
            }
            lines
        }),
    };

    tauri::Builder::default()
        .plugin(tauri_plugin_shell::init())
        .manage(state)
        .setup(move |app| {
            if quiet {
                if let Some(win) = app.get_webview_window("main") {
                    let _ = win.hide();
                }
            }

            if let Some(icon) = app.default_window_icon().cloned() {
                use tauri::menu::{Menu, MenuItem};
                use tauri::tray::{MouseButton, TrayIconBuilder, TrayIconEvent};

                let show_i = MenuItem::with_id(app, "show", "Show Proxilience", true, None::<&str>)?;
                let quit_i = MenuItem::with_id(app, "quit", "Quit", true, None::<&str>)?;
                let menu = Menu::with_items(app, &[&show_i, &quit_i])?;

                let _tray = TrayIconBuilder::new()
                    .icon(icon)
                    .menu(&menu)
                    .on_menu_event(|app, event| match event.id.as_ref() {
                        "show" => {
                            if let Some(win) = app.get_webview_window("main") {
                                let _ = win.show();
                                let _ = win.set_focus();
                            }
                        }
                        "quit" => {
                            app.exit(0);
                        }
                        _ => {}
                    })
                    .on_tray_icon_event(|tray, event| {
                        if let TrayIconEvent::Click {
                            button: MouseButton::Left,
                            ..
                        } = event
                        {
                            let app = tray.app_handle();
                            if let Some(win) = app.get_webview_window("main") {
                                let _ = win.show();
                                let _ = win.set_focus();
                            }
                        }
                    })
                    .build(app)?;
            }

            if start_on_launch {
                let handle = app.handle().clone();
                tauri::async_runtime::spawn(async move {
                    let state = handle.state::<AppState>();
                    let cfg = {
                        let guard = match state.config.lock() {
                            Ok(g) => g,
                            Err(_) => return,
                        };
                        guard.clone()
                    };
                    let _ = state.engine.start(&cfg).await;
                });
            }
            Ok(())
        })
        .invoke_handler(tauri::generate_handler![
            get_config,
            save_app_config,
            import_clipboard,
            paste_as_profile,
            set_active_profile,
            create_profile,
            rename_profile,
            delete_profile,
            add_rule,
            remove_rule,
            toggle_rule,
            engine_start,
            engine_stop,
            engine_status,
            fetch_engine_logs,
            export_diagnostics,
            set_autostart,
            set_start_elevated,
            save_proxy,
            pick_executable,
            pick_folder,
            system_theme,
            traffic_hint,
        ])
        .run(tauri::generate_context!())
        .expect("error running Proxilience desktop");
}

#[cfg(test)]
mod tests {
    use super::truncate_profile_name;

    #[test]
    fn unicode_profile_name_truncates_on_char_boundary() {
        let summary = format!("http {}жжжжжжжжжжжжжжжжжжжж:8080", "x");
        assert!(summary.len() > 48);
        assert!(!summary.is_char_boundary(45));
        let name = truncate_profile_name(&summary);
        assert!(name.ends_with('…'));
        assert!(name.len() < summary.len() + '…'.len_utf8());
        let stem = name.trim_end_matches('…');
        assert!(summary.starts_with(stem));
        assert!(stem.len() <= 45);
    }

    #[test]
    fn short_profile_name_is_unchanged() {
        assert_eq!(truncate_profile_name("socks5 10.1.1.1:1080"), "socks5 10.1.1.1:1080");
    }
}