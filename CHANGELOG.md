# Changelog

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
- Versions: Display Toggles 1.0.0, Far View 1.1.0, HUD Layout Editor 1.4.1, Smooth Fields 1.2.0, UI Menu 0.5.2, UI Suite 1.1.2; Core Pack 1.3.2 for ChaosGate 0.8.36
