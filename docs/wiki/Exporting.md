# Exporting

> **Warning:** Build the front end first, then build the C# project, then export. Otherwise, players may get an
> older UI.

## Export checklist

1. Build your front end, if you use a bundler.
2. Build the C# project.
3. Export the game from Godot.
4. Run the exported game on a machine that doesn’t have your project folder.
5. Check that the page loads and that the Godot log has no `not found` warning.

Step 4 matters. On your own machine, a problem with the embedded files can stay hidden.

## How your pages reach the exported game

The Godot exporter doesn’t pack raw `.html`, `.css`, and `.js` files, and the `.gdignore` file hides the content
folder from it. The addon uses the C# build instead.

```mermaid
flowchart LR
    Files["Content folder (ui/)"] -- "C# build embeds" --> Assembly["Game assembly (.dll)"]
    Assembly -- "Godot export packs" --> Export["Exported game"]
    Export -- "GdomUi reads" --> Page["Your page"]
```

1. When you build the C# project, `GdomUi.props` embeds each file of the content folder in the game assembly.
2. Godot exports the assembly with the game.
3. At run time, the node looks for each file in the project folder first. In an exported game the file isn’t
   there, so the node reads the embedded copy.

Two consequences follow:

- **The embedded files are a snapshot.** They are the files that existed when you last built the C# project.
  Edit a page, export without building, and the game ships the old page.
- **In the editor, you see the live files.** The node finds them in the project folder. A page that works in the
  editor proves nothing about the embedded copy.

## The content folder setting

The build embeds the folder named by `GdomUiContentDir`, which defaults to `ui`. The node reads the folder named
by `ContentRoot`, which defaults to `res://ui`. The two must name the same folder.

| `GdomUiContentDir` in `.csproj` | `ContentRoot` on the node |
| --- | --- |
| `ui` (default) | `res://ui` (default) |
| `web/dist` | `res://web/dist` |

If they differ, the editor works and the exported game returns a 404 for each file.

The build embeds each file in the folder and its subfolders, except `.gdignore`. Keep source files, notes, and
unused assets out of the content folder, or they ship in your game.

The build doesn’t embed [mounted folders](Pages-and-Navigation.md#mounted-folders). The node reads them from
disk only. In an exported game, a `res://` folder holds only the files the Godot export packed, so mount a
`user://` folder or an absolute path for files the game creates at run time.

## Release builds

- Release builds disable the web inspector, whatever the value of `DeveloperTools`.
- Console forwarding stays on. Your page’s `console.error` calls and uncaught errors appear in the game’s log.

## Windows

- Your players need the WebView2 Runtime. Windows 11 and current Windows 10 installations include it.
- If it isn’t installed, the addon writes an error with the download link, and the game runs without the web
  view. See [Platform Support](Platform-Support.md#when-the-webview2-runtime-is-missing).
- For players on older systems, link to the runtime’s download page on your store page, ship Microsoft’s
  installer with your game, or
  [ship the runtime itself](Platform-Support.md#ship-the-runtime-with-your-game).
- The build copies `WebView2Loader.dll` to `runtimes/win-x64/native` and `runtimes/win-arm64/native` in the
  export’s data folder. Keep that folder next to the executable. If the file is missing, the node writes an error
  that names the folder, and `IsSupported` is `false`.
- The backend loads `WebView2Loader.dll` from `runtimes/win-x64/native` or `runtimes/win-arm64/native`, next to
  the game assembly. The build copies it there. After you export, check that the folder is in the exported
  game’s data folder.

## macOS

Your players install nothing. The web view is part of macOS.

## Linux

Your players need `libgtk-3` and `libwebkit2gtk-4.1`, and an X11 session. List these requirements on your store
page. The Linux backend is untested: see [Platform Support](Platform-Support.md#linux).

## Unsupported targets

On Android, iOS, and web exports, the node shows nothing. Give these targets an alternative UI, or don’t export
to them. See [Platform Support](Platform-Support.md#unsupported-platforms).

## Problems after export

| Symptom | Cause | Fix |
| --- | --- | --- |
| The page is an old version | You exported without building the C# project | Build the front end, build C#, export again |
| Each file returns a 404 | `GdomUiContentDir` and `ContentRoot` name different folders | Make them match |
| One file returns a 404 | The file name’s case differs from the link | Match the case exactly. Embedded names are case-sensitive. |
| No page on Windows | The WebView2 Runtime is missing | Install the runtime, or ship it with your game |
| `WebView2Loader.dll is missing` on Windows | The export’s data folder is incomplete | Build the C# project, export again, and ship the whole data folder |
