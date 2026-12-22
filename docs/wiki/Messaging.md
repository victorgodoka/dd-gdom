# Messaging

The page and the game talk through one channel that carries strings. This page covers the raw channel. For
typed requests and replies on top of it, read [Typed Messages](Typed-Messages.md).

## The two directions

| Direction | Send | Receive |
| --- | --- | --- |
| Page → game | `window.godotHost.post(text)` | The `MessageReceived` event |
| Game → page | `ui.Post(text)` | The `window.__godotReceive` function |

The node delivers each string unchanged. Unicode text, including emoji and accented letters, arrives intact.

## From the page to the game

The addon defines `window.godotHost` in each page before your scripts run. Call `post` with a string:

```js
window.godotHost.post("start-game");
```

`post` converts its argument to a string. To send an object, serialize it yourself:

```js
window.godotHost.post(JSON.stringify({ action: "equip", slot: 2 }));
```

In C#, subscribe to `MessageReceived`:

```csharp
ui.MessageReceived += text => GD.Print($"The page sent: {text}");
```

`window.godotHost` exists only inside the game. If you also open the page in a normal browser, check for it
first. See [Using a Framework](Using-a-Framework.md#develop-in-a-normal-browser).

## From the game to the page

Define `window.__godotReceive` in the page. The node calls it with each string the game posts:

```js
window.__godotReceive = (text) => {
  console.log("The game sent:", text);
};
```

In C#, call `Post`:

```csharp
ui.Post("game-over");
```

A page has one `window.__godotReceive` function. If two scripts assign it, the second replaces the first. Assign
it in one place and dispatch from there.

If the page doesn’t define the function, the page drops the message and logs
`GdomUi: the page has no window.__godotReceive; a message was dropped.`

## Send JSON

Strings are enough for a small page. For anything larger, send JSON with a field that names the message.

### Game side

```csharp
using System.Text.Json;
using Godot;
using Gdom;

public partial class Hud : Node
{
    private GdomUi _ui = null!;

    public override void _Ready()
    {
        _ui = GetNode<GdomUi>("GdomUi");
        _ui.MessageReceived += OnMessage;
    }

    public void SetScore(int score) =>
        _ui.Post(JsonSerializer.Serialize(new { type = "score", value = score }));

    private void OnMessage(string text)
    {
        using var message = JsonDocument.Parse(text);
        var type = message.RootElement.GetProperty("type").GetString();

        if (type == "equip")
            GD.Print($"Equip slot {message.RootElement.GetProperty("slot").GetInt32()}");
    }
}
```

### Page side

```js
window.__godotReceive = (text) => {
  const message = JSON.parse(text);
  if (message.type === "score") {
    document.getElementById("score").textContent = message.value;
  }
};

function equip(slot) {
  window.godotHost.post(JSON.stringify({ type: "equip", slot }));
}
```

When you start to match replies to requests, or to validate payloads, switch to
[Typed Messages](Typed-Messages.md). `UiRouter` does both for you.

## When messages wait

You don’t have to time your calls. The node queues messages in both directions.

### Game → page

| Situation | What the node does |
| --- | --- |
| You call `Post` before the node enters the tree | Queues the message |
| You call `Post` while the page is loading | Queues the message |
| The page becomes ready | Sends the queued messages in the order you posted them |
| You call `Navigate` to another page | Discards the messages still queued for the old page |
| The page’s process crashes | Reloads the page and queues messages until it’s ready |
| The platform has no web view | Drops the message |

This lets you post the initial state in `_Ready`:

```csharp
public override void _Ready()
{
    var ui = GetNode<GdomUi>("GdomUi");
    ui.Post("difficulty:hard");   // delivered when the page has loaded
}
```

### Page → game

Messages from the page wait until your code adds the first `MessageReceived` handler. The node then delivers the
waiting messages in order. A page that posts on load doesn’t lose its first message when your script subscribes
a moment later.

## Order and threading

- Messages arrive in the order they were sent, in each direction.
- The node raises `MessageReceived` on Godot’s main thread. Your handler can call any Godot API.
- `Post` doesn’t wait for the page. It returns at once, and the page receives the message later.

## Run JavaScript from the game

`EvaluateJavaScript` runs a script in the current page:

```csharp
ui.EvaluateJavaScript("document.body.classList.add('night')");
```

Use it for one-off commands. It has three limits:

- It returns no result. To get a value back, have the script call `window.godotHost.post`.
- It doesn’t queue. If the page isn’t ready, the script may not run.
- It does nothing when the platform has no web view.

For regular communication, prefer `Post`. It queues, and it keeps the page’s logic in the page.

## Reload the page

The node has no reload method. Run the reload in the page:

```csharp
ui.EvaluateJavaScript("location.reload()");
```

The node queues the messages you post during the reload and raises `PageReady` again when the page is back.
