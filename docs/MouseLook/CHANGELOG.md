# Changelog

## 1.0.0 (2026-12-22)

- The settings start with an About page that explains the mod's features in plain words.
- All of Xero's mods share one settings window, Xero's Mods: every mod installed is listed on the left with the open mod's pages under it (a mod turned off stays listed, dimmed and marked OFF, with how to turn it on; an uninstalled one leaves), and the search covers every mod's settings. The Settings button opens it at this mod.
- Listening for a new binding ends when the ChaosGate menu closes (mouse look stayed off and the next key was bound).
- The cursor's show count is put back exactly after mouse look.
- Importing the Companion's config.json skips a value of the wrong type instead of failing the import.
- The settings window can be minimized to its caption strip, like ChaosGate's own (the button left of close; the square on the strip brings it back).
- **Settings in a wide window of their own, in the look of ChaosGate's Insert menu** (pages on the left, cards, one row per setting with help on mouse-over, a mark and Reset when it differs from its default, right-click to reset, and a search over every setting); ChaosGate's Settings button opens it.

- First version: the ReFragmented Linux Companion's mouse look (F8), scroll zoom (F9, Shift/Ctrl+F9 for its speed),
  face and shoulder buttons and remapping, inside the game, for Windows and Linux. Same timing and the same binding
  names and rules as the Companion; no X11 helper or Wayland worker needed.
- Imports the Companion's `config.json` (found by itself under Wine or Proton at the first start, or from a path).
- The cursor is hidden while mouse look holds it, and shown again the moment it lets go (paused, off, focus lost).
- Reads the mouse as raw input (relative movement, works on XWayland), with the cursor as a fallback; presses only
  the game's own keys; lets go while chat, the login box or the ChaosGate menu has the keyboard, and turns off when
  the game loses focus.
