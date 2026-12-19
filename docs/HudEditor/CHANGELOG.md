# Changelog

## 1.3.3 (2026-12-19)

Replace the HUD Layout Editor plugin. The core files are unchanged from 1.3.2.

- HUD Layout Editor 1.3.1: a plugin window that places itself (Skill Bar, Chatbox Replacer) was moved twice when that
  plugin started after the editor, until its box was touched. It's now moved once.

## 1.3.2 (2026-12-19)

Replace both core files. The HUD Layout Editor plugin is unchanged from 1.3.0.

- `Game.SetDisplay("draw_distance N")` is no longer accepted. Plugins can't draw players and monsters past the game's
  own Options limit (8000) any more, to follow the server's rule against showing what the game does not show. The
  list of display settings plugins may change is back to ChaosGate's own.

## 1.3.1 (2026-12-19)

Replace both core files. The HUD Layout Editor plugin is unchanged from 1.3.0.

- Smooth Fields Softness 0 (sharp): turns the game's distance blur off, so far terrain is drawn at full detail.
- `Game.SetDisplay("draw_distance N")` is accepted (250 to 24000, the client's own range), for plugins such as Far View.

## 1.3.0 (2026-12-19)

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

## 1.2.2 (2026-12-19)

Replace both core files. The HUD Layout Editor plugin is unchanged from 1.2.0.

- The core can now run the Smooth Fields plugin (API level 24), which smooths the blurred distance in fields. It does
  nothing unless that plugin is installed and enabled.

## 1.2.1 (2026-12-19)

Replace `overlay/chaosgate_overlay.dll`. The framework file and the HUD Layout Editor plugin are unchanged from 1.2.0.

- Fragment Ultrawide fix (Vulkan): out in fields, a second, narrower copy of the scene could show over most of the
  screen, with a hard edge near the right side. Reduced-size copies of the scene are now widened like the full-size
  one. Not yet confirmed in game.

## 1.2.0 (2026-12-18)

Replace both core files and the plugin. Core 1.2.0 and HUD Layout Editor 1.2.0 only work together.

- Works with Fragment Ultrawide. Game HUD pieces get boxes and move from where Ultrawide puts them, and moved chat
  stays clickable.
- Plugin boxes fit what each plugin really draws, including what it draws on top of its own window, so Custom HUD and
  Area Map boxes line up with them. Their frames and contents move together.
- Windows that draw nothing visible no longer get boxes.
- The screen-wide box for drawing outside plugin windows is gone. It's off by default, with an option in settings to
  turn it back on, and old moves of it no longer apply while it's off.
- Plugin windows named only by an id show that id instead of just the plugin name.

## 1.1.1 (2026-12-18)

- The edit mode key is now Ctrl+F7 (was Ctrl+F8).

## 1.1.0 (2026-12-18)

HUD Layout Editor plugin:

- Plugin windows that place themselves, such as Chatbox Replacer, can be moved and resized and stay clickable where
  they are drawn. See "For plugin authors" in the README.

The HUD layout core files are unchanged from 1.0.0.

## 1.0.0 (2026-12-18)

First version, for ChaosGate 0.8.36.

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
