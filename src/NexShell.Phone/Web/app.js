"use strict";
const words = {
  en: {
    pairTitle:"Connect to PC",pairHelp:"Your PC shows the same code. Confirm it there.",
    device:"Device name",request:"Request access",files:"Files",trackpad:"Trackpad",media:"Media",slides:"Slides",connection:"Connection",
    pick:"Choose files",cancel:"Cancel",speed:"Speed",reconnecting:"Reconnecting …",
    hintMove:"One finger",hintMoveDoes:"Move the pointer",hintTap:"Tap",hintTapDoes:"Click",hintTwo:"Two-finger tap",hintTwoDoes:"Right-click",
    hintScroll:"Two fingers",hintScrollDoes:"Scroll",hintDrag:"Tap twice, hold",hintDragDoes:"Drag",hintThree:"Three fingers",hintThreeDoes:"Up: overview · across: desktops",previous:"Previous",next:"Next",
    play:"Play",pause:"Pause",slidesHelp:"Keep the selected PowerPoint slide show in the foreground on the PC.",
    backSlide:"Previous slide",nextSlide:"Next slide",end:"End slide show",disconnect:"Disconnect",waiting:"Compare this code on your PC.",
    denied:"Pairing ended. Generate a new QR code on the PC.",scan:"Open Phone Connect on your PC to generate a QR code.",
    secure:"Scan the QR code on your PC again.",connected:"Connected",offline:"Connection interrupted.",
    failed:"The action could not be completed.",empty:"Files shared by the PC appear here.",
    choose:"Prepare download",save:"Save file",transferring:"Transferring…",noMedia:"No supported media session",
    permission:"Permissions",none:"Awaiting permissions on the PC",expired:"The session ended.",
    state:["Waiting","Transferring","Awaiting approval","Saving","Complete","Cancelled","Failed"]
  },
  de: {
    pairTitle:"Mit PC verbinden",pairHelp:"Dein PC zeigt denselben Code. Bestätige ihn dort.",
    device:"Gerätename",request:"Verbindung anfragen",files:"Dateien",trackpad:"Trackpad",media:"Medien",slides:"Folien",connection:"Verbindung",
    pick:"Dateien auswählen",cancel:"Abbrechen",speed:"Tempo",reconnecting:"Verbinde neu …",
    hintMove:"Ein Finger",hintMoveDoes:"Zeiger bewegen",hintTap:"Tippen",hintTapDoes:"Klicken",hintTwo:"Mit zwei tippen",hintTwoDoes:"Rechtsklick",
    hintScroll:"Zwei Finger",hintScrollDoes:"Scrollen",hintDrag:"Zweimal, halten",hintDragDoes:"Ziehen",hintThree:"Drei Finger",hintThreeDoes:"Hoch: Übersicht · quer: Desktops",previous:"Zurück",next:"Weiter",
    play:"Wiedergabe",pause:"Pause",slidesHelp:"Lass die ausgewählte PowerPoint-Bildschirmpräsentation auf dem PC im Vordergrund.",
    backSlide:"Vorherige Folie",nextSlide:"Nächste Folie",end:"Präsentation beenden",disconnect:"Verbindung trennen",waiting:"Vergleiche diesen Code mit dem PC.",
    denied:"Die Kopplung ist beendet. Erzeuge am PC einen neuen QR-Code.",scan:"Öffne Phone Connect am PC, um einen QR-Code zu erzeugen.",
    secure:"Scanne den QR-Code am PC noch einmal.",connected:"Verbunden",offline:"Verbindung unterbrochen.",
    failed:"Die Aktion konnte nicht abgeschlossen werden.",empty:"Am PC freigegebene Dateien erscheinen hier.",
    choose:"Download vorbereiten",save:"Datei speichern",transferring:"Übertragung läuft …",noMedia:"Keine unterstützte Mediensitzung",
    permission:"Berechtigungen",none:"Warte auf Berechtigungen am PC",expired:"Die Sitzung ist beendet.",
    state:["Wartet","Wird übertragen","Wartet auf Annahme","Wird gespeichert","Abgeschlossen","Abgebrochen","Fehlgeschlagen"]
  }
};
const $ = id => document.getElementById(id);
let language = navigator.language.startsWith("de") ? "de" : "en";
const t = key => words[language][key];
let offer = location.hash.startsWith("#pair=") ? location.hash.slice(6) : "";
// In the home network the QR code brings the key. It stays in this tab and is never sent.
let key, session;
const local = location.hash.match(/^#wlan=([A-Za-z0-9_-]{43})\.([A-Za-z0-9_-]{43})$/);
if (local) { [, key, offer] = local; sessionStorage.removeItem("nexshell"); }
else if (!offer) [key, session] = (sessionStorage.getItem("nexshell") || "").split(".");
const secret = key ? Uint8Array.from(atob(key.replace(/-/g, "+").replace(/_/g, "/") + "="), c => c.charCodeAt(0)) : undefined;
if (location.hash) history.replaceState(null, "", "/");
let device, tab = "connection", timer, upload, busy = false, mediaStamp = "", coverUrl, statusKey = "";
let transferStamp = "", chosen = false;
const sections = { files: 3, trackpad: 8, media: 4, slides: 16, connection: 0 };

function message(key) {
  statusKey = key;
  $("status").textContent = key ? t(key) : "";
  // On the trackpad only problems deserve a line.
  $("status").classList.toggle("quiet", !key || key === "connected");
}
function translate() {
  document.documentElement.lang = language;
  $("language").textContent = language === "en" ? "DE" : "EN";
  document.querySelectorAll("[data-text]").forEach(node => { node.textContent = t(node.dataset.text); });
  message(statusKey);
  transferStamp = "";
  if (device) render();
}
$("language").onclick = () => { language = language === "en" ? "de" : "en"; translate(); };

async function sealed(method, path, body, { type, name, wait = 6000, progress, started } = {}) {
  const call = await Seal.message(secret, { method, path, session, type, name }, body);
  const buffer = await new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest();
    xhr.open("POST", "/sealed");
    xhr.timeout = wait;
    xhr.responseType = "arraybuffer";
    xhr.setRequestHeader("X-NexShell", "1");
    xhr.setRequestHeader("Content-Type", "application/octet-stream");
    if (progress) xhr.upload.onprogress = progress;
    xhr.onload = () => xhr.status === 200 ? resolve(xhr.response) : reject(Object.assign(new Error("request rejected"), { status: xhr.status }));
    xhr.onerror = xhr.onabort = xhr.ontimeout = () => reject(new Error("connection"));
    started?.(xhr);
    xhr.send(call.data);
  });
  const { head, body: content } = await Seal.answer(secret, buffer, call.name);
  if (head.status < 200 || head.status > 299) throw Object.assign(new Error("request rejected"), { status: head.status });
  return new Response(head.status === 204 ? null : content, { status: head.status });
}
async function request(path, data, wait) {
  if (secret) return sealed(data === undefined ? "GET" : "POST", path,
    data === undefined ? undefined : new TextEncoder().encode(JSON.stringify(data)), { type: data === undefined ? undefined : "application/json", wait });
  const headers = { "X-NexShell": "1" };
  if (data !== undefined) headers["Content-Type"] = "application/json";
  const response = await fetch(path, { method: data === undefined ? "GET" : "POST", headers,
    body: data === undefined ? undefined : JSON.stringify(data), cache: "no-store", credentials: "same-origin", signal: typeof AbortSignal.timeout === 'function' ? AbortSignal.timeout(6000) : undefined });
  if (!response.ok) throw Object.assign(new Error("request rejected"), { status: response.status });
  return response;
}
async function json(path, data) { return (await request(path, data)).json(); }

function pairView(text) {
  showPad(false);
  if (text === "expired" || text === "denied") sessionStorage.removeItem("nexshell");
  clearTimeout(timer);
  device = null;
  cancelUploads = true;
  upload?.abort();
  if (coverUrl) URL.revokeObjectURL(coverUrl);
  coverUrl = undefined;
  mediaStamp = "";
  $("cover").removeAttribute("src");
  $("cover").hidden = true;
  $("session").hidden = true;
  $("pairing").hidden = false;
  $("code").hidden = true;
  message(text);
}
async function pair() {
  pairView("");
  try {
    const { ticket, code } = await json("/api/pair", { token: offer, name: "" });
    offer = "";
    $("code").textContent = code.replace(/^(.{3})(.{3})$/, "$1 $2");
    $("code").hidden = false;
    message("waiting");
    claim(ticket);
  } catch {
    offer = "";
    pairView("denied");
  }
}
async function claim(ticket) {
  try {
    const { status, session: opened } = await json("/api/claim", { token: ticket });
    if (status === "pending") timer = setTimeout(() => claim(ticket), 1300);
    else if (status === "connected") {
      $("code").textContent = "";
      if (secret) { session = opened; sessionStorage.setItem("nexshell", key + "." + session); }
      refresh();
    } else pairView("denied");
  } catch { pairView("offline"); }
}
function allowed(name) { return name === "connection" || (device.permissions & sections[name]) !== 0; }
function render() {
  if (!allowed(tab) || tab === "connection" && !chosen) tab = Object.keys(sections).find(allowed);
  $("session").hidden = false;
  $("pairing").hidden = true;
  const items = Object.keys(sections).filter(allowed);
  const tag = [language, tab, ...items].join("/");
  if ($("sections").dataset.render !== tag) {
    $("sections").dataset.render = tag;
    $("sections").replaceChildren(...items.map(name => {
      const button = document.createElement("button");
      button.type = "button";
      button.textContent = t(name);
      if (tab === name) button.setAttribute("aria-current", "page");
      button.onclick = () => { chosen = true; tab = name; render(); if (name === "media") readMedia(); };
      return button;
    }));
  }
  for (const name of Object.keys(sections)) $(name).hidden = name !== tab;
  showPad(tab === "trackpad");
  $("uploadPanel").hidden = (device.permissions & 1) === 0;
  $("permissionList").textContent = [device.name, items.filter(name => name !== "connection").map(t).join(" · ") || t("none")].join(" · ");
  if ($("fileHint").textContent === "") $("fileHint").textContent = t("empty");
}

async function refresh() {
  clearTimeout(timer);
  try {
    const data = await json("/api/state");
    device = data.device;
    render();
    renderTransfers(data.transfers);
    if (tab === "media") await readMedia();
    if (!statusKey || ["offline","scan","waiting"].includes(statusKey)) message("connected");
    timer = setTimeout(refresh, document.hidden ? 4000 : 1400);
  } catch (error) {
    if (error.status === 401) pairView(offer ? "" : device ? "expired" : "scan");
    else if (!device) pairView("offline");
    else { message("offline"); timer = setTimeout(refresh, 2400); }
  }
}

function renderTransfers(files) {
  $("fileHint").textContent = files.length ? "" : t("empty");
  const stamp = JSON.stringify([language, files]);
  if (stamp === transferStamp) return;
  transferStamp = stamp;
  const existing = new Map([...$("transfers").children].map(node => [node.dataset.id, node]));
  for (const file of files) {
    let line = existing.get(file.id);
    if (!line) {
      line = document.createElement("li"); line.dataset.id = file.id;
      const name = document.createElement("strong"), detail = document.createElement("small");
      line.append(name, detail);
      $("transfers").append(line);
    }
    existing.delete(file.id);
    line.children[0].textContent = file.name;
    line.children[1].textContent = [t("state")[file.state], size(file.size), file.state === 1 && file.size ? (100 * file.sent / file.size).toFixed(0) + "%" : ""].filter(Boolean).join(" · ");
    if (line.dataset.state === String(file.state)) continue;
    line.dataset.state = file.state;
    // A file that already arrived on the phone can still be saved.
    if (line.querySelector(".download[href^='blob:']")) continue;
    while (line.children.length > 2) line.lastElementChild.remove();
    if (file.direction === 1 && file.state === 0) line.append(fileButton(t("choose"), async button => {
      const { href } = await json("/api/download", { id: file.id });
      if (!/^\/download\/[A-Za-z0-9_-]{43}$/.test(href)) return;
      const link = document.createElement("a");
      link.className = "download"; link.href = href;
      if (secret) {
        button.disabled = true;
        button.textContent = t("transferring");
        try { link.href = URL.createObjectURL(await (await request(href, undefined, 185000)).blob()); }
        catch (error) { button.disabled = false; button.textContent = t("choose"); throw error; }
      }
      link.download = file.name; link.textContent = t("save");
      button.replaceWith(link);
      if (!secret) setTimeout(() => { if (link.isConnected) link.replaceWith(button); }, 19500);
    }));
    if ([1, 2].includes(file.state)) line.append(fileButton(t("cancel"), () => request("/api/cancel", { id: file.id })));
  }
  for (const line of existing.values()) line.remove();
}
function size(bytes) { return bytes >= 1048576 ? (bytes / 1048576).toFixed(1) + " MiB" : Math.ceil(bytes / 1024) + " KiB"; }
function fileButton(text, callback) {
  const button = document.createElement("button");
  button.type = "button"; button.textContent = text;
  button.onclick = async () => { try { await callback(button); } catch { message("failed"); } };
  return button;
}
let cancelUploads = false, sending = false;
$("upload").onchange = async () => {
  if (sending) return;
  sending = true;
  const files = [...$("upload").files];
  $("upload").value = "";
  cancelUploads = false;
  $("uploadProgress").hidden = $("cancelUpload").hidden = false;
  for (const file of files.slice(0, 12)) {
    if (cancelUploads) break;
    try {
      await sendFile(file);
      message("connected");
    } catch { if (!cancelUploads) message("failed"); }
  }
  $("uploadProgress").hidden = $("cancelUpload").hidden = true;
  sending = false;
};
$("cancelUpload").onclick = () => { cancelUploads = true; upload?.abort(); };
function sendFile(file) {
  if (secret) {
    $("uploadProgress").value = 0;
    message("transferring");
    return sealed("POST", "/api/upload", file, { type: "application/octet-stream", name: encodeURIComponent(file.name), wait: 185000,
      progress: event => { if (event.lengthComputable && event.total > 0) $("uploadProgress").value = event.loaded / event.total; },
      started: xhr => { upload = xhr; if (cancelUploads) throw new Error("cancelled"); } }).finally(() => { upload = undefined; });
  }
  return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest();
    upload = xhr;
    xhr.open("POST", "/api/upload");
    xhr.timeout = 185000;
    xhr.setRequestHeader("X-NexShell", "1");
    xhr.setRequestHeader("X-File-Name", encodeURIComponent(file.name));
    xhr.setRequestHeader("Content-Type", "application/octet-stream");
    $("uploadProgress").value = 0;
    message("transferring");
    xhr.upload.onprogress = event => { if (event.lengthComputable && event.total > 0) $("uploadProgress").value = event.loaded / event.total; };
    xhr.onload = () => xhr.status >= 200 && xhr.status < 300 ? resolve() : reject();
    xhr.onerror = xhr.onabort = xhr.ontimeout = reject;
    xhr.onloadend = () => { if (upload === xhr) upload = undefined; };
    xhr.send(file);
  });
}

async function send(name, action, x = 0, y = 0, noisy = true) {
  if (!device || !allowed(name)) return;
  try { await request("/api/" + name, { action, x, y }); }
  catch { if (noisy) message("failed"); }
}
for (const name of ["slides","media"])
  $(name).querySelectorAll("[data-action]").forEach(node => { node.onclick = () => send(name, node.dataset.action); });

const remember = (name, value) => { try { localStorage.setItem("nexshell." + name, value); } catch { } };
const recall = name => { try { return localStorage.getItem("nexshell." + name); } catch { return null; } };
const link = padLink({ secret, session: () => session,
  post: item => request("/api/trackpad", { action: item.action, x: item.x, y: item.y }),
  lost: gone => { $("padState").hidden = !gone; } });
const pad = padGestures($("touchArea"), {
  push: (action, x, y) => { if (device && allowed("trackpad")) link.push(action, x, y); },
  speed: () => Number($("sensitivity").value),
  used: () => { $("hint").hidden = true; remember("padSeen", "1"); }
});
$("sensitivity").value = recall("speed") || "1";
$("sensitivity").onchange = () => remember("speed", $("sensitivity").value);
$("hint").hidden = recall("padSeen") === "1";
function showPad(shown) {
  document.body.classList.toggle("pad", shown);
  if (shown && !document.hidden) link.open();
  else { pad.abort(); link.close(); }
}
// A phone that locks its screen or switches the app lets go of everything.
document.addEventListener("visibilitychange", () => {
  showPad(document.body.classList.contains("pad"));
  if (!document.hidden && device) refresh();
});
window.addEventListener("pagehide", () => { pad.abort(); link.close(); });
window.addEventListener("blur", () => pad.abort());
$("seek").onchange = () => send("media","seek",Number($("seek").value));
async function readMedia() {
  if (busy) return;
  busy = true;
  try {
    const item = await json("/api/media");
    $("track").textContent = item?.title || t("noMedia");
    $("artist").textContent = [item?.artist, item?.album].filter(Boolean).join(" · ");
    $("source").textContent = item?.source || "";
    const play = $("play");
    play.dataset.action = item?.status === "playing" ? "pause" : "play";
    play.dataset.text = play.dataset.action;
    play.textContent = t(play.dataset.action);
    play.disabled = !item?.[play.dataset.action];
    $("media").querySelector("[data-action='previous']").disabled = !item?.previous;
    $("media").querySelector("[data-action='next']").disabled = !item?.next;
    $("seek").disabled = !item?.seek;
    if (item?.duration > 0 && document.activeElement !== $("seek")) {
      $("seek").max = item.duration;
      $("seek").value = item.position;
    }
    const stamp = [item?.title, item?.artist, item?.source, item?.hasCover].join("|");
    if (mediaStamp !== stamp) {
      mediaStamp = stamp;
      if (coverUrl) URL.revokeObjectURL(coverUrl);
      $("cover").hidden = true;
      if (item?.hasCover) {
        try {
          coverUrl = URL.createObjectURL(await (await request("/api/cover")).blob());
          $("cover").src = coverUrl;
          $("cover").hidden = false;
        } catch { }
      }
    }
  } catch { $("track").textContent = t("noMedia"); } finally { busy = false; }
}
$("disconnect").onclick = async () => {
  try { await request("/api/disconnect", {}); } catch { }
  pairView("expired");
};
translate();
if (secret || window.isSecureContext && location.protocol === "https:") offer ? pair() : refresh();
else { offer = ""; pairView("secure"); }
