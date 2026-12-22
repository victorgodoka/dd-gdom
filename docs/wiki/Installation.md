# Installation

## Before you start

You need:

- **Godot 4 .NET**, the edition with C# support. The standard edition can’t run the addon.
- **The .NET SDK**, version 8 or later. The addon uses C# 12.
- **A C# project.** If your project has no `.csproj` file yet, create one C# script in Godot. Godot then
  generates the `.csproj` and `.sln` files.

The tested combination is Godot 4.8 and .NET 10. See [Platform Support](Platform-Support.md) for the operating
system requirements.

## Step 1: Copy the addon

1. Download `gDOM.zip` from the [latest release](https://github.com/victorgodoka/dd-gdom/releases/latest) and
   extract it.
2. Copy the folder `addons/gdom_ui/` from the extracted `gDOM` folder into your project, at the same path:
   `res://addons/gdom_ui/`.
3. Delete `addons/gdom_ui/demo/` if you don’t plan to use the demo.

The release zip is the full Godot project of the addon, with the demo. It leaves out the tests and the
documentation sources.

You don’t enable anything in **Project Settings → Plugins**. The addon is a set of C# files, and your project
compiles them with your own scripts.

## Step 2: Edit your project file

1. Open your game’s `.csproj` file in a text editor. The file is in the project root.
2. Add `<Nullable>enable</Nullable>` to the existing `<PropertyGroup>`, unless it’s already there.
3. Add the import line before `</Project>`.

The finished file looks like this. Your SDK version and target framework may differ.

```xml
<Project Sdk="Godot.NET.Sdk/4.8.0">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <Import Project="addons/gdom_ui/GdomUi.props" />
</Project>
```

## Step 3: Create the content folder

1. Create the folder `res://ui/`.
2. Put an empty file named `.gdignore` inside it.

The `.gdignore` file tells Godot to skip the folder. Without it, Godot imports your web images as textures and
reports errors for files it doesn’t understand.

## Step 4: Build and check

1. Build the C# project. In the Godot editor, click the **Build** button (the hammer icon) at the top right.
2. Open the **Add Child Node** dialog and search for `GdomUi`.

Done when: the dialog lists `GdomUi`. If it doesn’t, the build failed. Read the errors in the **MSBuild** panel
at the bottom of the editor, then see [Troubleshooting](Troubleshooting.md).

Next: [Quick Start](Quick-Start.md).

## What the import changes

[`GdomUi.props`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/GdomUi.props) changes your
build in four ways:

| Change | Reason |
| --- | --- |
| Embeds `bridge.js` in the game assembly | The node injects this script into each page. |
| Embeds each file of your content folder in the game assembly | Exported games read the pages from there. See [Exporting](Exporting.md). |
| Enables `AllowUnsafeBlocks` | The macOS and Linux backends call native libraries through pointers. |
| References the `Microsoft.Web.WebView2` package and copies `WebView2Loader.dll` | Windows builds need them. The package is added only when the target platform is Windows. |

The import also keeps the addon’s own tests out of your game’s build.

The addon uses nullable annotations, which is why you enable `Nullable` in the project file.

## Use a different content folder

The default content folder is `ui/`. To use another folder, change two settings. They must point to the same
place.

1. Set `GdomUiContentDir` **above** the import in your `.csproj`. The path is relative to the project root.

   ```xml
   <PropertyGroup>
     <GdomUiContentDir>web/dist</GdomUiContentDir>
   </PropertyGroup>
   <Import Project="addons/gdom_ui/GdomUi.props" />
   ```

2. Set the node’s `ContentRoot` to the same folder as a `res://` path, here `res://web/dist`.

If the two settings differ, the pages load in the editor but the exported game can’t find them.

For bundlers such as Vite, read [Using a Framework](Using-a-Framework.md).

## Update the addon

1. Download `gDOM.zip` from the [latest release](https://github.com/victorgodoka/dd-gdom/releases/latest).
2. Delete `res://addons/gdom_ui/` from your project.
3. Copy the new `addons/gdom_ui/` folder to the same path.
4. Build the C# project.

Your pages and your `.csproj` changes stay as they are.

## Remove the addon

1. Delete the `GdomUi` nodes from your scenes and the code that uses them.
2. Remove the `<Import Project="addons/gdom_ui/GdomUi.props" />` line from your `.csproj`.
3. Delete `res://addons/gdom_ui/`.
4. Build the C# project.
