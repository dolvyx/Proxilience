/** Desktop i18n bridge — subset of tools/gen_loc.py EN keys; extend via packages/i18n. */
const catalogs: Record<string, Record<string, string>> = {
  en: {
    "app.start": "Start",
    "app.stop": "Stop",
    "app.status.running": "Running",
    "app.status.stop": "Stopped",
    "app.tab.proxy": "Proxy",
    "app.tab.rules": "Rules",
    "app.tab.bypass": "Bypass",
    "app.tab.log": "Log",
    "app.tab.settings": "Settings",
    "app.nav.config": "CONFIG",
    "app.nav.runtime": "RUNTIME",
    "app.nav.system": "SYSTEM",
    "app.proxy.paste": "Paste",
    "app.proxy.pasteProfile": "Paste as profile",
    "app.allTraffic": "All traffic through proxy",
    "app.profile": "Profile",
    "app.log.export": "Export…",
    "app.saved": "Saved",
    "settings.autostart": "Start with OS (Task Scheduler / LaunchAgent / autostart)",
    "rules.add": "Add rule path",
    "bypass.add": "Add bypass host",
    "hint.ready": "Ready — press Start",
  },
  ru: {
    "app.start": "Старт",
    "app.stop": "Стоп",
    "app.status.running": "Работает",
    "app.status.stop": "Остановлено",
    "app.tab.proxy": "Прокси",
    "app.tab.rules": "Правила",
    "app.tab.bypass": "Обход",
    "app.tab.log": "Журнал",
    "app.tab.settings": "Настройки",
    "app.nav.config": "КОНФИГ",
    "app.nav.runtime": "РАНТАЙМ",
    "app.nav.system": "СИСТЕМА",
    "app.proxy.paste": "Вставить",
    "app.proxy.pasteProfile": "Вставить как профиль",
    "app.allTraffic": "Весь трафик через прокси",
    "app.profile": "Профиль",
    "app.log.export": "Экспорт…",
    "app.saved": "Сохранено",
    "settings.autostart": "Автозапуск с ОС",
    "rules.add": "Добавить путь правила",
    "bypass.add": "Добавить bypass",
    "hint.ready": "Готово — нажмите Старт",
  },
};

let lang = "en";

export function setLang(code: string) {
  lang = catalogs[code] ? code : "en";
}

export function t(key: string): string {
  return catalogs[lang]?.[key] ?? catalogs.en[key] ?? key;
}

export const languages = [
  { code: "en", name: "English" },
  { code: "ru", name: "Русский" },
];
