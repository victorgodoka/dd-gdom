# Typed Messages

`UiRouter` (C#) and `GodotBridge` (TypeScript) are optional. They use the same string channel as
[GdomUi](GdomUi-Node.md). Each message is a JSON object with this structure:

```json
{ "type": "settings.save", "payload": { "volume": 0.8 }, "id": "7" }
```

A message with an `id` is a request. The router sends the handler’s return value in a `reply` message with the
same `id`. A message without an `id` gets no reply.

```mermaid
sequenceDiagram
    participant Page as Page (GodotBridge)
    participant Game as Game (UiRouter)
    Page->>Game: { type: "app.info", id: "1" }
    Game-->>Page: { type: "reply", id: "1", payload: { version: "1.0" } }
    Game->>Page: { type: "level.finished", payload: { won: true } }
```

## Game side: UiRouter

Use the `GdomUi` node as `ui`. The settings example assumes your game defines `SaveRequest` and `Save`.

```csharp
var router = new UiRouter(ui);                              // GdomUi implements IUiHost
router.On("app.info", () => new { version = "1.0" });       // the return value is the reply
router.On<SaveRequest>("settings.save", r => Save(r));      // throw UiError to reply with an error
router.Emit("level.finished", new { won = true });          // an event the page did not ask for
```

| Member | Description |
| --- | --- |
| `On(type, handler)` | Registers a handler for a message without a payload. The return value is the reply. |
| `On<TPayload>(type, handler)` | Registers a handler and deserializes the payload to `TPayload`. |
| `Emit(type, payload)` | Sends an event the page did not ask for. The payload is optional. |
| `Diagnostic` | Fires with a description when the router can’t parse a message, finds no handler, or catches an exception other than `UiError`. |

The router writes property names in camelCase and omits null values. If you register a second handler for the
same type, `On` throws `ArgumentException`.

### Errors

The page receives only the error text you choose. This table shows the reply’s `error` value for each failure:

| Failure in the game | `error` value in the reply |
| --- | --- |
| The handler throws `UiError("Disk full")` | `Disk full` |
| The handler throws a different exception | `Internal error.` |
| The router can’t deserialize the payload | `Invalid payload for '<type>'.` |
| A typed handler receives no payload | `'<type>' requires a payload.` |
| No handler is registered for the type | `Unknown message '<type>'.` |

To log these failures in the game, subscribe to `router.Diagnostic`. It reports full exceptions, unknown types,
and JSON the router can’t parse.

## Page side: GodotBridge

Copy [`bridge.ts`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/client/bridge.ts) next to your TypeScript module for this example.

```ts
import { GodotBridge } from "./bridge";

interface Requests {
  "app.info": { payload: void; reply: { version: string } };
}

interface Events {
  "level.finished": { won: boolean };
}

export const godot = new GodotBridge<Requests, Events>();
const info = await godot.request("app.info");
console.log(info.version);
const off = godot.on("level.finished", (result) => console.log(result.won));
```

- `request` returns a promise. If the request fails, the promise rejects with the game’s error text.
- `on` returns a function. Call it to remove the listener.
- `GodotBridge` connects to the game on the first call, not on import, so you can import the module during
  prerender.
- If the page isn’t running in the game, the first call throws `Godot host not found`.

`bridge.ts` has no dependencies. You can also import it from the addon folder without copying it. If you do that
with Vite, add the addon path to `server.fs.allow`.

## Without TypeScript

You don’t need `bridge.ts`. Send and parse the same JSON with `window.godotHost.post` and
`window.__godotReceive`. The demo’s [`app.js`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/demo/www/app.js) does this in plain
JavaScript.
