# Changelog

Two version series live here: the **HUD Layout Editor** plugin, and the **Core Pack** (the two patched ChaosGate files,
which the editor and Smooth Fields need). Each entry says which one it is. The Core Pack version for the ChaosGate
version you run is in `core/index.json`.

## Core Pack 1.8.0 — 2027-01-01

- For ChaosGate **0.8.46** (`core/0.8.46/`); it replaces 1.7.1. It is 1.7.1 plus two framework features, for UI Suite's
  character select:
  - `TextureSwap.Update`: a plugin can give a texture new pixels while the game runs, so the video plays under your
    character.
  - `HudLayout.SetClipOverrides`: a plugin can widen a clip the game sets, such as the 3D view's, so a raised weapon
    isn't cut off.
- It ships HUD Layout Editor 1.8.1 (1.8.2 comes from `repo-core.json`) and Smooth Fields 1.3.1. The overlay log says `core patch: hud-layout 1.8.0`.

## HUD Layout Editor 1.8.3 — 2027-01-01

- Built with UI Suite 2.6.3's hooks on Simple-ModLink (the hook list).

## HUD Layout Editor 1.8.2 — 2027-01-01

- Built with UI Suite 2.6.2's menu hooks: the town player card works next to Flash Mail.

## HUD Layout Editor 1.8.1 — 2027-01-01

- Built with UI Suite 2.6.1's menu hooks: works next to other mods that change the same menus (Gear Specific
  Shortcuts, Word List Notes, Trade Tabs, Chaos KBM).

## HUD Layout Editor 1.8.0 — 2027-01-01

- **Unlock all** (Home page, Undo and reset): unlocks every piece and window at once, also ones off the screen or
  under others that can't be clicked. Undo brings the locks back.
- Other plugins can see where you moved each game HUD piece (HudEditor.PieceMoves), so one that draws its own version of a piece, such as UI Suite's party card, starts where you put the game's.

## Core Pack 1.7.1 — 2027-01-01

- For ChaosGate 0.8.46: Core Pack 1.6.0 rebased on v0.8.46. The HUD layout works with client 0.1.825a_1's HUD at
  ultrawide (that client draws its HUD at half the old scale). Replaced by 1.8.0 the same day.

## Core Pack 1.6.0 — 2026-12-27

- For ChaosGate 0.8.44 (`core/0.8.44/`): Core Pack 1.5.0 rebased on v0.8.44, with the same features.

## HUD Layout Editor 1.7.3 — 2026-12-23

- Virtual Hitboxes, merged in, is no longer also kept as a plugin of its own: its code is now part of the editor's source (nothing changes in game; an old Virtual Hitboxes plugin still installed is waited for, then can be removed).

- The game-look copies and Virtual Hitboxes hook none of the sharp-text windows (they don't use them), so the editor takes fewer of ChaosGate's live patches (128 shared by every plugin). Menu icons and portraits a worker finished just as the editor closed are freed on unload.
- Windows whose shape changes show it in the editor: the box follows UI Suite's chat box collapsed to its bar, at three lines, or growing on a new line, instead of always its full size, and is grabbed, snapped and sized as shown (the move stays the full box's). Plugins publish HudEditor.Shape:<window> for this.
- While the game's window is being resized, windows no longer jump for a frame: their moves wait until the size has held for two frames and every window has been drawn at it (the log names the size once, with how many sizes it passed through).
- Presets: the Editor page has a "Save the current layout" row too, and a preset now keeps every window with a screen-size place or a lock (a window whose only change was its place, or a locked one, was left out).
- Window moves fit every screen size and shape: a move is kept as a fraction of the screen's height, tied to the left
  edge, centre or right edge (and top, middle or bottom) of the screen the window was dropped nearest, and follows where
  the window's own plugin puts it. Switching to another resolution and back puts every window back exactly where it was.
  Your layout is copied to `config.v4-<date>.json` and its moves converted at the screen size the game has when the new
  version first runs (config version 5).
- A window that would be off screen is drawn pulled back in, but its setting is no longer changed: it goes back where you
  put it once there's room again (before, a smaller window size lost your moves for good).
- UI Suite's sharp text windows sit on the game's own windows and are no longer listed for moving.
- The names on the game's own chat tabs are written in the game's order (All, Area, Party, World), and only for game
  clients before 0.1.825: from 0.1.825 the game names its tabs itself.
- Fixed: with ChaosGate's menu open, the boxes of windows that take the mouse (UI Suite's main menu and screens, Custom HUD's party plates) couldn't be grabbed; they can now (not over Xero's settings windows or the toolbar).
- Window Control: the game-look menu, screens and chat copy follow its choice per window (they stop when the game's own or another mod is picked).
- Window Control: the editor tells it about its game-look main menu, screens and chat copy, and whether each is drawing, waiting or off. Nothing changes in what it draws.
- Fixed: with Virtual Hitboxes built in, ChaosGate could start Virtual Hitboxes in place of the editor (it runs the first plugin class it finds in the file). The editor then never started, its settings didn't show in Xero's Mods, and Virtual Hitboxes' settings were saved over the editor's layout. Only the editor's class is visible to ChaosGate now.
- Mod Tools: the Virtual Hitboxes readout goes through the shared ModToolsLink, so it also shows on Mod Tools' Linked mods page (same keys as before).
- The settings start with an About page that explains the mod's features in plain words.
- Virtual Hitboxes is part of the HUD Layout Editor now: its clickable boxes, its editor (Ctrl+F6) and its settings (four Hitboxes pages in this window, with an on/off switch) run from here. Your boxes and settings carry over (they stay in data\pluginConfigs\VirtualHitboxes), and UI Suite and other plugins work with it as before. Turn off or remove the separate Virtual Hitboxes plugin: until then this part waits and says so.
- All of Xero's mods share one settings window, Xero's Mods: every mod installed is listed on the left with the open mod's pages under it (a mod turned off stays listed, dimmed and marked OFF, with how to turn it on; an uninstalled one leaves), and the search covers every mod's settings. The Settings button opens it at this mod.
- The game-look chat copy writes its tab names, and its tabs and the names on the game's own chat tabs follow UI Suite's chat box tab order (from its settings, else its default).
- Built with UI Suite 2.5.0's settings window fix (a long page's window box fits the window).
- The chat tab and its other settings are kept after Undo (they went to a copy Undo replaced).
- A window dragged past the screen edge logs its correction once, not every frame.
- Built with UI Suite 2.5.0's screen hooks (character select).

## HUD Layout Editor 1.7.2 — 2026-12-23

- Built with UI Suite 2.4.0's screen hooks (the Chaos Gate).

## HUD Layout Editor 1.7.1 — 2026-12-23

- The settings window can be minimized to its caption strip, like ChaosGate's own (the button left of close; the square on the strip brings it back).

## HUD Layout Editor 1.7.0 — 2026-12-22

- **Names and descriptions for Re-Fragmented's new items** (Santa Hat, Torch, Present, Golden Grunty, Fairy Codex,
  Treasure Bag, Fairy Tracer, Inventory Expansion, Magic Powder) instead of "Item 6:64": the client defines them in its
  code, not in its item catalog, and they are now read from there too.
- **Settings in a wide window of their own, in the look of ChaosGate's Insert menu** (pages on the left, cards, one row per setting with help on mouse-over, a mark and Reset when it differs from its default, right-click to reset, and a search over every setting); ChaosGate's Settings button opens it.

- **Game-look windows** (settings, **Game-look windows**; both off by default). The editor can hide some of the game's
  own windows and draw copies of them, in the game's look and in the same place at the same size. Nothing seems to
  change until you move or size a copy in edit mode, like any other window.
  - **Game-look menu and screens**: the Personal menu with its Social, Card and Party pages, its popups (SELECT and an
    entry's options), the help panel underneath, and the Skills, Items, Key Items, Discard, Status and Equipment
    screens. They are drawn in code with colours taken from the game: the black plate with the red bevelled frame,
    the slanted title tab, the red cursor bar, the feather, LB / RB, the count, the scroll bar. Status and Equipment
    show the game's own texts at the game's own places, with the face picture, icons and equipment rows as UI Suite's
    menu draws them. A popup moves and sizes with the menu. In the editor they are **HudEditor: Game menu**,
    **Game screens** and **Game help**. While editing, closed ones show with sample entries so you can place them.
  - In edit mode a copy shows only when its window was open as the editor came up (it stays, with sample entries if
    the game closes it meanwhile); closed windows no longer pop up.
  - Mouse-over help in the settings is wrapped to fit a 4:3 screen.
  - **Colours**: the game's own blue (vanilla, sampled from the Equipment screen and the Personal menu) or the colour
    Menu Colours (MenuSkin) shows the menus in. The shapes are the vanilla ones: the translucent glass plate with
    rounded corners, the light pipe along its top and the gloss band along its bottom, the pill-shaped title tab, the
    outlined cursor box.
  - Status and Equipment texts sit where the game puts them with Fragment Ultrawide too (the game squeezes them
    towards the centre). The help panels of the list screens and Equipment's hint stay the game's own (only the menu's
    help line can be hidden).
  - **Name the game's chat tabs** (on by default): the game's gradient chat window (`chat_log_gradient_window` in its
    settings.xml) draws its tabs blank; their names are written on them: All, World, Area, Party. Only while that
    window is on and neither the game-look chat nor UI Suite's chat box is drawn.
  - **Game-look chat**: the game's chat with its tabs (All, World, Area, Party, and Tell), the log with its cyan glow, the
    game's letters in the channel colours, and the line you type. Click a tab to switch it; the mouse wheel scrolls the
    log. It starts at the left edge, where Fragment Ultrawide puts the game's chat. In the editor: **HudEditor: Game chat**.
  - The game still runs its windows and takes every key; only the picture is replaced. Hide a copy in the editor and
    the game's own window shows again.
  - **Virtual Hitboxes 1.2.0's boxes follow the copies**, so a click lands on the entry you see.
  - The game's menu and chat are read with UI Suite's own readers (compiled in). Only one plugin hooks the game's menu at
    a time: UI Suite's main menu part first (its own menu replaces the game's, so the copies wait while it runs), then
    the editor, then Virtual Hitboxes (it reads along). The chat copy waits while UI Suite's chat box runs.

## HUD Layout Editor 1.6.1 — 2026-12-22

- **The main menu is back where you put it.** 1.6.0 moved saved places to UI Suite 2.3's window names, but where a
  stale `UiSuite/Main Menu##UiMenu` entry (from an older UI Suite) already existed it kept that one and left your place,
  saved under UI Suite 2.2's `Main Menu##UiMenu##UiMenu`, unused. Your place now replaces the stale one (also for the
  Shortcut Button), in the settings and in presets.
- **No more windows off screen.** A saved move that puts a window past the edge of the screen (UI Suite's chat box was
  moved 304 px below its place, off the bottom of a 1440 px screen, so it vanished whenever the editor was on) is pulled
  back in, and the corrected move is saved. A window bigger than the screen keeps its top-left corner on screen.
- **Closed windows have no box.** A window that places itself (UI Suite's Main Menu, Screens, Pages) showed a box in
  edit mode even while closed; now only while it shows, or while you have hidden it (so you can show it again).
- **Virtual Hitboxes' lights aren't a "loose drawing" any more.** With "Also edit drawing outside plugin windows" on,
  its mouse-over lights made one huge box across the screen. A plugin can now keep a window or its loose drawing out of
  the editor with `HudEditor.Fixed:<plugin>/<window>` (or `<plugin>/#overlay`) = true; Virtual Hitboxes 1.1.1 does.

## Core Pack 1.4.0 — 2026-12-22

For ChaosGate 0.8.37.1 (`core/0.8.37.1/`). Core Pack 1.3.2 stays for 0.8.36.

- ChaosGate 0.8.37 has the HUD layout and Smooth Fields code but ships it off; the pack switches both on.
- Smooth Fields keeps the game's own pipeline beside the smoothed one and swaps them at draw time, so its settings apply
  at once and turning it off needs no restart (see Smooth Fields 1.3.0).
- Overlay API version 33 (public); version markers `core patch: hud-layout 1.4.0` and `ChaosGateCorePatch`.

## HUD Layout Editor 1.6.0 — 2026-12-22

Replace the HUD Layout Editor plugin (in Core Pack 1.4.0 too). Works with Core Pack 1.3.2 on 0.8.36 and 1.4.0 on
0.8.37.1.

- Includes ChaosGate's own HUD Layout Editor 1.5.0: asks ChaosGate for the HUD hooks (0.8.37 turns them on only when a
  plugin asks; restart the game once), and they stay idle while nothing is moved.
- Works hand in hand with UI Suite 2.3 and Virtual Hitboxes 1.1: windows are found by their full ImGui name, so UI
  Suite's main menu and Shortcut Button move and stay clickable (saved places move to the new names).
- One on-screen editor at a time: opening this one closes Virtual Hitboxes' editor and the other way round.
- Tells Virtual Hitboxes where each game HUD piece is after your moves.
- Re-Fragmented Companion can open and close edit mode and reset the layout (a copy of the settings is kept).
- Keeps 1.4.1's looser match rules for party status, prompts and minimap, so they're found at other client HUD sizes.

## HUD Layout Editor 1.4.1 — 2026-12-19

Replace the HUD Layout Editor plugin. The core files are unchanged from Core Pack 1.3.2.

- HUD Layout Editor 1.4.1: the HUD report moved to the separate Mod Tools plugin, so the editor has no
  diagnostics of its own.

## HUD Layout Editor 1.4.0 — 2026-12-19

Replace the HUD Layout Editor plugin. The core files are unchanged from Core Pack 1.3.2.

- HUD Layout Editor 1.4.0:
  - **Lock** any game HUD piece or plugin window, from the toolbar or the settings list. A locked one can't be
    dragged, resized, reset or changed by a preset, even in edit mode, and the lock is saved.
  - **Show hidden game parts and menus**: unhide any game piece hidden in the editor, and show again the game's chat,
    prompt or main menu that UI Suite or UI Menu hide.
  - **For plugin authors**: `HudEditorLink.cs`, a one-file MIT helper that gives any plugin's window moving, resizing,
    hiding and locking, and lists the game parts it hides. The AppDomain keys are in the README.

## HUD Layout Editor 1.3.2 — 2026-12-19

Replace the HUD Layout Editor plugin. The core files are unchanged from Core Pack 1.3.2.

- HUD Layout Editor 1.3.2: works with UI Suite 1.0 (Skill Bar, Chatbox Replacer, Status Effects Layout and Title
  Screen Black Bars in one plugin). UI Suite counts as the replacer of the game's chat, party status and prompts, but
  only for the parts that are on, so a hidden game piece still comes back while the part that replaces it is off.
- Saved places move to the new window names once: `SkillBar/…`, `ChatboxReplacer/…` and `StatusLayout/…` become
  `UiSuite/…`, and the old UI Suite menu's `UiSuite/Menu` and `UiSuite/Menu Button` become `UiMenu/…`. Presets too.

## HUD Layout Editor 1.3.1 — 2026-12-19

Replace the HUD Layout Editor plugin. The core files are unchanged from Core Pack 1.3.2.

- HUD Layout Editor 1.3.1: a plugin window that places itself (Skill Bar, Chatbox Replacer) was moved twice when that
  plugin started after the editor, until its box was touched in the editor. It's now moved once.

## Core Pack 1.3.2 — 2026-12-19

Replace both core files. The HUD Layout Editor plugin is unchanged from 1.3.0.

- `Game.SetDisplay("draw_distance N")` is no longer accepted. Plugins can't draw players and monsters past the game's
  own Options limit (8000) any more, to follow the server's rule against showing what the game does not show. The
  list of display settings plugins may change is back to ChaosGate's own.

## Core Pack 1.3.1 — 2026-12-19

Replace both core files. The HUD Layout Editor plugin is unchanged from 1.3.0.

- Smooth Fields Softness 0 (sharp): turns the game's distance blur off, so far terrain is drawn at full detail.

## Core Pack 1.3.0 and HUD Layout Editor 1.3.0 — 2026-12-19

Replace both core files and the plugin.

HUD Layout Editor 1.3.0:

- Save and load layout presets.
- A hidden game HUD piece shows again while every plugin that replaces it is off (chat: Chatbox Replacer; party
  status: Custom HUD or Status Effects Layout; minimap: Area Map; prompts: Custom HUD or Skill Bar). Turning a mod off
  never leaves you without that part.
- Pieces moved off the picture come back to their normal place.
- HUD report: saves every HUD rect the game drew, for adding game HUD pieces that have no box yet.

Core:

- Smooth Fields Softness and Quality settings (overlay.ini `[smoothfields] softness=` and `taps=`).
- The overlay log says `core patch: hud-layout 1.3.0` at start, and the framework carries the same tag, so install
  scripts can tell the patched files from ChaosGate's own.

## Core Pack 1.2.2 — 2026-12-19

Replace both core files. The HUD Layout Editor plugin is unchanged from 1.2.0.

- The core can now run the Smooth Fields plugin (API level 24), which smooths the blurred distance in fields. It does
  nothing unless that plugin is installed and enabled.

## Core Pack 1.2.1 — 2026-12-19

Replace `overlay/chaosgate_overlay.dll`. The framework file and the HUD Layout Editor plugin are unchanged from 1.2.0.

- Fragment Ultrawide fix (Vulkan): out in fields, a second, narrower copy of the scene could show over most of the
  screen, with a hard edge near the right side. Reduced-size copies of the scene are now widened like the full-size
  one. Not yet confirmed in game.

## Core Pack 1.2.0 and HUD Layout Editor 1.2.0 — 2026-12-18

Replace both core files and the plugin. Core Pack 1.2.0 and HUD Layout Editor 1.2.0 only work together.

- Works with Fragment Ultrawide. Game HUD pieces get boxes and move from where Ultrawide puts them, and moved chat
  stays clickable.
- Plugin boxes fit what each plugin really draws, including what it draws on top of its own window, so Custom HUD and
  Area Map boxes line up with them. Their frames and contents move together.
- Windows that draw nothing visible no longer get boxes.
- The screen-wide box for drawing outside plugin windows is gone. It's off by default, with an option in settings to
  turn it back on, and old moves of it no longer apply while it's off.
- Plugin windows named only by an id show that id instead of just the plugin name.

## HUD Layout Editor 1.1.1 — 2026-12-18

- The edit mode key is now Ctrl+F7 (was Ctrl+F8).

## HUD Layout Editor 1.1.0 — 2026-12-18

HUD Layout Editor plugin:

- Plugin windows that place themselves, such as Chatbox Replacer, can be moved and resized and stay clickable where
  they are drawn. See "For plugin authors" in the README.

The HUD layout core files are unchanged from 1.0.0.

## 1.0.0 — 2026-12-18

First version, for ChaosGate 0.8.36. The Core Pack and the HUD Layout Editor plugin are both 1.0.0.

HUD layout core:

- Plugin API level 23: `HudLayout`.
- Moves, scales and hides parts of the game's HUD by redrawing each part's clip rect elsewhere, on Vulkan and DX12.
  Game memory and game files are not changed.
- Mouse input follows moved pieces marked clickable.
- Moves, scales and hides other plugins' windows and their on-screen drawing.
- Off while Fragment Ultrawide is on. `[hudlayout] enabled=0` in `overlay.ini` turns it off.

HUD Layout Editor plugin:

- On-screen edit mode, from the plugin's settings in the Insert menu or with Ctrl+F8 (Ctrl+F7 from 1.1.1).
- Drag to move, drag a corner or scroll to resize, right-click to reset, Shift to stop snapping.
- Built-in pieces: chat, minimap, party status and prompts.
- Every window of other plugins (Custom HUD, Area Map, Ping and the rest).
- Hide, Clickable, Undo, Reset, and snapping to screen edges, the centre and other pieces.
- Find more HUD pieces: adds boxes for HUD parts the built-in list doesn't cover.
