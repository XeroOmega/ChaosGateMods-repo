# VirtualHitboxesLink.cs (link version 2)

A one-file helper (MIT) that gives your ChaosGate plugin's buttons and rows a box in Virtual Hitboxes 1.1 or later:
the player can then see them, move or resize them, bind a key to them, and Virtual Hitboxes runs their click. It talks
to Virtual Hitboxes only through AppDomain data, so your plugin loads and works the same when Virtual Hitboxes isn't
installed (every call is then a cheap no-op).

## Use

Copy `VirtualHitboxesLink.cs` into your project. Every frame a button is drawn, publish it where you draw it, in
screen pixels (after any HUD Layout Editor move or scale you apply), and run its click yourself only when Virtual
Hitboxes doesn't:

```csharp
const string Me = "MyPlugin";                       // your InternalName
var min = Ui.CursorScreenPos;
var clicked = Ui.Button("Open", size);
VirtualHitboxes.VirtualHitboxesLink.Publish(Me, "Main", "Open", "Open", min, min + size,
    window: Me + "/My Window", click: OpenThing);
if (clicked && !VirtualHitboxes.VirtualHitboxesLink.ClickPath && !VirtualHitboxes.VirtualHitboxesLink.IsEditorActive)
    OpenThing();
```

- `owner` is your InternalName; `screen` groups your boxes (saved edits are kept per screen); `id` is stable within it.
- `window` is `"<InternalName>/<exact Ui.Begin name>"`, `##` part included: clicks on your box aren't taken as clicks
  on another window.
- `click` runs on the render thread from Virtual Hitboxes' Update. Without one, `vk` is a key Virtual Hitboxes posts.
- `flags`: `FlagSelfHover` when you draw your own mouse-over light; `FlagSelfClick` when you run the click yourself
  (drag, reorder...): the box shows in the editor but Virtual Hitboxes never acts on it.
- `SetScreen(owner, screen)` says which of your screens shows now (or null).
- `ClearOwner(owner)` in Dispose removes everything of yours. A box not published again for 250 ms is gone anyway.

## Rules

- **One click, one action**: while `ClickPath` is true, Virtual Hitboxes runs the click of every box published with an
  action; don't run it again on your own click. When it's false (Virtual Hitboxes off or not installed, or its setting
  off), your own click handling is the fallback.
- **Editor open** (`IsEditorActive`): clicks are for editing boxes; act on none.
- Don't set `WindowMessage.Handled` for mouse messages to block clicks; other plugins need them.

## AppDomain keys

| Key | Value |
|---|---|
| `VirtualHitboxes.Boxes.v2` | `ConcurrentDictionary<string, object?[]>` by `owner:screen/id`: owner, screen, id, label, x, y, width, height, window, vk, `Action?` click, flags, `Environment.TickCount64` |
| `VirtualHitboxes.Probe` | non-null while Virtual Hitboxes runs |
| `VirtualHitboxes.ClickPath` | `true` while it runs the clicks of published boxes |
| `VirtualHitboxes.EditorActive` | `true` while its editor is open |
| `VirtualHitboxes.Screen:<owner>` | the screen that owner shows now |
| `XeroMods.Input.v1.ActiveEditor` | the on-screen editor open now (`HudEditor`, `VirtualHitboxes`), shared by Xero's mods |
| `XeroMods.Input.v1.Windows` | windows that take the mouse: `"<plugin>/<window>"` to `double[] { x0, y0, x1, y1, tick }` |

Link version 1 (`VirtualHitboxes.Hitboxes`, `PublishHitbox`) is gone: Virtual Hitboxes 1.1 reads version 2 only.
