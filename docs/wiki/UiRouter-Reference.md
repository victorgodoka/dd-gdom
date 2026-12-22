# UiRouter Reference

The C# types for typed messages. For a tutorial, read [Typed Messages](Typed-Messages.md).

All types are in the `Gdom` namespace. Their source is in
[`addons/gdom_ui/Router`](https://github.com/victorgodoka/dd-gdom/tree/main/addons/gdom_ui/Router). None of them
uses Godot.

| Type | Purpose |
| --- | --- |
| [`UiRouter`](#uirouter) | Dispatches messages to handlers and sends replies and events |
| [`UiError`](#uierror) | An exception whose message the page may see |
| [`IUiHost`](#iuihost) | The connection a router talks to. `GdomUi` implements it. |
| [`UiEnvelope`](#uienvelope) | The JSON shape of one message |
| [`UiStorage`](#uistorage) | The key-value storage behind `gdom.storage` |

## UiRouter

```csharp
public sealed class UiRouter
```

### Constructor

```csharp
public UiRouter(IUiHost host)
```

Creates a router and subscribes it to `host.MessageReceived`. Pass your `GdomUi` node.

```csharp
var router = new UiRouter(GetNode<GdomUi>("GdomUi"));
```

Create one router for each host. Register the handlers right after you create it.

### On

```csharp
public void On(string type, Func<object?> handler)
public void On<TPayload>(string type, Func<TPayload, object?> handler)
```

Registers the handler for a message type.

| Parameter | Meaning |
| --- | --- |
| `type` | The message type the handler answers, for example `settings.save` |
| `handler` | The function to run. Its return value is the reply payload. Return `null` for a reply without a payload. |
| `TPayload` | The type the router deserializes the payload to |

- Use the first form for a message without a payload. The router ignores a payload the page sends anyway.
- Use the second form for a message with a payload. If the message has no payload, the router replies with
  `'<type>' requires a payload.` and doesn’t call the handler.
- Throws `ArgumentException` if a handler is already registered for `type`.
- The handler runs on the thread that raises `MessageReceived`. With `GdomUi`, that is Godot’s main thread.

```csharp
router.On("app.info", () => new { version = "1.0" });
router.On<SaveRequest>("settings.save", request => Save(request));
```

A handler is synchronous. If the work takes time, reply at once and send the result later with [`Emit`](#emit).

### Emit

```csharp
public void Emit(string type, object? payload = null)
```

Sends an event to the page. The message has no `id`, and the page sends no reply.

```csharp
router.Emit("level.finished", new { won = true });
router.Emit("game.paused");
```

`Emit` uses the node’s `Post`, so it queues while the page loads.

### Handle

```csharp
public void Handle(string json)
```

Parses and dispatches one raw message. The router calls this for each message from the host. Call it yourself
to feed a message in from another source, for example in a test.

### Diagnostic

```csharp
public event Action<string>? Diagnostic;
```

Raised with a description when the router can’t parse a message, finds no handler, or catches an exception other
than `UiError`. [Typed Messages](Typed-Messages.md#errors) lists the texts.

### Types

```csharp
public IReadOnlyCollection<string> Types { get; }
```

The message types that have a handler.

### Json

```csharp
public static readonly JsonSerializerOptions Json;
```

The serializer settings the router uses in both directions: camelCase property names, case-insensitive reading,
and no `null` properties in the output. Use it to parse router messages yourself.

## UiError

```csharp
public sealed class UiError(string message, string code = UiError.Rejected) : Exception(message)
{
    public string Code { get; }
}
```

Throw it from a handler to reject a request. The router sends `message` as the reply’s `error` and `code` as the
reply’s `code`. On the page, both arrive in a `GdomError`. See [Errors](Errors.md).

| Constant | Value | Used when |
| --- | --- | --- |
| `UiError.Rejected` | `request_rejected` | You throw `UiError` without a code |
| `UiError.UnknownMessage` | `unknown_message` | No handler is registered for the type |
| `UiError.InvalidPayload` | `invalid_payload` | The payload doesn’t fit the handler’s type |
| `UiError.PayloadRequired` | `payload_required` | A typed handler receives no payload |
| `UiError.Internal` | `internal_error` | A handler throws another exception |

```csharp
router.On<SaveRequest>("settings.save", request =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
        throw new UiError("Choose a name first.", "name_required");
    return Save(request);
});
```

Any other exception produces the reply error `Internal error.` with the code `internal_error`, and the router reports the full exception
through `Diagnostic`.

## IUiHost

```csharp
public interface IUiHost
{
    event Action<string>? MessageReceived;
    void Post(string json);
    void SetVisible(bool visible);
}
```

The connection between a router and a page. `GdomUi` implements it. Implement it yourself to test handlers
without Godot. See [Typed Messages](Typed-Messages.md#test-your-handlers).

| Member | Meaning |
| --- | --- |
| `MessageReceived` | Raised for each raw message the page sends |
| `Post(json)` | Sends a raw message to the page |
| `SetVisible(visible)` | Shows or hides the page. On `GdomUi`, it calls `SetUiVisible`. |

## UiEnvelope

```csharp
public sealed record UiEnvelope(
    string Type,
    JsonElement? Payload = null,
    string? Id = null,
    string? Error = null,
    string? Code = null);
```

One message, as the router reads and writes it.

| Property | JSON name | Meaning |
| --- | --- | --- |
| `Type` | `type` | The message name, or `reply` for the answer to a request |
| `Payload` | `payload` | The message data, if any |
| `Id` | `id` | Set on a request, and repeated on its reply |
| `Error` | `error` | Set on a reply when the request failed: the text to show |
| `Code` | `code` | Set on a reply when the request failed: the machine-readable reason |

You need this type only when you read router messages yourself, as a fake host does.
[Message Protocol](Message-Protocol.md) describes the format in full.

## UiStorage

```csharp
public sealed class UiStorage(string filePath)
```

Key-value storage kept in one JSON file. `GdomUi.Storage` returns the instance the page uses. It doesn’t use
Godot, so you can create one in a test with any file path.

| Member | Purpose |
| --- | --- |
| `T? Get<T>(string key)` | Reads a value and converts it from JSON. Returns the default of `T` for a missing key. |
| `void Set<T>(string key, T value)` | Converts a value to JSON and saves it |
| `bool Delete(string key)` | Removes a value. Returns `true` if the key existed. |
| `IReadOnlyCollection<string> Keys` | The keys that have a value |
| `string? GetJson(string key)` | Reads the stored JSON text |
| `void SetJson(string key, string json)` | Saves a value that is already JSON text |
| `string FilePath` | The absolute path of the file |

Each method throws `UiError` with one of these codes:

| Constant | Value |
| --- | --- |
| `UiStorage.InvalidKey` | `invalid_key` |
| `UiStorage.InvalidValue` | `invalid_value` |
| `UiStorage.CorruptValue` | `corrupt_value` |
| `UiStorage.Unavailable` | `storage_unavailable` |

See [Storage](Storage.md) for the guide.
