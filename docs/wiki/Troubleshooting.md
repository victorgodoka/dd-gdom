# Troubleshooting

Check the Godot output first. The addon prefixes its own messages with `GdomUi:` and your page’s console output
with `[web]`.

## Godot doesn’t list the GdomUi node type

Build the C# project. Godot learns the node type from the built assembly.

## The web view doesn’t appear in the editor

On macOS and Linux, the embedded game window may hide the web view or block its input. Turn off
**Embed Game on Next Play** in the **Game** dock and run the scene again.

## The web view doesn’t appear at all

| Output message | Cause | Fix |
| --- | --- | --- |
| `native web views are not supported on …` | The platform has no backend. | Show an alternative UI when `IsSupported` is `false`. See [Platform Support](Platform-Support.md). |
| `the WebView2 Runtime is not installed` | Windows has no WebView2 Runtime. | Install it from the link in the message. |
| `could not create the web view: …` | The native library failed to load. | On Linux, install `libgtk-3` and `libwebkit2gtk-4.1`. |
| `… not found in res://ui` | The start page is missing. | Check `ContentRoot` and `StartPage` in the Inspector. |

The node also waits for the first page to load before it shows the web view. If `ShowOnReady` is off, call
`ShowUi()`.

## The game doesn’t receive keyboard or mouse input

The visible web view takes all input, including over transparent areas. Call `HideUi()` when the player needs to
control the game.

## The page doesn’t receive messages

- Define `window.__godotReceive` in the page. If it’s missing, the page drops each message and logs
  `the page has no window.__godotReceive`.
- If you use `GodotBridge`, call `request` or `on` once. The bridge connects on the first call.
- `Navigate` discards messages still queued for the old page. Post them again after `PageReady`.

## A request fails or never resolves

Each request gets a reply, so a failed request rejects with the error text from the game.
[Typed Messages](Typed-Messages.md#errors) lists each error text and its cause. For the full exception, subscribe
to `router.Diagnostic`.

A request never resolves in two cases:

- The game hasn’t created a `UiRouter`. Messages from the page wait until the first `MessageReceived` handler
  exists.
- The page replaced `window.__godotReceive` after `GodotBridge` connected. The bridge sets that function on its
  first call, so don’t assign it yourself when you use the bridge.

## The exported game shows an old page, or a 404

The build embeds your pages in the game assembly. Build the front end, rebuild the C# project, then export
again. See [Exporting](Exporting.md).

## Godot imports my images and scripts as game assets

Put an empty `.gdignore` file in the content folder. With a bundler, put it one level up, for example in `web/`
and not in `web/dist`. See [Installation](Installation.md).

## The background isn’t transparent

- Linux doesn’t support `TransparentBackground`.
- The node reads the property when it enters the tree. Set it in the Inspector or before you add the node.
- Give the page a transparent background too: `html, body { background: transparent; }`.

## Still stuck?

[Open an issue](https://github.com/victorgodoka/dd-gdom/issues) with your platform, your Godot and .NET versions,
and the Godot output.
