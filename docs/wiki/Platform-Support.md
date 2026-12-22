# Platform Support

Use **Godot 4 .NET** with **C# 12** (.NET 8 or later). The tested combination is **Godot 4.8 and .NET 10**.
Older versions are untested.

| Platform | Native web view | Requirements | Transparent background |
| --- | --- | --- | --- |
| macOS | WKWebView | Built in | Yes |
| Windows | WebView2 | WebView2 Runtime, included with Windows 11 and current Windows 10 installations | Yes |
| Linux (X11) | WebKitGTK | `libgtk-3` and `libwebkit2gtk-4.1` | No |

The Linux backend compiles but hasn’t been tested on a Linux machine.

## Unsupported platforms

On Wayland, Android, iOS, and web exports, `GdomUi.IsSupported` returns `false`, the node writes a warning to
the Godot output, and it ignores calls. Headless runs behave the same way, without the warning.

If your game depends on the menu, read `IsSupported` in `_Ready` or later and show an alternative UI. Before the
node enters the tree, the property is always `false`.

```csharp
public override void _Ready()
{
    var ui = GetNode<GdomUi>("GdomUi");
    if (!ui.IsSupported)
        GetNode<Control>("FallbackMenu").Show();
}
```

## The embedded game window

On macOS and Linux, the editor’s embedded game window may hide the web view or prevent it from receiving input.
The node writes a warning when this applies. Turn off **Embed Game on Next Play** in the **Game** dock and run
the scene again. Windows supports the embedded game window.
