/// Windows elevation helpers — relaunch Proxilience only, never Cursor/IDE.

#[cfg(windows)]
#[link(name = "shell32")]
extern "system" {
    fn IsUserAnAdmin() -> i32;
}

#[cfg(windows)]
pub fn is_elevated() -> bool {
    if std::env::var("PROXILIENCE_ELEVATED")
        .map(|v| v == "1")
        .unwrap_or(false)
    {
        return true;
    }
    unsafe { IsUserAnAdmin() != 0 }
}

#[cfg(not(windows))]
pub fn is_elevated() -> bool {
    true
}

/// Re-launch the current executable elevated (UAC). Returns true if a new process was started.
#[cfg(windows)]
pub fn relaunch_elevated(args: &[String]) -> bool {
    use std::process::Command;

    let exe = match std::env::current_exe() {
        Ok(p) => p,
        Err(_) => return false,
    };
    let mut argument_list = String::from("--elevated-child");
    for a in args {
        if a == "--elevated-child" || a == "--no-elevate" {
            continue;
        }
        argument_list.push(' ');
        if a.contains(' ') {
            argument_list.push('"');
            argument_list.push_str(a);
            argument_list.push('"');
        } else {
            argument_list.push_str(a);
        }
    }
    let ps = format!(
        "Start-Process -FilePath '{}' -ArgumentList '{}' -Verb RunAs",
        exe.display(),
        argument_list.replace('\'', "''")
    );
    Command::new("powershell")
        .args(["-NoProfile", "-NonInteractive", "-Command", &ps])
        .spawn()
        .is_ok()
}

#[cfg(not(windows))]
pub fn relaunch_elevated(_args: &[String]) -> bool {
    false
}