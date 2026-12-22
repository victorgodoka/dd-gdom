# gDOM

Build your Godot 4 menus and HUDs with HTML, CSS, and JavaScript. Keep your game logic in C# and connect it to
the page with one `GdomUi` node.

gDOM (Godot + DOM) displays your files in the operating system’s native web view, so you ship your UI without
bundling a browser engine. Start with a single HTML file or bring a React, Vue, or Svelte build.

![The HTML page sends two pings to Godot and displays the replies and live statistics](https://raw.githubusercontent.com/victorgodoka/dd-gdom/main/docs/demo.gif)

## Is gDOM right for your game?

gDOM fits when these statements are true:

- Your game uses **Godot 4 .NET** and C#.
- You target **macOS, Windows, or Linux on X11**.
- Your UI can cover the whole game window: a main menu, a pause menu, a settings screen, an inventory, or a HUD
  with transparent areas.

gDOM does not fit when you need one of these:

- An HTML panel in part of the window, or Godot controls drawn on top of the page.
- Mouse or keyboard input that reaches the game while the page is visible.
- Android, iOS, web exports, or Wayland.
- A project without C#.

[How It Works](How-It-Works.md) explains where these limits come from.

## Read in this order

If you are new to gDOM, read these four pages first. They take about 20 minutes.

1. [Installation](Installation.md): add the addon to your project.
2. [Quick Start](Quick-Start.md): build a button that talks to C#.
3. [How It Works](How-It-Works.md): learn the model behind the node.
4. [Showing and Hiding the UI](Showing-and-Hiding.md): give input back to the game.

## All pages

### Get started

| Page | Read it to |
| --- | --- |
| [Installation](Installation.md) | Add the addon and check that it works |
| [Quick Start](Quick-Start.md) | Get a page talking to C# |
| [How It Works](How-It-Works.md) | Understand the web view, the `app://` address, and the message channel |

### Guides

| Page | Read it to |
| --- | --- |
| [Showing and Hiding the UI](Showing-and-Hiding.md) | Build a pause menu or a transparent HUD and manage input |
| [Messaging](Messaging.md) | Send strings and JSON between the page and the game |
| [Typed Messages](Typed-Messages.md) | Use `UiRouter` and `GodotBridge` for requests, replies, and events |
| [Storage](Storage.md) | Save values from the page to a file with `gdom.storage` |
| [Errors](Errors.md) | Catch a `GdomError` and send your own error codes |
| [Gamepad](Gamepad.md) | Read gamepad buttons and sticks in the page |
| [Pages and Navigation](Pages-and-Navigation.md) | Organize files, load pages, and handle links |
| [Using a Framework](Using-a-Framework.md) | Use Vite, React, Vue, Svelte, or another bundler |
| [Debugging](Debugging.md) | Read console output and use the web inspector |

### Reference

| Page | Read it to |
| --- | --- |
| [GdomUi Node](GdomUi-Node.md) | Look up a property, method, or event of the node |
| [UiRouter Reference](UiRouter-Reference.md) | Look up the C# router types |
| [GodotBridge Reference](GodotBridge-Reference.md) | Look up the TypeScript client |
| [Message Protocol](Message-Protocol.md) | Write your own client for the router |

### Ship and maintain

| Page | Read it to |
| --- | --- |
| [Platform Support](Platform-Support.md) | Check your target platform and its requirements |
| [Exporting](Exporting.md) | Export the game with its pages |
| [Security](Security.md) | Learn what the page can and can’t reach |
| [Demo and Tests](Demo-and-Tests.md) | Run the demo, the tests, or the self-test, and generate the API documentation |
| [Troubleshooting](Troubleshooting.md) | Fix something that doesn’t work |
| [FAQ](FAQ.md) | Get a short answer to a common question |
