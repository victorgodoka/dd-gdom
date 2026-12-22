# GdomUi Node

`GdomUi` shows your pages in a native web view over the game window and carries string messages between the
page and the game.

| | |
| --- | --- |
| Namespace | `Gdom` |
| Inherits | `Node` |
| Implements | `IUiHost` |
| Source | [`addons/gdom_ui/GdomUi.cs`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/GdomUi.cs) |

Add one `GdomUi` node for each window that shows a page. Most games need one. For the model behind the node,
read [How It Works](How-It-Works.md).

## Summary

### Inspector properties

| Property | Type | Default |
| --- | --- | --- |
| [`ContentRoot`](#contentroot) | `string` | `res://ui` |
| [`StartPage`](#startpage) | `string` | `index.html` |
| [`ShowOnReady`](#showonready) | `bool` | `true` |
| [`TransparentBackground`](#transparentbackground) | `bool` | `false` |
| [`DeveloperTools`](#developertools) | `bool` | `true` |
| [`StoragePath`](#storagepath) | `string` | `user://gdom_storage.json` |
| [`ForwardGamepad`](#forwardgamepad) | `bool` | `true` |

![GdomUi properties in the Godot Inspector](https://raw.githubusercontent.com/victorgodoka/dd-gdom/main/docs/inspector.png)

### Methods

| Method | Purpose |
| --- | --- |
| [`Post(string text)`](#post) | Sends a string to the page |
| [`ShowUi()`](#showui) | Shows the web view |
| [`HideUi()`](#hideui) | Hides the web view |
| [`SetUiVisible(bool visible)`](#setuivisible) | Shows or hides the web view |
| [`Navigate(string page)`](#navigate) | Loads another page |
| [`EvaluateJavaScript(string script)`](#evaluatejavascript) | Runs a script in the page |
| [`Mount(string urlPrefix, string folder)`](#mount) | Serves one more folder to the page |
| [`Unmount(string urlPrefix)`](#unmount) | Stops serving a mounted folder |

### Events

| Event | Raised |
| --- | --- |
| [`MessageReceived`](#messagereceived) | For each string the page sends |
| [`PageReady`](#pageready) | Each time a page has loaded |

### State

| Property | Meaning |
| --- | --- |
| [`IsSupported`](#issupported) | A web view is available on this platform |
| [`IsPageReady`](#ispageready) | The current page has loaded |
| [`IsUiVisible`](#isuivisible) | The web view is visible |
| [`Storage`](#storage) | The storage the page uses as `gdom.storage` |

### Constants

| Constant | Value |
| --- | --- |
| `GdomUi.Origin` | `app://ui/` |
| `GdomUi.EmbeddedResourcePrefix` | `GdomUi:` |

## Inspector properties

### ContentRoot

```csharp
public string ContentRoot { get; set; } = "res://ui";
```

The folder that contains your pages, as a `res://` path. The node serves the files in this folder, and in its
subfolders, at `app://ui/`. To serve one more folder, such as a folder in `user://`, call [`Mount`](#mount).

If you change it, set `GdomUiContentDir` in your `.csproj` to the same folder. See
[Installation](Installation.md#use-a-different-content-folder).

### StartPage

```csharp
public string StartPage { get; set; } = "index.html";
```

The first page the node loads, relative to `ContentRoot`. The value can include a query string or a fragment.

The node also serves this page for a path that has no file extension and matches no file. See
[Pages and Navigation](Pages-and-Navigation.md#client-side-routers).

The node reads the property when it enters the tree. To load a different page later, call
[`Navigate`](#navigate).

### ShowOnReady

```csharp
public bool ShowOnReady { get; set; } = true;
```

When `true`, the web view appears as soon as the start page has loaded. When `false`, it stays hidden until you
call [`ShowUi`](#showui).

A call to `ShowUi`, `HideUi`, or `SetUiVisible` overrides this property, including a call made before the page
has loaded.

### TransparentBackground

```csharp
public bool TransparentBackground { get; set; }
```

When `true`, the game shows through the transparent areas of the page. Your page must also have a transparent
background.

- The node reads the property when it enters the tree. A later change has no effect.
- macOS and Windows support it. Linux doesn’t.
- If the platform can’t make the web view transparent, the node writes a warning and uses an opaque background.
- A transparent area still takes mouse input.

See [Showing and Hiding the UI](Showing-and-Hiding.md#recipe-a-transparent-page-over-the-game).

### DeveloperTools

```csharp
public bool DeveloperTools { get; set; } = true;
```

When `true`, the web inspector is available in debug builds: right-click the page and choose
**Inspect Element**. Release builds disable the inspector, whatever the value.

The node reads the property when it enters the tree. See [Debugging](Debugging.md#the-web-inspector).

### StoragePath

```csharp
public string StoragePath { get; set; } = "user://gdom_storage.json";
```

The file that `gdom.storage` and [`Storage`](#storage) keep their values in. The node reads the property the
first time the storage is used. See [Storage](Storage.md).

### ForwardGamepad

```csharp
public bool ForwardGamepad { get; set; } = true;
```

When `true`, the node sends each gamepad button and axis change to the page as a `gdom:gamepad` event while the
web view is visible. The game keeps receiving the gamepad either way. See [Gamepad](Gamepad.md).

## Methods

### Post

```csharp
public void Post(string text)
```

Sends `text` to the page. The page receives it as the argument of `window.__godotReceive`.

- If the page isn’t ready, the node queues the message and sends it when the page is ready. This includes calls
  made before the node enters the tree.
- The node sends queued messages in the order you posted them.
- If the platform has no web view, the node drops the message.
- The method returns at once. It doesn’t wait for the page.

```csharp
ui.Post("game-over");
ui.Post(JsonSerializer.Serialize(new { type = "score", value = 120 }));
```

### ShowUi

```csharp
public void ShowUi()
```

Shows the web view above the game and gives it keyboard focus. If no page has loaded yet, the web view appears
when the first page is ready.

### HideUi

```csharp
public void HideUi()
```

Hides the web view and returns keyboard focus to the game. The page keeps running and still receives messages.

### SetUiVisible

```csharp
public void SetUiVisible(bool visible)
```

Calls `ShowUi()` for `true` and `HideUi()` for `false`. If you call it before the node enters the tree, the node
keeps the request and applies it when the first page is ready.

```csharp
ui.SetUiVisible(!ui.IsUiVisible);   // toggle
```

### Navigate

```csharp
public void Navigate(string page)
```

Loads another page from `ContentRoot`. `page` is a path relative to the content folder. It can include a query
string or a fragment. A leading `/` is allowed.

- The node discards the messages still queued for the old page.
- `IsPageReady` becomes `false` until the new page has loaded. The node then raises `PageReady`.
- If only the fragment changes, the page stays loaded, and the node raises no `PageReady`.
- If you call it before the node enters the tree, the node loads `page` instead of `StartPage`.

```csharp
ui.Navigate("shop.html?tab=weapons");
```

### EvaluateJavaScript

```csharp
public void EvaluateJavaScript(string script)
```

Runs `script` in the current page. It doesn’t return a result, and it doesn’t queue: call it when
`IsPageReady` is `true`. It does nothing when the platform has no web view.

```csharp
ui.EvaluateJavaScript("document.body.classList.add('night')");
```

### Mount

```csharp
public void Mount(string urlPrefix, string folder)
```

Serves `folder` to the page under `app://ui/<urlPrefix>/`. Use it for files the game creates or downloads while
it runs, which aren’t in `ContentRoot`.

| Parameter | Value |
| --- | --- |
| `urlPrefix` | One path segment, such as `data`. The node ignores a `/` at either end. |
| `folder` | A `user://` path, a `res://` path, or an absolute path. |

- You can call it before the node enters the tree, and at any time after.
- A second call with the same prefix replaces the folder.
- While the prefix is mounted, it hides a folder of the same name in `ContentRoot`.
- The node reads the file from disk on each request. It never reads a mounted file from the game assembly.
- A missing file returns a 404, also for a path without an extension. The node doesn’t serve the start page
  for a path under a mounted prefix.
- A file that exists and can’t be read returns a 500.
- The node doesn’t follow a symbolic link or a junction inside the folder. A path through one returns a 404.
  The folder itself can be a link.
- The page can only read the folder. A page of another origin, such as a web page in an `<iframe>`, can’t read
  it.

The method throws `ArgumentException` if `urlPrefix` is empty, has a `/` in the middle, or is `..`, or if
`folder` is empty.

```csharp
ui.Mount("data", "user://downloads");
// app://ui/data/cards.json is now user://downloads/cards.json
```

See [Pages and Navigation](Pages-and-Navigation.md#mounted-folders).

### Unmount

```csharp
public bool Unmount(string urlPrefix)
```

Stops serving the folder mounted under `urlPrefix`. The node then looks the prefix up in `ContentRoot` again.
Returns `true` if the prefix was mounted, and `false` if it wasn’t.

```csharp
ui.Unmount("data");
```

## Events

Both events are C# events, not Godot signals. Subscribe with `+=` in C#.

### MessageReceived

```csharp
public event Action<string>? MessageReceived;
```

Raised on the main thread for each `window.godotHost.post(text)` call in the page. The argument is the text.

Messages that arrive before the first handler exists wait for it. When you add the first handler, the node
delivers the waiting messages in order.

```csharp
ui.MessageReceived += text => GD.Print(text);
```

### PageReady

```csharp
public event Action? PageReady;
```

Raised on the main thread each time a page has loaded and can receive messages. This covers the start page, each
`Navigate` call that loads a new document, each navigation the page starts, each reload, and the reload after a
page crash.

Before the node raises the event, it sends the queued messages and applies the visibility request.

```csharp
ui.PageReady += () => ui.Post(CurrentStateAsJson());
```

## State

### IsSupported

```csharp
public bool IsSupported { get; }
```

`true` if the node created a web view. It is `false` in these cases:

- The node hasn’t entered the tree yet.
- The platform has no backend: Wayland, Android, iOS, or a web export.
- The game runs headless.
- The web view failed to start. The node writes an error with the reason. On Windows, this includes a missing
  WebView2 Runtime. See [Platform Support](Platform-Support.md#when-the-webview2-runtime-is-missing).

When it is `false`, the node ignores each call. Read it in `_Ready` or later, and show an alternative UI. See
[Platform Support](Platform-Support.md#unsupported-platforms).

### IsPageReady

```csharp
public bool IsPageReady { get; }
```

`true` if the current page has loaded and receives messages at once. It is `false` while a page loads.

### IsUiVisible

```csharp
public bool IsUiVisible { get; }
```

`true` if the web view is visible. It becomes `true` when the web view appears, not when you call `ShowUi()`. If
you call `ShowUi()` before the first page has loaded, the property stays `false` until that page is ready.

### Storage

```csharp
public UiStorage Storage { get; }
```

The storage the page uses as `gdom.storage`. Use it to read and write the same values from the game. It works
before the node enters the tree and on platforms without a web view. See [Storage](Storage.md#from-the-game).

## Lifecycle

| Moment | What the node does |
| --- | --- |
| Enters the tree | Creates the web view, hidden, and loads the start page |
| Window resized | Resizes the web view to the window |
| Page ready | Sends queued messages, applies visibility, raises `PageReady` |
| Page process crashes | Writes a warning, reloads the page, queues messages until it’s ready |
| Leaves the tree | Destroys the web view and discards the queued messages |

If you remove the node and add it again, it creates a new web view and loads the start page again. Mounted
folders stay mounted.

## Related pages

- [Messaging](Messaging.md): how to use `Post` and `MessageReceived`.
- [Showing and Hiding the UI](Showing-and-Hiding.md): how to use the visibility calls.
- [Pages and Navigation](Pages-and-Navigation.md): how the node serves files and handles links.
