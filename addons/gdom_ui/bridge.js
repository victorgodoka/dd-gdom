(() => {
  if (window.godotHost) return;

  // WKWebView has one handler per channel; WebView2 has a single channel, so the name goes in the text.
  const send = window.webkit
    ? (channel, text) => window.webkit.messageHandlers[channel].postMessage(text)
    : (channel, text) => window.chrome.webview.postMessage(`${channel}\n${text}`);

  Object.defineProperty(window, "godotHost", {
    value: Object.freeze({
      post(json) {
        send("godot", String(json));
      },
    }),
  });

  const format = (value) => {
    if (typeof value === "string") return value;
    if (value instanceof Error) return value.stack || String(value);
    try {
      return JSON.stringify(value);
    } catch {
      return String(value);
    }
  };

  for (const level of ["log", "info", "warn", "error", "debug"]) {
    const original = console[level].bind(console);
    console[level] = (...args) => {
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

  const announceReady = () => send("godotReady", "");
  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", announceReady, { once: true });
  } else {
    announceReady();
  }
})();
