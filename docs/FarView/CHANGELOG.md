# Changelog

## 1.2.0 (2026-12-22)

- The settings start with an About page that explains the mod's features in plain words.
- All of Xero's mods share one settings window, Xero's Mods: every mod installed is listed on the left with the open mod's pages under it (a mod turned off stays listed, dimmed and marked OFF, with how to turn it on; an uninstalled one leaves), and the search covers every mod's settings. The Settings button opens it at this mod.
- A settings file that can't be written is logged instead of stopping the plugin (and turning it off still gives the far animation back).
- The settings window can be minimized to its caption strip, like ChaosGate's own (the button left of close; the square on the strip brings it back).
- Settings in a wide window of their own, in the look of ChaosGate's Insert menu (pages on the left, cards, one row per setting with help on mouse-over, a mark and Reset when it differs from its default, right-click to reset, and a search over every setting); ChaosGate's Settings button opens it.
- Plugin API level 13 (ChaosGate 0.8.18 or later), for the window's colours.

## 1.1.0 (2026-12-19)

- Removed the draw distance setting. Far View no longer draws players and monsters past the game's own limit (Options,
  Player draw distance, Max 8000), to follow the server's rule against showing what the game does not show. The Core
  Pack no longer unlocks `draw_distance` either.
- Far View needs no core files at all now.

## 1.0.0 (2026-12-19)

- First version: full-rate animation for far characters and shadow distance, saved and applied at every game start.
