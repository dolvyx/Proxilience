import { createSignal, onMount, Show, For } from "solid-js";
import { invoke } from "@tauri-apps/api/core";
import { languages, setLang, t } from "./i18n";

type ProxySettings = {
  protocol: string;
  host: string;
  port: number;
  username: string;
  password: string;
  tlsToProxy: boolean;
  httpPort: number;
  socksPort: number;
  wgPrivateKey: string;
  wgPublicKey: string;
  wgPresharedKey: string;
  wgLocalAddress: string;
  wgDns: string;
  wgAllowedIps: string;
  wgKeepalive: number;
  ssMethod: string;
  uuid: string;
  alterId: number;
  security: string;
  flow: string;
  network: string;
  sni: string;
  tlsEnabled: boolean;
};

type Profile = {
  id: string;
  name: string;
  proxy?: ProxySettings;
  rules?: { id: string; path: string; enabled: boolean; kind: string }[];
  bypassHosts?: string[];
  proxyAllTraffic?: boolean;
};

type AppConfig = {
  proxy: ProxySettings;
  proxyAllTraffic: boolean;
  startWithOs: boolean;
  startElevated: boolean;
  uiTheme: string;
  profiles: Profile[];
  activeProfileId?: string | null;
  rules: { id: string; path: string; enabled: boolean; kind: string }[];
  bypassHosts: string[];
  uiLanguage: string;
};

const protocols = [
  { id: "http", label: "HTTP" },
  { id: "socks5", label: "SOCKS5" },
  { id: "shadowsocks", label: "Shadowsocks" },
  { id: "vmess", label: "VMess" },
  { id: "vless", label: "VLESS" },
  { id: "trojan", label: "Trojan" },
  { id: "wireGuard", label: "WireGuard" },
];

function blankProxy(protocol: string, current?: ProxySettings): ProxySettings {
  return {
    protocol,
    host: current?.host ?? "",
    port: current?.port ?? (protocol === "socks5" ? 1080 : protocol === "http" ? 8080 : 443),
    username: current?.username ?? "",
    password: current?.password ?? "",
    tlsToProxy: current?.tlsToProxy ?? false,
    httpPort: current?.httpPort ?? 63728,
    socksPort: current?.socksPort ?? 63729,
    wgPrivateKey: current?.wgPrivateKey ?? "",
    wgPublicKey: current?.wgPublicKey ?? "",
    wgPresharedKey: current?.wgPresharedKey ?? "",
    wgLocalAddress: current?.wgLocalAddress ?? "",
    wgDns: current?.wgDns ?? "",
    wgAllowedIps: current?.wgAllowedIps ?? "0.0.0.0/0, ::/0",
    wgKeepalive: current?.wgKeepalive ?? 25,
    ssMethod: current?.ssMethod ?? "aes-256-gcm",
    uuid: current?.uuid ?? "",
    alterId: current?.alterId ?? 0,
    security: current?.security ?? "auto",
    flow: current?.flow ?? "",
    network: current?.network ?? "tcp",
    sni: current?.sni ?? "",
    tlsEnabled: current?.tlsEnabled ?? true,
  };
}

export default function App() {
  const [section, setSection] = createSignal<"profiles" | "profile-edit" | "log" | "settings">(
    "profiles",
  );
  const [editTab, setEditTab] = createSignal<"proxy" | "rules" | "bypass">("proxy");
  const [config, setConfig] = createSignal<AppConfig | null>(null);
  const [running, setRunning] = createSignal(false);
  const [logs, setLogs] = createSignal<string[]>([]);
  const [hint, setHint] = createSignal("—");
  const [paste, setPaste] = createSignal("");
  const [rulePath, setRulePath] = createSignal("");
  const [bypassHost, setBypassHost] = createSignal("");
  const [statusMsg, setStatusMsg] = createSignal("");
  const [chosenType, setChosenType] = createSignal<string | null>(null);
  const [draft, setDraft] = createSignal<ProxySettings | null>(null);
  const [systemTheme, setSystemTheme] = createSignal("dark");
  const [renameDraft, setRenameDraft] = createSignal("");
  const [, setTick] = createSignal(0);

  function applyTheme(cfg: AppConfig | null, system: string) {
    const mode = cfg?.uiTheme || "system";
    const resolved = mode === "system" ? system : mode;
    document.documentElement.dataset.theme = resolved === "light" ? "light" : "dark";
    try {
      localStorage.setItem("proxilience.uiTheme", mode);
    } catch {
      /* ignore quota / private mode */
    }
  }

  async function refresh() {
    const cfg = await invoke<AppConfig>("get_config");
    setConfig(cfg);
    setLang(cfg.uiLanguage || "en");
    const activeName =
      cfg.profiles.find((p) => p.id === cfg.activeProfileId)?.name ?? "";
    if (activeName) setRenameDraft(activeName);
    const system = await invoke<string>("system_theme");
    setSystemTheme(system);
    applyTheme(cfg, system);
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
    await invoke("set_active_profile", { id });
    setStatusMsg(t("app.profile.active"));
    setSection("profiles");
    refresh();
  }

  async function openProfileEdit(id: string) {
    await invoke("set_active_profile", { id });
    setEditTab("proxy");
    setChosenType(null);
    setDraft(null);
    setSection("profile-edit");
    await refresh();
    const cfg = config();
    const name = cfg?.profiles.find((p) => p.id === id)?.name ?? "";
    setRenameDraft(name);
  }

  async function addProfile() {
    const id = await invoke<string>("create_profile", { name: null });
    setStatusMsg(t("app.profile.add"));
    await openProfileEdit(id);
  }

  async function renameActive() {
    const cfg = config();
    const id = cfg?.activeProfileId;
    const name = renameDraft().trim();
    if (!id || !name) return;
    await invoke("rename_profile", { id, name });
    setStatusMsg(t("app.saved"));
    refresh();
  }

  async function deleteActive() {
    const id = config()?.activeProfileId;
    if (!id) return;
    try {
      await invoke("delete_profile", { id });
      setStatusMsg(t("app.profile.remove"));
      setSection("profiles");
      refresh();
    } catch (e) {
      setStatusMsg(String(e));
    }
  }

  function activeProfileName() {
    const cfg = config();
    if (!cfg?.activeProfileId) return "";
    return cfg.profiles.find((p) => p.id === cfg.activeProfileId)?.name ?? "";
  }

  function hasActiveProfile() {
    const cfg = config();
    return Boolean(cfg?.activeProfileId && cfg.profiles.some((p) => p.id === cfg.activeProfileId));
  }

  function openEditor(protocol: string) {
    const current = config()?.proxy;
    const same = current?.protocol === protocol;
    setChosenType(protocol);
    setDraft(blankProxy(protocol, same ? current : undefined));
  }

  function patchDraft(partial: Partial<ProxySettings>) {
    const current = draft();
    if (!current) return;
    setDraft({ ...current, ...partial });
  }

  async function saveDraft() {
    const proxy = draft();
    if (!proxy) return;
    await invoke("save_proxy", { proxy });
    setDraft(null);
    setChosenType(null);
    setStatusMsg(t("app.saved"));
    refresh();
  }

  async function addPicked(kind: "executable" | "folder") {
    const path = await invoke<string | null>(kind === "folder" ? "pick_folder" : "pick_executable");
    if (!path) return;
    await invoke("add_rule", { kind, path });
    setStatusMsg(t("app.saved"));
    refresh();
  }

  async function addRule() {
    const path = rulePath().trim();
    if (!path) return;
    const kind = path.includes("\\") || path.includes("/")
      ? path.toLowerCase().endsWith(".exe")
        ? "executable"
        : "folder"
      : "executable";
    await invoke("add_rule", { kind, path });
    setRulePath("");
    refresh();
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
  const themeLabel = () => {
    const mode = cfg()?.uiTheme || "system";
    const resolved = mode === "system" ? systemTheme() : mode;
    if (mode === "system") return `system → ${resolved}`;
    return `${mode} (system ${systemTheme()})`;
  };

  return (
    <div class="app">
      <header class="top">
        <div class="brand">
          <svg class="mark" viewBox="0 0 32 32" aria-hidden="true">
            <rect x="1" y="1" width="30" height="30" rx="8" fill="currentColor" opacity="0.12" />
            <path d="M8 22V10h7.2c3.4 0 5.4 1.8 5.4 4.6 0 2.9-2 4.6-5.5 4.6H12v2.8H8Zm4-6.1h2.8c1.3 0 2-.6 2-1.6s-.7-1.6-2-1.6H12v3.2Z" fill="currentColor" />
            <path d="M19 20.5 24.5 16 19 11.5" fill="none" stroke="var(--accent)" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" />
          </svg>
          <div>
            <div class="title">Proxilience</div>
            <div class="sub">
              5.0.0 — {activeProfileName() ? `${activeProfileName()} · ` : ""}
              {hint()}
            </div>
          </div>
        </div>
        <div class="actions">
          <span class={"pill " + (running() ? "on" : "off")}>
            {running() ? t("app.status.running") : t("app.status.stop")}
          </span>
          <button class="btn primary" disabled={running() || !hasActiveProfile()} onClick={start}>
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
            class={section() === "profiles" || section() === "profile-edit" ? "nav active" : "nav"}
            onClick={() => setSection("profiles")}
          >
            {t("app.tab.profiles")}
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

          <Show when={section() === "profiles" && cfg()}>
            <div class="panel" data-section="profiles">
              <div class="card">
                <h2>{t("app.tab.profiles")}</h2>
                <p class="muted">{t("app.profile.hint")}</p>
                <div class="row">
                  <button class="btn primary" onClick={addProfile}>
                    {t("app.profile.add")}
                  </button>
                </div>
                <Show
                  when={cfg()!.profiles.length > 0}
                  fallback={
                    <div class="empty-state">
                      <p class="muted">{t("app.profile.empty")}</p>
                      <button class="btn primary" onClick={addProfile}>
                        {t("app.profile.add")}
                      </button>
                    </div>
                  }
                >
                  <ul class="list">
                    <For each={cfg()!.profiles}>
                      {(p) => (
                        <li class={p.id === cfg()!.activeProfileId ? "profile-row active" : "profile-row"}>
                          <div>
                            <strong>{p.name}</strong>
                            <div class="mono muted">
                              {p.id === cfg()!.activeProfileId
                                ? t("app.profile.activeBadge")
                                : p.id.slice(0, 8)}
                            </div>
                          </div>
                          <div class="row profile-actions">
                            <button
                              class={p.id === cfg()!.activeProfileId ? "btn primary" : "btn"}
                              onClick={() => selectProfile(p.id)}
                            >
                              {p.id === cfg()!.activeProfileId
                                ? t("app.profile.activeBadge")
                                : t("app.profile.select")}
                            </button>
                            <button
                              class="btn icon"
                              title={t("app.profile.edit")}
                              aria-label={t("app.profile.edit")}
                              onClick={() => openProfileEdit(p.id)}
                            >
                              <svg viewBox="0 0 20 20" width="16" height="16" aria-hidden="true">
                                <path
                                  d="M3.5 14.6 4.2 11l7.9-7.9a1.5 1.5 0 0 1 2.1 0l1.7 1.7a1.5 1.5 0 0 1 0 2.1L8 15.8l-3.6.7a1 1 0 0 1-1.2-1.2Zm9.3-9.2L14 4.2M7.2 14.1l-1.3.3.3-1.3 6.6-6.6 1 1-6.6 6.6Z"
                                  fill="none"
                                  stroke="currentColor"
                                  stroke-width="1.4"
                                  stroke-linecap="round"
                                  stroke-linejoin="round"
                                />
                              </svg>
                            </button>
                          </div>
                        </li>
                      )}
                    </For>
                  </ul>
                </Show>
              </div>
            </div>
          </Show>

          <Show when={section() === "profile-edit" && cfg() && hasActiveProfile()}>
            <div class="panel" data-section="profile-edit">
              <div class="card">
                <div class="row edit-header">
                  <button class="btn ghost" onClick={() => setSection("profiles")}>
                    ← {t("app.profile.back")}
                  </button>
                </div>
                <h2>
                  {t("app.profile.edit")} · {activeProfileName()}
                </h2>
                <p class="muted">
                  {t("app.profile.tunnelFor")} <strong>{activeProfileName()}</strong>
                </p>
                <label class="field">
                  {t("app.profile.rename")}
                  <div class="row">
                    <input
                      class="input grow"
                      value={renameDraft() || activeProfileName()}
                      onFocus={() => setRenameDraft(activeProfileName())}
                      onInput={(e) => setRenameDraft(e.currentTarget.value)}
                    />
                    <button class="btn" onClick={renameActive}>
                      {t("app.saved")}
                    </button>
                    <button class="btn ghost" onClick={deleteActive}>
                      {t("app.profile.remove")}
                    </button>
                  </div>
                </label>

                <div class="edit-tabs" role="tablist">
                  <button
                    class={editTab() === "proxy" ? "edit-tab active" : "edit-tab"}
                    role="tab"
                    aria-selected={editTab() === "proxy"}
                    onClick={() => setEditTab("proxy")}
                  >
                    {t("app.tab.proxy")}
                  </button>
                  <button
                    class={editTab() === "rules" ? "edit-tab active" : "edit-tab"}
                    role="tab"
                    aria-selected={editTab() === "rules"}
                    onClick={() => setEditTab("rules")}
                  >
                    {t("app.tab.rules")}
                  </button>
                  <button
                    class={editTab() === "bypass" ? "edit-tab active" : "edit-tab"}
                    role="tab"
                    aria-selected={editTab() === "bypass"}
                    onClick={() => setEditTab("bypass")}
                  >
                    {t("app.tab.bypass")}
                  </button>
                </div>

                <Show when={editTab() === "proxy"}>
                  <div data-edit-tab="proxy">
                    <p class="mono">
                      {cfg()!.proxy.protocol} {cfg()!.proxy.host || "—"}:{cfg()!.proxy.port}
                      {cfg()!.proxy.username ? ` · ${cfg()!.proxy.username}` : ""}
                    </p>
                    <p class="muted">{t("proxy.pickType")}</p>
                    <div class="type-grid">
                      <For each={protocols}>
                        {(item) => (
                          <button
                            class={
                              (chosenType() ?? cfg()!.proxy.protocol) === item.id
                                ? "type selected"
                                : "type"
                            }
                            onClick={() => openEditor(item.id)}
                          >
                            {item.label}
                          </button>
                        )}
                      </For>
                    </div>
                    <label class="check">
                      <input
                        type="checkbox"
                        checked={cfg()!.proxyAllTraffic}
                        onChange={async (e) => {
                          const next = { ...cfg()!, proxyAllTraffic: e.currentTarget.checked };
                          setConfig(next);
                          await save(next);
                        }}
                      />
                      {t("app.allTraffic")}
                    </label>
                    <textarea
                      class="input area"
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

                <Show when={editTab() === "rules"}>
                  <div data-edit-tab="rules">
                    <div class="row">
                      <button class="btn primary" onClick={() => addPicked("executable")}>
                        {t("rules.pickExe")}
                      </button>
                      <button class="btn" onClick={() => addPicked("folder")}>
                        {t("rules.pickFolder")}
                      </button>
                    </div>
                    <ul class="list">
                      <For each={cfg()!.rules}>
                        {(r) => (
                          <li class="rule">
                            <label class="check">
                              <input
                                type="checkbox"
                                checked={r.enabled}
                                onChange={async (e) => {
                                  await invoke("toggle_rule", {
                                    id: r.id,
                                    enabled: e.currentTarget.checked,
                                  });
                                  refresh();
                                }}
                              />
                              <span class="mono">{r.kind}</span> {r.path}
                            </label>
                            <button
                              class="btn ghost"
                              onClick={async () => {
                                await invoke("remove_rule", { id: r.id });
                                refresh();
                              }}
                            >
                              {t("rules.remove")}
                            </button>
                          </li>
                        )}
                      </For>
                    </ul>
                    <div class="row">
                      <input
                        class="input grow"
                        placeholder="chrome.exe or a folder path"
                        value={rulePath()}
                        onInput={(e) => setRulePath(e.currentTarget.value)}
                      />
                      <button class="btn" onClick={addRule}>
                        {t("rules.add")}
                      </button>
                    </div>
                  </div>
                </Show>

                <Show when={editTab() === "bypass"}>
                  <div data-edit-tab="bypass">
                    <ul class="list">
                      <For each={cfg()!.bypassHosts}>
                        {(h) => (
                          <li class="rule">
                            <span class="mono">{h}</span>
                            <button
                              class="btn ghost"
                              onClick={async () => {
                                const next = {
                                  ...cfg()!,
                                  bypassHosts: cfg()!.bypassHosts.filter((x) => x !== h),
                                };
                                await save(next);
                              }}
                            >
                              {t("rules.remove")}
                            </button>
                          </li>
                        )}
                      </For>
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
              </div>
            </div>
          </Show>

          <Show when={section() === "profile-edit" && cfg() && !hasActiveProfile()}>
            <div class="panel" data-section="need-profile">
              <div class="card">
                <h2>{t("app.tab.profiles")}</h2>
                <p class="muted">{t("app.profile.needSelect")}</p>
                <button class="btn primary" onClick={() => setSection("profiles")}>
                  {t("app.tab.profiles")}
                </button>
              </div>
            </div>
          </Show>

          <Show when={section() === "log"}>
            <div class="panel" data-section="log">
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
            </div>
          </Show>

          <Show when={section() === "settings" && cfg()}>
            <div class="panel" data-section="settings">
            <div class="card">
              <h2>{t("app.tab.settings")}</h2>
              <label class="check">
                <input
                  type="checkbox"
                  checked={cfg()!.startElevated !== false}
                  onChange={async (e) => {
                    await invoke("set_start_elevated", { enabled: e.currentTarget.checked });
                    refresh();
                  }}
                />
                {t("settings.elevated")}
              </label>
              <label class="check">
                <input
                  type="checkbox"
                  checked={cfg()!.startWithOs !== false}
                  onChange={async (e) => {
                    await invoke("set_autostart", { enabled: e.currentTarget.checked });
                    refresh();
                  }}
                />
                {t("settings.autostart")}
              </label>
              <label class="field">
                {t("settings.theme")}
                <select
                  class="input"
                  value={cfg()!.uiTheme || "system"}
                  onChange={async (e) => {
                    const next = { ...cfg()!, uiTheme: e.currentTarget.value };
                    applyTheme(next, systemTheme());
                    await save(next);
                  }}
                >
                  <option value="system">{t("settings.theme.system")}</option>
                  <option value="light">{t("settings.theme.light")}</option>
                  <option value="dark">{t("settings.theme.dark")}</option>
                </select>
              </label>
              <p class="muted">
                {t("settings.theme.detected")}: {themeLabel()}
              </p>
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
            </div>
          </Show>
        </main>
      </div>

      <Show when={draft()}>
        <div class="overlay" onClick={() => setDraft(null)}>
          <div class="dialog" onClick={(e) => e.stopPropagation()}>
            <h2>
              {protocols.find((p) => p.id === draft()!.protocol)?.label} {t("proxy.details")}
            </h2>
            <label class="field">
              {draft()!.protocol === "wireGuard" ? t("proxy.endpoint") : t("proxy.host")}
              <input
                class="input"
                value={draft()!.host}
                onInput={(e) => patchDraft({ host: e.currentTarget.value })}
              />
            </label>
            <label class="field">
              {t("proxy.port")}
              <input
                class="input"
                type="number"
                value={draft()!.port}
                onInput={(e) => patchDraft({ port: Number(e.currentTarget.value) || 0 })}
              />
            </label>
            <Show when={draft()!.protocol === "http" || draft()!.protocol === "socks5"}>
              <label class="field">
                {t("proxy.username")}
                <input
                  class="input"
                  value={draft()!.username}
                  onInput={(e) => patchDraft({ username: e.currentTarget.value })}
                />
              </label>
              <label class="field">
                {t("proxy.password")}
                <input
                  class="input"
                  type="password"
                  value={draft()!.password}
                  onInput={(e) => patchDraft({ password: e.currentTarget.value })}
                />
              </label>
            </Show>
            <Show when={draft()!.protocol === "http"}>
              <label class="check">
                <input
                  type="checkbox"
                  checked={draft()!.tlsToProxy}
                  onChange={(e) => patchDraft({ tlsToProxy: e.currentTarget.checked })}
                />
                {t("proxy.tlsToProxy")}
              </label>
            </Show>
            <Show when={draft()!.protocol === "shadowsocks"}>
              <label class="field">
                {t("proxy.method")}
                <input
                  class="input"
                  value={draft()!.ssMethod}
                  onInput={(e) => patchDraft({ ssMethod: e.currentTarget.value })}
                />
              </label>
              <label class="field">
                {t("proxy.password")}
                <input
                  class="input"
                  type="password"
                  value={draft()!.password}
                  onInput={(e) => patchDraft({ password: e.currentTarget.value })}
                />
              </label>
            </Show>
            <Show
              when={
                draft()!.protocol === "vmess" ||
                draft()!.protocol === "vless" ||
                draft()!.protocol === "trojan"
              }
            >
              <Show when={draft()!.protocol !== "trojan"}>
                <label class="field">
                  UUID
                  <input
                    class="input"
                    value={draft()!.uuid}
                    onInput={(e) => patchDraft({ uuid: e.currentTarget.value })}
                  />
                </label>
              </Show>
              <Show when={draft()!.protocol === "vmess"}>
                <label class="field">
                  alterId
                  <input
                    class="input"
                    type="number"
                    value={draft()!.alterId}
                    onInput={(e) => patchDraft({ alterId: Number(e.currentTarget.value) || 0 })}
                  />
                </label>
                <label class="field">
                  {t("proxy.security")}
                  <input
                    class="input"
                    value={draft()!.security}
                    onInput={(e) => patchDraft({ security: e.currentTarget.value })}
                  />
                </label>
              </Show>
              <Show when={draft()!.protocol === "trojan"}>
                <label class="field">
                  {t("proxy.password")}
                  <input
                    class="input"
                    type="password"
                    value={draft()!.password}
                    onInput={(e) => patchDraft({ password: e.currentTarget.value })}
                  />
                </label>
              </Show>
              <Show when={draft()!.protocol === "vless"}>
                <label class="field">
                  flow
                  <input
                    class="input"
                    value={draft()!.flow}
                    onInput={(e) => patchDraft({ flow: e.currentTarget.value })}
                  />
                </label>
              </Show>
              <label class="field">
                network
                <input
                  class="input"
                  value={draft()!.network}
                  onInput={(e) => patchDraft({ network: e.currentTarget.value })}
                />
              </label>
              <label class="field">
                SNI
                <input
                  class="input"
                  value={draft()!.sni}
                  onInput={(e) => patchDraft({ sni: e.currentTarget.value })}
                />
              </label>
              <label class="check">
                <input
                  type="checkbox"
                  checked={draft()!.tlsEnabled}
                  onChange={(e) => patchDraft({ tlsEnabled: e.currentTarget.checked })}
                />
                TLS
              </label>
            </Show>
            <Show when={draft()!.protocol === "wireGuard"}>
              <label class="field">
                {t("proxy.privateKey")}
                <input
                  class="input"
                  value={draft()!.wgPrivateKey}
                  onInput={(e) => patchDraft({ wgPrivateKey: e.currentTarget.value })}
                />
              </label>
              <label class="field">
                {t("proxy.publicKey")}
                <input
                  class="input"
                  value={draft()!.wgPublicKey}
                  onInput={(e) => patchDraft({ wgPublicKey: e.currentTarget.value })}
                />
              </label>
              <label class="field">
                {t("proxy.preshared")}
                <input
                  class="input"
                  value={draft()!.wgPresharedKey}
                  onInput={(e) => patchDraft({ wgPresharedKey: e.currentTarget.value })}
                />
              </label>
              <label class="field">
                {t("proxy.localAddress")}
                <input
                  class="input"
                  value={draft()!.wgLocalAddress}
                  onInput={(e) => patchDraft({ wgLocalAddress: e.currentTarget.value })}
                />
              </label>
              <label class="field">
                DNS
                <input
                  class="input"
                  value={draft()!.wgDns}
                  onInput={(e) => patchDraft({ wgDns: e.currentTarget.value })}
                />
              </label>
              <label class="field">
                Allowed IPs
                <input
                  class="input"
                  value={draft()!.wgAllowedIps}
                  onInput={(e) => patchDraft({ wgAllowedIps: e.currentTarget.value })}
                />
              </label>
            </Show>
            <div class="row">
              <button class="btn primary" onClick={saveDraft}>
                {t("app.saved")}
              </button>
              <button class="btn ghost" onClick={() => setDraft(null)}>
                {t("proxy.cancel")}
              </button>
            </div>
          </div>
        </div>
      </Show>
    </div>
  );
}
