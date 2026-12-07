// Respiro (antes Umbral) — bloqueo de páginas concretas.
// La app de escritorio escribe rules.json en la carpeta de esta extensión; aquí se lee y se aplica:
//  - declarativeNetRequest corta las cargas completas antes de que lleguen a la red;
//  - webNavigation atrapa la navegación interna de las webs de una sola página (Instagram cambia
//    a /reels con history.pushState, sin recargar), que la red nunca ve.
// Si la app no está, se conserva el último estado conocido: el bloqueo no se cae al cerrarla.

const RULES_URL = chrome.runtime.getURL("rules.json");
const BLOCKED_URL = chrome.runtime.getURL("blocked.html");

let state = { on: false, rules: [], redirect: null, lang: "es" };
let loadedAt = 0;
let loading = null;

async function load(force) {
  if (!force && Date.now() - loadedAt < 2000) return state;
  if (loading) return loading;
  loading = (async () => {
    try {
      const res = await fetch(RULES_URL, { cache: "no-store" });
      if (!res.ok) throw new Error(String(res.status));
      const next = normalize(await res.json());
      const changed = JSON.stringify(next) !== JSON.stringify(state);
      state = next;
      loadedAt = Date.now();
      if (changed) {
        await chrome.storage.local.set({ state });
        await syncNetworkRules();
        await sweepOpenTabs();
      }
    } catch (e) {
      if (!loadedAt) {
        const saved = await chrome.storage.local.get("state");
        if (saved.state) state = normalize(saved.state);
        loadedAt = Date.now();
      }
    } finally {
      loading = null;
    }
    return state;
  })();
  return loading;
}

function normalize(s) {
  const rules = Array.isArray(s.rules) ? s.rules : [];
  return {
    on: !!s.on,
    lang: s.lang === "en" ? "en" : "es",
    redirect: typeof s.redirect === "string" && /^https?:\/\//.test(s.redirect) ? s.redirect : null,
    rules: rules
      .filter(r => r && typeof r.host === "string" && typeof r.path === "string" && r.path.startsWith("/"))
      .map(r => ({ host: r.host.toLowerCase(), path: r.path.toLowerCase() })),
  };
}

// Una regla es un tramo de ruta que puede estar en cualquier sitio de la dirección:
// "/reels" cubre /reels, /reels/..., /usuario/reels (la pestaña de un perfil) y también /reel/... (cada vídeo suelto).
function segmentIn(path, seg) {
  return path === seg || path.startsWith(seg + "/") || path.endsWith(seg) || path.includes(seg + "/");
}
function pathMatches(path, rulePath) {
  if (segmentIn(path, rulePath)) return true;
  if (rulePath.length > 2 && rulePath.endsWith("s")) return segmentIn(path, rulePath.slice(0, -1));
  return false;
}

function findRule(url, rules) {
  let u;
  try { u = new URL(url); } catch { return null; }
  if (u.protocol !== "http:" && u.protocol !== "https:") return null;
  const host = u.hostname.toLowerCase();
  const path = (u.pathname || "/").toLowerCase();
  return rules.find(r => (host === r.host || host.endsWith("." + r.host)) && pathMatches(path, r.path)) || null;
}

function targetFor(url) {
  return state.redirect || (BLOCKED_URL + "#" + url);
}

const esc = s => s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");

async function syncNetworkRules() {
  const existing = await chrome.declarativeNetRequest.getDynamicRules();
  const add = [];
  if (state.on) {
    state.rules.forEach((r, i) => {
      // The same segment anywhere in the path, ending at "/", "?", "#" or the end (as pathMatches).
      let path = esc(r.path);
      if (r.path.length > 2 && r.path.endsWith("s")) path = "(?:" + path + "|" + esc(r.path.slice(0, -1)) + ")";
      const regex = "^(https?://([^/?#]*\\.)?" + esc(r.host) + "(:[0-9]+)?(/[^?#]*)?" + path + "([/?#].*)?)$";
      add.push({
        id: i + 1,
        priority: 1,
        action: state.redirect
          ? { type: "redirect", redirect: { url: state.redirect } }
          : { type: "redirect", redirect: { regexSubstitution: BLOCKED_URL + "#\\1" } },
        condition: { regexFilter: regex, resourceTypes: ["main_frame"] },
      });
    });
  }
  await chrome.declarativeNetRequest.updateDynamicRules({
    removeRuleIds: existing.map(r => r.id),
    addRules: add,
  });
}

async function sweepOpenTabs() {
  if (!state.on || state.rules.length === 0) return;
  const tabs = await chrome.tabs.query({});
  for (const t of tabs) if (t.url && findRule(t.url, state.rules)) chrome.tabs.update(t.id, { url: targetFor(t.url) });
}

async function check(details) {
  if (details.frameId !== 0) return;
  const st = await load(false);
  if (!st.on || !findRule(details.url, st.rules)) return;
  chrome.tabs.update(details.tabId, { url: targetFor(details.url) });
}

const filter = { url: [{ schemes: ["http", "https"] }] };
chrome.webNavigation.onBeforeNavigate.addListener(check, filter);
chrome.webNavigation.onHistoryStateUpdated.addListener(check, filter);
chrome.webNavigation.onReferenceFragmentUpdated.addListener(check, filter);

chrome.alarms.create("umbral-refresh", { periodInMinutes: 0.5 });
// Reloading the rules when a tab regains focus keeps a change made in Respiro from waiting for the alarm.
chrome.tabs.onActivated.addListener(() => load(false));
chrome.alarms.onAlarm.addListener(a => { if (a.name === "umbral-refresh") load(true); });
chrome.runtime.onStartup.addListener(() => load(true));
chrome.runtime.onInstalled.addListener(() => load(true));
load(true);
