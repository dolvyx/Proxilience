/// Windows login autostart via Task Scheduler (elevated, quiet tray start).

pub fn set_enabled(enabled: bool) -> Result<(), String> {
    set_enabled_with(enabled, true)
}

pub fn set_enabled_with(enabled: bool, elevated: bool) -> Result<(), String> {
    use std::process::Command;
    const NAME: &str = "Proxilience";
    if !enabled {
        let _ = Command::new("schtasks")
            .args(["/Delete", "/TN", NAME, "/F"])
            .output();
        return Ok(());
    }
    let exe = std::env::current_exe().map_err(|e| e.to_string())?;
    let tr = format!("\"{}\" --autostart --quiet", exe.display());
    let level = if elevated { "HIGHEST" } else { "LIMITED" };
    let out = Command::new("schtasks")
        .args([
            "/Create",
            "/TN",
            NAME,
            "/TR",
            &tr,
            "/SC",
            "ONLOGON",
            "/RL",
            level,
            "/DELAY",
            "0000:45",
            "/F",
        ])
        .output()
        .map_err(|e| e.to_string())?;
    if !out.status.success() {
        let err = String::from_utf8_lossy(&out.stderr);
        return Err(format!("schtasks failed: {err}"));
    }
    Ok(())
}
