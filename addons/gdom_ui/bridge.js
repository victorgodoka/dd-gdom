// Generated from client/host.ts. Edit that file, then run: npm run build (in web/).
(() => {
  var __defProp = Object.defineProperty;
  var __defNormalProp = (obj, key, value) => key in obj ? __defProp(obj, key, { enumerable: true, configurable: true, writable: true, value }) : obj[key] = value;
  var __publicField = (obj, key, value) => __defNormalProp(obj, typeof key !== "symbol" ? key + "" : key, value);

  // ../addons/gdom_ui/client/bridge.ts
  var GdomError = class extends Error {
    /**
     * Creates an error.
     *
     * @param code - The machine-readable reason.
     * @param message - The text to show or log.
     * @param details - Extra data about the failure.
     */
    constructor(code, message, details) {
      super(message);
      /** Always `GdomError`. It identifies the error across copies of this class. */
      __publicField(this, "name", "GdomError");
      /** The machine-readable reason. Branch on this, not on the message. */
      __publicField(this, "code");
      /** Extra data about the failure, such as the key that was refused. */
      __publicField(this, "details");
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

  // ../addons/gdom_ui/client/host.ts
  var InternalPrefix = "gdom:";
  var ConsoleLevels = ["log", "info", "warn", "error", "debug"];
  function install() {
    if (window.godotHost) return;
    const webkit = window.webkit;
    const send = webkit ? (channel, text) => webkit.messageHandlers[channel].postMessage(text) : (channel, text) => window.chrome.webview.postMessage(`${channel}
${text}`);
    Object.defineProperty(window, "godotHost", {
      value: Object.freeze({
        post(json) {
          send("godot", String(json));
        }
      })
    });
    const pending = /* @__PURE__ */ new Map();
    const documentId = Math.random().toString(36).slice(2);
    let nextId = 1;
    const call = (method, params) => new Promise((resolve, reject) => {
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
      value: (settlement) => {
        const waiting = pending.get(settlement.id);
        if (!waiting) return;
        pending.delete(settlement.id);
        const error = settlement.error;
        if (error) waiting.reject(new GdomError(error.code, error.message, error.details));
        else waiting.resolve(settlement.result);
      }
    });
    const checkKey = (key) => {
      if (typeof key !== "string" || key.length === 0)
        throw new GdomError("invalid_key", "A storage key must be a non-empty string.", { key });
    };
    const storage = {
      async get(key) {
        checkKey(key);
        const text = await call("storage.get", { key });
        if (text === null || text === void 0) return null;
        try {
          return JSON.parse(text);
        } catch {
          throw new GdomError("corrupt_value", `The value stored under '${key}' is not valid JSON.`, { key });
        }
      },
      async set(key, value) {
        checkKey(key);
        let text;
        try {
          text = JSON.stringify(value);
        } catch (error) {
          throw new GdomError("invalid_value", `The value for '${key}' cannot be converted to JSON.`, { key, reason: String(error) });
        }
        if (text === void 0)
          throw new GdomError("invalid_value", `The value for '${key}' cannot be converted to JSON.`, { key, reason: `a ${typeof value} has no JSON form` });
        await call("storage.set", { key, value: text });
      },
      async delete(key) {
        checkKey(key);
        await call("storage.delete", { key });
      }
    };
    const gdom = Object.freeze({ storage: Object.freeze(storage), GdomError });
    Object.defineProperty(window, "gdom", { value: gdom });
    const format = (value) => {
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
      console[level] = (...args) => {
        original(...args);
        try {
          send("godotConsole", JSON.stringify({ level, message: args.map(format).join(" ") }));
        } catch {
        }
      };
    }
    window.addEventListener("error", (event) => {
      console.error(`${event.message} (${event.filename}:${event.lineno})`);
    });
    window.addEventListener("unhandledrejection", (event) => {
      console.error("Unhandled promise rejection:", event.reason);
    });
    const announceReady = () => send("godotReady", "");
    if (document.readyState === "loading") {
      document.addEventListener("DOMContentLoaded", announceReady, { once: true });
    } else {
      announceReady();
    }
  }
  install();
})();
