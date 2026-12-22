# ChaosGateMods TODO & Status

## Done (2026-12-22)
- [x] Rebased the core patch on ChaosGate 0.8.37.1 (Core Pack 1.4.0): HUD layout and Smooth Fields on, Smooth Fields
      twin pipeline with live settings (the old `smoothfields-hotreload` work, redone on 0.8.37.1).
- [x] HUD Layout Editor 1.6.0: upstream 1.5.0 changes, full window names, one editor at a time, piece places for
      Virtual Hitboxes, Companion commands.
- [x] UI Suite 2.3.0: the items announced for 2.2.0 (see CHANGELOG), one click path with Virtual Hitboxes, Right Ctrl +
      wheel window sizes, show-all-windows preview, more frames, seam fix.
- [x] Virtual Hitboxes 1.1.0: rebuilt (link version 2, no double clicks, editor that doesn't block other plugins).
- [x] Smooth Fields 1.3.0: live settings with Core Pack 1.4.0.

## To test in game (Proton)
- [ ] Core Pack 1.4.0 on 0.8.37.1: HUD Layout Editor moves the game's HUD after one restart; Smooth Fields on, then
      Softness/Quality change live, then off without restart.
- [ ] UI Suite menu moved and scaled in the HUD Layout Editor: clicks land on the rows; highlighted entry picks.
- [ ] Virtual Hitboxes: one click per row (no double Enter); Ctrl+F6 / Ctrl+F7 close each other; nothing clicks through
      the Insert menu or other plugins' windows.
- [ ] Vanilla menu and list screen boxes (UI Suite's menu/screens off): line them up with Shift+drag and note the
      values, so the defaults can be corrected.
- [ ] Item / Key Item / Discard tab clicks (direct write and Left/Right walk).
- [ ] Edit Card: no typing until the text is clicked; Esc and Enter still work.
- [ ] Right Ctrl + wheel over the menu, screens, chat and Shortcut Picker.
- [ ] Chat box gradients at odd window sizes: no seam lines.

## Ideas
- Per-client-HUD-size rect sets for the HUD pieces (Coyote's note: built-in rects match only at HUD size 1.0; the looser
  rules cover status, prompts and minimap, not chat, which is the client's own log).
