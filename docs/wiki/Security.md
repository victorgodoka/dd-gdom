# Security

This page describes what your page can reach, what the addon blocks, and what stays your job.

## The model in one paragraph

Your page is part of your game. It runs your own HTML and JavaScript from your own files. The page can’t call
Godot or C# directly. Its only way into the game is the message channel, and the game decides what each message
does.

## What the addon restricts

| Area | Restriction |
| --- | --- |
| Pages | The web view displays only `app://` pages. It can’t be navigated to a website. |
| Links | `http`, `https`, and `mailto` links open in the player’s default application. Other schemes are blocked. |
| Files | The node serves only files inside the content folder and the folders you mount. A path with `..` returns a 404. |
| Mounted folders | The page can only read them. The node doesn’t follow a symbolic link or a junction inside one, and a page of another origin can’t read their files. |
| Messages | On Windows, the node accepts messages only from `app://` pages. |
| Errors | The page sees only the text and the code of a `UiError`. Other exceptions become `Internal error.` |
| Storage | The page reads and writes only the keys of one file, named by `StoragePath`. It can’t choose a path. |
| Inspector | Release builds disable the web inspector. |

## What the addon doesn’t restrict

- **Network requests from the page.** The navigation rule doesn’t cover `fetch`, `<img>`, `<script>`, or
  `<link>`. A page can load a resource from a website, as any web page can.
- **What your handlers do.** The addon delivers each message. Your code decides what a message may do.
- **What the page stores.** Any script in the page can read, change, and delete each storage key. The addon
  sets no size limit.
- **What the page reads in a mounted folder.** Any script in the page can read each file in a folder you mount.

## Your responsibilities

### Treat messages as input

Validate each message in the game, as you would validate player input. Check ranges, lengths, and allowed
values before you act.

```csharp
router.On<VolumeRequest>("settings.volume", request =>
{
    if (request.Volume is < 0 or > 1)
        throw new UiError("Volume must be between 0 and 1.");
    // …
    return null;
});
```

Don’t build a handler that runs what the page names, such as a file path to read, a scene path to load, or a
method name to call. Offer a fixed set of actions instead.

### Keep third-party code out of the page

A script the page loads has the same access to the message channel as your own code. Follow these rules:

- Bundle your dependencies with the game. Don’t load scripts from a CDN at run time. A CDN script can change
  after you ship, and it fails when the player is offline.
- Don’t display content from the internet inside the page, such as a remote page in an `<iframe>` or HTML you
  fetched from a server.
- If you show text that players wrote, such as a chat message or a player name, insert it with `textContent`,
  not with `innerHTML`.

### Mount only what the page needs

`Mount` lets the page read each file in the folder and its subfolders. Mount one folder made for the page, such
as `user://downloads`. Don’t mount `user://` itself: it holds the storage file, the logs, and your save files.

A mounted folder often holds files that came from outside the game, such as a download or a mod. Treat what the
page reads from it as input: parse it with care, and insert text with `textContent`, not with `innerHTML`.

The node keeps pages of other origins from reading mounted files. It doesn’t keep them from reading the content
folder, and a script you load into your own page has your page’s origin.

### Choose your error texts

The text and the code of a `UiError` reach the page, and the text usually reaches the player. Write the text for
the player, and keep paths, keys, and other internal details out of both.

### Treat stored values as input

The storage file is plain JSON in the player’s user data folder. The player can read and edit it, and so can any
script in the page. Don’t store secrets in it, and validate each value the game reads from `GdomUi.Storage`
before you act on it.

### Keep secrets out of the page

A player can read each file in your game, including the embedded pages. Don’t put API keys, passwords, or
answers the player must not see in your HTML or JavaScript.

## Release builds

In a release build, the web inspector is off, and on Windows the right-click menu is off too. The player can’t
open developer tools in the web view. This is a convenience, not a protection: don’t rely on it to hide data
or to stop a determined player.

## Report a vulnerability

If you find a security problem in the addon, [open an issue](https://github.com/victorgodoka/dd-gdom/issues).
Leave out the details that would help someone exploit it, and ask the maintainer for a private channel.
