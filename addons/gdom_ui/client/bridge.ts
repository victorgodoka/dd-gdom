/**
 * Page-side client for the `gdom_ui` addon: typed requests, replies and events for `UiRouter`, persistent
 * storage, gamepad input and structured errors.
 *
 * @remarks
 * Copy or import this file from your front end. It has no dependencies.
 *
 * @packageDocumentation
 */

/**
 * Every message exchanged with the game's `UiRouter`.
 *
 * @remarks
 * Mirrors `Router/UiEnvelope.cs`.
 */
export interface Envelope {
  /** The message name, or `reply` for the answer to a request. */
  type: string;
  /** The message data, if any. */
  payload?: unknown;
  /** Set on a request, and repeated on its reply. */
  id?: string;
  /** Set on a reply when the request failed: the text to show. */
  error?: string;
  /** Set on a reply when the request failed: the machine-readable reason. */
  code?: string;
}

/**
 * The reasons a {@link GdomError} can carry.
 *
 * @remarks
 * Game code can add its own codes by throwing `UiError` with one, so any string is accepted.
 */
export type GdomErrorCode =
  | "host_unavailable"
  | "invalid_key"
  | "invalid_value"
  | "corrupt_value"
  | "storage_unavailable"
  | "unknown_method"
  | "request_rejected"
  | "unknown_message"
  | "invalid_payload"
  | "payload_required"
  | "internal_error"
  | (string & {});

/** The plain-object form of a {@link GdomError}, as it travels between the game and the page. */
export interface GdomErrorData {
  /** The machine-readable reason. Branch on this, not on the message. */
  code: GdomErrorCode;
  /** The text to show or log. */
  message: string;
  /** Extra data about the failure, such as the key that was refused. */
  details?: unknown;
}

/**
 * The one error type the addon throws in the page.
 *
 * @remarks
 * `instanceof GdomError` also recognizes errors created by another copy of this class, such as the one the game
 * injects into every page.
 *
 * @example
 * ```ts
 * try {
 *   await storage.set("settings", settings);
 * } catch (error) {
 *   if (error instanceof GdomError && error.code === "storage_unavailable") showSaveFailed();
 *   else throw error;
 * }
 * ```
 */
export class GdomError extends Error implements GdomErrorData {
  /** Always `GdomError`. It identifies the error across copies of this class. */
  override readonly name = "GdomError";
  /** The machine-readable reason. Branch on this, not on the message. */
  readonly code: GdomErrorCode;
  /** Extra data about the failure, such as the key that was refused. */
  readonly details?: unknown;

  /**
   * Creates an error.
   *
   * @param code - The machine-readable reason.
   * @param message - The text to show or log.
   * @param details - Extra data about the failure.
   */
  constructor(code: GdomErrorCode, message: string, details?: unknown) {
    super(message);
    this.code = code;
    this.details = details;
  }

  /**
   * Converts the error to a plain object, so `JSON.stringify` keeps its code and message.
   *
   * @returns The plain-object form.
   */
  toJSON(): GdomErrorData {
    return { code: this.code, message: this.message, details: this.details };
  }

  /**
   * Makes `instanceof` work across copies of this class.
   *
   * @param value - The value being tested.
   * @returns Whether the value has the shape of a `GdomError`.
   */
  static override [Symbol.hasInstance](value: unknown): boolean {
    const candidate = value as { name?: unknown; code?: unknown } | null;
    return typeof candidate === "object" && candidate !== null && candidate.name === "GdomError" && typeof candidate.code === "string";
  }
}

/**
 * Key-value storage that the game saves to a file, so it survives restarts on every platform.
 *
 * @remarks
 * Values are stored as JSON text. Every method returns a promise, and rejects with a {@link GdomError}.
 */
export interface GdomStorage {
  /**
   * Reads a value.
   *
   * @typeParam T - The type the value was saved with.
   * @param key - The key. A non-empty string.
   * @returns The parsed value, or `null` when the key does not exist.
   * @throws {@link GdomError} `invalid_key`, `corrupt_value` or `storage_unavailable`.
   */
  get<T = unknown>(key: string): Promise<T | null>;

  /**
   * Saves a value.
   *
   * @param key - The key. A non-empty string.
   * @param value - A string, or anything `JSON.stringify` accepts. {@link GdomStorage.get} returns it as it was.
   * @throws {@link GdomError} `invalid_key`, `invalid_value` or `storage_unavailable`.
   */
  set(key: string, value: unknown): Promise<void>;

  /**
   * Removes a value. Removing a key that does not exist is not an error.
   *
   * @param key - The key. A non-empty string.
   * @throws {@link GdomError} `invalid_key` or `storage_unavailable`.
   */
  delete(key: string): Promise<void>;
}

/**
 * One gamepad input the game forwarded to the page, as the detail of a `gdom:gamepad` event.
 *
 * @remarks
 * Indexes follow Godot's `JoyButton` and `JoyAxis` enums: button `0` is A (Xbox) or Cross (PlayStation), and
 * axes `0` and `1` are the left stick.
 *
 * @example
 * ```ts
 * window.addEventListener("gdom:gamepad", ({ detail }) => {
 *   if (detail.type === "button" && detail.index === 0 && detail.pressed) activateFocusedItem();
 * });
 * ```
 */
export interface GamepadInput {
  /** Whether a button or an axis changed. */
  type: "button" | "axis";
  /** The gamepad's device index in Godot. */
  device: number;
  /** The button or axis index. */
  index: number;
  /** For a button, whether it is down. For an axis, whether it is away from its center. */
  pressed: boolean;
  /** For a button, `1` or `0`. For an axis, its position from `-1` to `1`. */
  value: number;
}

/** What the game injects into every page as `window.gdom`. */
export interface Gdom {
  /** The persistent storage. */
  readonly storage: GdomStorage;
  /** The error class the injected code throws. */
  readonly GdomError: typeof GdomError;
}

declare global {
  /** What the addon adds to `window`. */
  interface Window {
    /** Injected by the `gdom_ui` addon when the page runs inside the game. */
    godotHost?: { post(json: string): void };
    /** Called by the `gdom_ui` addon to deliver a message to the page. */
    __godotReceive?: (json: string) => void;
    /** Injected by the `gdom_ui` addon when the page runs inside the game. */
    gdom?: Gdom;
  }

  /** The events the addon dispatches on `window`. */
  interface WindowEventMap {
    /** Dispatched for each gamepad button or axis change while the page is visible. */
    "gdom:gamepad": CustomEvent<GamepadInput>;
  }
}

/** The message of the error thrown when the page runs outside the game. */
const HostNotFound = "Godot host not found: open this page inside the game.";

/**
 * The persistent storage, typed. It forwards to `window.gdom.storage`.
 *
 * @remarks
 * Outside the game, every method rejects with a {@link GdomError} whose code is `host_unavailable`.
 *
 * @example
 * ```ts
 * await storage.set("settings", { volume: 0.8 });
 * const settings = await storage.get<{ volume: number }>("settings");
 * await storage.delete("settings");
 * ```
 */
export const storage: GdomStorage = {
  get: async <T = unknown>(key: string) => injectedStorage().get<T>(key),
  set: async (key, value) => injectedStorage().set(key, value),
  delete: async (key) => injectedStorage().delete(key),
};

/**
 * Finds the storage the game injected.
 *
 * @returns The injected storage.
 * @throws {@link GdomError} `host_unavailable` when the page is not running inside the game.
 */
function injectedStorage(): GdomStorage {
  const injected = window.gdom?.storage;
  if (!injected) throw new GdomError("host_unavailable", HostNotFound);
  return injected;
}

/**
 * Requests keyed by type, each with the payload it sends (`void` for none) and the reply it gets.
 *
 * @typeParam R - The interface that lists the requests.
 * @example
 * ```ts
 * interface Requests {
 *   "app.info": { payload: void; reply: { version: string } };
 * }
 * ```
 */
export type RequestMap<R> = {
  [K in keyof R]: {
    /** What the page sends with the request. `void` for nothing. */
    payload: unknown;
    /** What the game answers. */
    reply: unknown;
  };
};

/**
 * Typed connection to the game: request/reply calls and event subscriptions.
 *
 * @remarks
 * Create one bridge for each page. A bridge takes over `window.__godotReceive` on its first call, so a second
 * bridge would stop the first one from receiving replies.
 *
 * @typeParam R - The requests the page can send, as a {@link RequestMap}.
 * @typeParam E - The events the game can send, keyed by type, each with its payload.
 * @example
 * ```ts
 * interface Requests {
 *   "app.info": { payload: void; reply: { version: string } };
 * }
 * interface Events {
 *   "level.finished": { won: boolean };
 * }
 * const godot = new GodotBridge<Requests, Events>();
 * ```
 */
export class GodotBridge<R extends RequestMap<R>, E> {
  /** The injected host, once the bridge has connected. */
  private host: { post(json: string): void } | null = null;
  /** The requests that wait for a reply, by id. */
  private readonly pending = new Map<string, { resolve(value: unknown): void; reject(error: Error): void }>();
  /** The event listeners, by event type. */
  private readonly listeners = new Map<string, Set<(payload: unknown) => void>>();
  /** The id of the next request. */
  private nextId = 1;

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
  on<K extends keyof E & string>(type: K, listener: (payload: E[K]) => void): () => void {
    this.connect();
    let set = this.listeners.get(type);
    if (!set) this.listeners.set(type, (set = new Set()));
    set.add(listener as (payload: unknown) => void);
    return () => set.delete(listener as (payload: unknown) => void);
  }

  /**
   * Finds the injected host on first use, so importing this module never touches `window` during prerender.
   *
   * @returns The host object.
   * @throws {@link GdomError} `host_unavailable` when the page is not running inside the game.
   */
  private connect(): { post(json: string): void } {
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
  private receive(json: string): void {
    const message = JSON.parse(json) as Envelope;
    if (message.type === "reply" && message.id) {
      const waiting = this.pending.get(message.id);
      if (!waiting) return;
      this.pending.delete(message.id);
      if (message.error !== undefined || message.code !== undefined)
        waiting.reject(new GdomError(message.code ?? "request_rejected", message.error ?? ""));
      else waiting.resolve(message.payload);
      return;
    }
    this.listeners.get(message.type)?.forEach((listener) => listener(message.payload));
  }
}
