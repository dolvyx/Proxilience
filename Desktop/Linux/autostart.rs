/// Linux login autostart via an XDG `.desktop` entry.

pub fn set_enabled_with(enabled: bool, _elevated: bool) -> Result<(), String> {
    set_enabled(enabled)
}

pub fn set_enabled(enabled: bool) -> Result<(), String> {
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
