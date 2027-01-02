# Changelog

## 1.0.4 (2027-01-01)

- Windows+' RANKING (from UI Suite 2.6.2) is listed by name under Title. Before, it showed under Other by its id.

## 1.0.3 (2027-01-01)

- Windows+ and Windows Basic character creation are listed by name under Title.

## 1.0.2 (2026-12-29)

- Two parts of one mod drawing the same window (UI Suite's Windows Basic and Windows+ on the shops and the Chaos Gate) are no longer shown as "UI Suite and UI Suite both draw it": a window is a clash only when two different mods draw it. A real clash (for example UI Suite and Custom HUD) still shows, and each mod is named once.

## 1.0.1 (2026-12-26)

- The title screens' windows have their names in the list: Title art, Title screen videos, Login box, World screen menu, and Windows+' login box, World screen menu and character select (all under Title), and the player card and its menu under Town. They were listed under Other by their ids.

## 1.0.0 (unreleased)

- Custom HUD's "Draw the game menus" is listed on Hungry Grunty, Trade, Gate Out, the command lists and the new Server list row too (from Custom HUD's author).
- Custom HUD 0.18.0 and later: its "Draw the game menus" switch draws the menus, shops, command lists, talk boxes, character select, Chaos Gate, treasure maps and exchange in either theme (Plate too, not only Classic). These now show as a clash with UI Suite's, and the advice names that switch.
- Choices: each window gets a choice of each mod's own settings (the default), the game's own, or one of the mods that can draw it here (found and not waiting for another mod); the mods follow at once. Reset all puts every window back on the mods' own settings, and so does turning Window Control off.
- UI Suite and the HUD Layout Editor tell it what they draw (their next versions), part by part, with why a part isn't drawing (off, waiting, or not found in this client).
- First version.
- Windows page: every game window a mod draws its own way, grouped (HUD, Menus, Town, Gate, Title), with who draws it now, and a warning at the top when two mods draw the same window, naming Custom HUD's setting (or theme) to turn off.
- Mods tell it what they draw through HudEditorLink (new `WindowControl.*` keys, see `source/HudEditorLink/HudEditorLink.cs`); until they do, the game parts they hide for the HUD Layout Editor (chat, prompt, menu, screens) are listed.
- Custom HUD (PartyHud) is read from its own `plugin.json` and `config.json`, never written: Plate theme draws the HUD and the Personal menu, Classic (0.16.0 and later) also the menus, shops, choices, character select, dialogue, treasure maps and exchange.
- Found page for bug reports: ChaosGate's plugin list, Custom HUD's version and theme, and every window with every mod that can draw it.
- Settings in the shared Xero's Mods window, starting with an About page. Mod Tools readout `WindowControl/rows`.
