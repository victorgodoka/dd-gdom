/**
 * The page side of the demo: a desktop made of plain HTML that talks to the game through {@link GodotBridge},
 * keeps a value in the persistent storage and shows gamepad input.
 *
 * @remarks
 * This file is the source of `demo/www/app.js`. Run `npm run build` in `web/` after you change it.
 *
 * @packageDocumentation
 */

import { GdomError, GodotBridge, storage, type Envelope } from "../../client/bridge";

/** What the page can ask the game, with the reply to each request. */
interface Requests {
  "system.info": { payload: void; reply: { engine: string; os: string; renderer: string } };
  ping: { payload: { text: string }; reply: { echo: string; frame: number } };
  "game.show": { payload: void; reply: void };
  selftest: { payload: SelfTestResults; reply: void };
  received: { payload: Envelope; reply: void };
  "selftest.unknown": { payload: void; reply: void };
}

/** What the game sends without being asked. */
interface Events {
  stats: { fps: number; memoryMb: number };
}

/** What the self-test page reports to the game. */
interface SelfTestResults {
  fetchStatus: number;
  fetchType: string | null;
  missingStatus: number;
  traversalStatus: number;
  unicode: string;
  hasGodotHost: boolean;
  reply: Requests["ping"]["reply"];
  storageValue: unknown;
  storageAfterDelete: unknown;
  storageErrorCode: string;
  requestErrorCode: string;
}

const PingTextKey = "demo.pingText";

const query = new URLSearchParams(location.search);
const selfTest = query.has("selftest");
const confirming = selfTest || query.has("phase");
const inGame = typeof window.godotHost?.post === "function";
const godot = new GodotBridge<Requests, Events>();
let messages = 0;

/**
 * Finds an element that the page always has.
 *
 * @typeParam T - The element's type.
 * @param id - The element's id.
 * @returns The element.
 */
function element<T extends HTMLElement = HTMLElement>(id: string): T {
  return document.getElementById(id) as T;
}

/**
 * Appends a line to the message list and keeps the newest in view.
 *
 * @param text - The line to show.
 */
function log(text: string): void {
  const item = document.createElement("li");
  item.role = "option";
  item.textContent = text;
  const list = element("log");
  list.append(item);
  list.scrollTop = list.scrollHeight;
}

/**
 * Describes a failure for the message list, with its code when it is a structured error.
 *
 * @param error - What was thrown.
 * @returns The text to show.
 */
function describe(error: unknown): string {
  return error instanceof GdomError ? `${error.code}: ${error.message}` : String(error);
}

/**
 * Shows every message from the game in the list and, on the self-test pages, confirms each one so the game can
 * run its next step.
 *
 * @remarks
 * Call it after the bridge has connected: it wraps the function the bridge installed.
 */
function watchMessages(): void {
  const deliver = window.__godotReceive;
  window.__godotReceive = (text) => {
    const message = JSON.parse(text) as Envelope;
    element("count").textContent = `${++messages} messages`;
    deliver?.(text);
    if (message.type === "reply") return;
    if (message.type !== "stats") log(`Godot → ${message.type} ${JSON.stringify(message.payload ?? {})}`);
    if (confirming) void godot.request("received", message);
  };
}

const windows = [...document.querySelectorAll<HTMLElement>(".window")];
let top = 1;

/**
 * Shows a window above the others and marks it active.
 *
 * @param target - The window.
 */
function focusWindow(target: HTMLElement): void {
  target.hidden = false;
  target.style.zIndex = String(++top);
  for (const each of windows) each.classList.toggle("active", each === target);
  renderTasks();
}

/** Rebuilds the taskbar buttons from the windows that are not closed. */
function renderTasks(): void {
  element("tasks").replaceChildren(
    ...windows
      .filter((each) => !each.dataset.closed)
      .map((each) => {
        const button = document.createElement("button");
        button.textContent = each.querySelector(".title-bar-text")!.textContent;
        if (each.classList.contains("active") && !each.hidden) button.classList.add("default");
        button.addEventListener("click", () => (each.hidden || !each.classList.contains("active") ? focusWindow(each) : hideWindow(each)));
        return button;
      }),
  );
}

/**
 * Hides a window, keeping its taskbar button unless it was closed.
 *
 * @param target - The window.
 * @param closed - Whether it leaves the taskbar too.
 */
function hideWindow(target: HTMLElement, closed = false): void {
  target.hidden = true;
  target.classList.remove("active");
  if (closed) target.dataset.closed = "true";
  renderTasks();
}

for (const each of windows) {
  if (each.hidden) each.dataset.closed = "true";
  each.addEventListener("pointerdown", () => focusWindow(each));
  each.querySelector('[aria-label="Minimize"]')!.addEventListener("click", () => hideWindow(each));
  each.querySelector('[aria-label="Close"]')!.addEventListener("click", () => hideWindow(each, true));

  const bar = each.querySelector<HTMLElement>(".title-bar")!;
  bar.addEventListener("pointerdown", (down) => {
    if ((down.target as HTMLElement).closest("button")) return;
    const offsetX = down.clientX - each.offsetLeft;
    const offsetY = down.clientY - each.offsetTop;
    bar.setPointerCapture(down.pointerId);
    const move = (event: PointerEvent) => {
      each.style.left = `${event.clientX - offsetX}px`;
      each.style.top = `${Math.max(0, event.clientY - offsetY)}px`;
    };
    bar.addEventListener("pointermove", move);
    bar.addEventListener("pointerup", () => bar.removeEventListener("pointermove", move), { once: true });
  });
}

const startButton = element("start");
const startMenu = element("start-menu");

/**
 * Opens or closes the start menu.
 *
 * @param open - Whether it is shown.
 */
function toggleStart(open: boolean): void {
  startMenu.hidden = !open;
  startButton.setAttribute("aria-expanded", String(open));
}

startButton.addEventListener("click", (event) => {
  event.preventDefault();
  event.stopPropagation();
  toggleStart(Boolean(startMenu.hidden));
});
document.addEventListener("click", () => toggleStart(false));
document.addEventListener("keydown", (event) => {
  if (event.key === "Escape") toggleStart(false);
});

for (const opener of document.querySelectorAll<HTMLElement>("[data-open]")) {
  opener.addEventListener("click", (event) => {
    event.preventDefault();
    const target = element(opener.dataset.open!);
    delete target.dataset.closed;
    focusWindow(target);
  });
}
for (const button of document.querySelectorAll('[data-action="game"]')) {
  button.addEventListener("click", (event) => {
    event.preventDefault();
    if (inGame) void godot.request("game.show");
  });
}

/** Shows the current time and date in the taskbar. */
function tick(): void {
  const now = new Date();
  element("clock").textContent =
    `${now.toLocaleTimeString("en-US", { hour: "2-digit", minute: "2-digit" })}\n${now.toLocaleDateString("en-US")}`;
}
tick();
setInterval(tick, 1000);

element("ping").addEventListener("click", async () => {
  const text = element<HTMLInputElement>("ping-text").value;
  log(`Page → ping ${JSON.stringify({ text })}`);
  try {
    const reply = await godot.request("ping", { text });
    log(`Godot → reply ${JSON.stringify(reply)}`);
    await storage.set(PingTextKey, text);
  } catch (error) {
    log(`Godot → error ${describe(error)}`);
  }
});

window.addEventListener("gdom:gamepad", ({ detail }) => {
  if (confirming) console.log(`selftest gamepad ${JSON.stringify(detail)}`);
  element("system-gamepad").textContent =
    detail.type === "button"
      ? `Gamepad ${detail.device}: button ${detail.index} ${detail.pressed ? "down" : "up"}`
      : `Gamepad ${detail.device}: axis ${detail.index} at ${detail.value.toFixed(2)}`;
});

/**
 * Exercises the transport, the `app://` scheme, console forwarding, the storage and the structured errors, then
 * reports to Godot.
 */
async function runSelfTest(): Promise<void> {
  const css = await fetch("style.css");
  const reply = await godot.request("ping", { text: "selftest" });

  await storage.set("selftest", { text: "Hello, Godot ✓", count: 1 });
  const storageValue = await storage.get("selftest");
  await storage.delete("selftest");

  const results: SelfTestResults = {
    fetchStatus: css.status,
    fetchType: css.headers.get("content-type"),
    missingStatus: (await fetch("missing.txt")).status,
    traversalStatus: (await fetch("..%5C..%5Cproject.godot")).status,
    unicode: "Hello, Godot ✓",
    hasGodotHost: inGame,
    reply,
    storageValue,
    storageAfterDelete: await storage.get("selftest"),
    storageErrorCode: await storage.set("", 1).then(
      () => "none",
      (error: unknown) => (error instanceof GdomError ? error.code : "not structured"),
    ),
    requestErrorCode: await godot.request("selftest.unknown").then(
      () => "none",
      (error: unknown) => (error instanceof GdomError ? error.code : "not structured"),
    ),
  };
  console.log("selftest console ok");
  await godot.request("selftest", results);
}

focusWindow(element("demo"));
if (inGame) {
  godot.on("stats", ({ fps, memoryMb }) => {
    element("system-fps").textContent = `${fps} frames per second · ${memoryMb} MB in use`;
    element("system-fps-bar").style.width = `${Math.min(100, (fps / 144) * 100)}%`;
  });
  watchMessages();
}

if (selfTest) void runSelfTest();
else if (inGame && !confirming) {
  const info = await godot.request("system.info");
  element("status").textContent = `Connected to Godot ${info.engine}`;
  element("system-engine").textContent = `Godot ${info.engine}`;
  element("system-os").textContent = `${info.os} · ${info.renderer}`;

  const saved = await storage.get<string>(PingTextKey);
  if (saved !== null) element<HTMLInputElement>("ping-text").value = saved;
} else if (!inGame) {
  element("status").textContent = "Outside Godot";
}
