# Changelog


> Virtual Hitboxes is now part of the HUD Layout Editor (1.7.3 and later). This changelog ends at 1.2.3; later changes are in the HUD Layout Editor's.
> The standalone plugin is retired (2026-12-25): its source is in `source/HudEditor/Hitboxes/`, its link for other plugins in `source/VirtualHitboxesLink/`.

## 1.2.3 (2026-12-23)

- All of Xero's mods share one settings window, Xero's Mods: every mod installed is listed on the left with the open mod's pages under it (a mod turned off stays listed, dimmed and marked OFF, with how to turn it on; an uninstalled one leaves), and the search covers every mod's settings. The Settings button opens it at this mod.
- Boxes work with ChaosGate's Insert menu open: a click or the mouse-over light goes to the box wherever none of the overlay's windows is over it (before, every box but those whose plugin clicks them itself was off while the Insert menu was open).
- Clicks on the game's menus move its cursor faster (a shorter wait after the cursor is set and before the confirm).
- UI Suite's character select entries come in as boxes on a "Character select" screen.
- A key's release reaches the game even when it lost focus while the key was down (it could stay held).
- A box another plugin published with bad numbers is dropped instead of stopping the update every frame.
- Resizing your own box from its left or top corner stops at the smallest size instead of sliding the box.
- Built with UI Suite 2.5.0's screen hooks (character select).

## 1.2.2 (2026-12-23)

- Built with UI Suite 2.4.0's screen hooks (the Chaos Gate).

## 1.2.1 (2026-12-23)

- Its debug logging (the first clicks, the game menu's box placement and each screen's clip rects) moved to Mod Tools; Virtual Hitboxes keeps only a dormant tap that Mod Tools switches on.
- The settings window can be minimized to its caption strip, like ChaosGate's own (the button left of close; the square on the strip brings it back).

## 1.2.0 (2026-12-22)

- **Settings in a wide window of their own, in the look of ChaosGate's Insert menu** (pages on the left, cards, one row per setting with help on mouse-over, a mark and Reset when it differs from its default, right-click to reset, and a search over every setting); ChaosGate's Settings button opens it.

- **The game's own menu and screens without UI Suite.** The Personal menu, its sub-menus (the options of an entry) and
  the Skills, Items, Key Items and Discard screens get a box per entry and tab. A click moves the game's cursor there and
  presses its confirm key once the mouse button is up (as UI Suite does); a list entry is selected by a click and used
  by a second one; a tab opens that tab. Setting: **Boxes over the game's own menu and screens** (on), with what it is
  doing beside it.
- **Outline boxes while the HUD Layout Editor edits is off by default** (turned off once in your settings; turn it on
  again there). Mouse-over help in the settings is wrapped to fit a 4:3 screen.
- **Profiles: which boxes run, switched live.** Settings, **Boxes that run**: Both (default), Vanilla (the boxes over
  the game's own HUD, menu and screens, also when the HUD Layout Editor draws them), Mods (the boxes UI Suite and other
  plugins give their windows) or None. **Ctrl+Shift+F6** goes to the next one and says which; other plugins and the
  Companion can set it too (`VirtualHitboxes.SetProfile`, command `Profile:vanilla`). Your own boxes run in all but
  None; the editor shows every box.
- **No more turning it off and on between UI changes.** A plugin that starts while another one has the game's menu
  hooked can't find the menu's code (it is changed by that hook); it now takes the places the first one found, so
  Virtual Hitboxes started (or reloaded) while the HUD Layout Editor or UI Suite holds the menu reads along at once, and
  takes the menu over by itself when they let go.
- **Follows the HUD Layout Editor's game-look windows** (HUD Layout Editor 1.7.0): while the editor draws its copies of
  the game's menu and screens, it holds the game's menu; Virtual Hitboxes reads along and puts the boxes where the copies
  are, moved and sized as you set them in the editor.
- It uses UI Suite's own menu and screen readers (the same code, compiled in). Only one plugin hooks the game's menu at
  a time, UI Suite first, then the HUD Layout Editor, then Virtual Hitboxes: while UI Suite's main menu part runs, UI
  Suite reads it and gives the game's menu its boxes; when that part is off or UI Suite isn't loaded, Virtual Hitboxes
  reads it. They hand it over by themselves.
- **Measured on the game's own windows**, in the game's HUD units, so they follow them at any window size and with
  Fragment Ultrawide (the windows keep the centre of its 16:9 strip):
  - Personal menu, and the Social, Card and Party pages: a box per entry.
  - A popup (an entry's options, the shortcut's SELECT): centred, as wide as its longest option.
  - Skills, Items, Key Items, Discard: 8 rows, the tab header (each part opens a tab) and **LB / RB** boxes that
    open the tab before and after.
  - Status (LB, RB, the five equipment rows), Equipment (the equipped item, the available ones) and the Shortcut
    screen (LB/RB/LT/RT + A/Y/X/B): boxes you can give a key in the editor.
  - Settings, **Where the game draws its menu and lists**: sliders for the menu and list place, row spacing, box
    height and width, and the edge each keeps. Earlier guessed places, and editor moves made to line those boxes up,
    are reset once.
- **Rounded boxes.** Every box has a Corner rounding (editor, the box's window; Pill for round buttons), and its
  rounded corners don't take clicks. The game's rows are slightly rounded, LB and RB are pills.
- While the game's menu or a screen is up, the HUD boxes under it (party status, prompts, minimap) step aside; the
  chat box stays.
- A walk to an entry stops when the game's cursor doesn't follow the arrow keys.

- Also from 1.1.1 (not released on its own):
- Tells a plugin when it ran one of its boxes (`VirtualHitboxes.Fired`, `VirtualHitboxesLink.LastFired`), so UI Suite
  2.3.1 runs a menu click itself only when Virtual Hitboxes didn't.
- Its lights and labels are kept out of the HUD Layout Editor (1.6.1 or later), which showed them as one huge "loose
  drawing" box; they sit on the boxes they light.
- The game log says what became of the first 40 left clicks of each game start: the box under the mouse, and why it
  ran or not (another window in front, the game not focused, the Insert menu open...). For bug reports.

## 1.1.0 (2026-12-22)

- Rebuilt to work with UI Suite 2.3, the HUD Layout Editor 1.6 and every other window:
  - A click is handled once. Virtual Hitboxes runs the clicks of UI Suite's menu, screens and pages (UI Suite handles
    them itself when Virtual Hitboxes is off); it no longer posts Enter or Esc on top of UI Suite's own click.
  - No click goes through another plugin's window, the Insert menu, or the game while it is in the background.
  - Boxes are where the windows are drawn, after the HUD Layout Editor's moves and scales; the game's HUD boxes follow
    the editor's HUD moves.
  - The game's own menu and list screens get boxes (with UI Suite 2.3) when UI Suite's own are off.
  - HUD boxes do nothing (and don't light up) until you give them a key.
- Editor: no longer blocks other plugins' clicks; closes when the HUD Layout Editor opens and the other way round;
  Shift+drag moves every box of a screen; boxes can be pinned to a window; keys are bound by pressing them.
- Re-Fragmented Companion can open and close the editor and reset the boxes (a copy is kept).
- The colours follow UI Suite's menu palette (or MenuSkin's) as they change.
- Link version 2 for other plugins (`Link/VirtualHitboxesLink.cs`); version 1 is gone.
- 1.0.0 boxes are kept as your own boxes.

## 1.0.0 (2026-12-22)

- Initial release: automatic virtual hitboxes for UI Suite menus/screens/chat and vanilla HUD regions, independent **Ctrl+F6** light-green editor overlay, dedicated **Hitbox Properties** window with human-readable key bindings, MenuSkin hover highlights and `VirtualHitboxesLink.cs` companion helper.
