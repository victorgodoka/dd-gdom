# Message Protocol

This page specifies the JSON that `UiRouter` reads and writes. Read it to write your own client, in plain
JavaScript or in another language that compiles to it. To use the ready-made TypeScript client, read
[GodotBridge Reference](GodotBridge-Reference.md).

## Transport

Each message is one string on the raw channel:

- The page sends with `window.godotHost.post(json)`.
- The page receives through `window.__godotReceive(json)`.

Each string is one JSON object, called an envelope.

## The envelope

| Field | Type | Required | Meaning |
| --- | --- | --- | --- |
| `type` | string | Yes | The message name, or `reply` for the answer to a request |
| `payload` | any JSON value | No | The message data |
| `id` | string | No | Marks a request. The reply repeats it. |
| `error` | string | No | On a failed reply, the text to show |
| `code` | string | No | On a failed reply, the machine-readable reason |

Rules:

- `id` must be a JSON string, such as `"7"`. A number makes the message unreadable.
- The router omits fields that have no value. A reply to a handler that returned `null` has no `payload` field.
- Property names in payloads are camelCase. The router accepts any case from the page.

## Message kinds

### Request (page → game)

A message with an `id`. The game always answers it with one reply.

```json
{ "type": "settings.save", "payload": { "volume": 0.8 }, "id": "7" }
```

### Reply (game → page)

The answer to a request. `type` is `reply`, and `id` repeats the request’s id.

A successful reply carries the handler’s return value:

```json
{ "type": "reply", "payload": { "saved": true }, "id": "7" }
```

A failed reply carries `error` and `code`, and no `payload`:

```json
{ "type": "reply", "id": "7", "error": "Disk full", "code": "disk_full" }
```

### One-way message (page → game)

A message without an `id`. The handler runs, and the game sends nothing back, including when the handler fails.

```json
{ "type": "menu.closed" }
```

### Event (game → page)

A message the game sends on its own, without an `id`.

```json
{ "type": "level.finished", "payload": { "won": true } }
```

## Error texts

| `code` value | `error` value | Cause |
| --- | --- | --- |
| The code of a `UiError`, or `request_rejected` | The text of the `UiError` | A handler rejected the request |
| `internal_error` | `Internal error.` | A handler threw another exception |
| `invalid_payload` | `Invalid payload for '<type>'.` | The payload doesn’t fit the handler’s type |
| `payload_required` | `'<type>' requires a payload.` | A typed handler received no payload |
| `unknown_message` | `Unknown message '<type>'.` | No handler is registered for the type |

## Messages the router drops

The router sends no reply to these messages. It reports each one through its `Diagnostic` event.

| Message | Diagnostic |
| --- | --- |
| Text that isn’t valid JSON, or an envelope with a field of the wrong type | `Unreadable message: …` |
| An envelope without a `type`, or with an empty one | `Message without a type.` |

## What a client must do

1. Give each request a unique `id` string.
2. Keep the pending requests in a map from `id` to a pair of resolve and reject functions.
3. Define `window.__godotReceive` and parse each string as JSON.
4. For a `reply`, find the pending request by `id` and remove it. Reject with `error` and `code` if either is
   present, and resolve with `payload` otherwise. Don’t test `error` for truth: its text can be empty.
5. For any other `type`, call the listeners for that event.

## A minimal client

This plain JavaScript client implements the steps above. For TypeScript, use
[`bridge.ts`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/client/bridge.ts), which the demo
uses.

```js
const pending = new Map();
const listeners = new Map();
let nextId = 1;

/** Sends a message that expects no reply. */
function send(type, payload) {
  window.godotHost.post(JSON.stringify({ type, payload }));
}

/** Sends a request and waits for the game's reply. */
function request(type, payload) {
  const id = String(nextId++);
  return new Promise((resolve, reject) => {
    pending.set(id, { resolve, reject });
    window.godotHost.post(JSON.stringify({ type, payload, id }));
  });
}

window.__godotReceive = (text) => {
  const message = JSON.parse(text);
  if (message.type === "reply") {
    const waiting = pending.get(message.id);
    pending.delete(message.id);
    if (message.error !== undefined || message.code !== undefined)
      waiting?.reject(new gdom.GdomError(message.code ?? "request_rejected", message.error ?? ""));
    else waiting?.resolve(message.payload);
    return;
  }
  listeners.get(message.type)?.(message.payload);
};
```

Use it like this:

```js
listeners.set("stats", ({ fps }) => console.log(fps));

const info = await request("system.info");
send("game.show");
```

## Extra fields

The router ignores fields it doesn’t know in a message from the page. It also ignores a `code` field from the
page, whatever its type: only replies from the game carry a code.

## Reserved messages

The injected bridge uses the same channel for its own calls to the addon, such as `gdom.storage.get`. Each of
these messages starts with the control character U+001E followed by `gdom:`. The node answers them itself and
never passes them to `MessageReceived` or to the router. Don’t start your own messages with that prefix.
