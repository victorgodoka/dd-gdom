# Pages and Navigation

This page covers where your files go, how the page addresses them, how to serve files the game creates, how
to move between pages, and what happens to links.

## The content folder

The node serves your pages from one folder, set by the `ContentRoot` property. The default is `res://ui`.

```
res://ui/
├── .gdignore
├── index.html
├── settings.html
├── css/
│   └── menu.css
├── js/
│   └── menu.js
└── img/
    └── logo.png
```

The empty `.gdignore` file keeps Godot from importing the web files as game assets.

The node serves files only from this folder and from the folders you mount. A request for a path outside them
returns a 404. See [Mounted folders](#mounted-folders).

## Addresses

The node serves the content folder at `app://ui/`. The file `res://ui/css/menu.css` has the address
`app://ui/css/menu.css`.

All the usual ways to reference a file work:

```html
<link rel="stylesheet" href="css/menu.css">        <!-- relative -->
<link rel="stylesheet" href="/css/menu.css">       <!-- from the content folder -->
<script type="module" src="js/menu.js"></script>   <!-- ES modules -->
<img src="img/logo.png" alt="">
```

```js
const data = await fetch("data/items.json").then((response) => response.json());
```

A path that starts with `/` starts at the content folder, not at your project root.

## File types

The node sets the content type from the file extension.

| Extensions | Content type |
| --- | --- |
| `.html`, `.htm` | `text/html` |
| `.js`, `.mjs` | `text/javascript` |
| `.css` | `text/css` |
| `.json`, `.map` | `application/json` |
| `.txt` | `text/plain` |
| `.svg`, `.png`, `.jpg`, `.jpeg`, `.gif`, `.webp`, `.avif`, `.ico` | The matching image type |
| `.woff`, `.woff2`, `.ttf`, `.otf` | The matching font type |
| `.mp3`, `.ogg`, `.wav` | The matching audio type |
| `.mp4`, `.webm` | The matching video type |
| `.wasm` | `application/wasm` |
| Any other extension | `application/octet-stream` |

The node serves text files as UTF-8. Save your files in that encoding.

The web view doesn’t cache your files: the node answers each request with `Cache-Control: no-store`. After you
edit a file, a reload shows the new version.

## The start page

The `StartPage` property names the first page, relative to `ContentRoot`. The default is `index.html`.

The value can include a query string or a fragment, for example `index.html?mode=debug`. To choose the start
page from code, set the property before the node enters the tree:

```csharp
public override void _EnterTree()
{
    GetNode<GdomUi>("GdomUi").StartPage = "index.html?mode=debug";
}
```

A parent’s `_EnterTree` runs before its children enter the tree, so this code runs in time.

## Move between pages

### From the game

`Navigate` loads another page from the content folder:

```csharp
ui.Navigate("settings.html");
ui.Navigate("shop.html?tab=weapons");
ui.Navigate("help.html#controls");
```

When you navigate to a different page:

1. The node discards the messages still queued for the old page.
2. `IsPageReady` becomes `false`.
3. The new page loads.
4. The node raises `PageReady`.

Messages you post after the `Navigate` call go to the new page.

A call that only changes the fragment of the current page, such as `help.html#controls` to `help.html#audio`,
doesn’t load a new document. The page stays ready, and the node raises no `PageReady`.

If you call `Navigate` before the node enters the tree, the node loads that page instead of `StartPage`.

### From the page

Normal links and `location` changes work for pages in the content folder:

```html
<a href="settings.html">Settings</a>
```

```js
location.href = "settings.html";
```

The node tracks these navigations too. It queues the messages you post until the new page is ready, then raises
`PageReady`.

### Each page starts fresh

A new page is a new document. JavaScript variables don’t carry over. Three patterns handle this:

- **One page, many screens.** Keep one HTML page and switch screens with JavaScript. This is the simplest
  model, and what frameworks do.
- **Ask on load.** Each page asks the game for the state it needs when it loads, as the
  [Quick Start](Quick-Start.md) page does.
- **Send on ready.** The game posts the state in a `PageReady` handler.

  ```csharp
  ui.PageReady += () => ui.Post(CurrentStateAsJson());
  ```

## Client-side routers

If a path has no file extension and no file matches it, the node serves the start page. A request for
`app://ui/settings/audio` returns `index.html`, and your client-side router reads the path and shows the right
screen. React Router, Vue Router, and similar libraries work without extra setup.

A hash router keeps the screen in the fragment, as in `index.html#/settings`. Use one when the game changes
screens: `Navigate("index.html#/settings")` changes only the fragment, so the page doesn’t reload. See
[Using a Framework](Using-a-Framework.md#client-side-routing).

A path with an extension, such as `missing.png`, gets no such treatment. It returns a 404.

## Missing files

When a file is missing, the node returns a 404 response and writes a warning to the Godot output:

```
GdomUi: /img/missing.png not found in res://ui.
```

For a path under a mounted prefix, the warning names the mounted folder.

Watch the output while you develop. A broken image or a missing script shows up there.

## Mounted folders

The content folder holds the files you ship. A mounted folder holds files the game creates or downloads while
it runs, such as save thumbnails, downloaded data, or mods. `Mount` serves such a folder under a prefix of
`app://ui/`:

```csharp
ui.Mount("data", "user://downloads");
```

| File on disk | Address in the page |
| --- | --- |
| `user://downloads/cards.json` | `app://ui/data/cards.json` |
| `user://downloads/art/cover.png` | `app://ui/data/art/cover.png` |

The page reads the files as it reads its own:

```js
const cards = await fetch("/data/cards.json").then((response) => response.json());
```

```html
<img src="/data/art/cover.png" alt="">
```

The folder can be a `user://` path, a `res://` path, or an absolute path. The prefix is one path segment:
`data` works, and `data/cards` throws `ArgumentException`. You can call `Mount` before the node enters the tree,
and at any time after. `Unmount("data")` stops serving the folder.

### Send a notice, not the file

`Post` delivers a message as a string inside a script, which is slow for a large or binary file. Write the file
to a mounted folder instead, and post a short message that tells the page to fetch it:

```csharp
ui.Post(JsonSerializer.Serialize(new { type = "cards.changed" }));
```

The node reads the file from disk on each request, so the page gets the current version without a reload.

A request that arrives while the game writes a file gets what is on disk at that moment. Write to a temporary
file and rename it over the final one, then post the notice.

### How a mounted folder differs from the content folder

| | Content folder | Mounted folder |
| --- | --- | --- |
| Source | The project folder, then the game assembly | The disk only |
| Missing path without an extension | Serves the start page | Returns a 404 |
| Symbolic links and junctions | Followed | Not followed: returns a 404 |
| Pages of other origins | Can read the files on macOS and Windows | Can’t read the files |

- A mounted prefix hides a folder of the same name in the content folder for as long as it is mounted.
- Calling `Mount` again with the same prefix replaces the folder. One call can switch a save slot or a
  language.
- The node reads the whole file into memory for each request and doesn’t answer range requests. Keep mounted
  files small. A long audio or video file may not seek.
- The folder itself can be a symbolic link. Only links inside it are refused.
- A file that exists and can’t be read returns a 500, and the node writes the reason to the Godot output.

Any script in the page can read each file in a mounted folder. Mount the one folder the page needs, not all of
`user://`. See [Security](Security.md#mount-only-what-the-page-needs).

## External links

The web view shows only `app://` pages. The node decides what happens to each other navigation by its scheme:

| The page navigates to | Result |
| --- | --- |
| An `app://` address | Loads in the web view |
| An `http://` or `https://` address | Opens in the player’s default browser |
| A `mailto:` address | Opens in the player’s default mail application |
| Any other scheme, such as `file:` or `ftp:` | Blocked |

The web view never opens a second window. A link with `target="_blank"` to a web or mail address opens in the
player’s default application. A `target="_blank"` link to an `app://` page does nothing, so link to your own
pages without `target`.

This rule covers navigation. It doesn’t filter the requests a page makes with `fetch`, `<img>`, or `<script>`.
See [Security](Security.md).
