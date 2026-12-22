# Installation

You need **Godot 4 .NET** with **C# 12** (.NET 8 or later). See [Platform Support](Platform-Support.md) for the
tested versions.

## Add the addon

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
7. Build the C# project, so Godot knows the `GdomUi` node type.

Next: [Quick Start](Quick-Start.md).

## What the import changes

[`GdomUi.props`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/GdomUi.props) does three things:

- It embeds `bridge.js` and your web files in the game assembly.
- It enables `AllowUnsafeBlocks`.
- It references `Microsoft.Web.WebView2` for Windows builds.

The addon uses nullable annotations, which is why you enable them in the project file.

## Use a framework build folder

Follow these steps if your pages come from a bundler and land in a folder such as `web/dist`.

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
