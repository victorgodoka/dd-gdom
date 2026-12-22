# Demo and Tests

The repository contains a demo scene, a set of router tests, and a self-test for the web view.

## The demo

The demo recreates a Windows 7-style desktop with [7.css](https://khang-nd.github.io/7.css/). It shows each
feature of the addon in one scene.

![GdomUi demo with the message log and system statistics](https://raw.githubusercontent.com/victorgodoka/dd-gdom/main/docs/demo.png)

### Run it

1. Download `gDOM.zip` from the [latest release](https://github.com/victorgodoka/dd-gdom/releases/latest) and
   extract it.
2. Open the extracted `gDOM` folder in Godot and build the C# project.
3. Press **F5**. The demo is the main scene.

If you copied `demo/` into your own project, open `addons/gdom_ui/demo/GdomUiDemo.tscn` and press **F6**.

If you can’t see the demo or click it, read [Troubleshooting](Troubleshooting.md#the-web-view-doesnt-appear-in-the-editor).

### Try each feature

| Do this | It shows |
| --- | --- |
| Read the status bar of the **GdomUi Demo** window | A request with a reply. The page asks for the engine version on load. |
| Click **Send ping** | A typed request. The game echoes your text and adds the frame number. The page also saves your text with `gdom.storage`. |
| Close the game and run it again | Storage. The text you sent last is back in the field. |
| Click the **Computer** icon | An event. The game sends the frame rate and memory use once a second. |
| Press a gamepad button with the **System** window open | Gamepad forwarding. The window shows the last button or axis. |
| Click **Go to the game** | `HideUi()`. The page disappears, and the Godot scene behind it takes the input. |
| Click **Back to Windows 7** in the Godot scene | `ShowUi()`. The page returns in the state you left it. |
| Drag a window, open the start menu | Plain HTML, CSS, and JavaScript. None of it involves the game. |

### Read the code

| File | Contains |
| --- | --- |
| [`GdomUiDemo.cs`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/demo/GdomUiDemo.cs) | The game side: a `UiRouter`, five handlers, and a timer that emits an event |
| [`GdomUiDemo.tscn`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/demo/GdomUiDemo.tscn) | The scene: a `GdomUi` node with a custom `ContentRoot`, and the Godot controls behind the page |
| [`www/index.html`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/demo/www/index.html) | The page |
| [`src/app.ts`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/demo/src/app.ts) | The page side, in TypeScript: a `GodotBridge` with typed requests and events, the storage, and the gamepad event |
| [`www/app.js`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/demo/www/app.js) | The generated script the page loads. Don’t edit it. |

The demo keeps its pages in `addons/gdom_ui/demo/www`, not in `res://ui`. The repository’s `.csproj` sets
`GdomUiContentDir` to that folder, and the node’s `ContentRoot` points to it.

## Unit tests

The release zip doesn’t include the tests. Clone the [repository](https://github.com/victorgodoka/dd-gdom) to
run them. The router and storage files don’t use Godot, so the tests run with only the .NET SDK:

```sh
dotnet test addons/gdom_ui/tests
```

The router tests cover replies, typed payloads, messages without an id, each error text and code, malformed
JSON, and events. The storage tests cover saved values, missing keys, damaged files, and the calls the page
makes. Read
[`UiRouterTests.cs`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/tests/UiRouterTests.cs)
and [`UiStorageTests.cs`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/tests/UiStorageTests.cs)
for short, working examples.

GitHub Actions runs these tests on each push to `main` and on each pull request. A second job checks the
TypeScript. See [TypeScript sources](#typescript-sources).

## Web view self-test

The self-test drives the demo without input and then quits. Use it to check the addon on a new machine or a new
platform.

```sh
godot --path . addons/gdom_ui/demo/GdomUiDemo.tscn -- --gdom-selftest
```

Replace `godot` with the path to your Godot .NET executable. Build the C# project first. The self-test works
from the release zip, because the zip includes the demo.

### What it does

The self-test logs each step with a `[demo]` prefix.

1. It exchanges messages with the page.
2. It navigates to the page with a different query string.
3. It reloads the page.
4. It navigates to a fragment on the same page.
5. It tries a blocked URL.
6. It hides the web view and shows it again.
7. It removes the node from the tree, adds it again, and waits for the page.
8. It quits the game.

Before these steps, the page checks the `app://` address from the inside. It fetches a stylesheet, requests a
file that doesn’t exist, and requests a path outside the content folder. It also saves, reads, and deletes a
value in the storage, and it triggers one storage error and one router error to check their codes.

### Read the result

A successful run ends with this line:

```
[demo] selftest done
```

Along the way, these lines show the main checks:

| Output line | Meaning |
| --- | --- |
| `[web] selftest console ok` | Console forwarding works. |
| `[demo] page → selftest: {…}` | The page’s report. `fetchStatus` is `200`, and `missingStatus` and `traversalStatus` are `404`. `storageValue` is the saved object, `storageAfterDelete` is `null`, `storageErrorCode` is `invalid_key`, and `requestErrorCode` is `unknown_message`. |
| `[web] selftest gamepad {…}` | The page received a gamepad button that the game simulated. |
| `[demo] page → received: after_navigate` | A message posted during a navigation reached the new page. |
| `[demo] hidden: visible=False` | `HideUi()` worked. |
| `[demo] shown: visible=True` | `ShowUi()` worked. |
| `[demo] re-entered the tree: supported=True` | A second web view started in the same run. |

Three warnings in the output are expected. Two `not found` warnings come from the missing file and from the
path outside the content folder. `No handler for 'selftest.unknown'` comes from the router error check.

If the run stops before `selftest done`, the last `[demo]` line names the step that worked last.

## TypeScript sources

The project’s web code is TypeScript. Two JavaScript files in the addon are generated from it:

| Source | Generated file | Used as |
| --- | --- | --- |
| `addons/gdom_ui/client/host.ts` | `addons/gdom_ui/bridge.js` | The script the game injects into each page |
| `addons/gdom_ui/demo/src/app.ts` | `addons/gdom_ui/demo/www/app.js` | The demo page’s script |

The repository commits the generated files, so the release zip works without Node. Don’t edit them. Edit the
source, then rebuild in the `web/` folder of a repository clone. You need Node.js 20 or later.

```sh
cd web
npm ci
npm run typecheck
npm run build
```

Then build the C# project, because the game embeds `bridge.js`.

GitHub Actions runs the same commands and fails if a generated file differs from its source.

## API documentation

The source code carries its own reference documentation. Two tools turn it into HTML. Both need a clone of the
repository.

| Code | Comment format | Tool | Output folder |
| --- | --- | --- | --- |
| C# (`addons/gdom_ui/**/*.cs`) | XML documentation comments | [Doxygen](https://www.doxygen.nl/) | `docs/api/csharp` |
| TypeScript (`addons/gdom_ui/client/bridge.ts`) | TSDoc comments | [TypeDoc](https://typedoc.org/) | `docs/api/typescript` |

Generate the C# reference with the `Doxyfile` in the repository root:

```sh
doxygen
```

Generate the TypeScript reference in the `web/` folder, after `npm ci`:

```sh
cd web
npm run docs
```

Git ignores the `docs/api` folder. The addon has no GDScript files.
