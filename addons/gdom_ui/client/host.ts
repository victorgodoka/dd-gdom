/**
 * The script the `gdom_ui` addon injects into every page before the page's own scripts run. It defines
 * `window.godotHost` and `window.gdom`, forwards the console to Godot and tells the game when the page is ready.
 *
 * @remarks
 * This file is the source of `addons/gdom_ui/bridge.js`, which the game embeds. Run `npm run build` in `web/`
 * after you change it.
 *
 * @packageDocumentation
 */

import { GdomError, type Gdom, type GdomErrorData, type GdomStorage } from "./bridge";

declare global {
  /** What each native web view provides, and what this script adds. */
  interface Window {
    /** Present in WKWebView and WebKitGTK: one handler for each channel. */
    webkit?: { messageHandlers: Record<string, { postMessage(text: string): void }> };
    /** Present in WebView2: a single channel. */
    chrome?: { webview: { postMessage(text: string): void } };
    /** Called by the game with the outcome of an internal call. */
    __gdomSettle?: (settlement: Settlement) => void;
  }
}

/** The channels the native backends listen on. */
type Channel = "godot" | "godotConsole" | "godotReady";

/** The outcome of an internal call, as the game sends it back. */
interface Settlement {
  /** The id of the call. */
  id: string;
  /** The value the call returned, when it succeeded. */
  result?: unknown;
  /** The failure, when it did not. */
  error?: GdomErrorData;
}

/**
 * Marks a message on the `godot` channel as an internal call, which the game answers itself and never passes to
 * `MessageReceived`. Must match `UiHostCalls.Prefix` in `Storage/UiHostCalls.cs`.
 */
const InternalPrefix = "\u001egdom:";

/** The console methods that are forwarded to Godot. */
const ConsoleLevels = ["log", "info", "warn", "error", "debug"] as const;

/** Installs the host objects, once for each document. */
function install(): void {
  if (window.godotHost) return;

  const webkit = window.webkit;

  /**
   * Sends a text to the game on one channel, through whichever web view the page runs in.
   *
   * @param channel - The channel.
   * @param text - The text.
   */
  const send: (channel: Channel, text: string) => void = webkit
    ? (channel, text) => webkit.messageHandlers[channel].postMessage(text)
    : (channel, text) => window.chrome!.webview.postMessage(`${channel}\n${text}`);

  Object.defineProperty(window, "godotHost", {
    value: Object.freeze({
      post(json: string) {
        send("godot", String(json));
      },
    }),
  });

  /** The internal calls that wait for an answer, by id. */
  const pending = new Map<string, { resolve(value: unknown): void; reject(error: Error): void }>();
  /** A random part for the ids of this document's calls. */
  const documentId = Math.random().toString(36).slice(2);
  /** The number of the next call. */
  let nextId = 1;

  /**
   * Asks the game to run one of its internal methods.
   *
   * @remarks
   * The id carries a random part for this document. An answer can arrive after a navigation, and it must not
   * settle a call that the next page made with the same number.
   *
   * @param method - The method name, such as `storage.get`.
   * @param params - The method's arguments.
   * @returns The value the game sent back.
   * @throws {@link GdomError} with the game's code and message when the call fails.
   */
  const call = (method: string, params: Record<string, unknown>): Promise<unknown> =>
    new Promise((resolve, reject) => {
      const id = `${documentId}:${nextId++}`;
      pending.set(id, { resolve, reject });
      try {
        send("godot", InternalPrefix + JSON.stringify({ id, method, params }));
      } catch (error) {
        pending.delete(id);
        reject(new GdomError("host_unavailable", "The game could not be reached.", String(error)));
      }
    });

  Object.defineProperty(window, "__gdomSettle", {
    value: (settlement: Settlement) => {
      const waiting = pending.get(settlement.id);
      if (!waiting) return;
      pending.delete(settlement.id);
      const error = settlement.error;
      if (error) waiting.reject(new GdomError(error.code, error.message, error.details));
      else waiting.resolve(settlement.result);
    },
  });

  /**
   * Refuses anything that is not a usable storage key.
   *
   * @param key - The key the page passed.
   * @throws {@link GdomError} `invalid_key`.
   */
  const checkKey = (key: unknown): void => {
    if (typeof key !== "string" || key.length === 0)
      throw new GdomError("invalid_key", "A storage key must be a non-empty string.", { key });
  };

  /** The page's storage: each method checks its arguments, then calls the game. */
  const storage: GdomStorage = {
    async get<T = unknown>(key: string): Promise<T | null> {
      checkKey(key);
      const text = (await call("storage.get", { key })) as string | null | undefined;
      if (text === null || text === undefined) return null;
      try {
        return JSON.parse(text) as T;
      } catch {
        throw new GdomError("corrupt_value", `The value stored under '${key}' is not valid JSON.`, { key });
      }
    },

    async set(key: string, value: unknown): Promise<void> {
      checkKey(key);
      let text: string | undefined;
      try {
        text = JSON.stringify(value);
      } catch (error) {
        throw new GdomError("invalid_value", `The value for '${key}' cannot be converted to JSON.`, { key, reason: String(error) });
      }
      if (text === undefined)
        throw new GdomError("invalid_value", `The value for '${key}' cannot be converted to JSON.`, { key, reason: `a ${typeof value} has no JSON form` });
      await call("storage.set", { key, value: text });
    },

    async delete(key: string): Promise<void> {
      checkKey(key);
      await call("storage.delete", { key });
    },
  };

  /** The object exposed as `window.gdom`. */
  const gdom: Gdom = Object.freeze({ storage: Object.freeze(storage), GdomError });
  Object.defineProperty(window, "gdom", { value: gdom });

  /**
   * Turns a console argument into the text Godot prints.
   *
   * @param value - The argument.
   * @returns Its text form.
   */
  const format = (value: unknown): string => {
    if (typeof value === "string") return value;
    if (value instanceof Error) return value.stack || String(value);
    try {
      return JSON.stringify(value);
    } catch {
      return String(value);
    }
  };

  for (const level of ConsoleLevels) {
    const original = console[level].bind(console);
    console[level] = (...args: unknown[]) => {
      original(...args);
      try {
        send("godotConsole", JSON.stringify({ level, message: args.map(format).join(" ") }));
      } catch {}
    };
  }

  window.addEventListener("error", (event) => {
    console.error(`${event.message} (${event.filename}:${event.lineno})`);
  });
  window.addEventListener("unhandledrejection", (event) => {
    console.error("Unhandled promise rejection:", event.reason);
  });

  /** Tells the game that the page can receive messages. */
  const announceReady = () => send("godotReady", "");
  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", announceReady, { once: true });
  } else {
    announceReady();
  }
}

install();
