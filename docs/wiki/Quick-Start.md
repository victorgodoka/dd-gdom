# Quick Start

Build a mute button that asks Godot to mute or unmute the master bus. The button updates when C# sends back the
actual mute state. [Install](Installation.md) the addon first.

## 1. Create the page

Save this as `res://ui/index.html`. The page asks for the current state on load, so the button also works when
the game starts muted.

```html
<!doctype html>
<html lang="en">
  <meta charset="utf-8">
  <title>Audio settings</title>
  <style>
    body { margin: 0; display: grid; place-items: center; height: 100vh; background: #101827; }
    button { padding: 1rem 2rem; border: 0; border-radius: 0.75rem; background: #91e6ff;
             color: #101827; font: 600 1.25rem system-ui; cursor: pointer; }
  </style>
  <button disabled>Connecting…</button>
  <script>
    const button = document.querySelector("button");

    window.__godotReceive = (state) => {
      button.textContent = state === "muted" ? "Unmute audio" : "Mute audio";
      button.disabled = false;
    };

    button.onclick = () => window.godotHost.post("audio.toggle");
    window.godotHost.post("audio.state");
  </script>
</html>
```

## 2. Connect the scene

1. Build the C# project, so Godot knows the `GdomUi` node type.
2. Create a scene with a `Node` root named `AudioMenu`.
3. Add a child of type `GdomUi` and name it `GdomUi`. Leave the Inspector defaults in place.
4. Save the script below as `AudioMenu.cs`.
5. Attach `AudioMenu.cs` to the root.

```csharp
using Godot;
using Gdom;

public partial class AudioMenu : Node
{
    public override void _Ready()
    {
        var ui = GetNode<GdomUi>("GdomUi");
        int master = AudioServer.GetBusIndex("Master");

        ui.MessageReceived += message =>
        {
            if (message == "audio.toggle")
                AudioServer.SetBusMute(master, !AudioServer.IsBusMute(master));
            else if (message != "audio.state")
                return;

            ui.Post(AudioServer.IsBusMute(master) ? "muted" : "unmuted");
        };
    }
}
```

## 3. Run the scene

1. Save the scene.
2. Build the C# project again.
3. Press **F6**.
4. Click **Mute audio**. The label changes to **Unmute audio**, even if the scene has no sound playing.
5. Click again to restore the original state.

![The Mute audio button in the running AudioMenu scene](https://raw.githubusercontent.com/victorgodoka/dd-gdom/main/docs/quick-start.png)

## How the channel works

The channel passes strings unchanged. Choose your own format, or use [UiRouter](Typed-Messages.md) for structured
messages.

| Direction | Send | Receive |
| --- | --- | --- |
| Page → Godot | `window.godotHost.post(text)` | `ui.MessageReceived` |
| Godot → page | `ui.Post(text)` | `window.__godotReceive` |

Next: the full [GdomUi Node](GdomUi-Node.md) reference.
