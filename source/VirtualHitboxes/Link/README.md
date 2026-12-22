# VirtualHitboxesLink (for plugin authors)

One file, `VirtualHitboxesLink.cs`, MIT. Copy it into your plugin to work with Virtual Hitboxes 1.0.0 or later.
It talks to Virtual Hitboxes only through AppDomain data, so your plugin loads and works the same when
Virtual Hitboxes isn't installed.

## What your plugin gets

- **Publish clickable hitboxes** for your custom screens. Virtual Hitboxes draws them, handles hover
  highlights using the game's menu palette, and fires key presses or action callbacks when the player
  clicks them.
- **Register action callbacks**: when a hitbox is clicked, your `Action` runs instead of (or in
  addition to) a virtual key press.
- **Trigger existing hitboxes** programmatically by their ID.
- **Register custom screens** so they appear in the Virtual Hitboxes editor overlay.

## Quick start

```csharp
// In your plugin's Initialize:
var _link = new VirtualHitboxesLink(context.Manifest.InternalName);

// Register an action callback (optional):
_link.RegisterAction("OpenMyMenu", () => { _myMenuOpen = true; });

// When your screen appears, publish hitboxes:
_link.PublishHitbox("MyPlugin/CustomMenu", "Start Button",
    x: 400, y: 300, width: 200, height: 50,
    vkCode: 0, triggerMode: "SingleClick",
    callbackKey: "OpenMyMenu");

// When your screen closes:
_link.ClearScreen("MyPlugin/CustomMenu");

// In your plugin's Dispose:
_link.Dispose();
```

## Publishing hitboxes manually

For more control, build `Dictionary<string, object>` entries yourself:

```csharp
var hitbox = new Dictionary<string, object>
{
    { "Label", "My Button" },
    { "Rect", new float[] { 400, 300, 200, 50 } },
    { "VkCode", 0 },
    { "TriggerMode", "SingleClick" },
    { "ActionCallback", "MyPlugin.DoSomething" },
};

_link.Publish("MyPlugin/Screen", hitbox);
```

Each dictionary should contain:

| Key              | Type      | Description                                          |
|------------------|-----------|------------------------------------------------------|
| `Label`          | `string`  | Display name shown in hover tooltip and editor       |
| `Rect`           | `float[]` | `{ x, y, width, height }` in game HUD coordinates    |
| `VkCode`         | `int`     | Virtual key code to send (0 = callback only)         |
| `TriggerMode`    | `string`  | `"SingleClick"` or `"DoubleClick"`                   |
| `ActionCallback` | `string`  | Callback key registered via `RegisterAction()`       |

## API reference

| Method | Description |
|--------|-------------|
| `VirtualHitboxesLink(string pluginName)` | Constructor. Call once in `Initialize`. |
| `RegisterAction(string key, Action action)` | Register a callback for hitbox clicks. |
| `UnregisterAction(string key)` | Remove a previously registered callback. |
| `Publish(string screenId, params Dictionary[] hitboxes)` | Publish hitboxes for a screen. |
| `PublishHitbox(...)` | Convenience builder for a single hitbox. |
| `ClearScreen(string screenId)` | Remove all hitboxes for a screen. |
| `RegisterScreen(string screenId)` | Make the screen visible in the editor. |
| `Trigger(string hitboxId)` | Fire a hitbox by its ID programmatically. |
| `IsAvailable()` | Check if Virtual Hitboxes is installed. |
| `Dispose()` | Clean up all published data. Call in `Dispose`. |

## AppDomain keys

If you'd rather write the IPC yourself, these are the keys Virtual Hitboxes uses:

| Key | Who writes it | Value |
|-----|---------------|-------|
| `VirtualHitboxes.Hitboxes:<screen>` | your plugin | `object[]` of `Dictionary<string, object>` |
| `VirtualHitboxes.Action:<key>` | your plugin | `Action` delegate |
| `VirtualHitboxes.Trigger` | Virtual Hitboxes | `Func<string, bool>` |
| `VirtualHitboxes.Screens` | your plugin (optional) | `string[]` of screen IDs |
| `VirtualHitboxes.Probe` | Virtual Hitboxes | `Dictionary<string, object>` with status |

## Coordinate system

All coordinates are in **game HUD space**: `(0, 0)` is the top-left of the game's rendering area,
and `(HudLayout.Width, HudLayout.Height)` is the bottom-right. Virtual Hitboxes converts these to
screen pixels automatically.

## Only built-in CLR types

All IPC data uses only built-in types (`string`, `float[]`, `int`, `bool`, `Action`,
`Dictionary<string, object>`, `object[]`). No custom classes cross the AppDomain boundary.
