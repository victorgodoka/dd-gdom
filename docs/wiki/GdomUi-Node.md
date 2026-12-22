# GdomUi Node

`GdomUi` shows your pages in a native web view over the game window and carries string messages between the
page and the game. It lives in the `Gdom` namespace.

## Inspector properties

![GdomUi properties in the Godot Inspector](https://raw.githubusercontent.com/victorgodoka/dd-gdom/main/docs/inspector.png)

| Property | Default | Description |
| --- | --- | --- |
| `ContentRoot` | `res://ui` | The folder that contains your pages. |
| `StartPage` | `index.html` | The first page the node loads, relative to `ContentRoot`. |
| `ShowOnReady` | `true` | Shows the web view when the start page has loaded. A call to `ShowUi` or `HideUi` overrides it. |
| `TransparentBackground` | `false` | Lets the game show through transparent areas of the page. The node reads it when it enters the tree. Linux doesn’t support it. If the platform can’t make the web view transparent, the node writes a warning. |
| `DeveloperTools` | `true` | Makes the web inspector available (right-click, then Inspect Element). Release builds always disable it. |

## Methods

| Method | Description |
| --- | --- |
| `Post(string text)` | Calls `window.__godotReceive(text)` in the page. |
| `ShowUi()` | Shows the web view and gives it keyboard focus. |
| `HideUi()` | Hides the web view and returns keyboard focus to the game. The hidden page keeps running. |
| `SetUiVisible(bool)` | Same as `ShowUi()` for `true` and `HideUi()` for `false`. |
| `Navigate(string page)` | Loads another page from `ContentRoot`. The path can include a query string or a fragment. If you call it before the node enters the tree, the node loads that page instead of `StartPage`. |
| `EvaluateJavaScript(string script)` | Runs a script in the current page. It doesn’t return a result. |

## Events

| Event | Description |
| --- | --- |
| `MessageReceived` | Fires on the main thread for each `window.godotHost.post(text)` call. |
| `PageReady` | Fires on the main thread each time a page has loaded and can receive messages. |

## State

| Property | Description |
| --- | --- |
| `IsSupported` | `true` if a web view is available on this platform. Always `false` before the node enters the tree. |
| `IsPageReady` | `true` if the current page has loaded. |
| `IsUiVisible` | `true` if the web view is visible. |

## Behavior

### Message queues

- If the page isn’t ready, `Post` queues the message. That includes calls you make before the node enters the
  tree. The node sends queued messages in order once the page is ready.
- Messages from the page wait until you add the first `MessageReceived` handler.
- `Navigate` discards messages still queued for the old page.
- If the page doesn’t define `window.__godotReceive`, it drops the message and logs a warning.

### Visibility

The node doesn’t show the web view before the first page has loaded. If you call `ShowUi` earlier, the web view
appears when that page is ready.

### Page addresses

The node serves pages at `app://ui/`. If a path has no file extension and no file matches it, the node serves
`StartPage`, so client-side routers such as React Router work. If a file is missing, the node returns a 404 and
writes a warning to the Godot output.

### External links

The web view shows only `app://` pages. Links with the `http`, `https`, or `mailto` scheme open in the
system’s default application. The web view blocks every other scheme.

### Console output

The Godot output shows `console.log`, `console.info`, `console.debug`, `console.warn`, and `console.error`
calls with a `[web]` prefix. It also shows uncaught errors and unhandled promise rejections.

### Page crashes

If the process that renders the page stops, the node writes a warning and reloads the page. Messages you post
during the reload wait in the queue until the page is ready.
