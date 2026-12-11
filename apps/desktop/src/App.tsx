import { createSignal, onMount, Show, For } from "solid-js";
import { invoke } from "@tauri-apps/api/core";
import { languages, setLang, t } from "./i18n";

type ProxySettings = {
  protocol: string;
  host: string;
  port: number;
};

type AppConfig = {
  proxy: ProxySettings;
  proxyAllTraffic: boolean;
  startWithOs: boolean;
  profiles: { id: string; name: string }[];
  activeProfileId?: string | null;
  rules: { id: string; path: string; enabled: boolean; kind: string }[];
  bypassHosts: string[];
  uiLanguage: string;
};

export default function App() {
  const [section, setSection] = createSignal<"proxy" | "rules" | "bypass" | "log" | "settings">(
    "proxy",
  );
  const [config, setConfig] = createSignal<AppConfig | null>(null);
  const [running, setRunning] = createSignal(false);
  const [logs, setLogs] = createSignal<string[]>([]);
  const [hint, setHint] = createSignal("—");
  const [paste, setPaste] = createSignal("");
  const [rulePath, setRulePath] = createSignal("");
  const [bypassHost, setBypassHost] = createSignal("");
  const [statusMsg, setStatusMsg] = createSignal("");
  const [, setTick] = createSignal(0);

  async function refresh() {
    const cfg = await invoke<AppConfig>("get_config");
    setConfig(cfg);
    setLang(cfg.uiLanguage || "en");
    const st = await invoke<{ running: boolean }>("engine_status");
    setRunning(st.running);
    setHint(await invoke<string>("traffic_hint"));
    setLogs(await invoke<string[]>("fetch_engine_logs"));
    setTick((n) => n + 1);
  }

  onMount(() => {
    refresh();
    const id = setInterval(refresh, 2500);
    return () => clearInterval(id);
  });

  async function start() {
    try {
      await invoke("engine_start");
      setStatusMsg("Started");
    } catch (e) {
      setStatusMsg(String(e));
    }
    refresh();
  }

  async function stop() {
    await invoke("engine_stop");
    setStatusMsg("Stopped");
    refresh();
  }

  async function doPaste(asProfile = false) {
    const text = paste().trim() || (await navigator.clipboard.readText());
    const cmd = asProfile ? "paste_as_profile" : "import_clipboard";
    const summary = await invoke<string>(cmd, { text });
    setStatusMsg(asProfile ? `Profile: ${summary}` : `Imported: ${summary}`);
    refresh();
  }

  async function save(next?: AppConfig) {
    const cfg = next ?? config();
    if (!cfg) return;
    await invoke("save_app_config", { cfg });
    setStatusMsg(t("app.saved"));
    refresh();
  }

  async function selectProfile(id: string) {
    const cfg = config();
    if (!cfg) return;
    const next = { ...cfg, activeProfileId: id };
    await save(next);
  }

  async function addRule() {
    const path = rulePath().trim();
    if (!path || !config()) return;
    const cfg = config()!;
    const rule = {
      id: crypto.randomUUID().replace(/-/g, ""),
      kind: "executable",
      path,
      enabled: true,
    };
    await save({ ...cfg, rules: [...cfg.rules, rule] });
    setRulePath("");
  }

  async function addBypass() {
    const host = bypassHost().trim();
    if (!host || !config()) return;
    const cfg = config()!;
    if (cfg.bypassHosts.includes(host)) return;
    await save({ ...cfg, bypassHosts: [...cfg.bypassHosts, host] });
    setBypassHost("");
  }

  async function exportDiag() {
    const blob = await invoke<string>("export_diagnostics");
    await navigator.clipboard.writeText(blob);
    setStatusMsg("Diagnostics copied to clipboard");
  }

  const cfg = () => config();

  return (
    <div class="app">
      <header class="top">
        <div class="brand">
          <span class="accent-bar" />
          <div>
            <div class="title">
              Proxilience <span class="ops">· OPS</span>
            </div>
            <div class="sub">2.0.0 — {hint()}</div>
          </div>
        </div>
        <div class="actions">
          <span class={"pill " + (running() ? "on" : "off")}>
            {running() ? t("app.status.running") : t("app.status.stop")}
          </span>
          <button class="btn primary" disabled={running()} onClick={start}>
            {t("app.start")}
          </button>
          <button class="btn danger" disabled={!running()} onClick={stop}>
            {t("app.stop")}
          </button>
        </div>
      </header>

      <div class="body">
        <nav class="nav">
          <div class="nav-section">{t("app.nav.config")}</div>
          <button
            class={section() === "proxy" ? "nav active" : "nav"}
            onClick={() => setSection("proxy")}
          >
            {t("app.tab.proxy")}
          </button>
          <button
            class={section() === "rules" ? "nav active" : "nav"}
            onClick={() => setSection("rules")}
          >
            {t("app.tab.rules")}
          </button>
          <button
            class={section() === "bypass" ? "nav active" : "nav"}
            onClick={() => setSection("bypass")}
          >
            {t("app.tab.bypass")}
          </button>
          <div class="nav-section">{t("app.nav.runtime")}</div>
          <button class={section() === "log" ? "nav active" : "nav"} onClick={() => setSection("log")}>
            {t("app.tab.log")}
          </button>
          <div class="nav-section">{t("app.nav.system")}</div>
          <button
            class={section() === "settings" ? "nav active" : "nav"}
            onClick={() => setSection("settings")}
          >
            {t("app.tab.settings")}
          </button>
        </nav>

        <main class="content">
          <Show when={statusMsg()}>
            <div class="banner">{statusMsg()}</div>
          </Show>

          <Show when={section() === "proxy" && cfg()}>
            <div class="card">
              <h2>Endpoint</h2>
              <p class="mono">
                {cfg()!.proxy.protocol} {cfg()!.proxy.host}:{cfg()!.proxy.port}
              </p>
              <label class="field">
                {t("app.profile")}
                <select
                  class="input"
                  value={cfg()!.activeProfileId ?? ""}
                  onChange={(e) => selectProfile(e.currentTarget.value)}
                >
                  <For each={cfg()!.profiles}>
                    {(p) => <option value={p.id}>{p.name}</option>}
                  </For>
                </select>
              </label>
              <label class="check">
                <input
                  type="checkbox"
                  checked={cfg()!.proxyAllTraffic}
                  onChange={(e) =>
                    setConfig({ ...cfg()!, proxyAllTraffic: e.currentTarget.checked })
                  }
                />
                {t("app.allTraffic")}
              </label>
              <textarea
                class="input"
                placeholder="Paste proxy / WireGuard / URI…"
                value={paste()}
                onInput={(e) => setPaste(e.currentTarget.value)}
              />
              <div class="row">
                <button class="btn" onClick={() => doPaste(false)}>
                  {t("app.proxy.paste")}
                </button>
                <button class="btn ghost" onClick={() => doPaste(true)}>
                  {t("app.proxy.pasteProfile")}
                </button>
                <button class="btn ghost" onClick={() => save()}>
                  {t("app.saved")}
                </button>
              </div>
            </div>
          </Show>

          <Show when={section() === "rules" && cfg()}>
            <div class="card">
              <h2>{t("app.tab.rules")}</h2>
              <ul class="list">
                <For each={cfg()!.rules}>
                  {(r) => (
                    <li>
                      <span class="mono">{r.kind}</span> {r.path}
                    </li>
                  )}
                </For>
              </ul>
              <div class="row">
                <input
                  class="input grow"
                  placeholder="chrome.exe or C:\\Apps\\Cursor"
                  value={rulePath()}
                  onInput={(e) => setRulePath(e.currentTarget.value)}
                />
                <button class="btn" onClick={addRule}>
                  {t("rules.add")}
                </button>
              </div>
            </div>
          </Show>

          <Show when={section() === "bypass" && cfg()}>
            <div class="card">
              <h2>{t("app.tab.bypass")}</h2>
              <ul class="list">
                <For each={cfg()!.bypassHosts}>{(h) => <li class="mono">{h}</li>}</For>
              </ul>
              <div class="row">
                <input
                  class="input grow"
                  placeholder="example.com or 10.0.0.0/8"
                  value={bypassHost()}
                  onInput={(e) => setBypassHost(e.currentTarget.value)}
                />
                <button class="btn" onClick={addBypass}>
                  {t("bypass.add")}
                </button>
              </div>
            </div>
          </Show>

          <Show when={section() === "log"}>
            <div class="card log">
              <div class="row">
                <h2>{t("app.tab.log")}</h2>
                <button class="btn ghost" onClick={exportDiag}>
                  {t("app.log.export")}
                </button>
              </div>
              <pre class="mono log-pre">
                <For each={logs()}>{(l) => <div>{l}</div>}</For>
              </pre>
            </div>
          </Show>

          <Show when={section() === "settings" && cfg()}>
            <div class="card">
              <h2>Behavior</h2>
              <label class="check">
                <input
                  type="checkbox"
                  checked={cfg()!.startWithOs}
                  onChange={async (e) => {
                    await invoke("set_autostart", { enabled: e.currentTarget.checked });
                    refresh();
                  }}
                />
                {t("settings.autostart")}
              </label>
              <label class="field">
                Language
                <select
                  class="input"
                  value={cfg()!.uiLanguage || "en"}
                  onChange={async (e) => {
                    const next = { ...cfg()!, uiLanguage: e.currentTarget.value };
                    setLang(next.uiLanguage);
                    await save(next);
                  }}
                >
                  <For each={languages}>{(l) => <option value={l.code}>{l.name}</option>}</For>
                </select>
              </label>
            </div>
          </Show>
        </main>
      </div>
    </div>
  );
}
