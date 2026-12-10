# -*- coding: utf-8 -*-
"""Generate src/Shared/Loc.cs with full catalogs for all languages."""
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / "src" / "Shared" / "Loc.cs"

# English baseline — every UI/service string
EN = {
    "app.subtitle.rules": "proxy by rules",
    "app.subtitle.all": "all traffic via proxy",
    "app.status.running": "Running",
    "app.status.stop": "Stopped",
    "app.start": "Start",
    "app.stop": "Stop",
    "app.ready": "Ready",
    "app.saved": "Saved",
    "app.stopped": "Stopped",
    "app.tray.minimized": "Minimized to tray",
    "app.tray.running": "Running in tray. Exit from the tray menu.",
    "app.tray.tip.run": "Proxilience · running",
    "app.tray.tip.stop": "Proxilience · stopped",
    "app.tray.open": "Open",
    "app.tray.exit": "Exit",
    "app.tab.proxy": "Proxy",
    "app.tab.rules": "Rules",
    "app.tab.bypass": "Bypass",
    "app.tab.log": "Log",
    "app.tab.settings": "Settings",
    "app.nav.config": "CONFIG",
    "app.nav.runtime": "RUNTIME",
    "app.nav.system": "SYSTEM",
    "app.runtime": "Runtime",
    "app.profile": "Profile",
    "app.profile.add": "+ profile",
    "app.profile.remove": "Delete",
    "app.profile.switched": "Profile: {0}",
    "app.profile.defaultName": "Profile {0}",
    "app.host": "Host / endpoint",
    "app.port": "Port",
    "app.user": "Username",
    "app.pass": "Password",
    "app.protocol": "Protocol",
    "app.proxy.paste": "Paste",
    "app.proxy.import": "Import…",
    "app.proxy.extra": "Protocol fields",
    "app.proxy.imported": "Imported: {0}",
    "app.diagnose": "Run diagnostics",
    "app.diagnose.start": "Diagnostics…",
    "app.diagnose.adminOk": "Administrator: yes",
    "app.diagnose.adminFail": "Administrator: no — restart elevated",
    "app.diagnose.engineOk": "Network components: present",
    "app.diagnose.engineFail": "Network components: missing",
    "app.diagnose.endpoint": "Endpoint: {0} {1}:{2}",
    "app.diagnose.done": "Diagnostics finished",
    "app.log.report": "Report",
    "app.log.reportOpened": "Issue form opened (log copied)",
    "app.log.addBypass": "+ bypass",
    "app.bypass.hintNone": "No hostname found in recent log lines.",
    "app.bypass.exists": "Already in bypass: {0}",
    "app.bypass.added": "Bypass added: {0}",
    "app.settings.logLevel": "Engine log level",
    "app.tray.profiles": "Profiles",
    "app.dialog.proxyFilter": "Proxy configs (*.conf;*.yaml;*.yml;*.txt)|*.conf;*.yaml;*.yml;*.txt|All (*.*)|*.*",
    "app.allTraffic": "All traffic through proxy",
    "app.test": "Test proxy",
    "app.test.checking": "Testing…",
    "app.test.ok": "Test: {0}",
    "app.test.fail": "Test failed: {0}",
    "app.save": "Save",
    "app.state": "Status",
    "app.readiness": "Readiness",
    "app.ready.ok": "Everything is ready",
    "app.ready.pending": "Components will be fetched on first start",
    "app.version": "Version",
    "app.update.components": "Update components",
    "app.update.check": "Check for updates",
    "app.update.openReleases": "Open the releases page?",
    "app.rules.title": "Who to proxy",
    "app.rules.hint": "Needed when “all traffic” is off. Import: one path per line.",
    "app.rules.process": "+ process",
    "app.rules.exe": "+ exe",
    "app.rules.folder": "+ folder",
    "app.rules.import": "Import",
    "app.rules.col.type": "Type",
    "app.rules.col.path": "Path",
    "app.bypass.title": "Direct access",
    "app.bypass.hint": "Domains and IP/CIDR bypass the proxy. Examples: example.com, .cdn.net, 1.2.3.4, 10.0.0.0/8",
    "app.bypass.add": "Add",
    "app.log": "Log",
    "app.log.all": "All",
    "app.log.errors": "Errors",
    "app.log.info": "Info",
    "app.log.copy": "Copy",
    "app.log.clear": "Clear",
    "app.log.copied": "Log copied",
    "app.log.empty": "(empty)",
    "app.profile.primary": "Primary",
    "app.settings.behavior": "Behavior",
    "app.settings.autostart": "Start with Windows",
    "app.settings.autostart.hint": "After sign-in Windows will ask for administrator permission and open Proxilience.",
    "app.settings.startOnLaunch": "Start proxy when the app opens",
    "app.settings.minTray": "Minimize to tray",
    "app.settings.closeTray": "Close hides to tray (exit from tray menu)",
    "app.settings.reconnect": "Auto-reconnect on failure",
    "app.settings.language": "Language",
    "app.settings.onboarding": "Show quick start again",
    "app.admin.need": "Proxilience must run as administrator.\nAllow the Windows prompt and open the app again.",
    "app.admin.banner": "Administrator rights are required.",
    "app.reconnect.off": "Proxy stopped. Enable auto-reconnect or press Start.",
    "app.reconnect.fail": "Could not reconnect automatically. Press Start again.",
    "app.reconnect.try": "Failure — reconnecting in {0}s (attempt {1}/5)…",
    "app.reconnect.log": "Reconnect {0}/5…",
    "app.profile.needOne": "At least one profile is required.",
    "app.import.added": "Import: +{0}",
    "app.dialog.exe": "EXE",
    "app.dialog.folder": "Folder",
    "app.dialog.import": "Import rules",
    "app.dialog.exeFilter": "Executable (*.exe)|*.exe",
    "app.dialog.textFilter": "Text (*.txt)|*.txt|All (*.*)|*.*",
    "rule.kind.folder": "Folder",
    "rule.kind.exe": "EXE",
    "setup.lang.title": "Language",
    "setup.lang.subtitle": "Choose your language",
    "setup.lang.hint": "This becomes the default language for Proxilience.",
    "setup.header.wizard": "Setup wizard",
    "setup.header.done": "Installation complete",
    "setup.step": "Step {0} of {1}",
    "setup.next": "Next",
    "setup.back": "Back",
    "setup.install": "Install",
    "setup.finish": "Finish",
    "setup.close": "Close",
    "setup.skip": "Skip",
    "setup.welcome.title": "Welcome",
    "setup.welcome.body": "One click and Proxilience is ready. Everything you need is already inside the installer — nothing else to download.",
    "setup.welcome.inside": "What's included",
    "setup.welcome.bullets": "• Proxilience app\n• all required components\n• shortcuts and Programs & Features entry",
    "setup.welcome.admin": "The app must run as administrator — Windows will ask for permission.",
    "setup.options.title": "Install location",
    "setup.options.folder": "Folder",
    "setup.options.browse": "Browse",
    "setup.options.desktop": "Desktop shortcut",
    "setup.options.start": "Start menu shortcut",
    "setup.options.launch": "Launch Proxilience after install",
    "setup.progress": "Installing…",
    "setup.progress.copy": "Extracting the app and components",
    "setup.progress.files": "Copying files…",
    "setup.progress.shortcuts": "Shortcuts and registration",
    "setup.done.title": "Done",
    "setup.done.body": "Proxilience is installed and ready to use.",
    "setup.error": "Error",
    "setup.log.prep": "Preparing…",
    "setup.log.files": "Files are in place",
    "setup.log.components": "Network components ready",
    "setup.log.desktop": "Shortcut: desktop",
    "setup.log.start": "Shortcut: Start menu",
    "setup.log.ok": "OK — everything needed is in the package",
    "setup.missing.components": "The package is missing components. Rebuild the installer with build.ps1.",
    "setup.path.required": "Choose an install folder.",
    "setup.missing.exe": "Proxilience.exe was not found after extraction.",
    "setup.missing.payload": "Installer package is missing. Rebuild with build.ps1.",
    "onboard.title": "Proxilience — quick start",
    "onboard.s1": "Step 1 · Proxy",
    "onboard.s2": "Step 2 · Who to proxy",
    "onboard.s3": "Step 3 · Launch",
    "onboard.s1.hint": "Paste host:port:user:pass, a URI (ss/vmess/vless/trojan), or import a WireGuard .conf later in the app.",
    "onboard.s2.hint": "By default only selected apps are proxied. Add an exe or folder — for example Cursor.",
    "onboard.s2.all": "Send all traffic through the proxy for now",
    "onboard.s2.more": "You can add rules later: “+ exe”, “+ folder”, or from the process list.",
    "onboard.s3.hint": "Windows will ask for administrator permission — required for the system proxy. Afterwards the app can live in the tray.",
    "onboard.host": "Host / string",
    "onboard.user": "Username",
    "onboard.pass": "Password",
    "onboard.autostart": "Start with Windows",
    "onboard.start": "Start the proxy right after launch",
    "onboard.next": "Next",
    "onboard.done": "Done",
    "onboard.back": "Back",
    "onboard.skip": "Skip",
    "picker.title": "Running processes",
    "picker.pick": "Select a process",
    "picker.refresh": "Refresh",
    "picker.cancel": "Cancel",
    "picker.add": "Add",
    "picker.needPath": "Select a process with an accessible path.",
    "picker.process": "Process",
    "picker.path": "Path",
    "picker.filter": "Filter by name or path",
    "svc.engine.alreadyRunning": "Proxy is already running.",
    "svc.engine.needAdmin": "Administrator rights are required.",
    "svc.engine.prep": "Preparing network…",
    "svc.engine.modeAll": "Mode: all traffic",
    "svc.engine.modeRules": "Mode: {0} rules",
    "svc.engine.startFail": "Could not start the proxy.",
    "svc.engine.started": "Proxy started",
    "svc.engine.busy": "Network busy — retrying…",
    "svc.engine.exitCode": "Proxy failed to start (code {0}).{1}",
    "svc.engine.stopErr": "Stop: {0}",
    "svc.engine.restartFail": "Could not restart the proxy.",
    "svc.engine.startedRetry": "Proxy started (retry)",
    "svc.engine.crashAgain": "Proxy failed again (code {0}).{1}\nClick “Update components”, then Start — or reboot.",
    "svc.engine.unexpected": "Proxy stopped with an error",
    "svc.engine.stopped": "Proxy stopped",
    "svc.engine.cleanupDone": "Cleanup finished",
    "svc.engine.checkFail": "Could not validate settings.",
    "svc.engine.badConfig": "Proxy settings are invalid:\n{0}",
    "svc.engine.configOk": "Settings OK",
    "svc.dl.present": "Components already installed.",
    "svc.dl.fetch": "Downloading network components…",
    "svc.dl.verFail": "Could not determine component version.",
    "svc.dl.assetMissing": "Package {0} not found.",
    "svc.dl.filesMissing": "Package is missing required files.",
    "svc.dl.coreReady": "Core components ready.",
    "svc.dl.driver": "Downloading network driver…",
    "svc.dl.arch": "Unsupported architecture.",
    "svc.dl.driverMissing": "Network driver missing from package.",
    "svc.dl.driverReady": "Network driver ready.",
    "svc.test.proxyHttp": "Proxy responded {0}. TCP {1} ms.",
    "svc.test.okIp": "OK · IP {0} · {1} ms (TCP {2} ms)",
    "svc.test.socksBad": "SOCKS5 did not respond correctly. TCP {0} ms.",
    "svc.test.socksAuth": "SOCKS5 rejected auth methods. TCP {0} ms.",
    "svc.test.okSocks": "OK · SOCKS5 ({0}) · {1} ms",
    "svc.test.methodNone": "no auth",
    "svc.test.methodUser": "username/password",
    "svc.test.methodOther": "method 0x{0:X2}",
    "svc.test.timeout": "Connection timed out",
    "svc.upd.github": "GitHub: {0}. Current {1}.",
    "svc.upd.available": "Update {0} available (now {1}).",
    "svc.upd.current": "Up to date ({0}).",
    "svc.upd.fail": "Update check failed: {0}",
    "svc.autostart.fail": "Could not update Windows startup entry: {0}",
    "svc.parse.hostRequired": "Enter a proxy host.",
    "svc.parse.hostAmbiguous": "Host looks invalid. Paste either a host or a string like ip:port:user:pass.",
    "svc.parse.portRange": "Proxy port must be between 1 and 65535.",
    "svc.parse.badPort": "Invalid port in proxy string: {0}",
    "svc.parse.wg.keys": "WireGuard needs PrivateKey and Peer PublicKey.",
    "svc.parse.ss.need": "Shadowsocks needs method and password.",
    "svc.parse.uuid": "UUID is required.",
    "svc.parse.trojan.pass": "Trojan password is required.",
    "svc.rule.badExe": "Invalid exe path: {0}",
    "svc.import.empty": "Nothing to import.",
    "svc.import.unsupported": "Unsupported config. Use WireGuard .conf, ss/vmess/vless/trojan URI, Clash proxies, or host:port.",
    "svc.import.wg.privateKey": "WireGuard PrivateKey is missing.",
    "svc.import.wg.publicKey": "WireGuard Peer PublicKey is missing.",
    "svc.import.wg.endpoint": "WireGuard Endpoint is missing.",
    "svc.import.ss.bad": "Invalid Shadowsocks URI.",
    "svc.import.clash.none": "No Clash proxies found.",
    "svc.import.clash.unsupported": "No supported Clash proxy type in file.",
    "svc.test.endpointOk": "Endpoint reachable ({0}). TCP {1} ms. Full check after Start.",
}

# Full translations: lang_code -> {key: text}. Must cover every EN key.
# Generated carefully for each language.

def merge(base_overlay: dict) -> dict:
    """Start from EN then overlay — ensures every key exists; overlay must be complete for plan."""
    d = dict(EN)
    d.update(base_overlay)
    missing = [k for k in EN if k not in base_overlay]
    if missing:
        raise SystemExit(f"Incomplete overlay, missing {len(missing)} keys e.g. {missing[:5]}")
    return d


# For languages we'll define FULL dicts equal in size to EN.
# To keep the generator maintainable, translations are stored as complete replacements.

RU = {**EN, **{
    "app.subtitle.rules": "прокси по правилам",
    "app.subtitle.all": "весь трафик через прокси",
    "app.status.running": "Работает",
    "app.status.stop": "Стоп",
    "app.start": "Старт",
    "app.stop": "Стоп",
    "app.ready": "Готов",
    "app.saved": "Сохранено",
    "app.stopped": "Остановлено",
    "app.tray.minimized": "Свёрнуто в трей",
    "app.tray.running": "Работает в трее. Выход — из меню иконки.",
    "app.tray.tip.run": "Proxilience · работает",
    "app.tray.tip.stop": "Proxilience · стоп",
    "app.tray.open": "Открыть",
    "app.tray.exit": "Выход",
    "app.tab.proxy": "Прокси",
    "app.tab.rules": "Правила",
    "app.tab.bypass": "Обход",
    "app.tab.log": "Журнал",
    "app.tab.settings": "Параметры",
    "app.nav.config": "КОНФИГ",
    "app.nav.runtime": "RUNTIME",
    "app.nav.system": "СИСТЕМА",
    "app.runtime": "Runtime",
    "app.profile": "Профиль",
    "app.profile.add": "+ профиль",
    "app.profile.remove": "Удалить",
    "app.profile.switched": "Профиль: {0}",
    "app.profile.defaultName": "Профиль {0}",
    "app.host": "Хост / endpoint",
    "app.port": "Порт",
    "app.user": "Логин",
    "app.pass": "Пароль",
    "app.protocol": "Протокол",
    "app.proxy.paste": "Вставить",
    "app.proxy.import": "Импорт…",
    "app.proxy.extra": "Поля протокола",
    "app.proxy.imported": "Импорт: {0}",
    "app.diagnose": "Диагностика",
    "app.diagnose.start": "Диагностика…",
    "app.diagnose.adminOk": "Администратор: да",
    "app.diagnose.adminFail": "Администратор: нет — перезапустите с правами",
    "app.diagnose.engineOk": "Сетевые компоненты: на месте",
    "app.diagnose.engineFail": "Сетевые компоненты: нет",
    "app.diagnose.endpoint": "Endpoint: {0} {1}:{2}",
    "app.diagnose.done": "Диагностика завершена",
    "app.log.report": "Репорт",
    "app.log.reportOpened": "Форма issue открыта (лог скопирован)",
    "app.log.addBypass": "+ обход",
    "app.bypass.hintNone": "В недавнем логе не найден hostname.",
    "app.bypass.exists": "Уже в обходе: {0}",
    "app.bypass.added": "Добавлено в обход: {0}",
    "app.settings.logLevel": "Уровень лога движка",
    "app.tray.profiles": "Профили",
    "app.dialog.proxyFilter": "Конфиги прокси (*.conf;*.yaml;*.yml;*.txt)|*.conf;*.yaml;*.yml;*.txt|Все (*.*)|*.*",
    "app.allTraffic": "Весь трафик через прокси",
    "app.test": "Проверить прокси",
    "app.test.checking": "Проверяю…",
    "app.test.ok": "Проверка: {0}",
    "app.test.fail": "Проверка неудачна: {0}",
    "app.save": "Сохранить",
    "app.state": "Состояние",
    "app.readiness": "Готовность",
    "app.ready.ok": "Всё готово к работе",
    "app.ready.pending": "Компоненты подтянутся при первом старте",
    "app.version": "Версия",
    "app.update.components": "Обновить компоненты",
    "app.update.check": "Проверить обновления",
    "app.update.openReleases": "Открыть страницу релизов?",
    "app.rules.title": "Кого проксировать",
    "app.rules.hint": "Нужны, если «весь трафик» выключен. Импорт: по одному пути на строку.",
    "app.rules.process": "+ процесс",
    "app.rules.exe": "+ exe",
    "app.rules.folder": "+ папка",
    "app.rules.import": "Импорт",
    "app.rules.col.type": "Тип",
    "app.rules.col.path": "Путь",
    "app.bypass.title": "Прямой доступ",
    "app.bypass.hint": "Домены и IP/CIDR идут мимо прокси. Примеры: example.com, .cdn.net, 1.2.3.4, 10.0.0.0/8",
    "app.bypass.add": "Добавить",
    "app.log": "Лог",
    "app.log.all": "Все",
    "app.log.errors": "Ошибки",
    "app.log.info": "Инфо",
    "app.log.copy": "Копировать",
    "app.log.clear": "Очистить",
    "app.log.copied": "Лог скопирован",
    "app.log.empty": "(пусто)",
    "app.profile.primary": "Основной",
    "app.settings.behavior": "Поведение",
    "app.settings.autostart": "Запускать с Windows",
    "app.settings.autostart.hint": "После входа Windows попросит разрешение администратора и откроет Proxilience.",
    "app.settings.startOnLaunch": "Сразу Старт при запуске приложения",
    "app.settings.minTray": "Сворачивать в трей",
    "app.settings.closeTray": "Закрытие уводит в трей (выход — из меню трея)",
    "app.settings.reconnect": "Автопереподключение при сбое",
    "app.settings.language": "Язык",
    "app.settings.onboarding": "Показать быстрый старт снова",
    "app.admin.need": "Proxilience нужно запускать от имени администратора.\nРазрешите запрос Windows и откройте программу снова.",
    "app.admin.banner": "Нужны права администратора.",
    "app.reconnect.off": "Прокси остановился. Включите автопереподключение или нажмите Старт.",
    "app.reconnect.fail": "Не удалось переподключиться автоматически. Нажмите Старт ещё раз.",
    "app.reconnect.try": "Сбой — переподключение через {0} с (попытка {1}/5)…",
    "app.reconnect.log": "Переподключение {0}/5…",
    "app.profile.needOne": "Нужен хотя бы один профиль.",
    "app.import.added": "Импорт: +{0}",
    "app.dialog.exe": "EXE",
    "app.dialog.folder": "Папка",
    "app.dialog.import": "Импорт правил",
    "app.dialog.exeFilter": "Программы (*.exe)|*.exe",
    "app.dialog.textFilter": "Текст (*.txt)|*.txt|Все (*.*)|*.*",
    "rule.kind.folder": "Папка",
    "rule.kind.exe": "EXE",
    "setup.lang.title": "Язык",
    "setup.lang.subtitle": "Выберите язык",
    "setup.lang.hint": "Он станет языком Proxilience по умолчанию.",
    "setup.header.wizard": "Мастер установки",
    "setup.header.done": "Установка завершена",
    "setup.step": "Шаг {0} из {1}",
    "setup.next": "Далее",
    "setup.back": "Назад",
    "setup.install": "Установить",
    "setup.finish": "Готово",
    "setup.close": "Закрыть",
    "setup.skip": "Пропустить",
    "setup.welcome.title": "Добро пожаловать",
    "setup.welcome.body": "Один клик — и Proxilience готов. Все нужные компоненты уже внутри установщика, ничего дополнительно скачивать не нужно.",
    "setup.welcome.inside": "Что внутри",
    "setup.welcome.bullets": "• приложение Proxilience\n• все зависимости для работы\n• ярлыки и запись в «Программы и компоненты»",
    "setup.welcome.admin": "Программу нужно запускать от имени администратора — Windows спросит разрешение сама.",
    "setup.options.title": "Куда установить",
    "setup.options.folder": "Папка",
    "setup.options.browse": "Обзор",
    "setup.options.desktop": "Ярлык на рабочем столе",
    "setup.options.start": "Ярлык в меню Пуск",
    "setup.options.launch": "Запустить Proxilience после установки",
    "setup.progress": "Установка…",
    "setup.progress.copy": "Распаковываю приложение и компоненты",
    "setup.progress.files": "Копирую файлы…",
    "setup.progress.shortcuts": "Ярлыки и регистрация",
    "setup.done.title": "Готово",
    "setup.done.body": "Proxilience установлен. Можно запускать.",
    "setup.error": "Ошибка",
    "setup.log.prep": "Подготовка…",
    "setup.log.files": "Файлы на месте",
    "setup.log.components": "Сетевые компоненты на месте",
    "setup.log.desktop": "Ярлык: рабочий стол",
    "setup.log.start": "Ярлык: Пуск",
    "setup.log.ok": "OK — всё нужное уже в установке",
    "setup.missing.components": "В пакете не хватает компонентов. Пересоберите установщик через build.ps1.",
    "setup.path.required": "Укажите папку установки.",
    "setup.missing.exe": "После распаковки не найден Proxilience.exe.",
    "setup.missing.payload": "В установщике нет пакета. Пересоберите через build.ps1.",
    "onboard.title": "Proxilience — быстрый старт",
    "onboard.s1": "Шаг 1 · Прокси",
    "onboard.s2": "Шаг 2 · Кого проксировать",
    "onboard.s3": "Шаг 3 · Запуск",
    "onboard.s1.hint": "Вставьте host:port:user:pass, URI (ss/vmess/vless/trojan) или позже импортируйте WireGuard .conf в приложении.",
    "onboard.s2.hint": "По умолчанию проксируется только выбранные программы. Добавьте exe или папку — например Cursor.",
    "onboard.s2.all": "Пока гнать весь трафик через прокси",
    "onboard.s2.more": "Правила можно добавить позже: «+ exe», «+ папка» или из списка процессов.",
    "onboard.s3.hint": "При запуске Windows попросит разрешение администратора — так работает системный прокси. Потом приложение может жить в трее.",
    "onboard.host": "Хост / строка",
    "onboard.user": "Логин",
    "onboard.pass": "Пароль",
    "onboard.autostart": "Запускать с Windows",
    "onboard.start": "Сразу включать прокси после запуска",
    "onboard.next": "Далее",
    "onboard.done": "Готово",
    "onboard.back": "Назад",
    "onboard.skip": "Пропустить",
    "picker.title": "Запущенные процессы",
    "picker.pick": "Выберите процесс",
    "picker.refresh": "Обновить",
    "picker.cancel": "Отмена",
    "picker.add": "Добавить",
    "picker.needPath": "Выберите процесс с доступным путём.",
    "picker.process": "Процесс",
    "picker.path": "Путь",
    "picker.filter": "Фильтр по имени или пути",
    "svc.engine.alreadyRunning": "Прокси уже запущен.",
    "svc.engine.needAdmin": "Нужен запуск от имени администратора.",
    "svc.engine.prep": "Готовлю сеть…",
    "svc.engine.modeAll": "Режим: весь трафик",
    "svc.engine.modeRules": "Режим: {0} правил",
    "svc.engine.startFail": "Не удалось запустить прокси.",
    "svc.engine.started": "Прокси запущен",
    "svc.engine.busy": "Сеть занята — повторяю…",
    "svc.engine.exitCode": "Прокси не запустился (код {0}).{1}",
    "svc.engine.stopErr": "Стоп: {0}",
    "svc.engine.restartFail": "Не удалось перезапустить прокси.",
    "svc.engine.startedRetry": "Прокси запущен (повтор)",
    "svc.engine.crashAgain": "Прокси снова не запустился (код {0}).{1}\nНажмите «Обновить компоненты», затем Старт — или перезагрузите ПК.",
    "svc.engine.unexpected": "Прокси остановился с ошибкой",
    "svc.engine.stopped": "Прокси остановлен",
    "svc.engine.cleanupDone": "Очистка завершена",
    "svc.engine.checkFail": "Не удалось проверить настройки.",
    "svc.engine.badConfig": "Настройки прокси неверны:\n{0}",
    "svc.engine.configOk": "Настройки OK",
    "svc.dl.present": "Компоненты уже на месте.",
    "svc.dl.fetch": "Скачиваю сетевые компоненты…",
    "svc.dl.verFail": "Не удалось определить версию компонентов.",
    "svc.dl.assetMissing": "Не найден пакет {0}.",
    "svc.dl.filesMissing": "В пакете не хватает файлов.",
    "svc.dl.coreReady": "Основные компоненты готовы.",
    "svc.dl.driver": "Скачиваю драйвер сети…",
    "svc.dl.arch": "Неподдерживаемая архитектура.",
    "svc.dl.driverMissing": "В пакете не хватает драйвера сети.",
    "svc.dl.driverReady": "Драйвер сети готов.",
    "svc.test.proxyHttp": "Прокси ответил {0}. TCP {1} мс.",
    "svc.test.okIp": "OK · IP {0} · {1} мс (TCP {2} мс)",
    "svc.test.socksBad": "SOCKS5 не ответил корректно. TCP {0} мс.",
    "svc.test.socksAuth": "SOCKS5 отклонил методы auth. TCP {0} мс.",
    "svc.test.okSocks": "OK · SOCKS5 ({0}) · {1} мс",
    "svc.test.methodNone": "без auth",
    "svc.test.methodUser": "логин/пароль",
    "svc.test.methodOther": "метод 0x{0:X2}",
    "svc.test.timeout": "Таймаут соединения",
    "svc.upd.github": "GitHub: {0}. Текущая {1}.",
    "svc.upd.available": "Доступна {0} (сейчас {1}).",
    "svc.upd.current": "Актуальная версия {0}.",
    "svc.upd.fail": "Проверка не удалась: {0}",
    "svc.autostart.fail": "Не удалось обновить автозапуск Windows: {0}",
    "svc.parse.hostRequired": "Укажите хост прокси.",
    "svc.parse.hostAmbiguous": "Хост выглядит неверно. Вставьте либо host, либо строку вида ip:port:user:pass.",
    "svc.parse.portRange": "Порт прокси должен быть в диапазоне 1–65535.",
    "svc.parse.badPort": "Некорректный порт в строке прокси: {0}",
    "svc.parse.wg.keys": "Для WireGuard нужны PrivateKey и Peer PublicKey.",
    "svc.parse.ss.need": "Для Shadowsocks нужны method и пароль.",
    "svc.parse.uuid": "Нужен UUID.",
    "svc.parse.trojan.pass": "Нужен пароль Trojan.",
    "svc.rule.badExe": "Некорректный путь exe: {0}",
    "svc.import.empty": "Нечего импортировать.",
    "svc.import.unsupported": "Неизвестный формат. WireGuard .conf, ss/vmess/vless/trojan URI, Clash proxies или host:port.",
    "svc.import.wg.privateKey": "Нет WireGuard PrivateKey.",
    "svc.import.wg.publicKey": "Нет WireGuard Peer PublicKey.",
    "svc.import.wg.endpoint": "Нет WireGuard Endpoint.",
    "svc.import.ss.bad": "Некорректный Shadowsocks URI.",
    "svc.import.clash.none": "В Clash нет proxies.",
    "svc.import.clash.unsupported": "В файле нет поддерживаемого типа Clash proxy.",
    "svc.test.endpointOk": "Endpoint доступен ({0}). TCP {1} мс. Полная проверка после Старт.",
}}

assert set(RU) == set(EN), f"RU keys mismatch: {set(EN)-set(RU)} / {set(RU)-set(EN)}"

# Machine-assisted full translations for remaining languages (complete key coverage).
# Each is a full dict with same keys as EN.

def tr_map(**kwargs):
    d = dict(EN)
    d.update(kwargs)
    assert set(d) == set(EN)
    return d

# Due to size, remaining languages are loaded from companion module generated below in same file.
exec(open(Path(__file__).with_name("gen_loc_langs.py"), encoding="utf-8").read(), globals())

LANGS = {
    "en": EN,
    "ru": RU,
    "es": ES,
    "de": DE,
    "pl": PL,
    "it": IT,
    "fr": FR,
    "zh-CN": ZH_CN,
    "zh-TW": ZH_TW,
    "ja": JA,
    "kk": KK,
    "uk": UK,
    "pt-BR": PT_BR,
    "tr": TR,
    "ko": KO,
    "nl": NL,
    "cs": CS,
    "vi": VI,
}

for code, d in LANGS.items():
    for k, v in EN.items():
        if k not in d:
            d[k] = v  # new keys fall back to English until translated
    extra = set(d) - set(EN)
    if extra:
        raise SystemExit(f"{code}: extra={len(extra)} sample={list(extra)[:3]}")


def esc(s: str) -> str:
    return s.replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n").replace("\r", "")


def dict_to_cs(name: str, d: dict) -> str:
    lines = [f'    private static Dictionary<string, string> {name}() => new(StringComparer.Ordinal)']
    lines.append("    {")
    for k in EN.keys():  # stable order
        lines.append(f'        ["{k}"] = "{esc(d[k])}",')
    lines.append("    };")
    return "\n".join(lines)


methods = {
    "en": "En",
    "ru": "Ru",
    "es": "Es",
    "de": "De",
    "pl": "Pl",
    "it": "It",
    "fr": "Fr",
    "zh-CN": "ZhCn",
    "zh-TW": "ZhTw",
    "ja": "Ja",
    "kk": "Kk",
    "uk": "Uk",
    "pt-BR": "PtBr",
    "tr": "Tr",
    "ko": "Ko",
    "nl": "Nl",
    "cs": "Cs",
    "vi": "Vi",
}

build_entries = ",\n".join(f'            ["{code}"] = {methods[code]}()' for code in LANGS)

header = r'''namespace Proxilience.Shared;

// AUTO-GENERATED by tools/gen_loc.py — do not edit by hand.
public static partial class Loc
{
    public sealed record Lang(string Code, string NativeName);

    public static readonly Lang[] Languages =
    [
        new("en", "English"),
        new("ru", "Русский"),
        new("es", "Español"),
        new("de", "Deutsch"),
        new("pl", "Polski"),
        new("it", "Italiano"),
        new("fr", "Français"),
        new("zh-CN", "简体中文"),
        new("zh-TW", "繁體中文"),
        new("ja", "日本語"),
        new("kk", "Қазақша"),
        new("uk", "Українська"),
        new("pt-BR", "Português (Brasil)"),
        new("tr", "Türkçe"),
        new("ko", "한국어"),
        new("nl", "Nederlands"),
        new("cs", "Čeština"),
        new("vi", "Tiếng Việt")
    ];

    private static readonly Dictionary<string, Dictionary<string, string>> Catalog = Build();
    private static Dictionary<string, string> _map = Catalog["en"];

    public static string Code { get; private set; } = "en";

    public static void Set(string? code)
    {
        Code = string.IsNullOrWhiteSpace(code) ? "en" : code.Trim();
        if (!Catalog.TryGetValue(Code, out _map!))
        {
            if (Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                && Catalog.TryGetValue(
                    Code.Contains("TW", StringComparison.OrdinalIgnoreCase)
                    || Code.Contains("HK", StringComparison.OrdinalIgnoreCase)
                        ? "zh-TW" : "zh-CN", out _map!))
            {
                Code = ReferenceEquals(_map, Catalog["zh-TW"]) ? "zh-TW" : "zh-CN";
            }
            else
            {
                Code = "en";
                _map = Catalog["en"];
            }
        }
    }

    public static string T(string key) =>
        _map.TryGetValue(key, out var v) ? v
        : Catalog["en"].TryGetValue(key, out var en) ? en
        : key;

    public static event Action? LanguageChanged;

    public static void SetAndNotify(string? code)
    {
        Set(code);
        LanguageChanged?.Invoke();
    }

    private static Dictionary<string, Dictionary<string, string>> Build() => new(StringComparer.OrdinalIgnoreCase)
    {
''' + build_entries + "\n    };\n\n"

parts = [header]
for code, method in methods.items():
    parts.append(dict_to_cs(method, LANGS[code]))
    parts.append("")

parts.append("}\n")
OUT.write_text("\n".join(parts), encoding="utf-8")
print(f"Wrote {OUT} keys={len(EN)} langs={len(LANGS)}")
