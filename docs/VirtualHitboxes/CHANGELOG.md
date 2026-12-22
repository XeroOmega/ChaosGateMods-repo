# Changelog

## 1.1.0 (2026-12-22)

- Rebuilt to work with UI Suite 2.3, the HUD Layout Editor 1.6 and every other window:
  - A click is handled once. Virtual Hitboxes runs the clicks of UI Suite's menu, screens and pages (UI Suite handles
    them itself when Virtual Hitboxes is off); it no longer posts Enter or Esc on top of UI Suite's own click.
  - No click goes through another plugin's window, the Insert menu, or the game while it is in the background.
  - Boxes are where the windows are drawn, after the HUD Layout Editor's moves and scales; the game's HUD boxes follow
    the editor's HUD moves.
  - The game's own menu and list screens get boxes (with UI Suite 2.3) when UI Suite's own are off.
  - HUD boxes do nothing (and don't light up) until you give them a key.
- Editor: no longer blocks other plugins' clicks; closes when the HUD Layout Editor opens and the other way round;
  Shift+drag moves every box of a screen; boxes can be pinned to a window; keys are bound by pressing them.
- Re-Fragmented Companion can open and close the editor and reset the boxes (a copy is kept).
- The colours follow UI Suite's menu palette (or MenuSkin's) as they change.
- Link version 2 for other plugins (`Link/VirtualHitboxesLink.cs`); version 1 is gone.
- 1.0.0 boxes are kept as your own boxes.

## 1.0.0 (2026-12-22)

- Initial release: automatic virtual hitboxes for UI Suite menus/screens/chat and vanilla HUD regions, independent **Ctrl+F6** light-green editor overlay, dedicated **Hitbox Properties** window with human-readable key bindings, MenuSkin hover highlights and `VirtualHitboxesLink.cs` companion helper.
