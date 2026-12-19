# Changelog

## 0.5.0 (test build)

- **Status and Equipment** are drawn by UI Menu: the game's own texts for them, where the game puts them, in UI
  Menu's window and colours. The game's picture of them is hidden; its keys and controller work as always.
- Settings: Status and Equipment can be turned off on their own under Screens (they start on).
- Shortcut, Card and Party come in the next test builds.

## 0.4.1 (test build)

- The Skills, Items, Key Items and Discard screens list their entries in one column, a vertical list that scrolls.
  The tabs stay as they are.

## 0.4.0 (test build)

- UI Menu draws the **Skills, Items, Key Items and Discard** screens itself: the game's tabs and the list for the open
  tab (names and counts, in the game's order), with the entry the game's cursor is on lit. The game's own list and its
  help line are hidden while UI Menu draws the screen.
- The game's description of each entry shows on mouse-over. Optional: the selected entry's help under the list, for a
  controller.
- A click selects an entry or opens a tab; a double-click uses the entry (one press of your confirm key). The wheel
  scrolls the list. The game's keys, prompts and actions work as always.
- Settings: Screens, with each screen on or off, and the window's size. Move it with the HUD Layout Editor
  (UiMenu / Screens); "Show hidden game parts" can bring back the game's screens.
- Status, Equipment, Shortcut, Card and Party come in the next test builds.

## 0.3.2

- Screen report: also notes controller buttons (the first report was empty because it only watched the keyboard) and
  every change of the menu's page, popup or cursor, and writes what the hook sees.

## 0.3.1

- **Screen report** (settings): press Start, walk through the game's Items, Key Items, Skills, Status, Equipment,
  Shortcut, Area Info, Card and Party screens with the keyboard, then Save. The file
  (`data\pluginConfigs\UiMenu\menu-report.txt`) lists which navigation keys you pressed and which of the menu's
  numbers changed, so UI Menu can draw those screens itself next. It only reads, and pauses while you type in chat.

## 0.3.0

- The game's help line under the menu is hidden while UI Menu draws the menu. Hold the mouse over an entry to see the
  same help in a box instead (**Help on mouse-over**, on by default).
- The menu button opens the menu again: a click now sends the game's menu key as a real key press while the game has
  focus, because the game reads that key from the keyboard, not from window messages.
- The menu and the menu button no longer move by dragging during play. Move them with the HUD Layout Editor. Your
  current places are kept, and Reset menu place / Reset button place still work.
- The places found in the game are looked up again once, for the help line.

## 0.2.0

- Works with HUD Layout Editor 1.4.0: a lock set in the editor stops the menu and the menu button from being dragged,
  and the game's own main menu is listed under **Show hidden game parts and menus**, so you can show it again from
  there while UI Menu is on.

## 0.1.0 (UI Menu)

- The main menu that was UI Suite 0.3.0 is now its own plugin, UI Menu, with a low version number while it is tested.
  UI Suite is now Skill Bar, Chatbox Replacer, Status Effects Layout and Title Screen Black Bars in one plugin.
- Your menu settings are copied from UI Suite 0.3.0 (`data/pluginConfigs/UiSuite/config.json`) the first time.
- In the HUD Layout Editor the menu and its button are now **UiMenu / Menu** and **UiMenu / Menu Button**: place them
  again, or let HUD Layout Editor 1.3.2 carry the old positions over.
- For other plugins: `AppDomain` data `UiMenu.MenuOpen` (was `UiSuite.MenuOpen`).

## Before 0.1.0: UI Suite 0.1.0 to 0.3.0

### 0.3.0

- Sub-menus: when the game opens a popup list (an item's choices, party actions, Yes/No and so on), UI Suite showed it
  in its own window beside the menu, with the game's own texts and cursor, and hides the game's popup. Click an option
  to pick it, use Back to close it. Long lists scroll.
- The lit entry now follows the game's cursor when you move with the keyboard or a controller. The top-level list keeps
  its own cursor (one per page), which 0.2 didn't read, and clicks now move that cursor.
- The mouse wheel over the menu moves the cursor one entry per notch. The camera doesn't zoom while the pointer is
  over the menu.

### 0.2.1

- Fixed "ChaosGate refused the hook" (menu drawn 0 times). ChaosGate only patches code inside one aligned 8-byte
  block, and the calls UI Suite hooked could cross one. The hook now sits on the first five bytes of the menu's draw
  function, which always fit. It still uses no debug-register slots, so it can't clash with Custom HUD or Status Layout.

### 0.2.0

- Removed Optimize Equipment, its menu button and settings, and the bag copy in diagnostics. It scored gear with item
  stats read from the game's data that the game itself may not show, which the server's plugin rules don't allow.
- The menu's footer now has two buttons: Shortcuts and Close.

### 0.1.0

- First version.
- New M menu that replaces the game's top-level menu. It shows the game's own entries and cursor, is clickable, can be moved by dragging or with the HUD Layout Editor, and follows Menu Colours, with a vanilla default.
- Shortcuts button that opens Skill Bar's Shortcut Picker.
- Optimize Equipment: a class selector, level and focus, a preview of the best gear you carry, and a confirm press that opens the Equipment page.
- An on-screen menu button.
- Settings in the Insert menu: keys (with Learn), click mode, colours, size, width and opacity, plus status and diagnostics.
