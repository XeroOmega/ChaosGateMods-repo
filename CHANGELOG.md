# Changelog

## 2027-01-02: ChaosGate 0.8.48 has the Core Pack's changes built in; Smooth Fields 1.3.2

- ChaosGate merged Xero's pull request #8 (0.8.48): HUD layout, Smooth Fields, `TextureSwap.Update` and the HUD clip
  overrides are in stock ChaosGate, so players on 0.8.48 or later need no Core Pack. UI Suite, the HUD Layout Editor and
  Smooth Fields already recognise such a build.
- Smooth Fields 1.3.2: on such a build the first turn-on needs one restart; its Status card and About say so.

## 2027-01-01: Simple-ModLink step 1: UI Suite 2.6.3, HUD Layout Editor 1.8.3, Mouse Look 2.0.2, Mod Tools 1.5.4

- **Simple-ModLink** (`source/Shared/ModLink`, [docs/ModLink.md](docs/ModLink.md)) is one shared link Xero's mods
  compile in. Step 1 is in:
  - one call hooker, which hooks the game's calls and leaves the function's start as the game has it;
  - the **hook list** (`ModLink.Hooks.v1`, plain data that any modder can read);
  - a shared sites cache (`xero-sites.txt`).
- UI Suite's and Mouse Look's hooks go through it. A function another Xero mod already hooks is left alone, with both
  mods named in the log.
- Mod Tools' Linked mods page shows the hook list, and warns when two mods hook one function.

## 2027-01-01: UI Suite 2.6.2, Mouse Look 2.0.1, HUD Layout Editor 1.8.2, Window Control 1.0.4, Core Pack 1.8.0 for ChaosGate 0.8.46

- **Windows+** (UI Suite) and **Mouse Look 2.0** are open to every player: no developer key needed. Windows+ still
  needs the Core Pack.
- **Core Pack 1.8.0** (`core/0.8.46/`) for ChaosGate 0.8.46 replaces 1.7.1. With it, character select's video plays
  under your character and long weapons aren't cut off.
- **UI Suite 2.6.2**:
  - RANKING in UI Suite's windows (Windows Basic and Windows+).
  - GUILD and BBS have their own title videos (`packs/UiSuite`).
  - Character select, the shortcut picker and the town card work on client 0.1.825a_1.
- **UI Suite 2.6.1 / HUD Layout Editor 1.8.1**: works next to other mods that change the same menus (Gear Specific
  Shortcuts, Word List Notes, Trade Tabs, Chaos KBM).
- **Mouse Look 2.0.0**: choose who holds the mouse (Chaos KBM keeps it on Auto), and R toggles mouse look.
- `test-pack/` (temporary): notes for testing on stock ChaosGate, and all six title videos in two zips.

## 2027-01-01: UI Suite 2.6.0, HUD Layout Editor 1.8.0, Core Pack 1.7.1 for ChaosGate 0.8.46

- Works with the Re-Fragmented client 0.1.825a_1 (the older client keeps working), and starts about 3 s sooner.
- **Core Pack 1.7.1** for ChaosGate 0.8.46: the HUD layout works with the new client's HUD.
- HUD Layout Editor: **Unlock all**.

## 2026-12-27: Core Pack 1.6.0 for ChaosGate 0.8.44

- **Core Pack 1.6.0** (`core/0.8.44/`): the same features on 0.8.44's overlay and framework.

## 2026-12-24: Virtual Hitboxes retired into the HUD Layout Editor

- **Virtual Hitboxes** is no longer a plugin of its own: HUD Layout Editor 1.7.3 runs it (its boxes, its editor on
  Ctrl+F6, its settings as Hitboxes pages). Settings and boxes carry over from `data\pluginConfigs\VirtualHitboxes`.
  The separate plugin is gone from `repo.json`: turn it off or remove it in the Insert menu; until then the editor's
  part waits. Its last version was 1.2.3. Virtual Hitboxes now needs the Core Pack, like the editor.

## 2026-12-23: Core Pack 1.5.0 for ChaosGate 0.8.38

- **Core Pack 1.5.0** (`core/0.8.38/`), for ChaosGate 0.8.38: the same change as before (HUD layout and Smooth Fields
  on; Smooth Fields' settings, on and off apply at once; the ultrawide chat shader leaves the client's gradient chat
  window alone), on the 0.8.38 overlay and framework. It ships HUD Layout Editor 1.7.3 and Smooth Fields 1.3.1.
  Core Pack 1.4.0 for 0.8.37.1 and 1.3.2 for 0.8.36 stay available.

## 2026-12-22: UI Suite 2.3.1, Virtual Hitboxes 1.2.0, HUD Layout Editor 1.7.0, Mouse Look & Buttons 1.0.0, Far View 1.2.0, Display Toggles 1.1.0

- **Every mod's settings in a wide window** in the look of ChaosGate's Insert menu, in gold and black with .hack-style glyphs along its top bar: pages on the left, cards, one row per setting with help, a changed mark and Reset (right-click too), and a search over every setting. ChaosGate's Settings button opens it; its small window keeps a summary. Display Toggles, Far View and Mouse Look & Buttons now need plugin API level 13 (ChaosGate 0.8.18 or later).

- **Mouse Look & Buttons 1.0.0** (new): the ReFragmented Linux Companion's mouse look, scroll zoom and button bindings
  inside the game, for Windows and Linux alike; no X11 helper or Wayland worker. Imports the Companion's settings and
  bindings; Companion 4.24.0 leaves the input to it while it is on.
- **UI Suite 2.3.1**: the game's OK / Cancel confirm drawn out of the bottom of the menu; a diagnostic that names the
  game's own screens and popups (off by default).
- **UI Suite 2.3.1, HUD Layout Editor 1.7.0**: Re-Fragmented's new items (Santa Hat, Torch, Present, ...) show their
  names and descriptions instead of "Item 6:64".

- **UI Suite 2.3.1**: menu clicks work again (UI Suite runs a click itself when Virtual Hitboxes didn't); the log says
  whether the game runs its chat log draw, to find why the chat box stays hidden on ChaosGate 0.8.37.1.
- **Virtual Hitboxes 1.2.0**: boxes over the game's own menu, sub-menus and Skills/Items/Key Items/Discard screens
  without UI Suite (UI Suite's readers compiled in; one plugin hooks the menu at a time, UI Suite first); tells the plugin when it ran its box; logs the first 40 clicks of a game start; its lights
  no longer show as a huge "loose drawing" in the HUD Layout Editor.
- **HUD Layout Editor 1.7.0**: game-look windows: the game's menu, its pages and popups, its Skills, Items, Key Items,
  Discard, Status and Equipment screens and its chat hidden and drawn again in the game's look, in the same place, to
  move and size like any window; Virtual Hitboxes' boxes follow them.
- **HUD Layout Editor 1.6.1**: the main menu's place from UI Suite 2.2 replaces the stale one 1.6.0 kept; a window a
  saved move put off screen (UI Suite's chat box) is brought back in; closed windows have no box in edit mode;
  `HudEditor.Fixed:<key>` keeps a plugin's window or loose drawing out of the editor.

## 2026-12-22: ChaosGate 0.8.37.1, Core Pack 1.4.0, UI Suite 2.3.0, HUD Layout Editor 1.6.0, Virtual Hitboxes 1.1.0, Smooth Fields 1.3.0

- **Core Pack 1.4.0 for ChaosGate 0.8.37.1** (`core/0.8.37.1/`): ChaosGate 0.8.37 ships the HUD layout and Smooth Fields
  code switched off; the pack switches it on, and Smooth Fields settings apply at once. Core Pack 1.3.2 stays for 0.8.36.
- **UI Suite 2.3.0**: the menu works with the HUD Layout Editor again (full window names), every click runs once
  (through Virtual Hitboxes or UI Suite, never both), clickable tabs, the game's own menu and screens clickable with
  Virtual Hitboxes, Status/Equipment fit, Card portrait and click-to-type, Member Address names, Right Ctrl + wheel
  window sizes, show-all-windows in the Insert menu, 10 more frames, no chat seam lines, earlier title bars.
  See `docs/UiSuite/CHANGELOG.md`.
- **HUD Layout Editor 1.6.0**: ChaosGate's 1.5.0 changes (asks for the HUD hooks), full window names, one editor at a
  time with Virtual Hitboxes, HUD places for Virtual Hitboxes, Companion commands.
- **Virtual Hitboxes 1.1.0**: rebuilt as one click path for UI Suite and the game's HUD, with an editor that no longer
  blocks other plugins; link version 2 for plugin authors.
- **Smooth Fields 1.3.0**: live settings with Core Pack 1.4.0; the request is no longer dropped at game exit.

## 2026-12-22: Virtual Hitboxes 1.0.0, UI Suite 2.2.0 & HUD Layout Editor 1.4.1 (corrected)

- **Virtual Hitboxes 1.0.0**: first version (`docs/VirtualHitboxes/README.md`).
- **UI Suite 2.2.0** and **HUD Layout Editor 1.4.1**: this entry first listed changes those builds didn't contain (window
  name fixes, `RequestHudLayout`, and the UI Suite items under "2026-12-20: UI Suite 2.2.0" below). They are in UI Suite
  2.3.0 and HUD Layout Editor 1.6.0. The HUD Layout Editor 1.4.1 build did have looser match rules for party status,
  prompts and minimap at other client HUD sizes.

## 2026-12-20: documentation refresh

- New **README** with a feature table, requirements, install steps (in game, Core Pack, by hand) and usage for every
  mod.
- Diagnostics and tools now have their own readmes: `diagnostics/README.md` for **Mod Tools** 1.2.0 (updated in its
  package too) and `tools/README.md` for the plugin-list scripts, Core Pack build and CI workflows.
- Per-mod readmes updated with requirements, current install paths and the UI Suite 2.2.0 windows/features; HUD Layout
  Editor and Smooth Fields changelogs label the plugin and Core Pack version series separately.

## 2026-12-20: UI Suite 2.2.0 (planned items, shipped in 2.3.0)

These were announced for 2.2.0 but shipped in UI Suite 2.3.0 (2026-12-22), some in a different form:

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
