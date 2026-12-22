# Virtual Hitboxes

One place for the clickable boxes on screen, for [ChaosGate](https://github.com/dotChaosGate/ChaosGate). It runs the
clicks of UI Suite's main menu, screens and pages, gives the game's own menu and HUD boxes you can click or bind a key
to, and lets you move, resize, rebind and add boxes on screen. Needs nothing else; works alone, with UI Suite and with
the HUD Layout Editor.

- ChaosGate 0.8.33 or later (plugin API level 18). No Core Pack needed.
- Settings: Insert, Virtual Hitboxes, Settings. Saved in `data/pluginConfigs/VirtualHitboxes/config.json`.

## What it does

- **Runs UI Suite's clicks** (Run the clicks of UI Suite's menu, screens and pages, on by default). Every row, tab and
  button of UI Suite's menu, sub-menus, screens and pages is a box. A click runs it once, here, and UI Suite doesn't run
  it a second time. Turn it off and UI Suite handles its own clicks as before.
- **The game's own menu and list screens.** When UI Suite's menu or screens are off (so the game shows its own), UI
  Suite still reads the game's entries and gives each a box here, so a click picks it (UI Suite's setting Clickable game
  menu and screens). Their places are approximate: line them up once in the editor (Shift+drag moves them all), or with
  UI Suite's sliders.
- **The game's HUD** (Boxes over the game's HUD): chat, party status, prompts and minimap get a box, where the HUD
  Layout Editor put them. A HUD box does nothing until you give it a key in the editor.
- **Your own boxes**: add a box anywhere, on one screen or every screen, give it a key (pressed for you when you click
  it), single or double click. Pin it to a window and it moves and scales with that window.
- A click never goes through another plugin's window, the Insert menu, or the game while it is in the background, and
  boxes light up in your menu colours (UI Suite's palette, or MenuSkin's) when there is something to click.

## The editor (Ctrl+F6)

- **Ctrl+F6** (or "Edit boxes on screen" in the settings, or Re-Fragmented Companion) opens and closes it. Clicks are for
  editing while it is open; nothing underneath is clicked.
- Drag a box to move it, a corner to resize it. **Shift+drag** moves every box of that screen at once.
- Click a box for its properties: label, key (press **Press a key to bind...** then the key, Esc cancels), double-click,
  lock, turn off, and for your own boxes the screen, the window it is pinned to and its exact place. "Back to its own
  place and key" undoes your changes to a box that comes from a plugin or the HUD.
- **Reset all boxes...** in the settings removes your boxes and changes; a copy of the settings is kept beside them.

## With the other mods

- **HUD Layout Editor**: only one on-screen editor is open at a time. Opening one closes the other. While the HUD Layout
  Editor edits, every box is outlined so both layouts can be checked (Outline boxes while the HUD Layout Editor edits).
  Boxes follow windows and HUD pieces the editor moves or scales.
- **UI Suite**: see above; UI Suite 2.3.0 or later.
- **Re-Fragmented Companion** (4.24.0 or later): Mods, Virtual Hitboxes: open the settings, the editor, back up or reset
  the boxes.

## For plugin authors

Copy [`source/VirtualHitboxes/Link/VirtualHitboxesLink.cs`](../../source/VirtualHitboxes/Link/VirtualHitboxesLink.cs)
into your plugin to give your buttons a box. See [`source/VirtualHitboxes/Link/README.md`](../../source/VirtualHitboxes/Link/README.md).

## Upgrading from 1.0.0

Your 1.0.0 boxes are kept as your own boxes (on every screen when they had none). 1.0.0's boxes over the game's HUD
are replaced by the HUD boxes above.
