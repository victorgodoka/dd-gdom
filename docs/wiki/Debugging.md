# Debugging

You have three tools: the Godot output, the web inspector, and the router’s diagnostics.

## The Godot output

The addon writes to the Godot **Output** panel. Two prefixes tell you where a line comes from:

| Prefix | Source |
| --- | --- |
| `GdomUi:` | The addon itself: missing files, unsupported platforms, crashes |
| `[web]` | Your page’s console |

### Console forwarding

The bridge forwards your page’s console calls to Godot:

| Page call | Appears in Godot as |
| --- | --- |
| `console.log`, `console.info`, `console.debug` | A normal line |
| `console.warn` | A warning |
| `console.error` | An error |
| An uncaught exception | An error, with the file name and line number |
| An unhandled promise rejection | An error |

```js
console.log("menu opened", { tab: "audio" });
```

```
[web] menu opened {"tab":"audio"}
```

The bridge prints objects as JSON and errors with their stack trace. Console forwarding works in release builds
too, so the game’s log contains your page’s errors.

## The web inspector

The web inspector is the browser’s developer tools: elements, styles, console, network, and a JavaScript
debugger.

To open it, right-click the page and choose **Inspect** or **Inspect Element**.

The inspector is available when both conditions hold:

- The node’s `DeveloperTools` property is on. It is on by default.
- The game is a debug build. Running from the editor is a debug build.

Release builds disable the inspector, whatever the property’s value. Your players can’t open it.

On Windows, the right-click menu itself is disabled when the inspector is. If you build your own right-click
menus in the page, test them in a release build.

## Check that the page loaded

| Check | How |
| --- | --- |
| The platform has a web view | `ui.IsSupported` is `true` after the node enters the tree |
| The page has loaded | `ui.IsPageReady` is `true`, or your `PageReady` handler ran |
| The web view is visible | `ui.IsUiVisible` is `true` |

A quick probe for a new scene:

```csharp
ui.PageReady += () =>
    GD.Print($"page ready, supported={ui.IsSupported}, visible={ui.IsUiVisible}");
```

## Trace messages

To see each message in both directions, log them at the edges.

In the game:

```csharp
ui.MessageReceived += text => GD.Print($"page → game: {text}");
```

In the page:

```js
const receive = window.__godotReceive;
window.__godotReceive = (text) => {
  console.log("game → page:", text);
  receive?.(text);
};
```

Put the page snippet after the code that defines `window.__godotReceive`. With `GodotBridge`, put it after the
first `request` or `on` call.

## Router diagnostics

`UiRouter` reports problems through its `Diagnostic` event. Subscribe once in each project:

```csharp
router.Diagnostic += message => GD.PushWarning($"[ui] {message}");
```

[Typed Messages](Typed-Messages.md#errors) lists each diagnostic text and its cause.

## Missing files

A missing file produces a warning with the requested path and the content folder:

```
GdomUi: /js/menu.js not found in res://ui.
```

Compare the path with your folder. Paths are case-sensitive in exported games and on Linux, so `Menu.js` and
`menu.js` are different files.

## Run the addon’s self-test

If you suspect the addon and not your page, run the demo’s self-test. It checks messaging, navigation, reload,
blocked links, and visibility on your machine. See [Demo and Tests](Demo-and-Tests.md#web-view-self-test).
