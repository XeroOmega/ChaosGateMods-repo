# Changelog

## 0.3.0

- Sub-menus: when the game opens a popup list (an item's choices, party actions, Yes/No and so on), UI Suite shows it
  in its own window beside the menu, with the game's own texts and cursor, and hides the game's popup. Click an option
  to pick it, use Back to close it. Long lists scroll.
- The lit entry now follows the game's cursor when you move with the keyboard or a controller. The top-level list keeps
  its own cursor (one per page), which 0.2 didn't read, and clicks now move that cursor.
- The mouse wheel over the menu moves the cursor one entry per notch. The camera doesn't zoom while the pointer is
  over the menu.

## 0.2.1

- Fixed "ChaosGate refused the hook" (menu drawn 0 times). ChaosGate only patches code inside one aligned 8-byte
  block, and the calls UI Suite hooked could cross one. The hook now sits on the first five bytes of the menu's draw
  function, which always fit. It still uses no debug-register slots, so it can't clash with Custom HUD or Status Layout.

## 0.2.0

- Removed Optimize Equipment, its menu button and settings, and the bag copy in diagnostics. It scored gear with item
  stats read from the game's data that the game itself may not show, which the server's plugin rules don't allow.
- The menu's footer now has two buttons: Shortcuts and Close.

## 0.1.0

- First version.
- New M menu that replaces the game's top-level menu. It shows the game's own entries and cursor, is clickable, can be moved by dragging or with the HUD Layout Editor, and follows Menu Colours, with a vanilla default.
- Shortcuts button that opens Skill Bar's Shortcut Picker.
- Optimize Equipment: a class selector, level and focus, a preview of the best gear you carry, and a confirm press that opens the Equipment page.
- An on-screen menu button.
- Settings in the Insert menu: keys (with Learn), click mode, colours, size, width and opacity, plus status and diagnostics.
