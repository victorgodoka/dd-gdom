// The page side of the demo. It talks to the game with the addon's raw transport, window.godotHost.post
// and window.__godotReceive, using the UiRouter envelope: { type, payload?, id?, error? }.

const query = new URLSearchParams(location.search);
const selfTest = query.has("selftest");
// Later self-test pages only confirm what they receive, so the game can drive the next step.
const confirming = selfTest || query.has("phase");
const host = window.godotHost ?? { post: (text) => console.log("(sem Godot)", text) };
const pending = new Map();
const listeners = new Map();
let nextId = 1;
let messages = 0;

/**
 * Sends a message that expects no reply.
 * @param {string} type - The message type.
 * @param {unknown} [payload] - Data to send along.
 */
function send(type, payload) {
  host.post(JSON.stringify({ type, payload }));
}

/**
 * Sends a request and waits for the game's reply.
 * @param {string} type - The request type.
 * @param {unknown} [payload] - Data to send along.
 * @returns {Promise<any>} The reply payload.
 * @throws {Error} With the game's message when the request fails.
 */
function request(type, payload) {
  const id = String(nextId++);
  return new Promise((resolve, reject) => {
    pending.set(id, { resolve, reject });
    host.post(JSON.stringify({ type, payload, id }));
  });
}

window.__godotReceive = (text) => {
  const message = JSON.parse(text);
  count();
  if (message.type === "reply") {
    const waiting = pending.get(message.id);
    pending.delete(message.id);
    if (message.error) waiting?.reject(new Error(message.error));
    else waiting?.resolve(message.payload);
    return;
  }
  listeners.get(message.type)?.(message.payload);
  if (message.type !== "stats") log(`Godot → ${message.type} ${JSON.stringify(message.payload ?? {})}`);
  if (confirming) send("received", message);
};

/**
 * Appends a line to the message list and keeps the newest in view.
 * @param {string} text - The line to show.
 */
function log(text) {
  const item = document.createElement("li");
  item.role = "option";
  item.textContent = text;
  const list = document.getElementById("log");
  list.append(item);
  list.scrollTop = list.scrollHeight;
}

/** Counts one more message in the status bar. */
function count() {
  document.getElementById("count").textContent = `${++messages} mensagens`;
}

// Windows: focus, drag by the title bar, minimize, close, and one taskbar button each.

const windows = [...document.querySelectorAll(".window")];
let top = 1;

/**
 * Shows a window above the others and marks it active.
 * @param {HTMLElement} target - The window.
 */
function focusWindow(target) {
  target.hidden = false;
  target.style.zIndex = String(++top);
  for (const each of windows) each.classList.toggle("active", each === target);
  renderTasks();
}

/** Rebuilds the taskbar buttons from the windows that are not closed. */
function renderTasks() {
  document.getElementById("tasks").replaceChildren(
    ...windows
      .filter((each) => !each.dataset.closed)
      .map((each) => {
        const button = document.createElement("button");
        button.textContent = each.querySelector(".title-bar-text").textContent;
        if (each.classList.contains("active") && !each.hidden) button.classList.add("default");
        button.addEventListener("click", () => (each.hidden || !each.classList.contains("active") ? focusWindow(each) : hideWindow(each)));
        return button;
      }),
  );
}

/**
 * Hides a window, keeping its taskbar button unless it was closed.
 * @param {HTMLElement} target - The window.
 * @param {boolean} [closed] - Whether it leaves the taskbar too.
 */
function hideWindow(target, closed = false) {
  target.hidden = true;
  target.classList.remove("active");
  if (closed) target.dataset.closed = "true";
  renderTasks();
}

for (const each of windows) {
  if (each.hidden) each.dataset.closed = "true";
  each.addEventListener("pointerdown", () => focusWindow(each));
  each.querySelector('[aria-label="Minimize"]').addEventListener("click", () => hideWindow(each));
  each.querySelector('[aria-label="Close"]').addEventListener("click", () => hideWindow(each, true));

  const bar = each.querySelector(".title-bar");
  bar.addEventListener("pointerdown", (down) => {
    if (down.target.closest("button")) return;
    const offsetX = down.clientX - each.offsetLeft;
    const offsetY = down.clientY - each.offsetTop;
    bar.setPointerCapture(down.pointerId);
    const move = (event) => {
      each.style.left = `${event.clientX - offsetX}px`;
      each.style.top = `${Math.max(0, event.clientY - offsetY)}px`;
    };
    bar.addEventListener("pointermove", move);
    bar.addEventListener("pointerup", () => bar.removeEventListener("pointermove", move), { once: true });
  });
}

// Desktop icons, start menu and clock.

const startButton = document.getElementById("start");
const startMenu = document.getElementById("start-menu");

/**
 * Opens or closes the start menu.
 * @param {boolean} open - Whether it is shown.
 */
function toggleStart(open) {
  startMenu.hidden = !open;
  startButton.setAttribute("aria-expanded", String(open));
}

startButton.addEventListener("click", (event) => {
  event.preventDefault();
  event.stopPropagation();
  toggleStart(startMenu.hidden);
});
document.addEventListener("click", () => toggleStart(false));
document.addEventListener("keydown", (event) => event.key === "Escape" && toggleStart(false));

for (const opener of document.querySelectorAll("[data-open]")) {
  opener.addEventListener("click", (event) => {
    event.preventDefault();
    const target = document.getElementById(opener.dataset.open);
    delete target.dataset.closed;
    focusWindow(target);
  });
}
for (const button of document.querySelectorAll('[data-action="game"]')) {
  button.addEventListener("click", (event) => {
    event.preventDefault();
    send("game.show");
  });
}

/** Shows the current time and date in the taskbar. */
function tick() {
  const now = new Date();
  document.getElementById("clock").textContent =
    `${now.toLocaleTimeString("pt-BR", { hour: "2-digit", minute: "2-digit" })}\n${now.toLocaleDateString("pt-BR")}`;
}
tick();
setInterval(tick, 1000);

// Messages: a request with a reply, and an event the game sends by itself.

document.getElementById("ping").addEventListener("click", async () => {
  const text = document.getElementById("ping-text").value;
  log(`Página → ping ${JSON.stringify({ text })}`);
  try {
    const reply = await request("ping", { text });
    log(`Godot → resposta ${JSON.stringify(reply)}`);
  } catch (error) {
    log(`Godot → erro: ${error.message}`);
  }
});

listeners.set("stats", ({ fps, memoryMb }) => {
  document.getElementById("system-fps").textContent = `${fps} quadros por segundo · ${memoryMb} MB em uso`;
  document.getElementById("system-fps-bar").style.width = `${Math.min(100, (fps / 144) * 100)}%`;
});

/**
 * Exercises the transport, the app:// scheme and console forwarding, then reports to Godot.
 * @returns {Promise<void>}
 */
async function runSelfTest() {
  const results = {};
  const css = await fetch("style.css");
  results.fetchStatus = css.status;
  results.fetchType = css.headers.get("content-type");
  results.missingStatus = (await fetch("missing.txt")).status;
  results.traversalStatus = (await fetch("..%5C..%5Cproject.godot")).status;
  results.unicode = "Olá, Godot ✓";
  results.hasGodotHost = typeof window.godotHost?.post === "function";
  results.reply = await request("ping", { text: "selftest" });
  console.log("selftest console ok");
  send("selftest", results);
}

focusWindow(document.getElementById("demo"));
if (selfTest) void runSelfTest();
else if (window.godotHost && !confirming) {
  const info = await request("system.info");
  document.getElementById("status").textContent = `Conectado ao Godot ${info.engine}`;
  document.getElementById("system-engine").textContent = `Godot ${info.engine}`;
  document.getElementById("system-os").textContent = `${info.os} · ${info.renderer}`;
} else {
  document.getElementById("status").textContent = "Fora do Godot";
}
