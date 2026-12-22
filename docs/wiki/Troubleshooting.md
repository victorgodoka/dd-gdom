# Troubleshooting

Check the Godot **Output** panel first. The addon prefixes its own messages with `GdomUi:` and your page’s
console output with `[web]`. [Debugging](Debugging.md) explains each tool.

**On this page**

- [Setup and build](#setup-and-build)
- [Nothing appears](#nothing-appears)
- [Input](#input)
- [Messages](#messages)
- [Pages and files](#pages-and-files)
- [Appearance](#appearance)
- [After export](#after-export)

## Setup and build

### Godot doesn’t list the GdomUi node type

Build the C# project. Godot learns the node type from the built assembly. If the build fails, the type stays
missing: read the errors in the **MSBuild** panel.

### The build shows nullable warnings (CS8632)

Add `<Nullable>enable</Nullable>` to the `<PropertyGroup>` of your `.csproj`. The addon uses nullable
annotations.

### The build fails with “unsafe code” errors, or with missing WebView2 types

Your `.csproj` doesn’t import the addon’s build file. Add this line before `</Project>` and build again:

```xml
<Import Project="addons/gdom_ui/GdomUi.props" />
```

### The output says “Embedded resource 'GdomUi.bridge.js' is missing”

The cause and the fix are the same as above: import `GdomUi.props` in your `.csproj`, then build.

### Godot shows import errors for my web files

Put an empty `.gdignore` file in the content folder. With a bundler, put it one level up, for example in `web/`
and not in `web/dist`. See [Installation](Installation.md#step-3-create-the-content-folder).

## Nothing appears

### The web view doesn’t appear in the editor

On macOS, the node creates no web view when the game runs in the editor’s embedded game window. On Linux, the
embedded window may hide the web view or block its input. Turn off **Embed Game on Next Play** in the **Game**
dock and run the scene again. See [Platform Support](Platform-Support.md#the-embedded-game-window).

### The web view doesn’t appear at all

Look for one of these messages in the output:

| Output message | Cause | Fix |
| --- | --- | --- |
| `native web views are not supported on …` | The platform has no backend. | Show an alternative UI when `IsSupported` is `false`. See [Platform Support](Platform-Support.md). |
| `the WebView2 Runtime is not installed` | Windows has no WebView2 Runtime. `IsSupported` is `false`. | Install it from the link in the message, or [ship it with your game](Platform-Support.md#ship-the-runtime-with-your-game). |
| `WebView2Loader.dll is missing from …` | The loader library isn’t in the folder the message names. | Build the C# project. For an export, export again and keep the data folder next to the executable. |
| `could not create the web view: …` | The native web view failed to start. | On Linux, install `libgtk-3` and `libwebkit2gtk-4.1`, and use an X11 session. |
| `… not found in res://ui` | The start page is missing. | Check `ContentRoot` and `StartPage` in the Inspector. |

If the output has none of them, check these points:

- `ShowOnReady` is off. Call `ShowUi()`.
- Your code called `HideUi()`. That call overrides `ShowOnReady`.
- The page is transparent and empty. Turn off `TransparentBackground` to check.

### The page is blank

The page loaded, but it shows nothing. Look for `[web]` errors in the output: a script error or a missing file
is the usual cause. Then open the [web inspector](Debugging.md#the-web-inspector).

## Input

### The game doesn’t receive keyboard or mouse input

The visible web view takes all input, including over transparent areas. Call `HideUi()` when the player needs to
control the game. See [Showing and Hiding the UI](Showing-and-Hiding.md).

### A keyboard shortcut doesn’t work while the page is visible

The key press goes to the page, not to Godot. Handle the key in the page and send a message to the game. See
[the pause menu recipe](Showing-and-Hiding.md#why-the-page-handles-esc-too).

### The right-click menu is missing

On Windows, the web view’s right-click menu is available only when the web inspector is: `DeveloperTools` on and
a debug build.

## Messages

### The page doesn’t receive messages

- Define `window.__godotReceive` in the page. If it’s missing, the page drops each message and logs
  `the page has no window.__godotReceive`.
- If you use `GodotBridge`, call `request` or `on` once. The bridge connects on the first call.
- `Navigate` discards messages still queued for the old page. Post them again after `PageReady`.

### The game doesn’t receive messages

- Check that the page calls `window.godotHost.post` with a string.
- Check the output for `[web]` errors. A script error earlier in the page stops the code that posts.
- Check that your code subscribes to `MessageReceived`, or creates a `UiRouter`, on the same node the page runs
  in.

### `window.godotHost` is undefined

The page isn’t running in the game. `window.godotHost` exists only in the web view. See
[Using a Framework](Using-a-Framework.md#develop-in-a-normal-browser).

### A request fails or never resolves

Each request gets a reply, so a failed request rejects with the error text from the game.
[Typed Messages](Typed-Messages.md#errors) lists each error text and its cause. For the full exception, subscribe
to `router.Diagnostic`.

A request never resolves in three cases:

- The game hasn’t created a `UiRouter`. Messages from the page wait until the first `MessageReceived` handler
  exists.
- The page replaced `window.__godotReceive` after `GodotBridge` connected. The bridge sets that function on its
  first call, so don’t assign it yourself when you use the bridge.
- The page created two `GodotBridge` objects. The second one takes over `window.__godotReceive`. Share one
  bridge.

### `On` throws `ArgumentException`

A handler is already registered for that message type. Register each type once. This often happens when the
code that creates the router runs twice, for example in a scene you load again.

## Pages and files

### A file returns a 404

The output names the path and the content folder: `GdomUi: /js/menu.js not found in res://ui.`

- Check that the file is inside the content folder.
- Check the spelling and the case of the name.
- A path that starts with `/` starts at the content folder, not at the project root.
- Under a mounted prefix, the output names the mounted folder. The node looks only there: it doesn’t fall back
  to the content folder or to the start page, and it doesn’t follow a symbolic link inside the folder. See
  [Pages and Navigation](Pages-and-Navigation.md#mounted-folders).

### A file in a mounted folder returns a 500

The file exists, and the node couldn’t read it. The output gives the reason:
`GdomUi: could not read user://downloads/cards.json: FileCantOpen.` Check the file’s permissions, and check
that no other program holds it open.

### A file in a mounted folder arrives empty or cut short

The page fetched the file while the game was writing it. Write to a temporary file, rename it over the final
one, and tell the page after that.

### My changes don’t appear

- In the editor, reload the page or run the scene again. The node reads the files from the project folder on
  each request.
- With a bundler, build the front end first. The node serves the build output, not your source.
- In an exported game, build the C# project and export again.

### A link does nothing

- A link to a scheme other than `app`, `http`, `https`, or `mailto` is blocked.
- A `target="_blank"` link to one of your own pages does nothing. Remove the `target` attribute.

### A website doesn’t open inside the game

This is by design. The web view displays only your `app://` pages, and web links open in the player’s browser.

## Appearance

### The background isn’t transparent

- Linux doesn’t support `TransparentBackground`.
- The node reads the property when it enters the tree. Set it in the Inspector, or before you add the node.
- Give the page a transparent background too: `html, body { background: transparent; }`.

### The page looks different on another platform

Each platform uses a different browser engine. Test on each platform you ship, and avoid features that only one
engine supports. See [Platform Support](Platform-Support.md#platforms).

### The page appears a moment after the scene starts

The node shows the web view when the start page has loaded, so the game is visible first. Show a Godot loading
screen behind it, or keep your start page small.

## After export

### The exported game shows an old page, or a 404

The build embeds your pages in the game assembly. Build the front end, build the C# project, then export again.
[Exporting](Exporting.md#problems-after-export) has a table of causes.

### The exported game shows no page on a player’s Windows machine

The WebView2 Runtime is missing. `IsSupported` is `false` on that machine, so your fallback runs. See
[Platform Support](Platform-Support.md#when-the-webview2-runtime-is-missing).

### A `gdom.storage` call fails

Read the error’s `code`. [Storage](Storage.md#errors) lists each code and its cause.

### The page gets no gamepad events

See [Gamepad](Gamepad.md#when-events-dont-arrive).

## Still stuck?

1. Run the [self-test](Demo-and-Tests.md#web-view-self-test). It tells you whether the addon works on your
   machine.
2. [Open an issue](https://github.com/victorgodoka/dd-gdom/issues) with your platform, your Godot and .NET
   versions, and the Godot output.
