/// OS login autostart — Windows uses schtasks (elevated), others use XDG/desktop entry stub.

pub fn set_enabled(enabled: bool) -> Result<(), String> {
    #[cfg(windows)]
    {
        return set_windows(enabled);
    }
    #[cfg(target_os = "macos")]
    {
        return set_macos(enabled);
    }
    #[cfg(target_os = "linux")]
    {
        return set_linux(enabled);
    }
    #[cfg(not(any(windows, target_os = "macos", target_os = "linux")))]
    {
        let _ = enabled;
        Err("autostart not supported on this OS".into())
    }
}

#[cfg(windows)]
fn set_windows(enabled: bool) -> Result<(), String> {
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
            "HIGHEST",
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

#[cfg(target_os = "macos")]
fn set_macos(enabled: bool) -> Result<(), String> {
    use std::fs;
    use std::io::Write;
    use std::path::PathBuf;
    let home = dirs::home_dir().ok_or("no home dir")?;
    let plist = home
        .join("Library/LaunchAgents")
        .join("com.dolvyx.proxilience.plist");
    if !enabled {
        let _ = fs::remove_file(&plist);
        return Ok(());
    }
      let exe = std::env::current_exe().map_err(|e| e.to_string())?;
    let body = format!(
        r#"<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>Label</key><string>com.dolvyx.proxilience</string>
  <key>ProgramArguments</key>
  <array><string>{}</string><string>--autostart</string><string>--quiet</string></array>
  <key>RunAtLoad</key><true/>
</dict></plist>"#,
        exe.display()
    );
    fs::create_dir_all(plist.parent().unwrap()).map_err(|e| e.to_string())?;
    let mut f = fs::File::create(&plist).map_err(|e| e.to_string())?;
    f.write_all(body.as_bytes()).map_err(|e| e.to_string())?;
    Ok(())
}

#[cfg(target_os = "linux")]
fn set_linux(enabled: bool) -> Result<(), String> {
    use std::fs;
    use std::io::Write;
    let home = dirs::home_dir().ok_or("no home dir")?;
    let dir = home.join(".config/autostart");
    let desktop = dir.join("proxilience.desktop");
    if !enabled {
        let _ = fs::remove_file(&desktop);
        return Ok(());
    }
    let exe = std::env::current_exe().map_err(|e| e.to_string())?;
    fs::create_dir_all(&dir).map_err(|e| e.to_string())?;
    let body = format!(
        "[Desktop Entry]\nType=Application\nName=Proxilience\nExec={} --autostart --quiet\nX-GNOME-Autostart-enabled=true\n",
        exe.display()
    );
    let mut f = fs::File::create(&desktop).map_err(|e| e.to_string())?;
    f.write_all(body.as_bytes()).map_err(|e| e.to_string())?;
    Ok(())
}