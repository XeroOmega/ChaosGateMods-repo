# Changelog

## 1.0.5 (2026-12-19)

- With Menu Colours on, the chat box now really looks like its menus. 1.0.4 only used Menu Colours' near-black
  background value, which at the chat's see-through opacity looked the same as the plain game chat. It now takes the
  window colour from the menu art Menu Colours made (for crimson, a dark red-brown), draws a lighter title strip and the
  menus' edge colour around it, and lights the chosen tab and the line under the tabs in the accent colour.
- While following Menu Colours the background has its own opacity, 0.85 by default, like the nearly solid menus. The
  **Background** slider changes that one while Menu Colours is in use, and the game-style 0.55 otherwise.
- The log notes which Menu Colours it is following, for bug reports.

## 1.0.4 (2026-12-19)

- Follows **Menu Colours** (the MenuSkin plugin): the chat box background and its highlights (the chosen tab, the
  typing outline, the unread count) use the menu background and accent you picked there, and change when you switch
  colours. When Menu Colours is turned off, set to Off, or not installed, the chat box goes back to the game's own
  chat colours (black window, white highlights), so nothing is left half-styled. Chat text keeps its channel colours.
  **Follow Menu Colours** in Settings, Colours, turns this off.
- The Clean style no longer uses the ChaosGate theme accent by default; it uses the same game colours, or Menu Colours.
- Safer hook: the hook's own code now saves and restores the register it borrows, so it is correct whatever game
  instruction it moves aside.

## 1.0.3 (2026-12-18)

- New **Original** style, now the default: closer to the game's own chat window. Flat black background at the game's
  55% opacity, square corners, the tabs as a row of boxes with the chosen one lit, and the game's default colours
  (Area white, Party blue, World red, Tell yellow, yellow timestamps). The 1.0.2 look is still there as **Clean**
  (Settings, Style). Colours you changed yourself are kept.
- Collapsing now folds the box down: the bar stays at the bottom edge, next to where you type. **Collapse down to the
  bottom edge** in Settings switches back to the top.

## 1.0.2 (2026-12-18)

- Works alongside Custom HUD. Custom HUD finds the same game code by its first bytes, and 1.0.1 put its hook there,
  so Custom HUD didn't start when Chatbox Replacer loaded first. The hook now sits a little further in and leaves those
  bytes as they are.
- Tested against game builds v0.1.704a, v0.1.742a and v0.1.825a.

## 1.0.1 (2026-12-18)

- The chat box can now be dragged anywhere in the game window, including the black bars beside a 16:9 picture on
  21:9 and other wide screens. 1.0.0 stopped it at the edge of the picture. A position you set in 1.0.0 is kept.

## 1.0.0 (2026-12-18)

First version, for Re-Fragmented v0.1.742a and ChaosGate 0.8.33 or later.

- Replaces the game's chat log with a cleaner chat box: tabs for All, Area, Party, World, Tell and System, mouse wheel
  scrolling with a jump-to-newest button, and wrapped lines.
- Collapses to a slim bar with an unread count and the newest line, by button, click, a key (F5 to F12) or after some
  idle time.
- Click the input line or press Enter to chat; A, P, W and T buttons type the channel command.
- Move by dragging the tab bar, resize from the corner, or with HUD Layout Editor 1.1.0 or later, where it stays
  clickable.
- Settings for text size, background, text shadow, timestamps, channel tags and colours.
- Finds the game's chat by a text in the game's chat code, so it doesn't depend on fixed addresses.
