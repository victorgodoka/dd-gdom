/**
 * Page-side client for the `gdom_ui` addon's `UiRouter`: typed requests, replies and events.
 * Copy or import this file from your front end; it has no dependencies.
 */

/** Every message exchanged with the game. Mirrors `Router/UiEnvelope.cs`. */
export interface Envelope {
  type: string;
  payload?: unknown;
  id?: string;
  error?: string;
}

declare global {
  interface Window {
    /** Injected by the `gdom_ui` addon when the page runs inside the game. */
    godotHost?: { post(json: string): void };
    /** Called by the `gdom_ui` addon to deliver a message to the page. */
    __godotReceive?: (json: string) => void;
  }
}

/** Requests keyed by type, each with the payload it sends (`void` for none) and the reply it gets. */
export type RequestMap<R> = { [K in keyof R]: { payload: unknown; reply: unknown } };

/**
 * Typed connection to the game: request/reply calls and event subscriptions.
 */
export class GodotBridge<R extends RequestMap<R>, E> {
  private host: { post(json: string): void } | null = null;
  private readonly pending = new Map<string, { resolve(value: unknown): void; reject(error: Error): void }>();
  private readonly listeners = new Map<string, Set<(payload: unknown) => void>>();
  private nextId = 1;

  /**
   * Sends a request and waits for its reply.
   * @param type - The request type.
   * @param payload - The request data.
   * @returns The reply payload.
   * @throws Error with the game's message when the request fails.
   * @example
   * const info = await godot.request("app.info");
   */
  request<K extends keyof R & string>(
    type: K,
    ...payload: R[K]["payload"] extends void ? [] : [R[K]["payload"]]
  ): Promise<R[K]["reply"]> {
    const id = String(this.nextId++);
    return new Promise((resolve, reject) => {
      this.pending.set(id, { resolve: resolve as (value: unknown) => void, reject });
      this.connect().post(JSON.stringify({ type, payload: payload[0], id } satisfies Envelope));
    });
  }

  /**
   * Subscribes to an event from the game.
   * @param type - The event type.
   * @param listener - Called with each event payload.
   * @returns A function that removes the subscription.
   * @example
   * const off = godot.on("level.finished", (result) => console.log(result.won));
   */
  on<K extends keyof E & string>(type: K, listener: (payload: E[K]) => void): () => void {
    this.connect();
    let set = this.listeners.get(type);
    if (!set) this.listeners.set(type, (set = new Set()));
    set.add(listener as (payload: unknown) => void);
    return () => set.delete(listener as (payload: unknown) => void);
  }

  /**
   * Finds the injected host on first use, so importing this module never touches `window` during prerender.
   * @returns The host object.
   * @throws Error when the page is not running inside the game.
   */
  private connect(): { post(json: string): void } {
    if (!this.host) {
      const host = window.godotHost;
      if (!host) throw new Error("Godot host not found: open this page inside the game.");
      window.__godotReceive = (json) => this.receive(json);
      this.host = host;
    }
    return this.host;
  }

  /**
   * Routes a raw message from the game to its pending request or event listeners.
   * @param json - The serialized message.
   */
  private receive(json: string): void {
    const message = JSON.parse(json) as Envelope;
    if (message.type === "reply" && message.id) {
      const waiting = this.pending.get(message.id);
      if (!waiting) return;
      this.pending.delete(message.id);
      if (message.error) waiting.reject(new Error(message.error));
      else waiting.resolve(message.payload);
      return;
    }
    this.listeners.get(message.type)?.forEach((listener) => listener(message.payload));
  }
}
