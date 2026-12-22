# How It Works

This page explains the model behind gDOM. Read it once, and the rest of the wiki gets easier to follow.

## The parts

| Part | What it is | Where it lives |
| --- | --- | --- |
| `GdomUi` | A Godot node. It creates the web view, serves your files, and carries messages. | Your scene |
| Web view | The operating system’s own browser component: WKWebView, WebView2, or WebKitGTK. | Over the game window |
| Page | Your HTML, CSS, and JavaScript. | A folder in your project, `res://ui` by default |
| Bridge | A small script the addon injects into each page. It defines `window.godotHost` and `window.gdom`. | Inside the page |
| `UiRouter` and `GodotBridge` | Optional helpers for typed requests, replies, and events. | Your C# code and your page |

```mermaid
flowchart LR
    subgraph Game["Your game (C#)"]
        Logic["Game logic"]
        Node["GdomUi node"]
    end
    subgraph View["Native web view"]
        Bridge["window.godotHost"]
        Page["Your page"]
    end
    Files[("res://ui")]

    Logic -- "Post(text)" --> Node
    Node -- "MessageReceived" --> Logic
    Node -- "window.__godotReceive(text)" --> Page
    Page -- "godotHost.post(text)" --> Bridge
    Bridge --> Node
    Files -- "app://ui/…" --> Page
```

## The web view sits over the game

The web view is a native window component. Godot doesn’t draw it. The operating system places it over the game
window, and the node keeps it the same size as the window.

Three limits follow from this:

- **It covers the whole window.** You can’t confine it to a panel.
- **It sits above every Godot node.** You can’t draw a Godot control over the page.
- **It takes the input.** While the web view is visible, it receives the mouse and the keyboard, including over
  transparent areas of the page.

You work with these limits in two ways. To hand the screen back to the game, call `HideUi()`. To show the game
behind the page, enable `TransparentBackground`. [Showing and Hiding the UI](Showing-and-Hiding.md) covers both.

## Your files have an address

The node serves the files in `ContentRoot` at the address `app://ui/`. With the default settings:

| File in your project | Address in the page |
| --- | --- |
| `res://ui/index.html` | `app://ui/index.html` |
| `res://ui/css/menu.css` | `app://ui/css/menu.css` |
| `res://ui/img/logo.png` | `app://ui/img/logo.png` |

Relative links, absolute paths such as `/css/menu.css`, `fetch`, images, fonts, and ES modules work as they do
on a web server. No web server runs: the node answers each request from the project folder, or from the game
assembly in an exported game. [Pages and Navigation](Pages-and-Navigation.md) has the details.

Files the game creates or downloads while it runs aren’t in `ContentRoot`. `Mount("data", "user://downloads")`
serves such a folder at `app://ui/data/`, so the page reads those files the same way. See
[Mounted folders](Pages-and-Navigation.md#mounted-folders).

## The message channel carries strings

The page and the game exchange strings. The node doesn’t read or change the text.

| Direction | Send | Receive |
| --- | --- | --- |
| Page → game | `window.godotHost.post(text)` | The `MessageReceived` event of the node |
| Game → page | `ui.Post(text)` | The `window.__godotReceive` function you define |

The format is up to you. Most games send JSON. [Messaging](Messaging.md) shows the raw channel, and
[Typed Messages](Typed-Messages.md) shows the optional router built on top of it.

## The bridge adds storage and gamepad input

The bridge also gives each page two things the web view doesn’t provide the same way on each platform.

| In the page | Does | Guide |
| --- | --- | --- |
| `gdom.storage` | Saves values to a file the game owns | [Storage](Storage.md) |
| `gdom:gamepad` events | Deliver the gamepad input Godot receives | [Gamepad](Gamepad.md) |

Storage calls travel on the message channel, marked with a reserved prefix. The node answers them itself, so
they don’t reach your `MessageReceived` handlers. A failed call rejects with a `GdomError`. See
[Errors](Errors.md).

## The node waits for the page

A page takes time to load, so the node queues work until the page is ready:

1. The node enters the scene tree and creates the web view, hidden.
2. The node loads `StartPage`.
3. The bridge reports that the page has loaded.
4. The node sends the messages you posted earlier, in order.
5. The node shows the web view, if `ShowOnReady` is on or you called `ShowUi()`.
6. The node raises `PageReady`.

You can call `Post` at any time, including in `_Ready`. You don’t need to wait for `PageReady` first.

## Your handlers run on the main thread

The node raises `MessageReceived` and `PageReady` on Godot’s main thread. Your handlers can call any Godot API,
such as changing a scene or playing a sound.

## Exported games read embedded files

The Godot exporter doesn’t pack raw `.html`, `.css`, and `.js` files. The addon’s build file embeds your content
folder in the game’s C# assembly instead. At run time, the node reads each file from the project folder first
and from the assembly second. [Exporting](Exporting.md) explains what this means for your release process.

## Terms used in this wiki

| Term | Meaning |
| --- | --- |
| Page | An HTML document the web view displays, with its styles and scripts |
| Game | Your C# code that runs in Godot |
| Content folder | The folder that holds your pages. The `ContentRoot` property points to it. |
| Start page | The first page the node loads. The `StartPage` property names it. |
| Mounted folder | One more folder the node serves under a prefix of `app://ui/`, set with `Mount` |
| Message | One string sent from the page to the game, or from the game to the page |
| Request | A typed message with an `id`. The game answers it with a reply. |
| Event | A typed message without an `id`. Nobody answers it. |
| Storage | The key-value file behind `gdom.storage` and `GdomUi.Storage` |
| `GdomError` | The error type the addon throws in the page. It has a `code` and a `message`. |
