# Changelog

## 1.2.0 (2026-12-19)

- Game textures (developer): lists the textures in the game's disc image (Iso folder) and saves the small ones as PNG
  in `textures\`, to find the icons and pictures UI Menu should draw. Reads the disc image only.

## 1.1.0 (2026-12-19)

- UI Menu screen snapshot: the open screen as UI Menu reads it (cursor, entries, texts) and the cursor numbers beside
  it, added to `screen-snapshot.txt`, to give Status and Equipment a selection box.

## 1.0.0 (2026-12-19)

- First version: the diagnostics that were in UI Suite 1.1.1, UI Menu 0.5.1 and HUD Layout Editor 1.4.0, moved into
  one separate plugin (plugin status, chat channel numbers, UI Menu screen report, HUD report), and the offline tests.
- The screen report now notes keys only while the game window has focus.
