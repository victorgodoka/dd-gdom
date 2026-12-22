<p align="center">
  <img src="docs/banner.png" width="100%" alt="gDOM">
</p>

<p align="center">
  <strong>Build your Godot 4 menus and HUDs with HTML, CSS, and JavaScript.</strong><br>
  Keep your game logic in C# and connect it to the page with one <code>GdomUi</code> node.
</p>

<p align="center">
  <picture><source media="(prefers-color-scheme: dark)" srcset="docs/gdom/badge0-dark.png"><img src="docs/gdom/badge0-light.png" width="124" alt="Godot 4 .NET"></picture>
  <picture><source media="(prefers-color-scheme: dark)" srcset="docs/gdom/badge1-dark.png"><img src="docs/gdom/badge1-light.png" width="306" alt="Platforms: macOS, Windows, Linux X11"></picture>
  <picture><source media="(prefers-color-scheme: dark)" srcset="docs/gdom/badge2-dark.png"><img src="docs/gdom/badge2-light.png" width="103" alt="MIT license"></picture>
</p>

<p align="center">
  <img src="docs/demo.gif" width="960" alt="The HTML page sends two pings to Godot and displays the replies and live statistics.">
</p>

<p align="center">
  <a href="#install">Install</a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="#demo">Demo</a> ·
  <a href="#platform-support">Platforms</a> ·
  <a href="#the-gdomui-node">API</a> ·
  <a href="#typed-messages-with-uirouter">TypeScript</a> ·
  <a href="#export-your-game">Export</a> ·
  <a href="#tests">Tests</a> ·
  <a href="#documentation">Docs</a> ·
  <a href="#support-gdom">Support</a>
</p>

Start with a single HTML file or bring a React, Vue, or Svelte build. gDOM (Godot + DOM) displays your files in the
operating system’s native web view, so you ship your UI without bundling a browser engine.

| What you want to build | How it works |
| --- | --- |
| A pause menu | Call `ShowUi()` to focus the menu and `HideUi()` to return control to the game. The page keeps running while hidden. |
| A menu with the game visible behind it | Enable `TransparentBackground` on macOS or Windows and leave parts of the page transparent. |
| A settings screen | Send a value to C# and show the result in the page. Use [UiRouter](#typed-messages-with-uirouter) for requests and replies. |

<p align="center">
  <img src="docs/transparent.png" width="720" alt="A transparent HTML pause menu over a Godot scene">
</p>

> [!IMPORTANT]
> The web view fills the game window and sits above every Godot node. You can’t resize it to a panel
> or draw Godot controls on top of it. While it’s visible, it takes keyboard and mouse input, including
> over transparent areas. Call `HideUi()` when the player needs to control the game.

## Demo

<p align="center">
  <img src="docs/demo.png" width="960" alt="GdomUi demo with the message log and system statistics">
</p>

The included demo recreates a Windows 7-style desktop with [7.css](https://khang-nd.github.io/7.css/).

1. Download `gDOM.zip` from the [latest release](https://github.com/victorgodoka/dd-gdom/releases/latest) and extract it. Open the folder in Godot and build the C# project.
2. Press **F5**. The demo is the main scene. If you copied `demo/` into your own project, open
   [GdomUiDemo.tscn](addons/gdom_ui/demo/GdomUiDemo.tscn) and press **F6**.
3. Click the **Computer** icon to open the **System** window. The game sends the statistics in it once a second.
4. Click **Send ping** to send a request and read the reply in the message log.
5. Click **Go to the game** to hide the desktop and return to the game.
6. Click **Back to Windows 7** to show the desktop again.

<details>
<summary>Can’t see or interact with the demo in the Godot editor?</summary>

On macOS, the node creates no web view in the embedded game window. On Linux, the embedded window may hide
the web view or prevent it from receiving input. Check the Godot output for a warning, turn off
**Embed Game on Next Play** in the **Game** dock, and run the scene again. Windows supports the embedded game window.

</details>

## Platform support

Use **Godot 4 .NET** with **C# 12** (.NET 8 or later). The tested combination is **Godot 4.8 and .NET 10**.
Older versions are untested.

| Platform | Native web view | Requirements | Transparent background |
| --- | --- | --- | --- |
| macOS | WKWebView | Built in | Yes |
| Windows | WebView2 | WebView2 Runtime, included with Windows 11 and current Windows 10 installations. You can also [ship it with your game](docs/wiki/Platform-Support.md#ship-the-runtime-with-your-game). | Yes |
| Linux (X11) | WebKitGTK | `libgtk-3` and `libwebkit2gtk-4.1` | No |

The Linux backend compiles but hasn’t been tested on a Linux machine.

On Wayland, Android, iOS, and web exports, `GdomUi.IsSupported` returns `false`, the node writes a warning to
the Godot output, and it ignores calls. Headless runs behave the same way, without the warning.

If your game depends on the menu, read `IsSupported` in `_Ready` or later and show an alternative UI.
Before the node enters the tree, the property is always `false`.

## Install

1. Download `gDOM.zip` from the [latest release](https://github.com/victorgodoka/dd-gdom/releases/latest). Copy its `addons/gdom_ui/` folder into the same path in your game
   project. Keep `demo/` only if you plan to use it.
2. Open your game’s `.csproj`.
3. Add `<Nullable>enable</Nullable>` to the existing `<PropertyGroup>`, unless it’s already there. The
   project file that Godot generates doesn’t include it.
4. Add this import before `</Project>`.

   ```xml
   <Import Project="addons/gdom_ui/GdomUi.props" />
   ```

5. Create the folder `res://ui/`.
6. Put an empty `.gdignore` file inside it. This keeps Godot from importing web images and scripts as game
   assets.

<details>
<summary>What does the import change?</summary>

[GdomUi.props](addons/gdom_ui/GdomUi.props) embeds `bridge.js` and your web files in the game assembly,
enables `AllowUnsafeBlocks`, and references `Microsoft.Web.WebView2` for Windows builds.
The addon uses nullable annotations, which is why you enable them in the project file.

</details>

<details>
<summary>Using a framework build folder such as web/dist?</summary>

1. Set the build directory **above** the import in your `.csproj`.

   ```xml
   <PropertyGroup>
     <GdomUiContentDir>web/dist</GdomUiContentDir>
   </PropertyGroup>
   ```

2. Set the node’s `ContentRoot` to `res://web/dist` in the Inspector.
3. Set `StartPage` if your entry file isn’t `index.html`.
4. Put the empty `.gdignore` in `web/`, not in `web/dist`. Bundlers such as Vite empty the output folder on
   each build, which would delete the file. A `.gdignore` in `web/` also keeps Godot out of `node_modules`.

</details>

## Quick start

Build a mute button that asks Godot to mute or unmute the master bus. The button updates when C# sends
back the actual mute state. [Install](#install) the addon first.

### 1. Create the page

Save this as `res://ui/index.html`. The page asks for the current state on load, so the button also works
when the game starts muted.

```html
<!doctype html>
<html lang="en">
  <meta charset="utf-8">
  <title>Audio settings</title>
  <style>
    body { margin: 0; display: grid; place-items: center; height: 100vh; background: #101827; }
    button { padding: 1rem 2rem; border: 0; border-radius: 0.75rem; background: #91e6ff;
             color: #101827; font: 600 1.25rem system-ui; cursor: pointer; }
  </style>
  <button disabled>Connecting…</button>
  <script>
    const button = document.querySelector("button");

    window.__godotReceive = (state) => {
      button.textContent = state === "muted" ? "Unmute audio" : "Mute audio";
      button.disabled = false;
    };

    button.onclick = () => window.godotHost.post("audio.toggle");
    window.godotHost.post("audio.state");
  </script>
</html>
```

### 2. Connect the scene

1. Build the C# project, so Godot knows the `GdomUi` node type.
2. Create a scene with a `Node` root named `AudioMenu`.
3. Add a child of type `GdomUi` and name it `GdomUi`. Leave the Inspector defaults in place.
4. Save the script below as `AudioMenu.cs`.
5. Attach `AudioMenu.cs` to the root.

```csharp
using Godot;
using Gdom;

public partial class AudioMenu : Node
{
    public override void _Ready()
    {
        var ui = GetNode<GdomUi>("GdomUi");
        int master = AudioServer.GetBusIndex("Master");

        ui.MessageReceived += message =>
        {
            if (message == "audio.toggle")
                AudioServer.SetBusMute(master, !AudioServer.IsBusMute(master));
            else if (message != "audio.state")
                return;

            ui.Post(AudioServer.IsBusMute(master) ? "muted" : "unmuted");
        };
    }
}
```

### 3. Run the scene

1. Save the scene.
2. Build the C# project again.
3. Press **F6**.
4. Click **Mute audio**. The label changes to **Unmute audio**, even if the scene has no sound playing.
5. Click again to restore the original state.

The channel passes strings unchanged. Choose your own format or use [UiRouter](#typed-messages-with-uirouter)
for structured messages.

| Direction | Send | Receive |
| --- | --- | --- |
| Page → Godot | `window.godotHost.post(text)` | `ui.MessageReceived` |
| Godot → page | `ui.Post(text)` | `window.__godotReceive` |

<p align="center">
  <img src="docs/quick-start.png" width="800" alt="The Mute audio button in the running AudioMenu scene">
</p>

## The GdomUi node

### Inspector properties

<p align="center">
  <img src="docs/inspector.png" width="456" alt="GdomUi properties in the Godot Inspector">
</p>

| Property | Default | Description |
| --- | --- | --- |
| `ContentRoot` | `res://ui` | The folder that contains your pages. |
| `StartPage` | `index.html` | The first page the node loads, relative to `ContentRoot`. |
| `ShowOnReady` | `true` | Shows the web view when the start page has loaded. A call to `ShowUi` or `HideUi` overrides it. |
| `TransparentBackground` | `false` | Lets the game show through transparent areas of the page. The node reads it when it enters the tree. Linux doesn’t support it. If the platform can’t make the web view transparent, the node writes a warning. |
| `DeveloperTools` | `true` | Makes the web inspector available (right-click, then Inspect Element). Release builds always disable it. |
| `StoragePath` | `user://gdom_storage.json` | The file that `gdom.storage` saves its values in. |
| `ForwardGamepad` | `true` | Sends gamepad buttons and axes to the page as `gdom:gamepad` events while the web view is visible. |

### Methods, events, and state

| Member | Description |
| --- | --- |
| `Post(string text)` | Calls `window.__godotReceive(text)` in the page. |
| `MessageReceived` | Fires on the main thread for each `window.godotHost.post(text)` call. |
| `ShowUi()` | Shows the web view and gives it keyboard focus. |
| `HideUi()` | Hides the web view and returns keyboard focus to the game. The hidden page keeps running. |
| `SetUiVisible(bool)` | Same as `ShowUi()` for `true` and `HideUi()` for `false`. |
| `Navigate(string page)` | Loads another page from `ContentRoot`. The path can include a query string or a fragment. If you call it before the node enters the tree, the node loads that page instead of `StartPage`. |
| `EvaluateJavaScript(string script)` | Runs a script in the current page. It doesn’t return a result. |
| `Mount(string urlPrefix, string folder)` | Serves one more folder under `app://ui/<urlPrefix>/`, for files the game creates or downloads while it runs. The page reads them with `fetch`, `<img>`, and the like. |
| `Unmount(string urlPrefix)` | Stops serving a mounted folder. Returns `true` if the prefix was mounted. |
| `PageReady` | Fires each time a page has loaded and can receive messages. |
| `IsSupported` | `true` if a web view is available. `false` on an unsupported platform, and on Windows without the WebView2 Runtime. |
| `IsPageReady` | `true` if the current page has loaded. |
| `IsUiVisible` | `true` if the web view is visible. |
| `Storage` | The storage the page uses as `gdom.storage`, for the game’s own reads and writes. |

The guides explain how the node behaves:

- [Messaging](docs/wiki/Messaging.md): message queues, order, and threading.
- [Pages and Navigation](docs/wiki/Pages-and-Navigation.md): page addresses, missing files, mounted folders, and
  external links.
- [Debugging](docs/wiki/Debugging.md): console output and the web inspector.

### What each page gets

The addon injects two objects into each page before the page’s scripts run.

| In the page | Use it to |
| --- | --- |
| `window.godotHost.post(text)` | Send a string to the game. |
| `window.gdom.storage` | Save values to a file the game owns. See [Storage](docs/wiki/Storage.md). |
| `gdom:gamepad` events on `window` | Read gamepad buttons and sticks. See [Gamepad](docs/wiki/Gamepad.md). |

```js
await gdom.storage.set("settings", { volume: 0.8 });
const settings = await gdom.storage.get("settings");   // { volume: 0.8 }, or null if the key doesn’t exist
await gdom.storage.delete("settings");
```

Each storage method returns a promise and rejects with a `GdomError`, which has a `code` and a `message`.
[Errors](docs/wiki/Errors.md) lists the codes.

## Typed messages with UiRouter

`UiRouter` (C#) and `GodotBridge` (TypeScript) are optional. They use the same string channel. Each message is
a JSON object with this structure:

```json
{ "type": "settings.save", "payload": { "volume": 0.8 }, "id": "7" }
```

A message with an `id` is a request. The router sends the handler’s return value in a `reply` message with the
same `id`. A message without an `id` gets no reply.

```mermaid
sequenceDiagram
    participant Page as Page (GodotBridge)
    participant Game as Game (UiRouter)
    Page->>Game: { type: "app.info", id: "1" }
    Game-->>Page: { type: "reply", id: "1", payload: { version: "1.0" } }
    Game->>Page: { type: "level.finished", payload: { won: true } }
```

### Game side

Use the `GdomUi` node as `ui`. The settings example assumes your game defines `SaveRequest` and `Save`.

```csharp
var router = new UiRouter(ui);                              // GdomUi implements IUiHost
router.On("app.info", () => new { version = "1.0" });       // the return value is the reply
router.On<SaveRequest>("settings.save", r => Save(r));      // throw UiError to reply with an error
router.Emit("level.finished", new { won = true });          // an event the page did not ask for
```

The router writes property names in camelCase and omits null values. If you register a second handler for the
same type, `On` throws `ArgumentException`.

The page receives only the error text you choose. This table shows the reply’s `error` value for each failure:

| Failure in the game | `error` value in the reply |
| --- | --- |
| The handler throws `UiError("Disk full")` | `Disk full` |
| The handler throws a different exception | `Internal error.` |
| The router can’t deserialize the payload | `Invalid payload for '<type>'.` |
| A typed handler receives no payload | `'<type>' requires a payload.` |
| No handler is registered for the type | `Unknown message '<type>'.` |

To log these failures in the game, subscribe to `router.Diagnostic`. It reports full exceptions, unknown types,
and JSON the router can’t parse.

### Page side

Copy [bridge.ts](addons/gdom_ui/client/bridge.ts) next to your TypeScript module for this example.

```ts
import { GodotBridge } from "./bridge";

interface Requests {
  "app.info": { payload: void; reply: { version: string } };
}

interface Events {
  "level.finished": { won: boolean };
}

export const godot = new GodotBridge<Requests, Events>();
const info = await godot.request("app.info");
console.log(info.version);
const off = godot.on("level.finished", (result) => console.log(result.won));
```

- `request` returns a promise. If the request fails, the promise rejects with a `GdomError` that carries the
  game’s `code` and `message`. In C#, throw `new UiError(message, code)` to choose them.
- `on` returns a function. Call it to remove the listener.
- `GodotBridge` connects to the game on the first call, not on import, so you can import the module during
  prerender.
- If the page isn’t running in the game, the first call throws a `GdomError` with the code `host_unavailable`.
- The file also exports a typed `storage` object and the types for the `gdom:gamepad` event.

`bridge.ts` has no dependencies. You can also import it from the addon folder without copying it. If you do that
with Vite, add the addon path to `server.fs.allow`.

## Export your game

> [!WARNING]
> Build the front end first, then rebuild the C# project before exporting. Otherwise, players may get an older UI.

The Godot exporter doesn’t include raw web files, so `GdomUi.props` embeds every file in your content folder in
the game assembly when you build. `GdomUi` reads each file from the project folder first. If the file isn’t
there, `GdomUi` reads the embedded copy.

On Windows, your players need the WebView2 Runtime. If it isn’t installed, `IsSupported` is `false`, and the
addon writes an error with the download link. To remove that dependency,
[ship the runtime with your game](docs/wiki/Platform-Support.md#ship-the-runtime-with-your-game). The build
copies `WebView2Loader.dll` to the export for you.

## Tests

The release zip doesn’t include the tests, so clone the repository to run them. The router and storage files
don’t use Godot, so you only need the .NET SDK:

```sh
dotnet test addons/gdom_ui/tests
```

To test the web view, run the demo scene with the self-test argument:

```sh
godot --path . addons/gdom_ui/demo/GdomUiDemo.tscn -- --gdom-selftest
```

The self-test logs each step with a `[demo]` prefix and quits the game when it finishes.
[Demo and Tests](docs/wiki/Demo-and-Tests.md#web-view-self-test) lists the steps and the warnings to expect.

## TypeScript

The project’s web code is TypeScript. `addons/gdom_ui/bridge.js` and the demo’s `app.js` are generated files:
edit `client/host.ts` and `demo/src/app.ts`, then rebuild in the `web/` folder of a repository clone.

```sh
cd web
npm ci
npm run typecheck
npm run build
```

The repository commits the generated files, so the release zip works without Node. Your own pages can use
TypeScript or plain JavaScript.

## Documentation

The [docs/wiki](docs/wiki/Home.md) folder holds the full documentation. GitHub Actions publishes it to the
repository wiki.

| Page | Read it to |
| --- | --- |
| [Installation](docs/wiki/Installation.md) | Add the addon and check that it works |
| [Quick Start](docs/wiki/Quick-Start.md) | Get a page talking to C# |
| [How It Works](docs/wiki/How-It-Works.md) | Understand the web view, the `app://` address, and the message channel |
| [Showing and Hiding the UI](docs/wiki/Showing-and-Hiding.md) | Build a pause menu or a transparent page and manage input |
| [Messaging](docs/wiki/Messaging.md) | Send strings and JSON between the page and the game |
| [Typed Messages](docs/wiki/Typed-Messages.md) | Use `UiRouter` and `GodotBridge` |
| [Storage](docs/wiki/Storage.md) | Save values from the page to a file with `gdom.storage` |
| [Errors](docs/wiki/Errors.md) | Catch a `GdomError` and send your own error codes |
| [Gamepad](docs/wiki/Gamepad.md) | Read gamepad buttons and sticks in the page |
| [Pages and Navigation](docs/wiki/Pages-and-Navigation.md) | Organize files, load pages, and handle links |
| [Using a Framework](docs/wiki/Using-a-Framework.md) | Use Vite, React, Vue, Svelte, or another bundler |
| [Debugging](docs/wiki/Debugging.md) | Read console output and use the web inspector |
| [GdomUi Node](docs/wiki/GdomUi-Node.md) | Look up a property, method, or event |
| [UiRouter Reference](docs/wiki/UiRouter-Reference.md) | Look up the C# router types |
| [GodotBridge Reference](docs/wiki/GodotBridge-Reference.md) | Look up the TypeScript client |
| [Message Protocol](docs/wiki/Message-Protocol.md) | Write your own client for the router |
| [Platform Support](docs/wiki/Platform-Support.md) | Check your target platform |
| [Exporting](docs/wiki/Exporting.md) | Ship the game |
| [Security](docs/wiki/Security.md) | Learn what the page can and can’t reach |
| [Demo and Tests](docs/wiki/Demo-and-Tests.md) | Run the demo, the router tests, or the self-test |
| [Troubleshooting](docs/wiki/Troubleshooting.md) | Fix something that doesn’t work |
| [FAQ](docs/wiki/FAQ.md) | Get a short answer to a common question |

## Support gDOM

If gDOM helped you build a menu or HUD, you can buy me a coffee on Ko-fi. Your support pays for the time I spend
maintaining the addon and testing it on each platform.

[![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/H2H64LHFL)

## Credits

Pixel art for the transparent menu and social preview: <a href="https://www.magnific.com">designed by pikisuperstar - Magnific.com</a>.

## License

MIT. See [LICENSE](LICENSE). The copy of 7.css in the demo has a separate notice in
[docs/7.css.LICENSE](docs/7.css.LICENSE).
