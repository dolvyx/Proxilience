import { createSignal, onMount, Show, For } from "solid-js";
import { invoke } from "@tauri-apps/api/core";

type ProxySettings = {
  protocol: string;
  host: string;
  port: number;
};

type AppConfig = {
  proxy: ProxySettings;
  proxyAllTraffic: boolean;
  startWithOs: boolean;
  activeProfileId?: string | null;
  profiles: { id: string; name: string }[];
  rules: { id: string; path: string; enabled: boolean; kind: string }[];
  bypassHosts: string[];
  uiLanguage: string;
};

export default function App() {
  const [section, setSection] = createSignal<"proxy" | "rules" | "log" | "settings">("proxy");
  const [config, setConfig] = createSignal<AppConfig | null>(null);
  const [running, setRunning] = createSignal(false);
  const [logs, setLogs] = createSignal<string[]>([]);
  const [hint, setHint] = createSignal("—");
  const [paste, setPaste] = createSignal("");
  const [statusMsg, setStatusMsg] = createSignal("");
  const [newRulePath, setNewRulePath] = createSignal("");
  const [newRuleKind, setNewRuleKind] = createSignal<"executable" | "folder">("executable");

  async function refresh() {
    const cfg = await invoke<AppConfig>("get_config");
    setConfig(cfg);
    const st = await invoke<{ running: boolean }>("engine_status");
    setRunning(st.running);
    setHint(await invoke<string>("traffic_hint"));
    setLogs(await invoke<string[]>("fetch_engine_logs"));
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

  async function doPaste() {
    const text = paste().trim() || (await navigator.clipboard.readText());
    const summary = await invoke<string>("import_clipboard", { text });
    setStatusMsg(`Imported: ${summary}`);
    refresh();
  }

  async function doPasteProfile() {
    const text = paste().trim() || (await navigator.clipboard.readText());
    const name = await invoke<string>("paste_as_profile", { text });
    setStatusMsg(`Profile: ${name}`);
    refresh();
  }

  async function save() {
    const cfg = config();
    if (!cfg) return;
    await invoke("save_app_config", { cfg });
    setStatusMsg("Saved");
  }

  async function selectProfile(id: string) {
    await invoke("set_active_profile", { id });
    refresh();
  }

  async function addRule() {
    const path = newRulePath().trim();
    if (!path) return;
    await invoke("add_rule", { kind: newRuleKind(), path });
    setNewRulePath("");
    setStatusMsg("Rule added");
    refresh();
  }

  async function exportDiag() {
    const blob = await invoke<string>("export_diagnostics");
    await navigator.clipboard.writeText(blob);
    setStatusMsg("Diagnostics copied to clipboard");
  }

  const cfg = () => config();
  const activeProfile = () => cfg()?.activeProfileId ?? cfg()?.profiles[0]?.id;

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
          <span class={"pill " + (running() ? "on" : "off")}>{running() ? "Running" : "Stopped"}</span>
          <button class="btn primary" disabled={running()} onClick={start}>
            Start
          </button>
          <button class="btn danger" disabled={!running()} onClick={stop}>
            Stop
          </button>
        </div>
      </header>

      <div class="body">
        <nav class="nav">
          <div class="nav-section">CONFIG</div>
          <button class={section() === "proxy" ? "nav active" : "nav"} onClick={() => setSection("proxy")}>
            Proxy
          </button>
          <button class={section() === "rules" ? "nav active" : "nav"} onClick={() => setSection("rules")}>
            Rules
          </button>
          <div class="nav-section">RUNTIME</div>
          <button class={section() === "log" ? "nav active" : "nav"} onClick={() => setSection("log")}>
            Log
          </button>
          <div class="nav-section">SYSTEM</div>
          <button class={section() === "settings" ? "nav active" : "nav"} onClick={() => setSection("settings")}>
            Settings
          </button>
        </nav>

        <main class="content">
          <Show when={statusMsg()}>
            <div class="banner">{statusMsg()}</div>
          </Show>

          <Show when={section() === "proxy" && cfg()}>
            <div class="card">
              <h2>Profiles</h2>
              <div class="row">
                <For each={cfg()!.profiles}>
                  {(p) => (
                    <button
                      class={activeProfile() === p.id ? "btn primary" : "btn ghost"}
                      onClick={() => selectProfile(p.id)}
                    >
                      {p.name}
                    </button>
                  )}
                </For>
              </div>
              <h2>Endpoint</h2>
              <p class="mono">
                {cfg()!.proxy.protocol} {cfg()!.proxy.host}:{cfg()!.proxy.port}
              </p>
              <label class="check">
                <input
                  type="checkbox"
                  checked={cfg()!.proxyAllTraffic}
                  onChange={(e) => setConfig({ ...cfg()!, proxyAllTraffic: e.currentTarget.checked })}
                />
                All traffic through proxy
              </label>
              <textarea
                class="input"
                placeholder="Paste proxy / WireGuard / URI…"
                value={paste()}
                onInput={(e) => setPaste(e.currentTarget.value)}
              />
              <div class="row">
                <button class="btn" onClick={doPaste}>
                  Paste
                </button>
                <button class="btn ghost" onClick={doPasteProfile}>
                  Paste as profile
                </button>
                <button class="btn ghost" onClick={save}>
                  Save
                </button>
              </div>
            </div>
          </Show>

          <Show when={section() === "rules" && cfg()}>
            <div class="card">
              <h2>Rules</h2>
              <ul class="list">
                <For each={cfg()!.rules}>
                  {(r) => (
                    <li class="row">
                      <label class="check">
                        <input
                          type="checkbox"
                          checked={r.enabled}
                          onChange={async (e) => {
                            await invoke("toggle_rule", { id: r.id, enabled: e.currentTarget.checked });
                            refresh();
                          }}
                        />
                        <span class="mono">{r.kind}</span> {r.path}
                      </label>
                      <button
                        class="btn danger"
                        onClick={async () => {
                          await invoke("remove_rule", { id: r.id });
                          refresh();
                        }}
                      >
                        Remove
                      </button>
                    </li>
                  )}
                </For>
              </ul>
              <div class="row">
                <select
                  class="input"
                  value={newRuleKind()}
                  onChange={(e) => setNewRuleKind(e.currentTarget.value as "executable" | "folder")}
                >
                  <option value="executable">Executable</option>
                  <option value="folder">Folder</option>
                </select>
                <input
                  class="input"
                  placeholder="chrome.exe or C:\Apps\Foo\"
                  value={newRulePath()}
                  onInput={(e) => setNewRulePath(e.currentTarget.value)}
                />
                <button class="btn" onClick={addRule}>
                  Add
                </button>
              </div>
              <p class="muted">Process rules only — Cursor is not added automatically.</p>
            </div>
          </Show>

          <Show when={section() === "log"}>
            <div class="card log">
              <div class="row">
                <h2>Log</h2>
                <button class="btn ghost" onClick={exportDiag}>
                  Export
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
                Start with OS (Task Scheduler / LaunchAgent / autostart)
              </label>
            </div>
          </Show>
        </main>
      </div>
    </div>
  );
}