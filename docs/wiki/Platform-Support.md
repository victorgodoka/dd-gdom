# Platform Support

## Requirements

| Requirement | Version |
| --- | --- |
| Godot | 4, the .NET edition |
| C# | 12 |
| .NET SDK | 8 or later |

The tested combination is **Godot 4.8 and .NET 10**. Older versions are untested.

## Platforms

| Platform | Native web view | Player needs | Transparent background | Status |
| --- | --- | --- | --- | --- |
| macOS | WKWebView | Nothing. It is part of macOS. | Yes | Tested |
| Windows | WebView2 | WebView2 Runtime | Yes | Tested |
| Linux (X11) | WebKitGTK | `libgtk-3` and `libwebkit2gtk-4.1` | No | Compiles, untested |
| Linux (Wayland) | None | | | Not supported |
| Android, iOS | None | | | Not supported |
| Web export | None | | | Not supported |

Your pages run in a different browser engine on each platform: WebKit on macOS and Linux, Chromium on Windows.
Test your pages on each platform you ship. A CSS feature or a JavaScript API that one engine supports may be
missing in another.

## macOS

- The web view is a WKWebView, which is part of macOS. Your players install nothing.
- The engine version depends on the player’s macOS version.
- Transparent backgrounds work. If a macOS version can’t make the web view transparent, the node writes a
  warning and uses an opaque background.

## Windows

- The web view is WebView2, which uses the Chromium engine of Microsoft Edge.
- Your players need the **WebView2 Runtime**. Windows 11 and current Windows 10 installations include it. You
  can also [ship it with your game](#ship-the-runtime-with-your-game).
- The addon’s build file adds the `Microsoft.Web.WebView2` package and copies `WebView2Loader.dll` for x64 and
  ARM64. You install nothing by hand.
- The web view keeps its profile data, such as `localStorage`, in the `webview2` folder of your game’s
  `user://` directory.
- Windows supports the editor’s embedded game window.

### When the WebView2 Runtime is missing

The node checks for the runtime when it enters the tree. If the runtime is missing:

- `IsSupported` is `false`, as on an unsupported platform.
- The node writes this error:
  `GdomUi: could not create the web view: the WebView2 Runtime is not installed. Get it from https://developer.microsoft.com/microsoft-edge/webview2/, or ship a Fixed Version runtime in a WebView2Runtime folder next to the game's executable.`
- The node ignores each call, and your `IsSupported` fallback runs.

### Ship the runtime with your game

To remove the dependency on the player’s system, ship Microsoft’s **Fixed Version** runtime with your game.

1. Download the Fixed Version runtime from the
   [WebView2 download page](https://developer.microsoft.com/microsoft-edge/webview2/) and extract it.
2. Put the extracted files in a folder named `WebView2Runtime` next to your game’s executable.

When that folder exists, the node uses it and ignores the installed runtime. The game then runs the engine
version you tested, on any Windows machine. The cost is size: the runtime adds well over 100 MB to your game.
This path has not been tested yet: verify it with your export before you ship.

## Linux

- The web view is WebKitGTK. Your players need GTK 3 and WebKitGTK 4.1. Most desktop distributions name the
  packages `libgtk-3-0` and `libwebkit2gtk-4.1-0`, or similar.
- The backend needs an **X11** session. On Wayland, the node reports the platform as unsupported.
- Transparent backgrounds don’t work. The node writes a warning and uses an opaque background.
- Frames inside the page are limited to `app://` addresses. An `<iframe>` that points to a website doesn’t load.
- The backend compiles but hasn’t been tested on a Linux machine. Test it before you ship a Linux build, and
  [report what you find](https://github.com/victorgodoka/dd-gdom/issues).

## Unsupported platforms

On Wayland, Android, iOS, and web exports, the node behaves this way:

- `IsSupported` returns `false`.
- The node writes a warning to the Godot output.
- The node ignores each call. `Post` drops its message, and no event fires.

Headless runs behave the same way, without the warning.

If your game depends on the menu, read `IsSupported` in `_Ready` or later and show an alternative UI. Before the
node enters the tree, the property is always `false`.

```csharp
public override void _Ready()
{
    var ui = GetNode<GdomUi>("GdomUi");
    if (!ui.IsSupported)
        ShowFallbackMenu();
}
```

## The embedded game window

Godot can run the game inside the editor, in the **Game** dock.

| Platform | Embedded game window |
| --- | --- |
| Windows | Works |
| macOS | The node creates no web view and the UI is off |
| Linux | The web view may not appear, or may not receive input |

On macOS, the embedded game has no native window to hold the web view. The node raises no error. It creates no
web view, the rest of the game runs, and the node writes this warning:

```
GdomUi: the game is embedded in the editor, where macOS gives it no native window to hold the web view, so
the UI is disabled. Turn off 'Embed Game on Next Play' in the Game dock and run again.
```

On Linux, the node still tries to create the web view and writes this warning:

```
GdomUi: the game is embedded in the editor, where the native web view may not appear or get input.
Turn off 'Embed Game on Next Play' in the Game dock to use it.
```

Turn the embedded window off in one of these two ways, then run the scene again. The game then opens in its
own window.

- **For every project:** open **Editor Settings**, go to **Run > Window Placement**, and set
  **Game Embed Mode** to **Disabled**.
- **For this project:** leave **Game Embed Mode** on **Use Per-Project Configuration**, open the three-dot menu
  of the **Game** dock, and turn off **Embed Game on Next Play**.

## Feature summary

| Feature | macOS | Windows | Linux (X11) |
| --- | --- | --- | --- |
| Pages, messages, navigation | Yes | Yes | Yes |
| Transparent background | Yes | Yes | No |
| Web inspector in debug builds | Yes | Yes | Yes |
| Embedded game window in the editor | No | Yes | Unreliable |
| Web frames (`<iframe>` to a website) | Yes | Yes | No |
| [Storage](Storage.md) and [structured errors](Errors.md) | Yes | Yes | Yes |
| [Gamepad forwarding](Gamepad.md) | Yes | Yes | Yes |
