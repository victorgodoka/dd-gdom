// Generated from demo/src/app.ts. Edit that file, then run: npm run build (in web/).

// ../addons/gdom_ui/client/bridge.ts
var GdomError = class extends Error {
  /** Always `GdomError`. It identifies the error across copies of this class. */
  name = "GdomError";
  /** The machine-readable reason. Branch on this, not on the message. */
  code;
  /** Extra data about the failure, such as the key that was refused. */
  details;
  /**
   * Creates an error.
   *
   * @param code - The machine-readable reason.
   * @param message - The text to show or log.
   * @param details - Extra data about the failure.
   */
  constructor(code, message, details) {
    super(message);
    this.code = code;
    this.details = details;
  }
  /**
   * Converts the error to a plain object, so `JSON.stringify` keeps its code and message.
   *
   * @returns The plain-object form.
   */
  toJSON() {
    return { code: this.code, message: this.message, details: this.details };
  }
  /**
   * Makes `instanceof` work across copies of this class.
   *
   * @param value - The value being tested.
   * @returns Whether the value has the shape of a `GdomError`.
   */
  static [Symbol.hasInstance](value) {
    const candidate = value;
    return typeof candidate === "object" && candidate !== null && candidate.name === "GdomError" && typeof candidate.code === "string";
  }
};
var HostNotFound = "Godot host not found: open this page inside the game.";
var storage = {
  get: async (key) => injectedStorage().get(key),
  set: async (key, value) => injectedStorage().set(key, value),
  delete: async (key) => injectedStorage().delete(key)
};
function injectedStorage() {
  const injected = window.gdom?.storage;
  if (!injected) throw new GdomError("host_unavailable", HostNotFound);
  return injected;
}
var GodotBridge = class {
  /** The injected host, once the bridge has connected. */
  host = null;
  /** The requests that wait for a reply, by id. */
  pending = /* @__PURE__ */ new Map();
  /** The event listeners, by event type. */
  listeners = /* @__PURE__ */ new Map();
  /** The id of the next request. */
  nextId = 1;
  /**
   * Sends a request and waits for its reply.
   *
   * @remarks
   * A request has no timeout: the promise stays pending until the game replies.
   *
   * @typeParam K - The request type.
   * @param type - The request type.
   * @param payload - The request data. Omitted when the request's payload is `void`.
   * @returns The reply payload.
   * @throws {@link GdomError} with the game's code and message when the request fails, or `host_unavailable`
   * when the page is not running inside the game.
   * @example
   * ```ts
   * const info = await godot.request("app.info");
   * ```
   */
  request(type, ...payload) {
    const id = String(this.nextId++);
    return new Promise((resolve, reject) => {
      this.pending.set(id, { resolve, reject });
      this.connect().post(JSON.stringify({ type, payload: payload[0], id }));
    });
  }
  /**
   * Subscribes to an event from the game.
   *
   * @typeParam K - The event type.
   * @param type - The event type.
   * @param listener - Called with each event payload.
   * @returns A function that removes the subscription.
   * @throws {@link GdomError} `host_unavailable` when the page is not running inside the game.
   * @example
   * ```ts
   * const off = godot.on("level.finished", (result) => console.log(result.won));
   * off();
   * ```
   */
  on(type, listener) {
    this.connect();
    let set = this.listeners.get(type);
    if (!set) this.listeners.set(type, set = /* @__PURE__ */ new Set());
    set.add(listener);
    return () => set.delete(listener);
  }
  /**
   * Finds the injected host on first use, so importing this module never touches `window` during prerender.
   *
   * @returns The host object.
   * @throws {@link GdomError} `host_unavailable` when the page is not running inside the game.
   */
  connect() {
    if (!this.host) {
      const host = window.godotHost;
      if (!host) throw new GdomError("host_unavailable", HostNotFound);
      window.__godotReceive = (json) => this.receive(json);
      this.host = host;
    }
    return this.host;
  }
  /**
   * Routes a raw message from the game to its pending request or event listeners.
   *
   * @param json - The serialized message.
   */
  receive(json) {
    const message = JSON.parse(json);
    if (message.type === "reply" && message.id) {
      const waiting = this.pending.get(message.id);
      if (!waiting) return;
      this.pending.delete(message.id);
      if (message.error !== void 0 || message.code !== void 0)
        waiting.reject(new GdomError(message.code ?? "request_rejected", message.error ?? ""));
      else waiting.resolve(message.payload);
      return;
    }
    this.listeners.get(message.type)?.forEach((listener) => listener(message.payload));
  }
};

// ../addons/gdom_ui/demo/src/app.ts
var PingTextKey = "demo.pingText";
var query = new URLSearchParams(location.search);
var selfTest = query.has("selftest");
var confirming = selfTest || query.has("phase");
var inGame = typeof window.godotHost?.post === "function";
var godot = new GodotBridge();
var messages = 0;
function element(id) {
  return document.getElementById(id);
}
function log(text) {
  const item = document.createElement("li");
  item.role = "option";
  item.textContent = text;
  const list = element("log");
  list.append(item);
  list.scrollTop = list.scrollHeight;
}
function describe(error) {
  return error instanceof GdomError ? `${error.code}: ${error.message}` : String(error);
}
function watchMessages() {
  const deliver = window.__godotReceive;
  window.__godotReceive = (text) => {
    const message = JSON.parse(text);
    element("count").textContent = `${++messages} messages`;
    deliver?.(text);
    if (message.type === "reply") return;
    if (message.type !== "stats") log(`Godot \u2192 ${message.type} ${JSON.stringify(message.payload ?? {})}`);
    if (confirming) void godot.request("received", message);
  };
}
var windows = [...document.querySelectorAll(".window")];
var top = 1;
function focusWindow(target) {
  target.hidden = false;
  target.style.zIndex = String(++top);
  for (const each of windows) each.classList.toggle("active", each === target);
  renderTasks();
}
function renderTasks() {
  element("tasks").replaceChildren(
    ...windows.filter((each) => !each.dataset.closed).map((each) => {
      const button = document.createElement("button");
      button.textContent = each.querySelector(".title-bar-text").textContent;
      if (each.classList.contains("active") && !each.hidden) button.classList.add("default");
      button.addEventListener("click", () => each.hidden || !each.classList.contains("active") ? focusWindow(each) : hideWindow(each));
      return button;
    })
  );
}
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
var startButton = element("start");
var startMenu = element("start-menu");
function toggleStart(open) {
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
for (const opener of document.querySelectorAll("[data-open]")) {
  opener.addEventListener("click", (event) => {
    event.preventDefault();
    const target = element(opener.dataset.open);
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
function tick() {
  const now = /* @__PURE__ */ new Date();
  element("clock").textContent = `${now.toLocaleTimeString("en-US", { hour: "2-digit", minute: "2-digit" })}
${now.toLocaleDateString("en-US")}`;
}
tick();
setInterval(tick, 1e3);
element("ping").addEventListener("click", async () => {
  const text = element("ping-text").value;
  log(`Page \u2192 ping ${JSON.stringify({ text })}`);
  try {
    const reply = await godot.request("ping", { text });
    log(`Godot \u2192 reply ${JSON.stringify(reply)}`);
    await storage.set(PingTextKey, text);
  } catch (error) {
    log(`Godot \u2192 error ${describe(error)}`);
  }
});
window.addEventListener("gdom:gamepad", ({ detail }) => {
  if (confirming) console.log(`selftest gamepad ${JSON.stringify(detail)}`);
  element("system-gamepad").textContent = detail.type === "button" ? `Gamepad ${detail.device}: button ${detail.index} ${detail.pressed ? "down" : "up"}` : `Gamepad ${detail.device}: axis ${detail.index} at ${detail.value.toFixed(2)}`;
});
async function runSelfTest() {
  const css = await fetch("style.css");
  const reply = await godot.request("ping", { text: "selftest" });
  await storage.set("selftest", { text: "Hello, Godot \u2713", count: 1 });
  const storageValue = await storage.get("selftest");
  await storage.delete("selftest");
  const results = {
    fetchStatus: css.status,
    fetchType: css.headers.get("content-type"),
    missingStatus: (await fetch("missing.txt")).status,
    traversalStatus: (await fetch("..%5C..%5Cproject.godot")).status,
    unicode: "Hello, Godot \u2713",
    hasGodotHost: inGame,
    reply,
    storageValue,
    storageAfterDelete: await storage.get("selftest"),
    storageErrorCode: await storage.set("", 1).then(
      () => "none",
      (error) => error instanceof GdomError ? error.code : "not structured"
    ),
    requestErrorCode: await godot.request("selftest.unknown").then(
      () => "none",
      (error) => error instanceof GdomError ? error.code : "not structured"
    )
  };
  console.log("selftest console ok");
  await godot.request("selftest", results);
}
focusWindow(element("demo"));
if (inGame) {
  godot.on("stats", ({ fps, memoryMb }) => {
    element("system-fps").textContent = `${fps} frames per second \xB7 ${memoryMb} MB in use`;
    element("system-fps-bar").style.width = `${Math.min(100, fps / 144 * 100)}%`;
  });
  watchMessages();
}
if (selfTest) void runSelfTest();
else if (inGame && !confirming) {
  const info = await godot.request("system.info");
  element("status").textContent = `Connected to Godot ${info.engine}`;
  element("system-engine").textContent = `Godot ${info.engine}`;
  element("system-os").textContent = `${info.os} \xB7 ${info.renderer}`;
  const saved = await storage.get(PingTextKey);
  if (saved !== null) element("ping-text").value = saved;
} else if (!inGame) {
  element("status").textContent = "Outside Godot";
}
