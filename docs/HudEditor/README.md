# HUD Layout 1.3.6 for ChaosGate 0.8.36

Move, resize and hide each piece of the game's HUD (chat, minimap, party status, prompts) and the windows of other
plugins (Custom HUD, Area Map, Ping and the rest), one by one, on screen.

Plugins can't reach the game's HUD on their own, so HUD Layout comes in two parts:

- **The HUD layout core**: `overlay\chaosgate_overlay.dll` and `framework\ChaosGate.Framework.dll`. These replace two
  files of ChaosGate 0.8.36 and add plugin API levels 23 and 24. The same core files come with Smooth Fields 1.2.1. Everything else in ChaosGate works as before.
- **The HUD Layout Editor plugin**: `plugins-available\HudEditor`.

## Install

Only for the official ChaosGate 0.8.36. Check your version in the launcher first.

1. Close the game and ChaosGate.
2. Back up two files from your ChaosGate folder: `overlay\chaosgate_overlay.dll` and
   `framework\ChaosGate.Framework.dll`.
3. Copy the `overlay`, `framework` and `plugins-available` folders from this zip into your ChaosGate folder (the folder
   with `ChaosGate Launcher.exe`), and replace the files when asked.
4. Start ChaosGate and the game. Press Insert, open **All plugins**, and install **HUD Layout Editor**. It shows
   UNVERIFIED because it isn't signed. Then enable it.

Your settings, login, plugins and `data` folder are not touched.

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
  resized, reset or loaded over by a preset, in edit mode too, and plugins that let you drag their windows (UI Suite,
  UI Menu) stop that too. The lock is saved with your layout. Untick it to move the piece again.
- **Show hidden game parts and menus** (settings) lists every game HUD piece you hid in the editor, and the game parts
  other plugins hide (UI Suite's chat box and prompt, UI Menu's main menu). Tick one to show the game's own part
  again, or press Show them all.
- **HUD report**: now in the separate **Mod Tools** plugin. If a part of the game's own HUD has no box, start its
  HUD report, walk around with that part on screen, then save and send `data\pluginConfigs\ModTools\hud-report.txt`.
- Your layout and presets are saved in `data\pluginConfigs\HudEditor\config.json`.

## Updates and uninstall

- When ChaosGate updates itself to a newer version, it replaces the two core files. The editor then says it needs a
  newer ChaosGate, and your layout stays saved. Install a HUD Layout built for that version, or wait until the feature
  is in ChaosGate itself.
- To uninstall: uninstall the plugin in the Insert menu, close the game, and put your two backed-up files back.
  Reinstalling the official ChaosGate 0.8.36 release also restores them.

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
- A plugin that hides a part of the game sets `"HudEditor.Vanilla:<InternalName>"` to a `string[]` of
  `"<InternalName>/<id>"`, and `"HudEditor.Vanilla:<InternalName>/<id>"` to a label. When the player wants the game's
  part back, the editor sets `"HudEditor.ShowVanilla:<InternalName>/<id>"` to `true`: don't hide it then.

The easy way: copy `examples/HudEditorLink/HudEditorLink.cs` from the patch (MIT, one file) into your plugin. It does
all of the above for you: `link.Window("My Window").Place(pos, size)`, `.Locked`, `link.HidesGamePart(id, label)`
and `link.ShowGamePart(id)`. See `examples/HudEditorLink/README.md`.
