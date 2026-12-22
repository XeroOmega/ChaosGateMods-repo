# Virtual Hitboxes

Clickable virtual hitboxes around rendered menu rows, buttons, chat tabs and vanilla HUD elements for [ChaosGate](https://github.com/dotChaosGate/ChaosGate), with an in-game **Ctrl+F6** layout and key-binding editor. Works standalone with no hard dependencies.

## Features

- **Invisible during normal play:** Hitboxes stay hidden until hovered, then light up using your **MenuSkin** / **MenuColors** highlight and border palette.
- **Independent Ctrl+F6 editor overlay:** Press **Ctrl+F6** anytime in game (even while the `Insert` overlay is closed) to open the light-green editor overlay without triggering menu or button actions underneath.
- **Dedicated Hitbox Properties window:** Click any hitbox in edit mode to open its properties window beside it—edit its label, lock it to a `HudEditor` window (`UiSuite/Main Menu##UiMenu`, `Menu Sub-menu##UiMenu`, `Screens##UiMenu`), fine-tune X/Y/Width/Height, switch between single-click and double-click, or bind a human-readable key (`Enter`, `Esc`, `Space`, `M`, `F1–F12`, `A–Z`, `0–9`, or **Press Key to Bind...**).
- **Automatic cleanup & vanilla fallback:** Companion mod hitboxes expire immediately when a window closes or a mod turns off; vanilla HUD/menu regions are detected automatically when replacements are off.
- **Drop-in `VirtualHitboxesLink.cs`:** Other plugins can copy `source/VirtualHitboxes/Link/VirtualHitboxesLink.cs` to publish their own buttons and screen hitboxes with zero hard DLL dependency.
