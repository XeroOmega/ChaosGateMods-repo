# Changelog

## 2026-12-22: Virtual Hitboxes 1.0.0, UI Suite 2.2.0 & HUD Layout Editor 1.4.1

- **New mod: Virtual Hitboxes 1.0.0** (`docs/VirtualHitboxes/README.md`). Draws invisible clickable hitboxes over menu rows, sub-menus, screens, chat box controls and vanilla HUD elements. Hover highlights follow your MenuSkin palette; press **Ctrl+F6** anywhere in game to open the light-green editor overlay, click any hitbox for a dedicated **Hitbox Properties** window, drag/resize boxes, lock them to `HudEditor` windows and bind human-readable keys.
- **UI Suite 2.2.0:** Fixed `##UiMenu` SelfPlaced keys (`MenuWindow`, `ButtonWindow`, `ScreenWindow`, `PageWindow`) so `HudEditor` moves and clicks align cleanly; added drop-in `VirtualHitboxesLink.cs` publishing for Main Menu, Sub-menu, Screens and Chatbox Replacer, and cleared hitboxes automatically on dispose.
- **HUD Layout Editor 1.4.1:** Calls `context.RequestHudLayout(true)` on startup for ChaosGate's on-demand HUD hook update and adds multi-scale clip rules for non-`1.0` client HUD scales.

## 2026-12-20: documentation refresh

- New **README** with a feature table, requirements, install steps (in game, Core Pack, by hand) and usage for every
  mod.
- Diagnostics and tools now have their own readmes: `diagnostics/README.md` for **Mod Tools** 1.2.0 (updated in its
  package too) and `tools/README.md` for the plugin-list scripts, Core Pack build and CI workflows.
- Per-mod readmes updated with requirements, current install paths and the UI Suite 2.2.0 windows/features; HUD Layout
  Editor and Smooth Fields changelogs label the plugin and Core Pack version series separately.

## 2026-12-20: UI Suite 2.2.0

- Title Bars timing fix: reduced `LoginSettleSeconds` from 1.5s to 1.0s, added `TitleTransitionStart = 0.1s` for smoother transitions.
- Main Menu & Items menu Insert-overlay pinning: track `_menuWasOpenBeforeInsert` state to restore pinned visibility after Insert closes.
- Main Menu click & hitbox fixes: hover tracking with immediate activation (`_hoverOption`, `_hoverEntry`) for reliable click detection on already-hovered items.
- Item / Key / Discard clickable category tabs: direct tab switching via `SwitchTab()` using CompareExchange writes without packed cursor validation.
- Status & Equipment tighter fit: window width calculated based on actual content width instead of full window width.
- Card screen portrait rendering: extended portrait display from Status (ID 6) to Card screen (ID 10).
- Card screen text input selection: clickable dummy element over text area sets `_keyInText` only after user clicks, preventing auto-capture on open.
- Member Address left-column hitboxes: restricted hover/click hitboxes strictly to player names column (excludes level/status columns).

- UI Suite 2.1.0: each window's own frame, frame size, frame position and text size (settings or the window's Look button with the Insert menu open); each skill bar slot's own border and size.
- UI Suite 2.0.1: element icons on the Equipment and Status screens; the game's "△ button: view status." box is hidden under UI Suite's Equipment screen.
- UI Suite 2.0.0: UI Menu is now UI Suite's Main menu part, with your settings carried over. UI Menu is no longer
  listed on its own: turn it off once UI Suite 2.0.0 is in.

## 2026-12-20: UI Menu 0.8.3, UI Suite 1.6.0

- UI Suite 1.6.0: Active or Selectable per shortcut slot in the Shortcut Picker, with a gold flag on Selectable slots.
- UI Suite 1.5.0: 26 window frames (Window frame in UI Suite's settings, with Frame size) that stretch or shrink to fit the chat box, the Shortcut Picker and UI Menu's windows; Default keeps each window's own look.
- UI Menu 0.8.3: uses UI Suite's window frame round its windows.
- UI Suite 1.3.4: a cleaner Shortcut Picker that opens in the middle of the screen; keyboard and controller can pick up a skill or item and drop it on a slot, and while it is open the game ignores keys and the D-pad (the stick still moves the character).
- UI Menu 0.7.3 (testing): Shortcut (click, keyboard or controller) opens the Shortcut Picker; the Shortcuts button is gone from the menu; Status shows your character's face picture, the same one the game's own Status screen shows, for every character with nothing to set; a double-click on the selected entry uses it.

## 2026-12-19: UI Menu 0.6.0

- UI Menu 0.6.0 (testing): the game's icons in the lists and beside equipment; Status and Equipment spacing;
  Mod Tools 1.2.0 (game textures finder).

## 2026-12-19: UI Menu 0.5.5

- UI Menu 0.5.5 (testing): clicks no longer jump tabs; Equipment mouse-over box with the game's comparison.

## 2026-12-19: UI Menu 0.5.4

- UI Menu 0.5.4 (testing): clicks in sub-menus and screen lists (arrow keys were sent as number pad keys); Equipment
  selection box.

## 2026-12-19: UI Menu 0.5.3 clicks, Mod Tools 1.1.0

- UI Menu 0.5.3 (testing): mouse clicks walk the game's cursor with its arrow keys when it doesn't keep the one UI Menu sets;
  real key presses; a selection box on the list screens. Mod Tools 1.1.0: screen snapshot.

## 2026-12-19: diagnostics split out into Mod Tools

- New **Mod Tools** 1.0.0, a separate diagnostics plugin (in `diagnostics/` and `ChaosGateMods-tools-<date>.zip`, not
  in the plugin lists): plugin status, chat channel numbers, the UI Menu screen report and the HUD report, plus the
  offline tests. The screen report now notes keys only while the game window has focus.
- UI Suite 1.1.2, UI Menu 0.5.2 (testing) and HUD Layout Editor 1.4.1 (HUD Layout 1.3.6) carry no diagnostics of their
  own any more. The core files are unchanged.

## 2026-12-19: UI Menu 0.5.1 (testing) and UI Suite 1.1.1

- UI Suite 1.1.1: the skill bar no longer offers other plugins a copy of your bags; nothing uses it any more.
- UI Menu 0.5.1 (test build): its own Skills, Items, Key Items, Discard, Status and Equipment screens, with the game's tabs and lists,
  the game's cursor lit, help on mouse-over, one scrolling column per tab, click to select and double-click to use; the game's keys and prompts work
  as always. Shortcut, Card and Party come next.

## 2026-12-19: UI Suite 1.1.0

- UI Suite 1.1.0: chat box shapes, gradients, text styles and custom colours (Menu Colours still followed); chat tabs
  can be re-sorted and pulled out into their own windows; the skill bar shows the game's default keyboard keys.
- HUD Layout Editor 1.4.0: lock any window or HUD piece (saved, kept in edit mode), show again any game HUD part or menu
  that the editor or a plugin hides, and `HudEditorLink.cs`, a one-file helper for other mods' windows.
- UI Menu 0.3.2 (testing): works with the editor's locks and its "show the game's menu" switch; help on mouse-over in
  place of the game's help line; the menu button opens the menu again; the menu and button move only in the editor.

## 2026-12-19: UI Suite 1.0.0

- Skill Bar, Chatbox Replacer, Status Effects Layout and Title Screen Black Bars are merged into **UI Suite** 1.0.0,
  one plugin with a part for each, and are no longer in `repo.json`. Their settings are carried over.
- The main menu that was UI Suite 0.3.0 is now **UI Menu** 0.1.0 (testing), with its settings carried over.
- HUD Layout Editor 1.3.2: works with UI Suite's parts and moves saved window places to the new names.

## 2026-12-19: first public release

- Third-party plugin lists for ChaosGate and Re-Fragmented Companion: `repo.json` (plugin-only mods) and
  `repo-core.json` (mods that need the Core Pack).
- Opt-in Core Pack for ChaosGate 0.8.36 with version-checked install and undo scripts for Windows and Linux.
- Daily check and build of a Core Pack for new ChaosGate releases.
- Licences: MIT for plugins and tools, MPL-2.0 for the core patch.
- Versions: Display Toggles 1.0.0, Far View 1.1.0, HUD Layout Editor 1.4.1, Smooth Fields 1.2.0, UI Suite 2.1.0; Core Pack 1.3.2 for ChaosGate 0.8.36
