namespace Proxilience.Shared;

public static class Loc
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
            // zh-Hans style fallbacks
            if (Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                && Catalog.TryGetValue(Code.Contains("TW", StringComparison.OrdinalIgnoreCase) || Code.Contains("HK", StringComparison.OrdinalIgnoreCase) ? "zh-TW" : "zh-CN", out _map!))
            {
                Code = _map == Catalog["zh-TW"] ? "zh-TW" : "zh-CN";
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

    private static Dictionary<string, Dictionary<string, string>> Build()
    {
        var en = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["app.subtitle.rules"] = "proxy by rules",
            ["app.subtitle.all"] = "all traffic via proxy",
            ["app.status.running"] = "Running",
            ["app.status.stop"] = "Stopped",
            ["app.start"] = "Start",
            ["app.stop"] = "Stop",
            ["app.ready"] = "Ready",
            ["app.saved"] = "Saved",
            ["app.stopped"] = "Stopped",
            ["app.tray.minimized"] = "Minimized to tray",
            ["app.tray.running"] = "Running in tray. Exit from the tray menu.",
            ["app.tray.tip.run"] = "Proxilience · running",
            ["app.tray.tip.stop"] = "Proxilience · stopped",
            ["app.tab.proxy"] = "Proxy",
            ["app.tab.rules"] = "Rules",
            ["app.tab.bypass"] = "Bypass",
            ["app.tab.log"] = "Log",
            ["app.tab.settings"] = "Settings",
            ["app.profile"] = "Profile",
            ["app.profile.add"] = "+ profile",
            ["app.profile.remove"] = "Delete",
            ["app.host"] = "Host / ip:port:user:pass",
            ["app.port"] = "Port",
            ["app.user"] = "Username",
            ["app.pass"] = "Password",
            ["app.protocol"] = "Protocol",
            ["app.allTraffic"] = "All traffic through proxy",
            ["app.test"] = "Test proxy",
            ["app.save"] = "Save",
            ["app.state"] = "Status",
            ["app.readiness"] = "Readiness",
            ["app.ready.ok"] = "Everything is ready",
            ["app.ready.pending"] = "Components will be fetched on first start",
            ["app.version"] = "Version",
            ["app.update.components"] = "Update components",
            ["app.update.check"] = "Check for updates",
            ["app.rules.title"] = "Who to proxy",
            ["app.rules.hint"] = "Needed when “all traffic” is off. Import: one path per line.",
            ["app.rules.process"] = "+ process",
            ["app.rules.exe"] = "+ exe",
            ["app.rules.folder"] = "+ folder",
            ["app.rules.import"] = "Import",
            ["app.bypass.title"] = "Direct access",
            ["app.bypass.hint"] = "Domains and IP/CIDR bypass the proxy. Examples: example.com, .cdn.net, 1.2.3.4, 10.0.0.0/8",
            ["app.bypass.add"] = "Add",
            ["app.log"] = "Log",
            ["app.log.all"] = "All",
            ["app.log.errors"] = "Errors",
            ["app.log.info"] = "Info",
            ["app.log.copy"] = "Copy",
            ["app.log.clear"] = "Clear",
            ["app.log.copied"] = "Log copied",
            ["app.settings.behavior"] = "Behavior",
            ["app.settings.autostart"] = "Start with Windows",
            ["app.settings.autostart.hint"] = "After sign-in Windows will ask for administrator permission and open Proxilience.",
            ["app.settings.startOnLaunch"] = "Start proxy when the app opens",
            ["app.settings.minTray"] = "Minimize to tray",
            ["app.settings.closeTray"] = "Close hides to tray (exit from tray menu)",
            ["app.settings.reconnect"] = "Auto-reconnect on failure",
            ["app.settings.language"] = "Language",
            ["app.settings.onboarding"] = "Show quick start again",
            ["app.admin.need"] = "Proxilience must run as administrator.\nAllow the Windows prompt and open the app again.",
            ["app.admin.banner"] = "Administrator rights are required.",
            ["app.reconnect.off"] = "Proxy stopped. Enable auto-reconnect or press Start.",
            ["app.reconnect.fail"] = "Could not reconnect automatically. Press Start again.",
            ["app.reconnect.try"] = "Failure — reconnecting in {0}s (attempt {1}/5)…",
            ["app.profile.needOne"] = "At least one profile is required.",
            ["app.import.added"] = "Import: +{0}",
            ["setup.lang.title"] = "Language",
            ["setup.lang.subtitle"] = "Choose your language",
            ["setup.lang.hint"] = "This becomes the default language for Proxilience.",
            ["setup.header.wizard"] = "Setup wizard",
            ["setup.header.done"] = "Installation complete",
            ["setup.step"] = "Step {0} of {1}",
            ["setup.next"] = "Next",
            ["setup.back"] = "Back",
            ["setup.install"] = "Install",
            ["setup.finish"] = "Finish",
            ["setup.close"] = "Close",
            ["setup.skip"] = "Skip",
            ["setup.welcome.title"] = "Welcome",
            ["setup.welcome.body"] = "One click and Proxilience is ready. Everything you need is already inside the installer — nothing else to download.",
            ["setup.welcome.inside"] = "What's included",
            ["setup.welcome.bullets"] = "• Proxilience app\n• all required components\n• shortcuts and Programs & Features entry",
            ["setup.welcome.admin"] = "The app must run as administrator — Windows will ask for permission.",
            ["setup.options.title"] = "Install location",
            ["setup.options.folder"] = "Folder",
            ["setup.options.browse"] = "Browse",
            ["setup.options.desktop"] = "Desktop shortcut",
            ["setup.options.start"] = "Start menu shortcut",
            ["setup.options.launch"] = "Launch Proxilience after install",
            ["setup.progress"] = "Installing…",
            ["setup.progress.copy"] = "Extracting the app and components",
            ["setup.progress.files"] = "Copying files…",
            ["setup.progress.shortcuts"] = "Shortcuts and registration",
            ["setup.done.title"] = "Done",
            ["setup.done.body"] = "Proxilience is installed and ready to use.",
            ["setup.error"] = "Error",
            ["setup.log.prep"] = "Preparing…",
            ["setup.log.files"] = "Files are in place",
            ["setup.log.components"] = "Network components ready",
            ["setup.log.desktop"] = "Shortcut: desktop",
            ["setup.log.start"] = "Shortcut: Start menu",
            ["setup.log.ok"] = "OK — everything needed is in the package",
            ["setup.missing.components"] = "The package is missing components. Rebuild the installer with build.ps1.",
            ["setup.path.required"] = "Choose an install folder.",
            ["setup.missing.exe"] = "Proxilience.exe was not found after extraction.",
            ["onboard.s1"] = "Step 1 · Proxy",
            ["onboard.s2"] = "Step 2 · Who to proxy",
            ["onboard.s3"] = "Step 3 · Launch",
            ["onboard.s1.hint"] = "Paste a proxy string or fill the fields. Format: host:port:user:pass",
            ["onboard.s2.hint"] = "By default only selected apps are proxied. Add an exe or folder — for example Cursor.",
            ["onboard.s2.all"] = "Send all traffic through the proxy for now",
            ["onboard.s2.more"] = "You can add rules later: “+ exe”, “+ folder”, or from the process list.",
            ["onboard.s3.hint"] = "Windows will ask for administrator permission — required for the system proxy. Afterwards the app can live in the tray.",
            ["onboard.autostart"] = "Start with Windows",
            ["onboard.start"] = "Start the proxy right after launch",
            ["onboard.next"] = "Next",
            ["onboard.done"] = "Done",
            ["onboard.back"] = "Back",
            ["onboard.skip"] = "Skip",
            ["picker.title"] = "Running processes",
            ["picker.pick"] = "Select a process",
            ["picker.refresh"] = "Refresh",
            ["picker.cancel"] = "Cancel",
            ["picker.add"] = "Add",
            ["picker.needPath"] = "Select a process with an accessible path."
        };

        var map = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = en,
            ["ru"] = Overlay(en, Ru()),
            ["es"] = Overlay(en, Es()),
            ["de"] = Overlay(en, De()),
            ["pl"] = Overlay(en, Pl()),
            ["it"] = Overlay(en, It()),
            ["fr"] = Overlay(en, Fr()),
            ["zh-CN"] = Overlay(en, ZhCn()),
            ["zh-TW"] = Overlay(en, ZhTw()),
            ["ja"] = Overlay(en, Ja()),
            ["kk"] = Overlay(en, Kk()),
            ["uk"] = Overlay(en, Uk()),
            ["pt-BR"] = Overlay(en, PtBr()),
            ["tr"] = Overlay(en, Tr()),
            ["ko"] = Overlay(en, Ko()),
            ["nl"] = Overlay(en, Nl()),
            ["cs"] = Overlay(en, Cs()),
            ["vi"] = Overlay(en, Vi())
        };
        return map;
    }

    private static Dictionary<string, string> Overlay(Dictionary<string, string> baseline, Dictionary<string, string> over)
    {
        var d = new Dictionary<string, string>(baseline, StringComparer.Ordinal);
        foreach (var kv in over)
        {
            d[kv.Key] = kv.Value;
        }

        return d;
    }

    private static Dictionary<string, string> Ru() => new()
    {
        ["app.subtitle.rules"] = "прокси по правилам",
        ["app.subtitle.all"] = "весь трафик через прокси",
        ["app.status.running"] = "Работает",
        ["app.status.stop"] = "Стоп",
        ["app.start"] = "Старт",
        ["app.stop"] = "Стоп",
        ["app.ready"] = "Готов",
        ["app.saved"] = "Сохранено",
        ["app.stopped"] = "Остановлено",
        ["app.tray.minimized"] = "Свёрнуто в трей",
        ["app.tray.running"] = "Работает в трее. Выход — из меню иконки.",
        ["app.tray.tip.run"] = "Proxilience · работает",
        ["app.tray.tip.stop"] = "Proxilience · стоп",
        ["app.tab.proxy"] = "Прокси",
        ["app.tab.rules"] = "Правила",
        ["app.tab.bypass"] = "Обход",
        ["app.tab.log"] = "Журнал",
        ["app.tab.settings"] = "Параметры",
        ["app.profile"] = "Профиль",
        ["app.profile.add"] = "+ профиль",
        ["app.profile.remove"] = "Удалить",
        ["app.host"] = "Хост / ip:port:user:pass",
        ["app.port"] = "Порт",
        ["app.user"] = "Логин",
        ["app.pass"] = "Пароль",
        ["app.protocol"] = "Протокол",
        ["app.allTraffic"] = "Весь трафик через прокси",
        ["app.test"] = "Проверить прокси",
        ["app.save"] = "Сохранить",
        ["app.state"] = "Состояние",
        ["app.readiness"] = "Готовность",
        ["app.ready.ok"] = "Всё готово к работе",
        ["app.ready.pending"] = "Компоненты подтянутся при первом старте",
        ["app.version"] = "Версия",
        ["app.update.components"] = "Обновить компоненты",
        ["app.update.check"] = "Проверить обновления",
        ["app.rules.title"] = "Кого проксировать",
        ["app.rules.hint"] = "Нужны, если «весь трафик» выключен. Импорт: по одному пути на строку.",
        ["app.rules.process"] = "+ процесс",
        ["app.rules.exe"] = "+ exe",
        ["app.rules.folder"] = "+ папка",
        ["app.rules.import"] = "Импорт",
        ["app.bypass.title"] = "Прямой доступ",
        ["app.bypass.hint"] = "Домены и IP/CIDR идут мимо прокси. Примеры: example.com, .cdn.net, 1.2.3.4, 10.0.0.0/8",
        ["app.bypass.add"] = "Добавить",
        ["app.log"] = "Лог",
        ["app.log.all"] = "Все",
        ["app.log.errors"] = "Ошибки",
        ["app.log.info"] = "Инфо",
        ["app.log.copy"] = "Копировать",
        ["app.log.clear"] = "Очистить",
        ["app.log.copied"] = "Лог скопирован",
        ["app.settings.behavior"] = "Поведение",
        ["app.settings.autostart"] = "Запускать с Windows",
        ["app.settings.autostart.hint"] = "После входа Windows попросит разрешение администратора и откроет Proxilience.",
        ["app.settings.startOnLaunch"] = "Сразу Старт при запуске приложения",
        ["app.settings.minTray"] = "Сворачивать в трей",
        ["app.settings.closeTray"] = "Закрытие уводит в трей (выход — из меню трея)",
        ["app.settings.reconnect"] = "Автопереподключение при сбое",
        ["app.settings.language"] = "Язык",
        ["app.settings.onboarding"] = "Показать быстрый старт снова",
        ["app.admin.need"] = "Proxilience нужно запускать от имени администратора.\nРазрешите запрос Windows и откройте программу снова.",
        ["app.admin.banner"] = "Нужны права администратора.",
        ["app.reconnect.off"] = "Прокси остановился. Включите автопереподключение или нажмите Старт.",
        ["app.reconnect.fail"] = "Не удалось переподключиться автоматически. Нажмите Старт ещё раз.",
        ["app.reconnect.try"] = "Сбой — переподключение через {0} с (попытка {1}/5)…",
        ["app.profile.needOne"] = "Нужен хотя бы один профиль.",
        ["app.import.added"] = "Импорт: +{0}",
        ["setup.lang.title"] = "Язык",
        ["setup.lang.subtitle"] = "Выберите язык",
        ["setup.lang.hint"] = "Он станет языком Proxilience по умолчанию.",
        ["setup.header.wizard"] = "Мастер установки",
        ["setup.header.done"] = "Установка завершена",
        ["setup.step"] = "Шаг {0} из {1}",
        ["setup.next"] = "Далее",
        ["setup.back"] = "Назад",
        ["setup.install"] = "Установить",
        ["setup.finish"] = "Готово",
        ["setup.close"] = "Закрыть",
        ["setup.skip"] = "Пропустить",
        ["setup.welcome.title"] = "Добро пожаловать",
        ["setup.welcome.body"] = "Один клик — и Proxilience готов. Все нужные компоненты уже внутри установщика, ничего дополнительно скачивать не нужно.",
        ["setup.welcome.inside"] = "Что внутри",
        ["setup.welcome.bullets"] = "• приложение Proxilience\n• все зависимости для работы\n• ярлыки и запись в «Программы и компоненты»",
        ["setup.welcome.admin"] = "Программу нужно запускать от имени администратора — Windows спросит разрешение сама.",
        ["setup.options.title"] = "Куда установить",
        ["setup.options.folder"] = "Папка",
        ["setup.options.browse"] = "Обзор",
        ["setup.options.desktop"] = "Ярлык на рабочем столе",
        ["setup.options.start"] = "Ярлык в меню Пуск",
        ["setup.options.launch"] = "Запустить Proxilience после установки",
        ["setup.progress"] = "Установка…",
        ["setup.progress.copy"] = "Распаковываю приложение и компоненты",
        ["setup.progress.files"] = "Копирую файлы…",
        ["setup.progress.shortcuts"] = "Ярлыки и регистрация",
        ["setup.done.title"] = "Готово",
        ["setup.done.body"] = "Proxilience установлен. Можно запускать.",
        ["setup.error"] = "Ошибка",
        ["setup.log.prep"] = "Подготовка…",
        ["setup.log.files"] = "Файлы на месте",
        ["setup.log.components"] = "Сетевые компоненты на месте",
        ["setup.log.desktop"] = "Ярлык: рабочий стол",
        ["setup.log.start"] = "Ярлык: Пуск",
        ["setup.log.ok"] = "OK — всё нужное уже в установке",
        ["setup.missing.components"] = "В пакете не хватает компонентов. Пересоберите установщик через build.ps1.",
        ["setup.path.required"] = "Укажите папку установки.",
        ["setup.missing.exe"] = "После распаковки не найден Proxilience.exe.",
        ["onboard.s1"] = "Шаг 1 · Прокси",
        ["onboard.s2"] = "Шаг 2 · Кого проксировать",
        ["onboard.s3"] = "Шаг 3 · Запуск",
        ["onboard.s1.hint"] = "Вставьте строку прокси или заполните поля. Формат: host:port:user:pass",
        ["onboard.s2.hint"] = "По умолчанию проксируется только выбранные программы. Добавьте exe или папку — например Cursor.",
        ["onboard.s2.all"] = "Пока гнать весь трафик через прокси",
        ["onboard.s2.more"] = "Правила можно добавить позже: «+ exe», «+ папка» или из списка процессов.",
        ["onboard.s3.hint"] = "При запуске Windows попросит разрешение администратора — так работает системный прокси. Потом приложение может жить в трее.",
        ["onboard.autostart"] = "Запускать с Windows",
        ["onboard.start"] = "Сразу включать прокси после запуска",
        ["onboard.next"] = "Далее",
        ["onboard.done"] = "Готово",
        ["onboard.back"] = "Назад",
        ["onboard.skip"] = "Пропустить",
        ["picker.title"] = "Запущенные процессы",
        ["picker.pick"] = "Выберите процесс",
        ["picker.refresh"] = "Обновить",
        ["picker.cancel"] = "Отмена",
        ["picker.add"] = "Добавить",
        ["picker.needPath"] = "Выберите процесс с доступным путём."
    };

    private static Dictionary<string, string> Es() => new()
    {
        ["app.start"] = "Iniciar", ["app.stop"] = "Detener", ["app.status.running"] = "En ejecución", ["app.status.stop"] = "Detenido",
        ["app.tab.proxy"] = "Proxy", ["app.tab.rules"] = "Reglas", ["app.tab.bypass"] = "Excepciones", ["app.tab.log"] = "Registro", ["app.tab.settings"] = "Ajustes",
        ["app.settings.autostart"] = "Iniciar con Windows", ["app.settings.language"] = "Idioma", ["app.test"] = "Probar proxy", ["app.save"] = "Guardar",
        ["app.allTraffic"] = "Todo el tráfico por el proxy", ["setup.lang.title"] = "Idioma", ["setup.lang.subtitle"] = "Elige tu idioma",
        ["setup.next"] = "Siguiente", ["setup.back"] = "Atrás", ["setup.install"] = "Instalar", ["setup.finish"] = "Listo",
        ["setup.welcome.title"] = "Bienvenido", ["setup.welcome.body"] = "Un clic y Proxilience está listo. Todo lo necesario ya está en el instalador.",
        ["setup.options.title"] = "Ubicación", ["setup.options.desktop"] = "Acceso directo en el escritorio", ["setup.options.launch"] = "Abrir Proxilience al terminar",
        ["setup.done.title"] = "Listo", ["setup.done.body"] = "Proxilience está instalado.", ["app.ready"] = "Listo", ["app.saved"] = "Guardado"
    };

    private static Dictionary<string, string> De() => new()
    {
        ["app.start"] = "Start", ["app.stop"] = "Stopp", ["app.status.running"] = "Aktiv", ["app.status.stop"] = "Gestoppt",
        ["app.tab.proxy"] = "Proxy", ["app.tab.rules"] = "Regeln", ["app.tab.bypass"] = "Umgehung", ["app.tab.log"] = "Protokoll", ["app.tab.settings"] = "Einstellungen",
        ["app.settings.autostart"] = "Mit Windows starten", ["app.settings.language"] = "Sprache", ["app.test"] = "Proxy testen", ["app.save"] = "Speichern",
        ["app.allTraffic"] = "Gesamter Verkehr über Proxy", ["setup.lang.title"] = "Sprache", ["setup.lang.subtitle"] = "Sprache wählen",
        ["setup.next"] = "Weiter", ["setup.back"] = "Zurück", ["setup.install"] = "Installieren", ["setup.finish"] = "Fertig",
        ["setup.welcome.title"] = "Willkommen", ["setup.welcome.body"] = "Ein Klick — Proxilience ist bereit. Alles Nötige steckt bereits im Installer.",
        ["setup.options.title"] = "Installationsordner", ["setup.options.desktop"] = "Desktop-Verknüpfung", ["setup.options.launch"] = "Proxilience nach der Installation starten",
        ["setup.done.title"] = "Fertig", ["setup.done.body"] = "Proxilience ist installiert.", ["app.ready"] = "Bereit", ["app.saved"] = "Gespeichert"
    };

    private static Dictionary<string, string> Pl() => new()
    {
        ["app.start"] = "Start", ["app.stop"] = "Stop", ["app.status.running"] = "Działa", ["app.status.stop"] = "Zatrzymany",
        ["app.tab.proxy"] = "Proxy", ["app.tab.rules"] = "Reguły", ["app.tab.bypass"] = "Pomijanie", ["app.tab.log"] = "Dziennik", ["app.tab.settings"] = "Ustawienia",
        ["app.settings.autostart"] = "Uruchamiaj z Windows", ["app.settings.language"] = "Język", ["app.test"] = "Sprawdź proxy", ["app.save"] = "Zapisz",
        ["setup.lang.title"] = "Język", ["setup.lang.subtitle"] = "Wybierz język", ["setup.next"] = "Dalej", ["setup.back"] = "Wstecz",
        ["setup.install"] = "Zainstaluj", ["setup.finish"] = "Gotowe", ["setup.welcome.title"] = "Witamy",
        ["setup.welcome.body"] = "Jeden klik — Proxilience gotowy. Wszystko jest już w instalatorze.",
        ["setup.done.title"] = "Gotowe", ["setup.done.body"] = "Proxilience został zainstalowany.", ["app.ready"] = "Gotowy", ["app.saved"] = "Zapisano"
    };

    private static Dictionary<string, string> It() => new()
    {
        ["app.start"] = "Avvia", ["app.stop"] = "Stop", ["app.status.running"] = "In esecuzione", ["app.status.stop"] = "Fermo",
        ["app.tab.settings"] = "Impostazioni", ["app.settings.autostart"] = "Avvia con Windows", ["app.settings.language"] = "Lingua",
        ["app.test"] = "Verifica proxy", ["app.save"] = "Salva", ["setup.lang.title"] = "Lingua", ["setup.lang.subtitle"] = "Scegli la lingua",
        ["setup.next"] = "Avanti", ["setup.back"] = "Indietro", ["setup.install"] = "Installa", ["setup.finish"] = "Fine",
        ["setup.welcome.title"] = "Benvenuto", ["setup.welcome.body"] = "Un clic e Proxilience è pronto. Tutto è già nell'installer.",
        ["setup.done.title"] = "Fatto", ["setup.done.body"] = "Proxilience è installato.", ["app.ready"] = "Pronto", ["app.saved"] = "Salvato"
    };

    private static Dictionary<string, string> Fr() => new()
    {
        ["app.start"] = "Démarrer", ["app.stop"] = "Arrêter", ["app.status.running"] = "En cours", ["app.status.stop"] = "Arrêté",
        ["app.tab.settings"] = "Paramètres", ["app.settings.autostart"] = "Lancer avec Windows", ["app.settings.language"] = "Langue",
        ["app.test"] = "Tester le proxy", ["app.save"] = "Enregistrer", ["setup.lang.title"] = "Langue", ["setup.lang.subtitle"] = "Choisissez la langue",
        ["setup.next"] = "Suivant", ["setup.back"] = "Retour", ["setup.install"] = "Installer", ["setup.finish"] = "Terminer",
        ["setup.welcome.title"] = "Bienvenue", ["setup.welcome.body"] = "Un clic et Proxilience est prêt. Tout est déjà dans l'installateur.",
        ["setup.done.title"] = "Terminé", ["setup.done.body"] = "Proxilience est installé.", ["app.ready"] = "Prêt", ["app.saved"] = "Enregistré"
    };

    private static Dictionary<string, string> ZhCn() => new()
    {
        ["app.start"] = "启动", ["app.stop"] = "停止", ["app.status.running"] = "运行中", ["app.status.stop"] = "已停止",
        ["app.tab.proxy"] = "代理", ["app.tab.rules"] = "规则", ["app.tab.bypass"] = "直连", ["app.tab.log"] = "日志", ["app.tab.settings"] = "设置",
        ["app.settings.autostart"] = "开机启动", ["app.settings.language"] = "语言", ["app.test"] = "测试代理", ["app.save"] = "保存",
        ["app.allTraffic"] = "全部流量走代理", ["setup.lang.title"] = "语言", ["setup.lang.subtitle"] = "选择语言",
        ["setup.next"] = "下一步", ["setup.back"] = "上一步", ["setup.install"] = "安装", ["setup.finish"] = "完成",
        ["setup.welcome.title"] = "欢迎", ["setup.welcome.body"] = "一键即可使用 Proxilience。安装包已包含全部组件。",
        ["setup.done.title"] = "完成", ["setup.done.body"] = "Proxilience 已安装。", ["app.ready"] = "就绪", ["app.saved"] = "已保存"
    };

    private static Dictionary<string, string> ZhTw() => new()
    {
        ["app.start"] = "啟動", ["app.stop"] = "停止", ["app.status.running"] = "執行中", ["app.status.stop"] = "已停止",
        ["app.tab.proxy"] = "代理", ["app.tab.rules"] = "規則", ["app.tab.bypass"] = "直連", ["app.tab.log"] = "日誌", ["app.tab.settings"] = "設定",
        ["app.settings.autostart"] = "開機啟動", ["app.settings.language"] = "語言", ["app.test"] = "測試代理", ["app.save"] = "儲存",
        ["setup.lang.title"] = "語言", ["setup.lang.subtitle"] = "選擇語言", ["setup.next"] = "下一步", ["setup.back"] = "上一步",
        ["setup.install"] = "安裝", ["setup.finish"] = "完成", ["setup.welcome.title"] = "歡迎",
        ["setup.welcome.body"] = "一鍵即可使用 Proxilience。安裝程式已包含全部元件。",
        ["setup.done.title"] = "完成", ["setup.done.body"] = "Proxilience 已安裝。", ["app.ready"] = "就緒", ["app.saved"] = "已儲存"
    };

    private static Dictionary<string, string> Ja() => new()
    {
        ["app.start"] = "開始", ["app.stop"] = "停止", ["app.status.running"] = "実行中", ["app.status.stop"] = "停止中",
        ["app.tab.settings"] = "設定", ["app.settings.autostart"] = "Windows と同時に起動", ["app.settings.language"] = "言語",
        ["app.test"] = "プロキシをテスト", ["app.save"] = "保存", ["setup.lang.title"] = "言語", ["setup.lang.subtitle"] = "言語を選択",
        ["setup.next"] = "次へ", ["setup.back"] = "戻る", ["setup.install"] = "インストール", ["setup.finish"] = "完了",
        ["setup.welcome.title"] = "ようこそ", ["setup.welcome.body"] = "ワンクリックで Proxilience の準備完了。必要なものはインストーラーに含まれています。",
        ["setup.done.title"] = "完了", ["setup.done.body"] = "Proxilience をインストールしました。", ["app.ready"] = "準備完了", ["app.saved"] = "保存しました"
    };

    private static Dictionary<string, string> Kk() => new()
    {
        ["app.start"] = "Бастау", ["app.stop"] = "Тоқтату", ["app.status.running"] = "Жұмыс істеп тұр", ["app.status.stop"] = "Тоқтатылған",
        ["app.tab.settings"] = "Параметрлер", ["app.settings.autostart"] = "Windows-пен бірге іске қосу", ["app.settings.language"] = "Тіл",
        ["app.test"] = "Проксиді тексеру", ["app.save"] = "Сақтау", ["setup.lang.title"] = "Тіл", ["setup.lang.subtitle"] = "Тілді таңдаңыз",
        ["setup.next"] = "Келесі", ["setup.back"] = "Артқа", ["setup.install"] = "Орнату", ["setup.finish"] = "Дайын",
        ["setup.welcome.title"] = "Қош келдіңіз", ["setup.welcome.body"] = "Бір басу — Proxilience дайын. Қажеттінің бәрі орнатқышта.",
        ["setup.done.title"] = "Дайын", ["setup.done.body"] = "Proxilience орнатылды.", ["app.ready"] = "Дайын", ["app.saved"] = "Сақталды"
    };

    private static Dictionary<string, string> Uk() => new()
    {
        ["app.start"] = "Старт", ["app.stop"] = "Стоп", ["app.status.running"] = "Працює", ["app.status.stop"] = "Зупинено",
        ["app.tab.settings"] = "Параметри", ["app.settings.autostart"] = "Запускати з Windows", ["app.settings.language"] = "Мова",
        ["app.test"] = "Перевірити проксі", ["app.save"] = "Зберегти", ["setup.lang.title"] = "Мова", ["setup.lang.subtitle"] = "Оберіть мову",
        ["setup.next"] = "Далі", ["setup.back"] = "Назад", ["setup.install"] = "Встановити", ["setup.finish"] = "Готово",
        ["setup.welcome.title"] = "Ласкаво просимо", ["setup.welcome.body"] = "Один клік — і Proxilience готовий. Усе потрібне вже в установнику.",
        ["setup.done.title"] = "Готово", ["setup.done.body"] = "Proxilience встановлено.", ["app.ready"] = "Готово", ["app.saved"] = "Збережено"
    };

    private static Dictionary<string, string> PtBr() => new()
    {
        ["app.start"] = "Iniciar", ["app.stop"] = "Parar", ["app.status.running"] = "Em execução", ["app.status.stop"] = "Parado",
        ["app.tab.settings"] = "Configurações", ["app.settings.autostart"] = "Iniciar com o Windows", ["app.settings.language"] = "Idioma",
        ["setup.lang.title"] = "Idioma", ["setup.lang.subtitle"] = "Escolha o idioma", ["setup.next"] = "Avançar", ["setup.back"] = "Voltar",
        ["setup.install"] = "Instalar", ["setup.finish"] = "Concluir", ["setup.welcome.title"] = "Bem-vindo",
        ["setup.welcome.body"] = "Um clique e o Proxilience está pronto. Tudo já está no instalador.",
        ["setup.done.title"] = "Pronto", ["setup.done.body"] = "Proxilience instalado.", ["app.ready"] = "Pronto", ["app.saved"] = "Salvo"
    };

    private static Dictionary<string, string> Tr() => new()
    {
        ["app.start"] = "Başlat", ["app.stop"] = "Durdur", ["app.status.running"] = "Çalışıyor", ["app.status.stop"] = "Durdu",
        ["app.tab.settings"] = "Ayarlar", ["app.settings.autostart"] = "Windows ile başlat", ["app.settings.language"] = "Dil",
        ["setup.lang.title"] = "Dil", ["setup.lang.subtitle"] = "Dil seçin", ["setup.next"] = "İleri", ["setup.back"] = "Geri",
        ["setup.install"] = "Kur", ["setup.finish"] = "Bitir", ["setup.welcome.title"] = "Hoş geldiniz",
        ["setup.welcome.body"] = "Tek tıkla Proxilience hazır. Gerekli her şey kurulumda.",
        ["setup.done.title"] = "Tamam", ["setup.done.body"] = "Proxilience kuruldu.", ["app.ready"] = "Hazır", ["app.saved"] = "Kaydedildi"
    };

    private static Dictionary<string, string> Ko() => new()
    {
        ["app.start"] = "시작", ["app.stop"] = "중지", ["app.status.running"] = "실행 중", ["app.status.stop"] = "중지됨",
        ["app.tab.settings"] = "설정", ["app.settings.autostart"] = "Windows와 함께 시작", ["app.settings.language"] = "언어",
        ["setup.lang.title"] = "언어", ["setup.lang.subtitle"] = "언어 선택", ["setup.next"] = "다음", ["setup.back"] = "뒤로",
        ["setup.install"] = "설치", ["setup.finish"] = "완료", ["setup.welcome.title"] = "환영합니다",
        ["setup.welcome.body"] = "한 번의 클릭으로 Proxilience가 준비됩니다. 필요한 것은 모두 설치 파일에 있습니다.",
        ["setup.done.title"] = "완료", ["setup.done.body"] = "Proxilience가 설치되었습니다.", ["app.ready"] = "준비됨", ["app.saved"] = "저장됨"
    };

    private static Dictionary<string, string> Nl() => new()
    {
        ["app.start"] = "Start", ["app.stop"] = "Stop", ["app.status.running"] = "Actief", ["app.status.stop"] = "Gestopt",
        ["app.tab.settings"] = "Instellingen", ["app.settings.autostart"] = "Starten met Windows", ["app.settings.language"] = "Taal",
        ["setup.lang.title"] = "Taal", ["setup.lang.subtitle"] = "Kies je taal", ["setup.next"] = "Volgende", ["setup.back"] = "Terug",
        ["setup.install"] = "Installeren", ["setup.finish"] = "Klaar", ["setup.welcome.title"] = "Welkom",
        ["setup.welcome.body"] = "Eén klik en Proxilience is klaar. Alles zit al in de installer.",
        ["setup.done.title"] = "Klaar", ["setup.done.body"] = "Proxilience is geïnstalleerd.", ["app.ready"] = "Klaar", ["app.saved"] = "Opgeslagen"
    };

    private static Dictionary<string, string> Cs() => new()
    {
        ["app.start"] = "Start", ["app.stop"] = "Stop", ["app.status.running"] = "Běží", ["app.status.stop"] = "Zastaveno",
        ["app.tab.settings"] = "Nastavení", ["app.settings.autostart"] = "Spouštět s Windows", ["app.settings.language"] = "Jazyk",
        ["setup.lang.title"] = "Jazyk", ["setup.lang.subtitle"] = "Vyberte jazyk", ["setup.next"] = "Další", ["setup.back"] = "Zpět",
        ["setup.install"] = "Nainstalovat", ["setup.finish"] = "Hotovo", ["setup.welcome.title"] = "Vítejte",
        ["setup.welcome.body"] = "Jedno kliknutí a Proxilience je připraven. Vše je už v instalátoru.",
        ["setup.done.title"] = "Hotovo", ["setup.done.body"] = "Proxilience je nainstalován.", ["app.ready"] = "Připraveno", ["app.saved"] = "Uloženo"
    };

    private static Dictionary<string, string> Vi() => new()
    {
        ["app.start"] = "Bắt đầu", ["app.stop"] = "Dừng", ["app.status.running"] = "Đang chạy", ["app.status.stop"] = "Đã dừng",
        ["app.tab.settings"] = "Cài đặt", ["app.settings.autostart"] = "Chạy cùng Windows", ["app.settings.language"] = "Ngôn ngữ",
        ["setup.lang.title"] = "Ngôn ngữ", ["setup.lang.subtitle"] = "Chọn ngôn ngữ", ["setup.next"] = "Tiếp", ["setup.back"] = "Quay lại",
        ["setup.install"] = "Cài đặt", ["setup.finish"] = "Xong", ["setup.welcome.title"] = "Chào mừng",
        ["setup.welcome.body"] = "Một cú nhấp và Proxilience sẵn sàng. Mọi thứ đã có trong trình cài đặt.",
        ["setup.done.title"] = "Xong", ["setup.done.body"] = "Đã cài Proxilience.", ["app.ready"] = "Sẵn sàng", ["app.saved"] = "Đã lưu"
    };
}
