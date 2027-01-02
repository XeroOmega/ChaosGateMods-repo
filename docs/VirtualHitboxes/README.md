# Virtual Hitboxes (part of the HUD Layout Editor)

> **Merged, standalone retired:** Virtual Hitboxes is part of the [HUD Layout Editor](../HudEditor/README.md) from 1.7.3. The separate plugin is no longer built or published (its source moved to `source/HudEditor/Hitboxes/`, 2026-12-25). Install the HUD Layout Editor and remove the old Virtual Hitboxes plugin; your boxes and settings (`pluginConfigs/VirtualHitboxes/`) carry over. While an old copy is still installed and on, the editor's own boxes wait for it to go. The rest of this page describes how the boxes work (in the editor now).

One place for the clickable boxes on screen, for [ChaosGate](https://github.com/dotChaosGate/ChaosGate). It runs the
clicks of UI Suite's main menu, screens and pages, gives the game's own menu and HUD boxes you can click or bind a key
to, and lets you move, resize, rebind and add boxes on screen. It runs inside the HUD Layout Editor (so it needs the
Core Pack, as the editor does), with or without UI Suite. The rest of this page describes it as it was up to 1.2.3;
the editor's readme has what changed since.

- ChaosGate 0.8.33 or later (plugin API level 18). No Core Pack needed.
- Settings: Insert, Virtual Hitboxes, Settings. Saved in `data/pluginConfigs/VirtualHitboxes/config.json`.

## What it does

- **Runs UI Suite's clicks** (Run the clicks of UI Suite's menu, screens and pages, on by default). Every row, tab and
  button of UI Suite's menu, sub-menus, screens and pages is a box. A click runs it once, here, and UI Suite doesn't run
  it a second time. Turn it off and UI Suite handles its own clicks as before.
- **The game's own menu and list screens** (Boxes over the game's own menu and screens, on by default). The Personal
  menu, its sub-menus and the Skills, Items, Key Items and Discard screens get a box per entry and tab, with or without
  UI Suite. A click moves the game's cursor there and confirms; a list entry is selected by one click and used by a
  second; a tab box opens that tab. Without UI Suite (or with its main menu part off), Virtual Hitboxes reads the game's
  menu itself; while UI Suite's main menu part runs, UI Suite reads it and gives the game's entries their boxes (its
  setting Clickable game menu and screens), and the two hand the menu over by themselves. The settings show which one
  reads it. The boxes are measured on the game's windows and follow them at any resolution and with Fragment
  Ultrawide; Skills, Items, Key Items and Discard also get LB / RB boxes (tab before / after). Status, Equipment and
  the Shortcut screen get boxes you can give a key. Fine-tune in the editor (Shift+drag moves every box of that
  screen; the screens are `Game menu`, `Game Social`, `Game Card`, `Game Party`, `Game sub-menu`, `Game Skills`,
  `Game Items`, `Game Key Items`, `Game Discard Item`, `Game Status`, `Game Equipment`, `Game Shortcut`).
- **Rounded boxes**: each box's Corner rounding (or Pill) in the editor; the rounded corners don't take clicks.
- **The game's HUD** (Boxes over the game's HUD): chat, party status, prompts and minimap get a box, where the HUD
  Layout Editor put them. A HUD box does nothing until you give it a key in the editor.
- **Your own boxes**: add a box anywhere, on one screen or every screen, give it a key (pressed for you when you click
  it), single or double click. Pin it to a window and it moves and scales with that window.
- A click never goes through another plugin's window, the Insert menu, or the game while it is in the background, and
  boxes light up in your menu colours (UI Suite's palette, or MenuSkin's) when there is something to click.

## Profiles (Ctrl+Shift+F6)

**Boxes that run** in the settings picks which boxes work, at once and without a restart: **Both** (default),
**Vanilla** (the game's own HUD, menu and screens, also when the HUD Layout Editor draws its game-look copies of them),
**Mods** (the boxes UI Suite and other plugins give their windows) or **None**. Ctrl+Shift+F6 goes to the next one and
shows which. Your own boxes run in every profile but None. Mix and match freely: for example UI Suite's chat box with
the HUD Layout Editor's game-look menu; the boxes follow whichever plugin draws each window.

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
- **UI Suite**: see above; UI Suite 2.3.1 or later (2.3.0 doesn't hand the game's menu over: with it, turn UI Suite's
  main menu part on before starting the game, or turn off Boxes over the game's own menu and screens here).
- **Re-Fragmented Companion** (4.24.0 or later): Mods, Virtual Hitboxes: open the settings, the editor, back up or reset
  the boxes.

## For plugin authors

Copy [`source/VirtualHitboxesLink/VirtualHitboxesLink.cs`](../../source/VirtualHitboxesLink/VirtualHitboxesLink.cs)
into your plugin to give your buttons a box. See [`source/VirtualHitboxesLink/README.md`](../../source/VirtualHitboxesLink/README.md).

## Upgrading from 1.0.0

Your 1.0.0 boxes are kept as your own boxes (on every screen when they had none). 1.0.0's boxes over the game's HUD
are replaced by the HUD boxes above.
