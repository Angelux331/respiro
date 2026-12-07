// Página de bloqueo: muestra qué se bloqueó y ofrece ir al resto de la web.
(async () => {
  const raw = location.hash.slice(1) || "";
  let original = raw;
  try { original = decodeURIComponent(raw); } catch { }
  let lang = "es";
  try {
    const res = await fetch(chrome.runtime.getURL("rules.json"), { cache: "no-store" });
    lang = (await res.json()).lang === "en" ? "en" : "es";
  } catch { }

  const t = lang === "en"
    ? { title: "This page is blocked", note: h => `The rest of ${h} is still available.`, home: h => `Go to ${h}`, close: "Close tab" }
    : { title: "Esta página está bloqueada", note: h => `El resto de ${h} sigue disponible.`, home: h => `Ir a ${h}`, close: "Cerrar pestaña" };

  document.documentElement.lang = lang;
  document.getElementById("title").textContent = t.title;
  document.getElementById("close").textContent = t.close;

  let u = null;
  try { u = new URL(original); } catch { }
  const urlEl = document.getElementById("url");
  const home = document.getElementById("home");
  if (u) {
    const host = u.hostname.replace(/^www\./, "");
    urlEl.textContent = host + u.pathname;
    document.getElementById("note").textContent = t.note(host);
    home.textContent = t.home(host);
    home.href = u.origin + "/";
  } else {
    urlEl.hidden = true;
    home.hidden = true;
  }

  document.getElementById("close").addEventListener("click", async () => {
    const tab = await chrome.tabs.getCurrent();
    if (tab) chrome.tabs.remove(tab.id); else window.close();
  });
})();
