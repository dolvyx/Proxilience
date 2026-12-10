# Proxilience

Smart proxy / tunnel client for Windows. End users need **one file**: the installer.

**[Download latest release](https://github.com/dolvyx/Proxilience/releases/latest)** → `Proxilience.Setup.exe`

## RU (кратко)

Скачайте `Proxilience.Setup.exe` с [Releases](https://github.com/dolvyx/Proxilience/releases/latest). Один файл: приложение + runtime + сетевые компоненты. Нужны права администратора (Windows спросит сама). Языки: 18 шт., установщик стартует на английском.

Протоколы: HTTP, SOCKS5, WireGuard (`.conf`), Shadowsocks / VMess / VLESS / Trojan (URI), Clash `proxies`. Вставка из буфера и импорт файла — на вкладке Proxy.

## For users

1. Download **Proxilience.Setup.exe** from Releases.
2. Run the installer, pick a language, finish.
3. Paste or import a proxy / WireGuard config, add rules (or enable all traffic), press **Start**.

The app always runs as administrator (Windows consent prompt).

## Languages

Installer opens in **English** until a language is chosen. Change later in **Settings → Language**.

Supported: English, Russian, Spanish, German, Polish, Italian, French, Chinese (Simplified / Traditional), Japanese, Kazakh, Ukrainian, Portuguese (Brazil), Turkish, Korean, Dutch, Czech, Vietnamese.

## Features

- Protocols: HTTP, SOCKS5, WireGuard, Shadowsocks, VMess, VLESS, Trojan
- Import: clipboard, `.conf` / YAML / URI, Clash `proxies`
- Proxy profiles + tray profile switch
- Rules by exe / folder / running process
- Domain / IP bypass (+ hint from log)
- Diagnostics, quiet / log level, report issue
- Tray, Windows autostart, auto-reconnect
- Update check via GitHub Releases

## Build

```powershell
.\build.ps1
.\build.ps1 -Portable   # also release\portable\ + zip + checksums.txt
```

Output: `release\Proxilience.Setup.exe` (+ optional zip / `checksums.txt`).

### Code signing

Optional. Buy an **Authenticode Code Signing** certificate (OV/EV) from DigiCert, Sectigo, SSL.com, or Certum. Export a `.pfx`, then:

```powershell
$env:PROXILIENCE_CERT = "C:\path\to\cert.pfx"
$env:PROXILIENCE_CERT_PASSWORD = "…"
.\build.ps1
```

Self-signed certificates do **not** clear SmartScreen. Without a cert, trust grows from download reputation on GitHub Releases.

### Packaging templates

- `packaging/winget/` — winget manifest stubs (fill SHA256 from `checksums.txt`)
- `packaging/scoop/proxilience.json` — Scoop portable zip stub

### Demo shot-list (30–60s)

1. Open Proxilience → paste WireGuard `.conf` or proxy URI  
2. Add Cursor (or your app) under Rules  
3. Start → show tray / profile switch  
4. Open a site / app that uses the tunnel  

## License

Proprietary unless stated otherwise in the repository.
