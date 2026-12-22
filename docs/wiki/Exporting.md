# Exporting

> **Warning:** Build the front end first, then rebuild the C# project before exporting. Otherwise, players may get an older UI.

## Export checklist

1. Build your front end, if you use a bundler.
2. Build the C# project.
3. Export the game from Godot.
4. Run the exported game and check that the page loads.

## How your pages reach the exported game

The Godot exporter doesn’t include raw web files, so `GdomUi.props` embeds every file in your content folder in
the game assembly when you build. `GdomUi` reads each file from the project folder first. If the file isn’t
there, `GdomUi` reads the embedded copy.

The content folder is `ui/` unless you set `GdomUiContentDir`. See [Installation](Installation.md).

## Release builds

Release builds disable the web inspector, whatever the value of `DeveloperTools`.

## Windows

Your players need the WebView2 Runtime. Windows 11 and current Windows 10 installations include it. If it isn’t
installed, the addon writes an error with the download link, and the game runs without the web view.

`GdomUi.props` copies `WebView2Loader.dll` for x64 and ARM64 into the build output.

## Linux

Your players need `libgtk-3` and `libwebkit2gtk-4.1`, and an X11 session. See
[Platform Support](Platform-Support.md).
