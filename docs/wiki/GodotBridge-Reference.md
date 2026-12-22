# GodotBridge Reference

The TypeScript client: `GodotBridge` for `UiRouter`, plus typed access to the storage, the gamepad event, and
the error type. For a tutorial, read [Typed Messages](Typed-Messages.md).

The client is one file with no dependencies:
[`addons/gdom_ui/client/bridge.ts`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/client/bridge.ts).
Copy it into your front end or import it from the addon folder. See
[Using a Framework](Using-a-Framework.md#import-the-bridge).

## Exports

| Export | Kind | Purpose |
| --- | --- | --- |
| [`GodotBridge`](#godotbridge) | Class | Sends requests and listens for events |
| [`RequestMap`](#requestmap) | Type | The constraint for your request map |
| [`GdomError`](#gdomerror) | Class | The error the addon throws in the page |
| [`storage`](#storage) | Object | Typed access to `gdom.storage` |
| [`GdomStorage`](#storage) | Interface | The shape of the storage |
| [`GamepadInput`](#gamepadinput) | Interface | The detail of a `gdom:gamepad` event |
| [`Gdom`](#storage) | Interface | The shape of `window.gdom` |
| [`Envelope`](#envelope) | Interface | The JSON shape of one message |

The file also declares `window.godotHost`, `window.__godotReceive`, `window.gdom`, and the `gdom:gamepad`
event for TypeScript.

## Describe your messages

Write two interfaces. The compiler then checks each call.

```ts
interface Requests {
  "app.info": { payload: void; reply: { version: string } };
  "settings.save": { payload: { volume: number }; reply: void };
}

interface Events {
  "level.finished": { won: boolean };
}
```

- In `Requests`, each key is a request type. `payload` is what the page sends, and `reply` is what the game
  returns. Use `void` for none.
- In `Events`, each key is an event type, and the value is the event’s payload.

The types must match what your C# handlers accept and return. The compiler can’t check that for you.

## GodotBridge

```ts
class GodotBridge<R extends RequestMap<R>, E>
```

### Constructor

```ts
const godot = new GodotBridge<Requests, Events>();
```

The constructor takes no arguments and touches nothing in the page. You can create the bridge at module level,
including in code that runs during prerender.

Create **one** bridge for each page and share it. On its first call, a bridge sets `window.__godotReceive`. A
second bridge would replace the first one’s function, and the first bridge would stop receiving replies.

### request

```ts
request(type, payload?): Promise<Reply>
```

Sends a request and returns a promise for the reply.

| Parameter | Meaning |
| --- | --- |
| `type` | A key of your `Requests` interface |
| `payload` | The request data. Omit it when the request’s `payload` type is `void`. |

- The promise resolves with the reply payload. It resolves with `undefined` when the handler returns `null`.
- The promise rejects with a [`GdomError`](#gdomerror) when the request fails. Its `code` and `message` come
  from the game.
- The method throws a `GdomError` with the code `host_unavailable` if the page isn’t running in the game.
- A request has no timeout. If the game never replies, the promise stays pending.

```ts
const info = await godot.request("app.info");

try {
  await godot.request("settings.save", { volume: 0.8 });
} catch (error) {
  if (error instanceof GdomError) console.error(error.code, error.message);
}
```

### on

```ts
on(type, listener): () => void
```

Subscribes to an event from the game.

| Parameter | Meaning |
| --- | --- |
| `type` | A key of your `Events` interface |
| `listener` | A function the bridge calls with each event’s payload |

- Returns a function. Call it to remove the listener.
- You can add several listeners for one event type.
- The method throws a `GdomError` with the code `host_unavailable` if the page isn’t running in the game.

```ts
const off = godot.on("level.finished", (result) => console.log(result.won));

off();   // stop listening
```

In a component framework, subscribe when the component mounts and call the returned function when it unmounts.

## RequestMap

```ts
type RequestMap<R> = {
  [K in keyof R]: { payload: unknown; reply: unknown };
};
```

The shape your `Requests` interface must have. You don’t use it directly.

## Envelope

```ts
interface Envelope {
  type: string;
  payload?: unknown;
  id?: string;
  error?: string;
  code?: string;
}
```

One message. It mirrors the C# `UiEnvelope`. You need it only when you handle raw messages yourself.

## GdomError

```ts
class GdomError extends Error {
  readonly name: "GdomError";
  readonly code: GdomErrorCode;
  readonly details?: unknown;
  constructor(code: GdomErrorCode, message: string, details?: unknown);
  toJSON(): GdomErrorData;
}
```

The one error type the addon throws in the page. [Errors](Errors.md) lists the codes and shows how to catch it.

- `instanceof GdomError` also accepts errors created by another copy of the class, such as the one the game
  injects into the page.
- `GdomErrorCode` is a string type that lists the built-in codes and accepts your own.
- `GdomErrorData` is the plain-object form: `code`, `message`, and optional `details`.

## storage

```ts
const storage: GdomStorage;

interface GdomStorage {
  get<T = unknown>(key: string): Promise<T | null>;
  set(key: string, value: unknown): Promise<void>;
  delete(key: string): Promise<void>;
}
```

Typed access to `window.gdom.storage`. Outside the game, each method rejects with the code `host_unavailable`.
See [Storage](Storage.md).

```ts
import { storage } from "./bridge";

await storage.set("settings", { volume: 0.8 });
const settings = await storage.get<{ volume: number }>("settings");
```

## GamepadInput

```ts
interface GamepadInput {
  type: "button" | "axis";
  device: number;
  index: number;
  pressed: boolean;
  value: number;
}
```

The detail of a `gdom:gamepad` event. See [Gamepad](Gamepad.md).

## Behavior notes

- **Connection.** The bridge looks for `window.godotHost` on the first `request` or `on` call, not on import.
- **Ids.** The bridge numbers its requests from `1` and sends each id as a string.
- **Unknown replies.** The bridge ignores a reply whose id it doesn’t know.
- **Events without listeners.** The bridge ignores an event that has no listener.
- **Other code.** Don’t assign `window.__godotReceive` yourself on a page that uses the bridge.
