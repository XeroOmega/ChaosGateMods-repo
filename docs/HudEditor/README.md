# HUD Layout Editor 1.8.2 for ChaosGate

Move, resize and hide each piece of the game's HUD (chat, minimap, party status, prompts) and the windows of other
plugins (Custom HUD, Area Map, Ping and the rest), one by one, on screen.

## Requirements

- ChaosGate **0.8.46** and the **Core Pack 1.8.0** for it (`core/0.8.46/`), or an older pair: 0.8.44 and 1.6.0,
  0.8.38 and 1.5.0, 0.8.37.1 and 1.4.0, 0.8.36 and 1.3.2.
  ChaosGate has the HUD layout code (plugin API levels 23 and
  24) but ships it switched off; the Core Pack switches it on. The editor asks ChaosGate for the HUD hooks; the first
  time, restart the game once.
- The Re-Fragmented client v0.1.825a_1 (or the v0.1.825a before it).
- Vulkan or DX12. Fragment Ultrawide is supported.
- The editor is part of this repository; only the Core Pack is opt-in.

Plugins can't reach the game's HUD on their own, so HUD Layout comes in two parts:

- **The HUD layout core**: `overlay\chaosgate_overlay.dll` and `framework\ChaosGate.Framework.dll`. These replace two
  files of ChaosGate with the HUD layout and Smooth Fields code switched on. The Core Pack installs them and the two plugins that
  need them, HUD Layout Editor and Smooth Fields. Everything else in ChaosGate works as before.
- **The HUD Layout Editor plugin**: `plugins-available\HudEditor`, installed from the Insert menu.

## What it does

- Every piece of the game's HUD gets a box: chat, minimap, party status and prompts, and any other HUD part the game
  draws.
- Every window of another plugin gets a box too, and it moves and scales on screen with what that plugin draws.
- Boxes snap to the screen edges, the centre and each other; hold Shift to stop snapping.
- Layout presets: save the current layout under a name and load it back later.
- Locks: a locked piece or window stays where it is, even in edit mode.
- Undo, reset (one piece or everything) and hiding of any piece.
- A hidden game HUD piece shows again by itself while the plugin that replaces it is off, so you're never left without
  chat, party status, minimap or prompts.
- **Game-look windows (1.7.0)**: the game's menu, its pages and popups, its Skills, Items, Key Items, Discard, Status
  and Equipment screens, and its chat can be hidden and drawn again by the editor, the way the game draws them and in
  the same place. Then you can move and size them like any window (**HudEditor: Game menu**, **Game screens**,
  **Game help**, **Game chat**). Turn them on under **Game-look windows** in the settings. Virtual Hitboxes' boxes
  follow the copies. While UI Suite's Windows Basic or chat box runs, UI Suite draws that window instead.
- **Virtual Hitboxes built in (1.7.3)**: the clickable boxes, their editor (Ctrl+F6) and their settings (the Hitboxes
  pages) run inside the HUD Layout Editor. Your boxes and settings carry over (`pluginConfigs/VirtualHitboxes`); remove
  the old separate Virtual Hitboxes plugin. See [`../VirtualHitboxes/README.md`](../VirtualHitboxes/README.md).
- **Every screen size and shape (1.7.3)**: a move is kept as a share of the screen's height, tied to the left edge,
  centre or right edge (and top, middle or bottom) it was dropped nearest, so switching to another resolution and back
  puts every window exactly where it was. A window that would be off screen is drawn pulled back in without changing
  your setting. Your old layout is copied to `config.v4-<date>.json` when 1.7.3 first runs.
- **Window Control (1.7.3)**: the game-look menu, screens and chat copy follow Window Control's choice per window.
- **Chat tab names (1.7.0)**: the game's gradient chat window draws its tabs blank; the editor writes their names on
  them (All, World, Area, Party). **Name the game's chat tabs** in the settings, on by default.

## Install

Only for the official ChaosGate version the pack is built for (0.8.46, 0.8.44, 0.8.38, 0.8.37.1 or 0.8.36). Check your version in the launcher first.

1. Close the game and ChaosGate.
2. Download the Core Pack for your version (`core/index.json` lists them) and unzip it, or use the release bundle,
   where it is already unpacked in `core-pack-optional/`.
3. Windows: double-click `Install Core Pack.cmd`. Linux (Wine/Proton): `./install-core.sh "/path/to/ChaosGate"`.
   It checks both files by SHA-256 and only swaps over that exact version, and keeps the originals in
   `data\core-pack\backup-<version>`.
4. Start ChaosGate and the game. Press Insert, open **All plugins**, and install **HUD Layout Editor**. It shows
   UNVERIFIED because it isn't signed. Then enable it.
5. Add `repo-core.json` to ChaosGate's third-party repositories, so the editor updates itself in game.

Your settings, login, plugins and `data` folder are not touched.

To install by hand instead of with the script: copy the `overlay` and `framework` folders from the Core Pack over
your ChaosGate folder (the folder with `ChaosGate Launcher.exe`), replacing the files when asked, and copy
`plugins-available\HudEditor` into `plugins-available`. Keep a copy of the two files you replace: see "Updates and
uninstall".

## With UI Suite and Virtual Hitboxes

- UI Suite's windows show up by their full names: **UiSuite / Main Menu**, Main Menu Button, Menu Sub-menu, Screens,
  Pages, Chat, Skill Bar and Shortcut Button. Their clicks follow them wherever you put them.
- Only one on-screen editor is open at a time: Ctrl+F7 (this one) closes Virtual Hitboxes' editor (Ctrl+F6) and the
  other way round. Virtual Hitboxes can outline its boxes while you edit here.
- Re-Fragmented Companion (Mods, HUD Layout Editor) can open and close edit mode, open the settings folder, back up
  and reset the layout.

## Use

- Press Insert, open the HUD Layout Editor card's **Settings**, and tick **Edit layout on screen**. Ctrl+F7 does the
  same in game.
- Every piece gets a box:
  - Drag a box to move it.
  - Drag a corner, or scroll over the box, to resize it.
  - Right-click a box to reset it.
- Boxes snap to the screen edges, the centre and each other. Hold Shift to stop snapping.
- The toolbar shows the selected piece's size, Hide, Undo, Snap and Done.
- The settings window lists every piece with size, Hide and Reset, plus Reset everything.
- **Clickable** (game HUD pieces): clicks on the moved piece go to it. It's on for chat. Turn it on for other pieces
  you click.
- **Find more HUD pieces** (settings) lists parts of the game's HUD that have no box yet. Hover one to see it, then
  press Add to give it a box.
- **Presets** (settings): type a name and press Save current layout. Load switches to it, and Undo takes a load back.
  - Windows of plugins that are off when you load keep their place and come back when the plugin is on.
  - A game HUD piece the layout hides (such as the game's chat while UI Suite's chat box is on) shows again by itself
    while the plugin that replaces it is off, so you're never left without chat, party status, minimap or prompts.
  - A piece moved off the picture comes back to its normal place.
- **Lock** (toolbar, or the Lock box in each row of the settings list): a locked piece or window can't be dragged,
  resized, reset or loaded over by a preset, in edit mode too, and plugins that let you drag their windows (UI Suite)
  stop that too. The lock is saved with your layout. Untick it to move the piece again.
- **Show hidden game parts and menus** (settings) lists every game HUD piece you hid in the editor, and the game parts
  other plugins hide (UI Suite's chat box and prompt, Windows Basic's main menu). Tick one to show the game's own part
  again, or press Show them all.
- If a part of the game's own HUD has no box, report it with a screenshot of that part on screen. (The HUD report that
  lists the game's HUD rects is developer tooling, in Mod Tools.)
- Your layout and presets are saved in `data\pluginConfigs\HudEditor\config.json`.

## Updates and uninstall

- When ChaosGate updates itself to a newer version, it replaces the two core files. The editor then says it needs a
  newer ChaosGate, and your layout stays saved. Install a Core Pack for that version, or wait until the feature
  is in ChaosGate itself.
- To uninstall: uninstall the plugin in the Insert menu, close the game, and put your two backed-up files back.
  Reinstalling the official ChaosGate release also restores them. The Core Pack's own uninstaller does the
  same: `Uninstall Core Pack.cmd` on Windows, `./install-core.sh "/path/to/ChaosGate" --uninstall` on Linux.

## Limits

- Pieces stay inside the game's picture. They can't go into black bars.
- Other plugins' windows move and scale on screen, but clicks still go to where that plugin drew them. Most of these
  windows are display-only.
- What a plugin draws outside its windows (name plates, target markers) isn't listed unless you tick "Also edit
  drawing outside plugin windows" in the settings. It then moves as one box.
- Works with Fragment Ultrawide: game HUD pieces move from where it puts them.
- The piece list comes from the HUD rects the game uses now. If a game update changes them, use Find more HUD pieces.
- `[hudlayout] enabled=0` in `data\overlay.ini` turns the core off.

## For plugin authors

The core adds `HudLayout` (API level 23): `Set` for HUD groups matched by their clip rects, `SetPanels` for other
plugins' windows, `DrawnGroups`, `DrawnPanels` and `RecentClips`. See `hud-layout-source.patch` for the source and the
docs/PLUGINS.md entry. One plugin owns the layout at a time.

A plugin whose window must stay clickable when moved (UI Suite's chat box and skill bar do this) can place itself instead of being
moved as a picture. Neither plugin references the other; the values go through `AppDomain.CurrentDomain` data:

- Every frame, the plugin sets `"HudEditor.SelfPlaced:" + key` to `float[] { x, y, w, h }`, its window's unmoved rect
  in window pixels, and `null` on Dispose. `key` is `"<InternalName>/<window name>"`, as the editor lists it.
- The editor edits that rect, leaves the window out of its picture moves, and every frame sets
  `"HudEditor.Move:" + key` to `float[] { offsetX, offsetY, scale, hidden }` (hidden is 1 or 0), or `null` when it
  unloads.
- The plugin draws its window at `x + offsetX, y + offsetY`, size `w * scale, h * scale`, and not at all when hidden.
- While the player locks the window, the editor sets `"HudEditor.Locked:" + key` to `true`. Stop your own dragging then.
- The editor shows a self-placed window's box only while the window is drawn (or hidden by the player), and keeps it
  on screen: a saved move that would put it past an edge is pulled back in.
- A window, or drawing outside your windows (`"<InternalName>/#overlay"`), that must stay where you draw it (lights or
  labels that follow other things) is kept out of the editor when you set `"HudEditor.Fixed:" + key` to `true` (1.6.1;
  `null` on Dispose). Virtual Hitboxes does this for its lights.
- A plugin that hides a part of the game sets `"HudEditor.Vanilla:<InternalName>"` to a `string[]` of
  `"<InternalName>/<id>"`, and `"HudEditor.Vanilla:<InternalName>/<id>"` to a label. When the player wants the game's
  part back, the editor sets `"HudEditor.ShowVanilla:<InternalName>/<id>"` to `true`: don't hide it then.

The easy way: copy `HudEditorLink.cs` (MIT, one file) into your plugin; it is in the core patch under
`examples/HudEditorLink/` and in this repository under `source/HudEditorLink/`. It does all of the above for you:
`link.Window("My Window").Place(pos, size)`, `.Locked`, `link.HidesGamePart(id, label)` and
`link.ShowGamePart(id)`. See `source/HudEditorLink/README.md`.
