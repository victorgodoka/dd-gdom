# Typed Messages

`UiRouter` (C#) and `GodotBridge` (TypeScript) are optional helpers. They use the same string channel as
[Messaging](Messaging.md) and add three things:

- **Requests with replies.** The page asks, the game answers, and the page gets a promise.
- **Typed payloads.** The router converts JSON to your C# types and rejects payloads that don’t fit.
- **Events.** The game tells the page something the page did not ask for.

Use them when your page sends more than a few kinds of message, or when the page needs an answer to what it
sends.

## The idea

Each message is a JSON object with a `type` and, optionally, a `payload`:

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

You rarely write this JSON by hand. [Message Protocol](Message-Protocol.md) has the full specification.

## Tutorial: a settings screen

The page loads the current volume, lets the player change it, and shows an error when the game rejects a value.

### Step 1: Create the router

Create one `UiRouter` for each `GdomUi` node. Keep it in a field so you can emit events later.

```csharp
using Godot;
using Gdom;

public partial class Settings : Node
{
    private UiRouter _router = null!;

    public override void _Ready()
    {
        var ui = GetNode<GdomUi>("GdomUi");
        _router = new UiRouter(ui);
        _router.Diagnostic += message => GD.PushWarning($"[ui] {message}");

        // Handlers go here.
    }
}
```

The `Diagnostic` line prints the problems the page doesn’t see in full. Add it in each project.

### Step 2: Answer a request without a payload

The handler’s return value becomes the reply. Return an anonymous object, a record, or any type the JSON
serializer can write.

```csharp
int master = AudioServer.GetBusIndex("Master");

_router.On("settings.load", () => new
{
    volume = Mathf.DbToLinear(AudioServer.GetBusVolumeDb(master)),
    muted = AudioServer.IsBusMute(master),
});
```

### Step 3: Answer a request with a payload

Declare a type for the payload. The router fills it from the JSON.

```csharp
public sealed record VolumeRequest(float Volume);
```

```csharp
_router.On<VolumeRequest>("settings.volume", request =>
{
    if (request.Volume is < 0 or > 1)
        throw new UiError("Volume must be between 0 and 1.");

    AudioServer.SetBusVolumeDb(master, Mathf.LinearToDb(request.Volume));
    return null;
});
```

Return `null` when the page needs no data back. The page’s promise still resolves, so the page knows the game
handled the request.

Throw `UiError` to reject the request with a message for the player. The page receives that text.

### Step 4: Send an event

Call `Emit` when the game has news for the page.

```csharp
_router.Emit("settings.changed", new { volume = 0.5f });
```

### Step 5: Call the game from the page

Copy [`bridge.ts`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/client/bridge.ts) next to
your TypeScript module. Describe your requests and events once, and the compiler checks each call.

```ts
import { GdomError, GodotBridge } from "./bridge";

interface Requests {
  "settings.load": { payload: void; reply: { volume: number; muted: boolean } };
  "settings.volume": { payload: { volume: number }; reply: void };
}

interface Events {
  "settings.changed": { volume: number };
}

export const godot = new GodotBridge<Requests, Events>();

const settings = await godot.request("settings.load");
slider.value = String(settings.volume);

slider.addEventListener("change", async () => {
  try {
    await godot.request("settings.volume", { volume: Number(slider.value) });
  } catch (error) {
    if (error instanceof GdomError) showError(error.message);   // "Volume must be between 0 and 1."
  }
});

godot.on("settings.changed", ({ volume }) => {
  slider.value = String(volume);
});
```

`slider` and `showError` stand for your own page code.

## Naming

- Property names travel in camelCase. The C# property `Volume` becomes `volume` in the page, and the router
  reads either case from the page.
- The router omits properties whose value is `null`.
- Use dotted type names such as `settings.load`. The name `reply` is reserved for replies.
- Each type has one handler. If you register a second handler for the same type, `On` throws
  `ArgumentException`.

## Errors

The page receives only the error text you choose. Other exceptions stay in the game, so a stack trace or a file
path doesn’t reach the page.

| Failure in the game | `error` value in the reply |
| --- | --- |
| The handler throws `UiError("Disk full")` | `Disk full` |
| The handler throws a different exception | `Internal error.` |
| The router can’t deserialize the payload | `Invalid payload for '<type>'.` |
| A typed handler receives no payload | `'<type>' requires a payload.` |
| No handler is registered for the type | `Unknown message '<type>'.` |

On the page, a failed request rejects its promise with an `Error` whose `message` is the text above.

The `Diagnostic` event reports what the page doesn’t see:

| Diagnostic text | Cause |
| --- | --- |
| `Unreadable message: …` | The page sent text that isn’t valid JSON for a message. |
| `Message without a type.` | The JSON has no `type`. |
| `No handler for '<type>'.` | No handler is registered for the type. |
| `'<type>' failed: …` | A handler threw an exception other than `UiError`. The text includes the full exception. |

## Messages without a reply

The page can send a message without an `id` when it needs no answer. The handler runs, and the router sends
nothing back. `GodotBridge` always sends an `id`, so use the raw channel for this:

```js
window.godotHost.post(JSON.stringify({ type: "menu.closed" }));
```

The game handles it with the same `On` call. The router ignores the handler’s return value.

## Without TypeScript

You don’t need `bridge.ts`. [Message Protocol](Message-Protocol.md#a-minimal-client) has a client for requests
and events in about 30 lines of plain JavaScript, and lists what a client must do.

## Test your handlers

`UiRouter` doesn’t use Godot. It talks to an `IUiHost`, and `GdomUi` is one implementation. In a test project,
pass a fake host and play the part of the page. The addon’s own tests work this way:

```csharp
internal sealed class FakeUiHost : IUiHost
{
    public event Action<string>? MessageReceived;

    public List<UiEnvelope> Posted { get; } = [];

    public void Post(string json) => Posted.Add(JsonSerializer.Deserialize<UiEnvelope>(json, UiRouter.Json)!);

    public void SetVisible(bool visible)
    {
    }

    public void FromPage(string json) => MessageReceived?.Invoke(json);
}
```

```csharp
[Fact]
public void RequestGetsReplyWithSameId()
{
    var host = new FakeUiHost();
    new UiRouter(host).On("app.info", () => new { Version = "1.0" });

    host.FromPage("""{"type":"app.info","id":"7"}""");

    var reply = Assert.Single(host.Posted);
    Assert.Equal("reply", reply.Type);
    Assert.Equal("7", reply.Id);
    Assert.Equal("1.0", reply.Payload!.Value.GetProperty("version").GetString());
}
```

For this to work, your handlers must not call Godot APIs, or your test must run inside Godot. Keep the logic
you want to test in plain C# classes and call them from the handlers.

## Reference

- [UiRouter Reference](UiRouter-Reference.md): each C# type and member.
- [GodotBridge Reference](GodotBridge-Reference.md): each TypeScript member.
- [Message Protocol](Message-Protocol.md): the JSON on the wire.
