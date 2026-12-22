# Using a Framework

gDOM serves static files. Any tool that builds to static files works: Vite, React, Vue, Svelte, Astro, plain
TypeScript, and others. This page shows the setup with Vite. Other bundlers follow the same steps with their own
option names.

For a complete, tested configuration, go to [React with Vite](#react-with-vite).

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

### Step 4: Run the game in its own window

Godot can run the game inside the editor, in the **Game** dock. The web view needs a native window, and the
embedded game doesn’t have one on every platform.

| Platform | Embedded game window |
| --- | --- |
| Windows | Works |
| macOS | The node creates no web view and the UI is off |
| Linux | The web view may not appear, or may not receive input |

On macOS and Linux, turn the embedded window off in one of these two ways:

- **For every project:** open **Editor Settings**, go to **Run > Window Placement**, and set
  **Game Embed Mode** to **Disabled**.
- **For this project:** leave **Game Embed Mode** on **Use Per-Project Configuration**, open the three-dot menu
  of the **Game** dock, and turn off **Embed Game on Next Play**.

If the game still runs embedded on macOS, the node raises no error. It writes a warning, creates no web view,
and the rest of the game runs. See [Platform Support](Platform-Support.md#the-embedded-game-window).

### Step 5: Build and run

1. Build the front end, for example with `npm run build` in `web/`.
2. Build the C# project.
3. Run the scene.

## Asset paths

The node serves the content folder at the root of `app://ui/`. Both kinds of asset path load:

- **Absolute paths**, the default of most bundlers. `/assets/index-abc123.js` resolves to
  `app://ui/assets/index-abc123.js`.
- **Relative paths**, such as `./assets/index-abc123.js`. With Vite, set `base: './'`. The build then works
  from any folder, not only from the root of the content folder.

Relative paths resolve against the address of the page. They break when the address has more than one
segment, such as `app://ui/settings/audio`. If you use relative paths, use a hash router, which keeps the
address at `index.html`.

Check the paths you wrote by hand too. An `index.html` with `href="/favicon.svg"` keeps the absolute path
after the build. Write `href="./favicon.svg"` to match a relative base.

## Client-side routing

Keep one `index.html` and make each screen a route. Both kinds of router work.

| Router | Address of a screen | From the game |
| --- | --- | --- |
| Hash router | `app://ui/index.html#/settings` | `Navigate("index.html#/settings")` changes only the fragment |
| History router | `app://ui/settings` | `Navigate("settings")` loads a new document |

**Use a hash router when the game changes screens.** A `Navigate` call that only changes the fragment stays in
the same document. The page doesn’t reload, the node keeps its queued messages, and `IsPageReady` stays `true`.

```csharp
ui.Navigate("index.html#/settings");
```

A history router works without extra setup, because the node serves the start page for a path that has no
file extension and matches no file. A `Navigate` call to such a path loads a new document: the app starts
again, and the node discards the messages still queued for the old page. Navigation inside the page, with
links and the router’s own functions, has no such cost.

Don’t build one HTML file for each screen, and don’t use a framework mode that renders pages on a server.
gDOM serves static files, and each new document restarts your JavaScript. See
[Pages and Navigation](Pages-and-Navigation.md#client-side-routers).

## The development loop

The web view shows only `app://` pages, so it can’t display a development server such as `http://localhost:5173`.
Hot module replacement inside the game is not available. Use one of these two loops instead.

### Loop 1: Rebuild and reload in the game

In the editor, the node reads each file from the project folder on each request. A new front-end build shows
up after a page reload. You don’t need to rebuild the C# project.

1. Run the bundler in watch mode, for example `npm run watch`.
2. Run your scene.
3. After a change, reload the page. Right-click the page and choose **Reload** (**Refresh** on Windows), or run
   the scene again.

The right-click menu needs `DeveloperTools` on and a debug build.

The watch command must not be your `build` script. A watch never ends, so a `build` script that watches
blocks every step that follows it. Keep one script for each job:

```json
"scripts": {
  "dev": "vite",
  "watch": "vite build --watch",
  "build": "tsc -b && vite build",
  "typecheck": "tsc -b"
}
```

| Script | Use it |
| --- | --- |
| `watch` | While you work with Godot. Leave it running and reload the page after a change. |
| `build` | Before you export. Build the C# project after it. |
| `dev` | To work on the layout in a normal browser. The page isn’t connected to the game there. |
| `typecheck` | To check the types without a build. |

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

An alias keeps the import short. Declare it once, in the `paths` of your `tsconfig`, with `/*` on both sides
and a path relative to the `tsconfig` file:

```json
"paths": {
  "@/*": ["./src/*"],
  "@client/*": ["../addons/gdom_ui/client/*"]
}
```

```ts
import { GodotBridge } from "@client/bridge";
```

Vite 8 reads these aliases with `resolve.tsconfigPaths: true`, so you don’t repeat them in `resolve.alias`.

Keep the `include` of the `tsconfig` on your own source. TypeScript follows the import and checks `bridge.ts`
without it. An `include` of the whole `addons` folder also checks the addon’s demo source.

`GodotBridge` connects to the game on its first call, not on import. A framework that prerenders pages on the
server can import the module without errors.

## React with Vite

A complete setup for React, Vite, and React Router. It applies each rule on this page: relative asset paths,
aliases in the `tsconfig`, one script for each job, and a hash router.

### Versions

| Package | Tested | Minimum | Reason |
| --- | --- | --- | --- |
| `vite` | 8.4.5 | 8.x | `resolve.tsconfigPaths` is built in. An older version needs `resolve.alias` or the `vite-tsconfig-paths` plugin. |
| `@vitejs/plugin-react` | 6.3.1, 6.4.0 | 6.x | Requires `vite` 8. |
| `typescript` | 6.0.3, 7.1.2 | 5.x | `paths` without `baseUrl`, and `moduleResolution: "bundler"`. |
| `react`, `react-dom` | 19.3.1 | 19.2.7 | Required by React Router 8. |
| `@types/react`, `@types/react-dom` | 19.3.4, 19.3.0 | 19.2.0 | Required by React Router 8. |
| `react-router` | 8.5.5 | 8.x | `createHashRouter` and `RouterProvider`. |
| Node.js | 22.23.5 | 22.22.0 | Required by React Router 8. Vite 8 alone accepts 20.19 or later. |

### Step 1: Create the project

Run these commands in the folder that holds `project.godot`:

```bash
npm create vite@latest web -- --template react-ts
cd web
npm install
npm install react-router
```

Then do the four steps of [Setup](#setup): the `.gdignore` in `web/`, `GdomUiContentDir`, `ContentRoot`, and
the game in its own window.

### Step 2: Declare the aliases

In `web/tsconfig.app.json`, add `paths` to `compilerOptions`. Leave `include` as `["src"]`.

```json
{
  "compilerOptions": {
    "paths": {
      "@/*": ["./src/*"],
      "@client/*": ["../addons/gdom_ui/client/*"]
    }
  },
  "include": ["src"]
}
```

### Step 3: Configure Vite

`web/vite.config.ts`:

```ts
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  base: './',
  plugins: [react()],
  resolve: {
    tsconfigPaths: true,
  },
  server: {
    fs: {
      allow: ['..'],
    },
  },
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    target: 'safari16',
  },
})
```

| Option | Effect |
| --- | --- |
| `base: './'` | Writes relative asset paths. See [Asset paths](#asset-paths). |
| `resolve.tsconfigPaths` | Reads the aliases from the `tsconfig`. |
| `server.fs.allow: ['..']` | Lets the development server serve `addons/`, which is outside `web/`. |
| `build.outDir`, `build.emptyOutDir` | Writes the build to `web/dist` and empties the folder first. |
| `build.target` | Optional. Sets the oldest engine the build supports. |

The page runs in the system’s WebKit on macOS and Linux, and in WebView2 on Windows. The oldest macOS version
you support sets the limit for `build.target`. `safari16` is an example, not a tested minimum. See
[Platform Support](Platform-Support.md).

In `web/index.html`, change `href="/favicon.svg"` to `href="./favicon.svg"`.

### Step 4: Set the scripts

In `web/package.json`:

```json
"scripts": {
  "dev": "vite",
  "watch": "vite build --watch",
  "build": "tsc -b && vite build",
  "typecheck": "tsc -b"
}
```

[The development loop](#the-development-loop) explains each script.

### Step 5: Create the bridge

`web/src/godot.ts`:

```ts
import { GodotBridge } from '@client/bridge'

interface Requests {
  'settings.load': { payload: void; reply: { volume: number } }
}

interface Events {
  'level.finished': { won: boolean }
}

export const godot = new GodotBridge<Requests, Events>()
```

Replace the two interfaces with your own messages. See [Typed Messages](Typed-Messages.md).

### Step 6: Add the routes

Use React Router in data mode, with a hash router. `web/src/router.tsx`:

```tsx
import { createHashRouter } from 'react-router'
import { MainMenu } from '@/routes/MainMenu'
import { RootLayout } from '@/routes/RootLayout'
import { RouteError } from '@/routes/RouteError'
import { Settings, loadSettings } from '@/routes/Settings'

export const router = createHashRouter([
  {
    path: '/',
    element: <RootLayout />,
    errorElement: <RouteError />,
    children: [
      { index: true, element: <MainMenu /> },
      { path: 'settings', element: <Settings />, loader: loadSettings },
    ],
  },
])
```

`web/src/main.tsx`:

```tsx
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { RouterProvider } from 'react-router'
import './index.css'
import { router } from '@/router'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <RouterProvider router={router} />
  </StrictMode>,
)
```

`RootLayout` renders an `<Outlet />`, and `MainMenu` is a normal component.

Don’t use React Router’s framework mode. It adds a build step and a server model that a single static
`index.html` doesn’t need.

### Step 7: Load game data in a route

A `loader` asks the game for data before the screen renders. `web/src/routes/Settings.tsx`:

```tsx
import { useLoaderData } from 'react-router'
import { godot } from '@/godot'

export function loadSettings() {
  return godot.request('settings.load')
}

export function Settings() {
  const settings = useLoaderData<typeof loadSettings>()
  return <p>Volume: {settings.volume}</p>
}
```

When the game rejects the request, the loader throws a `GdomError` and the router renders the `errorElement`.
`web/src/routes/RouteError.tsx`:

```tsx
import { useRouteError } from 'react-router'
import { GdomError } from '@client/bridge'

export function RouteError() {
  const error = useRouteError()
  if (error instanceof GdomError)
    return <p>The game answered with an error: {error.code}</p>
  return <p>Something went wrong.</p>
}
```

In a normal browser, the same loader throws a `GdomError` with the code `host_unavailable`. See
[Develop in a normal browser](#develop-in-a-normal-browser).

### Step 8: Change screens from the game

```csharp
ui.Navigate("index.html#/settings");
```

The call changes only the fragment. The page doesn’t reload, and the router shows the screen.

### Step 9: Run it

1. Run `npm run watch` in `web/`.
2. Build the C# project once.
3. Run the scene.
4. After a change, reload the page.

## Before you export

The C# build embeds the files that are in `web/dist` at that moment. Build in this order:

1. Build the front end.
2. Build the C# project.
3. Export the game.

If you skip step 2, the exported game contains the previous front-end build. See [Exporting](Exporting.md).
