# Gamepad

A visible web view takes the keyboard and the mouse, but not the gamepad. Godot keeps receiving gamepad input,
and the node forwards it to the page. Your page can react to buttons and sticks on every platform, without the
browser’s own Gamepad API.

> **Note:** The [self-test](Demo-and-Tests.md#web-view-self-test) checks forwarding with a simulated button.
> Forwarding has not been tested with a physical gamepad. Test it with your hardware before you ship.

## How it works

While the web view is visible and the page is ready, the node sends each gamepad button and axis change to the
page as a `gdom:gamepad` event on `window`.

```js
window.addEventListener("gdom:gamepad", (event) => {
  const input = event.detail;
  console.log(input.type, input.index, input.pressed, input.value);
});
```

The game still receives the same input. Forwarding doesn’t consume it.

## The event detail

| Field | Type | Meaning |
| --- | --- | --- |
| `type` | `"button"` or `"axis"` | What changed |
| `device` | number | The gamepad’s device index in Godot. The first gamepad is `0`. |
| `index` | number | The button or axis index |
| `pressed` | boolean | For a button, whether it is down. For an axis, whether it is at least halfway from its center. |
| `value` | number | For a button, `1` or `0`. For an axis, its position from `-1` to `1`. |

Indexes follow Godot’s `JoyButton` and `JoyAxis` enums.

| Button index | Xbox | PlayStation |
| --- | --- | --- |
| `0` | A | Cross |
| `1` | B | Circle |
| `2` | X | Square |
| `3` | Y | Triangle |
| `4` | Back | Share |
| `6` | Start | Options |
| `9` | Left shoulder | L1 |
| `10` | Right shoulder | R1 |
| `11` to `14` | D-pad up, down, left, right | D-pad up, down, left, right |

| Axis index | Control |
| --- | --- |
| `0`, `1` | Left stick, horizontal and vertical |
| `2`, `3` | Right stick, horizontal and vertical |
| `4`, `5` | Left and right triggers |

## Recipe: navigate a menu

This script moves the focus through the page’s buttons with the D-pad and activates the focused button with A.

```js
const items = [...document.querySelectorAll("button")];

function moveFocus(step) {
  const current = items.indexOf(document.activeElement);
  const next = (current + step + items.length) % items.length;
  items[next].focus();
}

window.addEventListener("gdom:gamepad", ({ detail }) => {
  if (detail.type !== "button" || !detail.pressed) return;

  if (detail.index === 11) moveFocus(-1);                    // D-pad up
  if (detail.index === 12) moveFocus(1);                     // D-pad down
  if (detail.index === 0) document.activeElement?.click();   // A or Cross
  if (detail.index === 1) window.godotHost.post("resume");   // B or Circle
});
```

Style the focused item, so the player sees where the focus is:

```css
button:focus-visible { outline: 3px solid #91e6ff; }
```

## Sticks

An axis sends an event each time its value changes, which can be once a frame while the stick moves. For menu
navigation, react when `pressed` changes instead of on each event:

```js
let wasDown = false;

window.addEventListener("gdom:gamepad", ({ detail }) => {
  if (detail.type !== "axis" || detail.index !== 1) return;

  const down = detail.pressed && detail.value > 0;
  if (down && !wasDown) moveFocus(1);
  wasDown = down;
});
```

## With TypeScript

[`bridge.ts`](https://github.com/victorgodoka/dd-gdom/blob/main/addons/gdom_ui/client/bridge.ts) declares the
event and its detail. After you import anything from it, `addEventListener("gdom:gamepad", …)` is typed.

```ts
import type { GamepadInput } from "./bridge";

window.addEventListener("gdom:gamepad", ({ detail }: CustomEvent<GamepadInput>) => {
  if (detail.type === "button" && detail.index === 0 && detail.pressed) activate();
});
```

## Turn it off

Forwarding is on by default. To turn it off, clear `ForwardGamepad` on the node in the Inspector, or set it from
code:

```csharp
ui.ForwardGamepad = false;
```

## While the game is paused

The node forwards input from its `_Input` method. A paused tree stops that method, so a pause menu receives no
gamepad events unless the node keeps processing. Set the `GdomUi` node’s **Process Mode** to **Always** in the
Inspector.

## When events don’t arrive

- The web view is hidden. The node forwards input only while the page is visible.
- The page hasn’t loaded yet. Add the listener at the top of your script.
- The tree is paused, and the node’s process mode isn’t **Always**.
- `ForwardGamepad` is off.
- Godot doesn’t see the gamepad. Check with a Godot control scene first.

## The browser’s Gamepad API

Each web view may also offer `navigator.getGamepads()`. Its support differs between platforms, and browsers
usually hide gamepads until the player presses a button while the page has focus. Use the `gdom:gamepad` event
for the same behavior on each platform.
