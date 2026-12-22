# Errors

The addon reports each failure in the page as one error type, `GdomError`. It has a `code` for your program and
a `message` for people.

## The shape

| Field | Type | Meaning |
| --- | --- | --- |
| `name` | `"GdomError"` | Identifies the error type |
| `code` | string | The machine-readable reason. Branch on this field. |
| `message` | string | The text to show or log |
| `details` | any, optional | Extra data, such as the key that was refused |

`GdomError` extends the JavaScript `Error`, so it has a stack trace and works with `try`, `catch`, and promise
rejections.

## Where errors come from

| Source | When it fails |
| --- | --- |
| [`gdom.storage`](Storage.md) | A promise rejects with a `GdomError`. |
| [`GodotBridge.request`](GodotBridge-Reference.md#request) | The promise rejects with a `GdomError` that carries the game’s code and message. |
| `GodotBridge` outside the game | The call throws a `GdomError` with the code `host_unavailable`. |

## Codes

| Code | Raised by | Meaning |
| --- | --- | --- |
| `host_unavailable` | Bridge, storage wrapper | The page isn’t running in the game. |
| `invalid_key` | Storage | The key is not a non-empty string. |
| `invalid_value` | Storage | The value has no JSON form. |
| `corrupt_value` | Storage | The stored value can’t be parsed. |
| `storage_unavailable` | Storage | The game can’t read or write the storage file. |
| `request_rejected` | Router | A handler threw `UiError` without a code. |
| `unknown_message` | Router | No handler is registered for the message type. |
| `invalid_payload` | Router | The payload doesn’t fit the handler’s type. |
| `payload_required` | Router | A typed handler received no payload. |
| `internal_error` | Router, storage | The game threw an exception the page isn’t allowed to see. |
| Your own codes | Your handlers | A handler threw `UiError` with a code you chose. |

## Catch an error

Check the type, then branch on the code.

```ts
import { GdomError } from "./bridge";

try {
  await godot.request("shop.buy", { item: "sword" });
} catch (error) {
  if (!(error instanceof GdomError)) throw error;

  switch (error.code) {
    case "not_enough_gold":
      showMessage(error.message);
      break;
    case "host_unavailable":
      showMessage("Open this page inside the game.");
      break;
    default:
      console.error(error.code, error.message, error.details);
  }
}
```

In plain JavaScript, without `bridge.ts`, use the injected class or check the name:

```js
if (error instanceof gdom.GdomError) { /* … */ }
if (error?.name === "GdomError") { /* … */ }
```

`instanceof GdomError` works across copies of the class. An error the injected code created passes the check
against the class you imported from `bridge.ts`.

## Throw your own codes from the game

In a `UiRouter` handler, throw `UiError` with a message and a code. The page receives both.

```csharp
router.On<BuyRequest>("shop.buy", request =>
{
    if (player.Gold < Price(request.Item))
        throw new UiError("You don’t have enough gold.", "not_enough_gold");

    return Buy(request.Item);
});
```

If you leave the code out, the page receives `request_rejected`:

```csharp
throw new UiError("Choose a name first.");
```

Choose codes that name the reason, in lowercase with underscores. Keep them stable: your page depends on them.
The message can be empty. The page still receives a `GdomError` with your code.

## What the page never sees

An exception other than `UiError` stays in the game. The page receives the code `internal_error` and the message
`Internal error.`, and the full exception goes to the router’s `Diagnostic` event or to the Godot output. A
stack trace or a file path doesn’t reach the page.

## Log an error

`GdomError` converts to a plain object, so `JSON.stringify` keeps its fields:

```js
console.error(JSON.stringify(error));
// {"code":"invalid_key","message":"A storage key must be a non-empty string.","details":{"key":""}}
```

An unhandled `GdomError` in a promise appears in the Godot output through console forwarding. See
[Debugging](Debugging.md).

## On the wire

A failed reply from the router carries both fields:

```json
{ "type": "reply", "id": "7", "error": "You don’t have enough gold.", "code": "not_enough_gold" }
```

See [Message Protocol](Message-Protocol.md).
