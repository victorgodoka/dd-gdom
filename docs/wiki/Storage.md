# Storage

`gdom.storage` saves values from the page to a file on the player’s machine. The game writes the file, so the
values survive restarts on every platform, and the game can read the same values.

Use it for what the page owns: settings, the last screen the player opened, a draft the player typed. Keep save
games and other game state in your own C# code.

## Why not `localStorage`?

The web view provides `localStorage`, but each platform keeps it in a different place and clears it under
different rules. `gdom.storage` behaves the same way on macOS, Windows, and Linux, and it puts the data where
the game can reach it.

## The API

The addon injects `window.gdom` into each page. You don’t import anything to use it.

| Method | Does | Returns |
| --- | --- | --- |
| `gdom.storage.get(key)` | Reads a value | A promise for the value, or `null` if the key doesn’t exist |
| `gdom.storage.set(key, value)` | Saves a value | A promise that resolves when the game has saved it |
| `gdom.storage.delete(key)` | Removes a value | A promise that resolves when the game has removed it |

Each method returns a promise, because the call travels to the game and back. Use `await`.

```js
await gdom.storage.set("settings", { volume: 0.8, language: "pt-BR" });

const settings = await gdom.storage.get("settings");
console.log(settings.volume);   // 0.8

await gdom.storage.delete("settings");
console.log(await gdom.storage.get("settings"));   // null
```

### Keys

A key is a non-empty string. Use a prefix to group your keys, for example `settings.audio`.

### Values

`set` accepts a string, a number, a boolean, an array, an object, or `null`: anything `JSON.stringify` accepts.
The page converts the value to JSON text, and the game stores that text. `get` parses the text and returns the
value as you saved it.

| You save | You get back |
| --- | --- |
| `"hello"` | `"hello"` |
| `42` | `42` |
| `{ volume: 0.8 }` | `{ volume: 0.8 }` |
| `[1, 2, 3]` | `[1, 2, 3]` |
| A `Date` | A string. JSON has no date type. |

`set` rejects a value that has no JSON form: `undefined`, a function, a symbol, a `BigInt`, or an object that
refers to itself.

## Errors

Each method rejects with a `GdomError`. Read its `code` to decide what to do. [Errors](Errors.md) explains the
error type.

| Code | Method | Cause |
| --- | --- | --- |
| `invalid_key` | All | The key is not a string, or it is empty. |
| `invalid_value` | `set` | The value has no JSON form. |
| `corrupt_value` | `get` | The stored text is not valid JSON. This happens only if something else edited the file. |
| `storage_unavailable` | All | The game can’t read or write the file, or `get` found a damaged file. |
| `host_unavailable` | All | The page isn’t running in the game. Only the TypeScript wrapper reports this. |

```js
try {
  await gdom.storage.set("settings", settings);
} catch (error) {
  if (error.code === "storage_unavailable") showMessage("Your settings could not be saved.");
  else throw error;
}
```

## With TypeScript

[`bridge.ts`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/client/bridge.ts) exports a typed
`storage` object that forwards to `window.gdom.storage`. `get` takes the value’s type.

```ts
import { GdomError, storage } from "./bridge";

interface Settings {
  volume: number;
  language: string;
}

const settings = (await storage.get<Settings>("settings")) ?? { volume: 1, language: "en" };

try {
  await storage.set("settings", { ...settings, volume: 0.5 });
} catch (error) {
  if (error instanceof GdomError) console.error(error.code, error.message);
}
```

Outside the game, the wrapper’s methods reject with the code `host_unavailable`. `window.gdom` itself is
`undefined` there.

## From the game

The node exposes the same storage as `GdomUi.Storage`. The game and the page read and write the same values.

```csharp
public sealed record Settings(float Volume, string Language);
```

```csharp
var ui = GetNode<GdomUi>("GdomUi");

var settings = ui.Storage.Get<Settings>("settings");   // null if the page never saved it
ui.Storage.Set("settings", new Settings(0.5f, "en"));
ui.Storage.Delete("settings");
```

| Member | Does |
| --- | --- |
| `Get<T>(key)` | Reads a value and converts it from JSON |
| `Set<T>(key, value)` | Converts a value to JSON and saves it |
| `Delete(key)` | Removes a value. Returns `true` if the key existed. |
| `Keys` | The keys that have a value |
| `GetJson(key)`, `SetJson(key, json)` | Read and write the stored JSON text directly |
| `FilePath` | The absolute path of the file |

Property names are camelCase in the file, so the C# property `Volume` and the page’s `volume` are the same
field. The C# methods throw `UiError` with the same codes the page receives.

The storage doesn’t notify the page when the game changes a value. Send a message, and let the page read the
value again.

## Where the file is

The `StoragePath` property of the node names the file. The default is `user://gdom_storage.json`, in your
game’s user data folder.

To use another file, set the property in the Inspector. The node reads it the first time the storage is used.

The file is a JSON object. Each value is the JSON text of what you saved:

```json
{ "settings": "{\"volume\":0.8,\"language\":\"pt-BR\"}", "demo.pingText": "\"Hello, Godot!\"" }
```

## A damaged file

If the file isn’t valid JSON, for example after a hand edit, `get` rejects with `storage_unavailable`. The
storage repairs itself on the next `set` or `delete`: the game renames the damaged file to
`gdom_storage.json.damaged` and starts an empty one. The earlier values stay in the `.damaged` file, and the
storage no longer returns them.

To recover in the page, save a default when a read fails:

```js
async function loadSettings() {
  try {
    return (await gdom.storage.get("settings")) ?? defaults;
  } catch (error) {
    if (error.code !== "storage_unavailable") throw error;
    await gdom.storage.set("settings", defaults);
    return defaults;
  }
}
```

The game writes each change to a temporary file, flushes it to the disk, and renames it over the real file. A
crash or a power cut during a save leaves the old file or the new one.

## Limits

- **Size.** The game reads the whole file once and rewrites it on each `set` and `delete`. This suits settings
  and small records. Don’t store large data, and don’t call `set` on each frame.
- **One file for each node.** Two `GdomUi` nodes with the same `StoragePath` each keep their own copy in memory
  and overwrite each other. Use one node, or give each node its own file.
- **No encryption.** The file is plain text on the player’s machine. The player can read and edit it. Don’t
  store secrets, and validate what you read.
- **Unsupported platforms.** Without a web view, no page runs, so the page API isn’t available. `GdomUi.Storage`
  still works from C#.
