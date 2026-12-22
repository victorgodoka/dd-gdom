# Using a Framework

gDOM serves static files. Any tool that builds to static files works: Vite, React, Vue, Svelte, Astro, plain
TypeScript, and others. This page shows the setup with Vite. Other bundlers follow the same steps with their own
option names.

## The layout

Keep the front-end source in its own folder and let the bundler write its output inside it.

```
your-game/
├── project.godot
├── YourGame.csproj
├── addons/gdom_ui/
└── web/
    ├── .gdignore          ← keeps Godot out of the whole folder
    ├── package.json
    ├── src/
    └── dist/              ← the bundler’s output; gDOM serves this
```

## Setup

### Step 1: Hide the folder from Godot

Put an empty `.gdignore` file in `web/`.

Put it in `web/`, not in `web/dist`. Bundlers such as Vite empty the output folder on each build, which would
delete the file. A `.gdignore` in `web/` also keeps Godot out of `node_modules`.

### Step 2: Point the build at the output folder

Set `GdomUiContentDir` **above** the import in your `.csproj`:

```xml
<PropertyGroup>
  <GdomUiContentDir>web/dist</GdomUiContentDir>
</PropertyGroup>
<Import Project="addons/gdom_ui/GdomUi.props" />
```

### Step 3: Point the node at the output folder

1. Select the `GdomUi` node.
2. Set `ContentRoot` to `res://web/dist` in the Inspector.
3. Set `StartPage` if your entry file isn’t `index.html`.

### Step 4: Build and run

1. Build the front end, for example with `npm run build` in `web/`.
2. Build the C# project.
3. Run the scene.

## Asset paths

The node serves the content folder at the root of `app://ui/`. A bundler’s default absolute paths, such as
`/assets/index-abc123.js`, resolve to `app://ui/assets/index-abc123.js` and load. You don’t need to change the
bundler’s base path.

## Client-side routing

If a path has no file extension and no file matches it, the node serves the start page. Routers that use the
History API, such as React Router and Vue Router, work without extra setup. See
[Pages and Navigation](Pages-and-Navigation.md#client-side-routers).

## The development loop

The web view shows only `app://` pages, so it can’t display a development server such as `http://localhost:5173`.
Hot module replacement inside the game is not available. Use one of these two loops instead.

### Loop 1: Rebuild and reload in the game

In the editor, the node reads each file from the project folder on each request. A new front-end build shows
up after a page reload. You don’t need to rebuild the C# project.

1. Run the bundler in watch mode, for example `npx vite build --watch`.
2. Run your scene.
3. After a change, reload the page. Right-click the page and choose **Reload** (**Refresh** on Windows), or run
   the scene again.

The right-click menu needs `DeveloperTools` on and a debug build.

### Loop 2: Develop in a normal browser

Run the development server and open the page in your browser, with hot module replacement. The page isn’t
connected to the game there, so give it a stand-in.

## Develop in a normal browser

`window.godotHost` exists only inside the game. Two approaches keep the page working outside it.

With the raw channel, fall back to a stub, as the demo does:

```js
const host = window.godotHost ?? { post: (text) => console.log("(no Godot)", text) };
host.post("start-game");
```

With `GodotBridge`, the first call throws a `GdomError` with the code `host_unavailable` outside the game.
Check before you call:

```ts
const inGame = typeof window.godotHost?.post === "function";

const info = inGame ? await godot.request("app.info") : { version: "dev" };
```

## Import the bridge

[`bridge.ts`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/client/bridge.ts) has no
dependencies. Choose one way to use it:

- **Copy it** into your front-end source. This is the simplest way. Copy it again when you update the addon.
- **Import it from the addon folder**, for example `import { GodotBridge } from "../../addons/gdom_ui/client/bridge"`.
  With Vite, add the addon path to `server.fs.allow`, or the development server refuses to serve a file outside
  the project root.

`GodotBridge` connects to the game on its first call, not on import. A framework that prerenders pages on the
server can import the module without errors.

## Before you export

The C# build embeds the files that are in `web/dist` at that moment. Build in this order:

1. Build the front end.
2. Build the C# project.
3. Export the game.

If you skip step 2, the exported game contains the previous front-end build. See [Exporting](Exporting.md).
