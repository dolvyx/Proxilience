# Proxilience

Smart proxy / tunnel client for Windows. End users need **one file**: the installer.

**[Download latest release](https://github.com/dolvyx/Proxilience/releases/latest)** → `Proxilience.Setup.exe`

## RU (кратко)

Скачайте `Proxilience.Setup.exe` с [Releases](https://github.com/dolvyx/Proxilience/releases/latest). Один файл: приложение + runtime + сетевые компоненты. Нужны права администратора (Windows спросит сама). Языки: 18 шт., установщик стартует на английском.

Протоколы: HTTP, SOCKS5, WireGuard (`.conf`), Shadowsocks / VMess / VLESS / Trojan (URI), Clash `proxies`. Вставка из буфера и импорт файла — на вкладке Proxy.

Автозапуск с Windows идёт через Task Scheduler (elevated, тихий старт в трей). Если SmartScreen ругается — это нормально без code signing; репутация растёт с числом скачиваний с GitHub.

Проблемы / фидбек: [Issues](https://github.com/dolvyx/Proxilience/issues) — в приложении **Log → Export…** или **Report**.

## For users

1. Download **Proxilience.Setup.exe** from Releases.
2. Run the installer, pick a language, finish.
3. Paste or import a proxy / WireGuard config, add rules (or enable all traffic), press **Start**.

The app always runs as administrator (Windows consent prompt). Autostart uses Task Scheduler (highest privileges, delayed quiet tray start).

If Windows SmartScreen warns on first download, choose **More info → Run anyway** until an Authenticode certificate is used for releases.

## Feedback

- Bugs / hangs: [new issue](https://github.com/dolvyx/Proxilience/issues/new?template=bug_report.yml) — attach **Log → Export…**
- In-app: **Log → Report** opens GitHub with a redacted diagnostics snippet on the clipboard

## Languages

Installer opens in **English** until a language is chosen. Change later in **Settings → Language**.

Supported: English, Russian, Spanish, German, Polish, Italian, French, Chinese (Simplified / Traditional), Japanese, Kazakh, Ukrainian, Portuguese (Brazil), Turkish, Korean, Dutch, Czech, Vietnamese.

## Features

- Protocols: HTTP, SOCKS5, WireGuard, Shadowsocks, VMess, VLESS, Trojan
- Import: clipboard, paste-as-profile, `.conf` / YAML / URI, Clash `proxies`
- Proxy profiles + tray profile switch
- Rules by exe / folder / running process
- Domain / IP bypass (+ hint from log)
- Status bar traffic hint, diagnostics export, quiet autostart, report issue
- Tray, Windows autostart (Task Scheduler), auto-reconnect
- Update check via GitHub Releases

## Demo shot-list (30–60s)

Record in this order (OBS / ShareX):

1. Open Proxilience (OPS shell) → **Paste** WireGuard `.conf` or `ss://` / `vless://` URI  
2. Optional: **Paste as profile** for a second endpoint → switch profiles  
3. **Rules** → add Cursor (or your app), or enable **All traffic**  
4. **Start** → status pill goes green; status bar shows “Tunnel up”  
5. Show tray menu (profiles / stop)  
6. Open a site or app that uses the tunnel  
7. **Log → Export…** (optional outro: “report bugs on GitHub Issues”)

## Proxilience 2.0 (Rust + Tauri)

Legacy WPF 1.6 lives under `legacy/windows-wpf/`. The 2.0 stack:

- `crates/proxilience-core` — config schema v2, import, migration from 1.6
- `crates/proxilience-engine` — sing-box config builder and runtime
- `apps/desktop` — SolidJS + Tauri shell (OPS UI)

Dev (no UAC relaunch in debug):

```powershell
.\build.ps1 -Dev
```

Release build:

```powershell
.\build.ps1 -Release
```

Requires Rust, Node.js, and MSVC (see `tools/msvc-env.ps1` if `vcvars64` is unavailable).

## Build (1.6 WPF)

```powershell
.\legacy\windows-wpf\build.ps1
.\build.ps1 -Portable   # also release\portable\ + zip + checksums.txt
.\tools\update-packaging-hashes.ps1   # fill winget/scoop SHA256 from checksums.txt
```

Output: `release\Proxilience.Setup.exe` (+ optional zip / `checksums.txt`).

### Code signing

Optional but recommended for SmartScreen. Buy an **Authenticode Code Signing** certificate (OV preferred, EV for fastest reputation) from DigiCert, Sectigo, SSL.com, or Certum. Export a `.pfx`, then:

```powershell
$env:PROXILIENCE_CERT = "C:\path\to\cert.pfx"
$env:PROXILIENCE_CERT_PASSWORD = "…"
.\build.ps1 -Portable
```

The build signs `Proxilience.exe` (payload) and `Proxilience.Setup.exe` when `signtool.exe` is on PATH (Windows SDK).

Self-signed certificates do **not** clear SmartScreen. Without a cert, trust grows from download reputation on GitHub Releases.

### Packaging templates

After each release:

```powershell
.\tools\update-packaging-hashes.ps1
```

- `packaging/winget/` — submit to [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs)
- `packaging/scoop/proxilience.json` — Scoop portable zip manifest

## License

Proprietary unless stated otherwise in the repository.
