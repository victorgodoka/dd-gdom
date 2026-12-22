# FAQ

## General

### What is gDOM?

A Godot 4 addon that displays HTML pages over your game and lets them exchange messages with your C# code.

### Why use HTML for a game UI?

HTML and CSS handle layout, text, forms, and animation well, and many developers already know them. You can
also reuse web tools: component frameworks, CSS libraries, and the browser’s developer tools.

### When should I use Godot’s own Control nodes instead?

Use Control nodes when the UI must share the screen and the input with the game: a HUD in a mouse-and-keyboard
game, a health bar above a character, or a panel in part of the window. Use them also when you target Android,
iOS, or the web. See [the limits](How-It-Works.md#the-web-view-sits-over-the-game).

### Does gDOM bundle a browser?

No. It uses the web view that the operating system provides. Your game grows by the size of your pages, not by
the size of a browser engine.

## Requirements

### Can I use gDOM from GDScript?

Not on its own. The addon is written in C#, so your project must use Godot .NET. Its events are C# events, not
Godot signals, so you subscribe to them from C#. A small C# script can forward them to GDScript as signals.

### Which platforms does it support?

macOS, Windows, and Linux on X11. See [Platform Support](Platform-Support.md).

### Does it work on Steam Deck?

The Linux backend needs X11, GTK 3, and WebKitGTK 4.1 on the player’s system, and it is untested. Don’t count on
it without testing.

### Do my players need to install something?

On macOS, no. On Windows, they need the WebView2 Runtime, which Windows 11 and current Windows 10 installations
include. You can also [ship it with your game](Platform-Support.md#ship-the-runtime-with-your-game). On Linux, they need GTK 3 and WebKitGTK 4.1.

## Capabilities

### Can I show the page in part of the window?

No. The web view covers the whole window. Make the rest of the page transparent to show the game around your
UI, but note that the page still takes the input there.

### Can I draw Godot nodes on top of the page?

No. The web view is above every Godot node.

### Can the player click through transparent areas to the game?

No. While the web view is visible, it takes the mouse everywhere. Hide it to give the mouse back.

### Can I use more than one GdomUi node?

Each node creates its own web view over the whole window. Two visible nodes cover each other, so one node is the
practical choice. Use several pages, or one page with several screens.

### Can I open a website inside the game?

No. The web view displays only your own pages. Web links open in the player’s browser.

### Can the page fetch data from the internet?

The addon doesn’t block it. Read [Security](Security.md) before you load remote content.

### Can the page read files the game creates or downloads?

Yes. Call `Mount("data", "user://downloads")`, and the page reads `user://downloads/cards.json` as
`app://ui/data/cards.json` with `fetch`, `<img>`, and the like. See
[Pages and Navigation](Pages-and-Navigation.md#mounted-folders).

### Does `localStorage` work?

The web view provides the usual browser storage APIs, but whether the data persists between runs depends on
the platform’s web view. Use [`gdom.storage`](Storage.md) instead. The game saves its values to a file, so they
persist on each platform.

### Can the page read a gamepad?

Yes. The node forwards gamepad buttons and sticks to the page as `gdom:gamepad` events. See
[Gamepad](Gamepad.md).

### Do I have to use TypeScript?

No. The addon’s own web code is TypeScript, and `bridge.ts` gives you types for requests, events, the storage,
and the gamepad. Your pages can use plain JavaScript: `window.godotHost` and `window.gdom` need no import.

### Can I play audio and video in the page?

The web view supports HTML audio and video. The supported formats depend on each platform’s engine, and the
page’s audio doesn’t go through Godot’s audio buses, so the game’s volume settings don’t affect it.

## Working with it

### Do I need a framework?

No. One HTML file is enough. See [Quick Start](Quick-Start.md).

### Can I use React, Vue, or Svelte?

Yes. Any tool that builds to static files works. See [Using a Framework](Using-a-Framework.md), which has a
complete [React with Vite](Using-a-Framework.md#react-with-vite) setup.

### Does hot reload work?

Not inside the game. The web view can’t display a development server. Reload the page after each build, or
develop in a normal browser. See [Using a Framework](Using-a-Framework.md#the-development-loop).

### Do I need UiRouter?

No. The raw channel sends and receives strings, and that is enough for a small page. Use `UiRouter` when the
page needs replies or sends many kinds of message. See [Typed Messages](Typed-Messages.md).

### Do I need TypeScript?

No. `bridge.ts` is optional. The demo talks to `UiRouter` from plain JavaScript.

### How do I reload the page?

Call `ui.EvaluateJavaScript("location.reload()")`, or use the right-click menu in a debug build.

### Does the page keep running while it’s hidden?

Yes. Its scripts and timers continue, and it receives messages.

### Does the page keep running while the game is paused?

Yes. The web view doesn’t follow Godot’s pause state.

## Shipping

### Why does my exported game show an old page?

The C# build embeds your pages. Build the C# project after you change a page, then export. See
[Exporting](Exporting.md).

### Can players open the developer tools?

Not in a release build. The web inspector is off there.

### Can players read my HTML and JavaScript?

Yes, with enough effort, as they can read any file in a game. Don’t put secrets in the page.

### What is the license?

MIT. The demo includes a copy of 7.css, which has its own notice in the repository.
