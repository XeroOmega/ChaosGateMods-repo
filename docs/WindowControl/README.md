# Window Control 1.0.4

One list of the game's windows that mods draw their own way (chat, menus, shops, character select...), who draws each
one now, and where two mods draw the same window, with which setting to turn off.

Each window has a choice: **Each mod's own settings** (the default, as without Window Control), **The game's own**, or one
of the mods that can draw it in your game. The mods follow at once. Turning Window Control off puts every mod back on its
own settings. Custom HUD doesn't follow these choices; where it draws a window another mod draws too, the page names
the Custom HUD setting to turn off. Its settings file is read, never written.

- **Windows**: the list, grouped HUD / Menus / Town / Gate / Title, with a choice per window and **Reset all**. Hover a
  row for every mod that can draw it and what each is doing.
- **Found**: what Window Control found (plugin list, Custom HUD's version and theme). A screenshot of it is enough for a
  bug report.

For mod authors: `source/HudEditorLink/HudEditorLink.cs` has `Offers`, `MayDraw` and `State`; see `DESIGN.md`.
