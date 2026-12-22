# gDOM

Build your Godot 4 menus and HUDs with HTML, CSS, and JavaScript. Keep your game logic in C# and connect it to
the page with one `GdomUi` node.

gDOM (Godot + DOM) displays your files in the operating system’s native web view, so you ship your UI without
bundling a browser engine. Start with a single HTML file or bring a React, Vue, or Svelte build.

![The HTML page sends two pings to Godot and displays the replies and live statistics](https://raw.githubusercontent.com/victorgodoka/dd-gdom/main/docs/demo.gif)

## Start here

| If you want to | Read |
| --- | --- |
| Add the addon to your project | [Installation](Installation.md) |
| Get a page talking to C# in five minutes | [Quick Start](Quick-Start.md) |
| Look up a property, method, or event | [GdomUi Node](GdomUi-Node.md) |
| Send typed requests and events | [Typed Messages](Typed-Messages.md) |
| Check your target platform | [Platform Support](Platform-Support.md) |
| Ship the game | [Exporting](Exporting.md) |
| Run the demo or the tests | [Demo and Tests](Demo-and-Tests.md) |
| Fix something that doesn’t work | [Troubleshooting](Troubleshooting.md) |

## What you can build

| What you want to build | How it works |
| --- | --- |
| A pause menu | Call `ShowUi()` to focus the menu and `HideUi()` to return control to the game. The page keeps running while hidden. |
| A menu with the game visible behind it | Enable `TransparentBackground` on macOS or Windows and leave parts of the page transparent. |
| A settings screen | Send a value to C# and show the result in the page. Use [UiRouter](Typed-Messages.md) for requests and replies. |

## Know this limit first

The web view fills the game window and sits above every Godot node. You can’t resize it to a panel or draw
Godot controls on top of it. While it’s visible, it takes keyboard and mouse input, including over transparent
areas. Call `HideUi()` when the player needs to control the game.
