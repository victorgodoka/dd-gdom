# Showing and Hiding the UI

The web view covers the game window and takes the mouse and the keyboard while it’s visible. This page shows
how to control when the player sees the page and when the game gets the input.

## The three calls

| Call | Effect |
| --- | --- |
| `ui.ShowUi()` | Shows the web view and gives it keyboard focus. |
| `ui.HideUi()` | Hides the web view and returns keyboard focus to the game. |
| `ui.SetUiVisible(bool)` | Does one or the other from a `bool`. |

Read the current state from `ui.IsUiVisible`.

A hidden page keeps running. Its timers, animations, and scripts continue, and it still receives the messages
you post. When you show it again, it appears in its current state, with no reload.

## Choose the starting state

The `ShowOnReady` property decides what happens when the start page has loaded.

| `ShowOnReady` | Result | Use it for |
| --- | --- | --- |
| `true` (default) | The web view appears as soon as the start page has loaded. | A main menu, or a game whose whole UI is HTML |
| `false` | The web view stays hidden until you call `ShowUi()`. | A pause menu, an inventory, or another screen the player opens |

A call to `ShowUi()` or `HideUi()` overrides `ShowOnReady`, including a call made before the page has loaded.

The node doesn’t show an empty web view. If you call `ShowUi()` before the first page has loaded, the web view
appears when that page is ready.

## Recipe: a pause menu

The menu opens when the player presses **Esc** in the game and closes when the player clicks **Resume** or
presses **Esc** in the page.

### The scene

1. Add a `GdomUi` node to your scene.
2. Turn off `ShowOnReady` in the Inspector.
3. Attach the script below to a node that has the `GdomUi` node as a child named `GdomUi`.

### The game side

```csharp
using Godot;
using Gdom;

public partial class PauseMenu : Node
{
    private GdomUi _ui = null!;

    public override void _Ready()
    {
        // Keep this node running while the tree is paused.
        ProcessMode = ProcessModeEnum.Always;

        _ui = GetNode<GdomUi>("GdomUi");
        _ui.MessageReceived += message =>
        {
            if (message == "resume")
                Resume();
        };
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel") && !_ui.IsUiVisible)
        {
            GetTree().Paused = true;
            _ui.ShowUi();
        }
    }

    private void Resume()
    {
        _ui.HideUi();
        GetTree().Paused = false;
    }
}
```

### The page side

```html
<button id="resume">Resume</button>
<script>
  const resume = () => window.godotHost.post("resume");
  document.getElementById("resume").onclick = resume;
  addEventListener("keydown", (event) => {
    if (event.key === "Escape") resume();
  });
</script>
```

### Why the page handles Esc too

While the web view is visible, it has the keyboard. Godot doesn’t receive the key press, so `_UnhandledInput`
doesn’t run. The page must listen for **Esc** and tell the game to close the menu.

This rule applies to every shortcut. A key the player presses while the page is visible goes to the page.

## Recipe: a transparent page over the game

Use this for a menu that shows the game behind it.

![A transparent HTML pause menu over a Godot scene](https://raw.githubusercontent.com/victorgodoka/dd-gdom/main/docs/transparent.png)

1. Turn on `TransparentBackground` in the Inspector. The node reads this property when it enters the tree, so
   set it before you run the scene.
2. Give the page a transparent background.

   ```css
   html, body { background: transparent; }
   ```

3. Draw your menu on part of the page and leave the rest empty.

macOS and Windows support transparent backgrounds. Linux doesn’t: the page gets an opaque background, and the
node writes a warning.

> **Important:** A transparent area still takes the mouse. A click on the visible game behind the page goes to
> the page, not to the game. Hide the web view when the player needs to click in the game.

### What this means for a HUD

A HUD that stays on screen during play only works if the player doesn’t need the mouse or the keyboard in the
game at the same time. Gamepad input doesn’t go through the web view, so a gamepad-controlled game can keep a
transparent HUD visible. The page can still read the gamepad: see [Gamepad](Gamepad.md). Test this on each platform you ship. For a mouse-and-keyboard game, build the always-on HUD with Godot controls and use gDOM
for the screens that take over the input, such as menus and inventories.

## Send data to a hidden page

A hidden page receives messages. Keep it up to date while it’s hidden, and it shows current data the moment you
call `ShowUi()`.

```csharp
ui.Post($"score:{score}");   // works whether the page is visible or not
```

## Pausing the game

The web view doesn’t depend on Godot’s pause state. The page keeps running, and messages keep flowing in both
directions while `GetTree().Paused` is `true`.

Your own nodes follow Godot’s rules. A node that must react while the tree is paused needs
`ProcessMode = ProcessModeEnum.Always`, as in the pause menu recipe.

## Checklist

- [ ] `ShowOnReady` matches the starting state you want.
- [ ] Each way to open the page calls `ShowUi()`.
- [ ] Each way to close the page sends a message, and the game calls `HideUi()`.
- [ ] The page handles its own keyboard shortcuts, such as **Esc**.
- [ ] Your game shows an alternative when `IsSupported` is `false`. See [Platform Support](Platform-Support.md).
