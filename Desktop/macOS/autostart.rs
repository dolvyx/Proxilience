/// macOS login autostart via a LaunchAgent plist.

pub fn set_enabled_with(enabled: bool, _elevated: bool) -> Result<(), String> {
    set_enabled(enabled)
}

pub fn set_enabled(enabled: bool) -> Result<(), String> {
    use std::fs;
    use std::io::Write;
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
