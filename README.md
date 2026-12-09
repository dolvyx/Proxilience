# Proxilience

Smart HTTP/SOCKS5 proxy for Windows. End users need **one file**: the installer.

## For users

Download and run:

`release/Proxilience.Setup.exe`

It is a single self-contained executable (app + runtime + network components inside). No zip folder to unpack.

The app always runs as administrator (Windows shows the consent prompt).

## Languages

Installer opens in **English** until a language is chosen. That choice becomes the app default.

Supported: English, Russian, Spanish, German, Polish, Italian, French, Chinese (Simplified / Traditional), Japanese, Kazakh, Ukrainian, Portuguese (Brazil), Turkish, Korean, Dutch, Czech, Vietnamese.

Change later in **Settings → Language**.

## Features

- Proxy profiles
- Rules by exe / folder / running process + import
- Domain / IP bypass
- Proxy test before start
- Tray, Windows autostart, auto-reconnect
- Log filter + copy for support
- Update check on GitHub
- First-run quick start

## Build

```powershell
.\build.ps1
```

Output for users: `release\Proxilience.Setup.exe` only.

Optional portable folder: `.\build.ps1 -Portable`

Optional signing: set `PROXILIENCE_CERT` (+ `PROXILIENCE_CERT_PASSWORD`) then rebuild.
