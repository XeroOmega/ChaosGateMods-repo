# UI Suite 0.1.0

A new main menu for Re-Fragmented, for ChaosGate 0.8.36 (API level 18) on client v0.1.825a. It needs no core change.

## What it does

- **A new M menu.** When you open the menu, UI Suite draws its own window with the game's own entries (Personal, Skills, Items, Equipment, Shortcut, Log Out or Gate Out, and the rest), in the game's order, with the game's cursor lit. The game's own top-level menu is hidden while it shows.
- **Clickable.** Clicking an entry moves the game's cursor there and presses your confirm key once, so the game opens that page the normal way. You can set it to only move the cursor instead.
- **Movable.** Drag the menu by its title, or place it with the HUD Layout Editor. It shows up there as **UiSuite / Menu**, and its on-screen button as **UiSuite / Menu Button**.
- **Matches your menu colours.** It follows Menu Colours (MenuSkin). When Menu Colours is off or not installed, it uses the vanilla game's teal and silver, so it never breaks. You can also choose "Always vanilla".
- **Shortcuts button.** Opens Skill Bar's Shortcut Picker. This needs Skill Bar 1.2.0 or later.
- **Optimize Equipment.** Pick one of the six classes, and optionally your level and a focus (Balanced, Attack or Defence), then press **Optimize**. It lists the best piece you carry for each slot (Weapon, Head, Body, Hands, Legs), with the next best beside it. Nothing changes yet. Press **Confirm** and it opens the game's Equipment page. The list stays on screen while you put the gear on. Hover a piece to see its stats.
- **Menu button.** A small button on screen, shown out of menus, that opens the menu. Drag it to move it.
- No hotkeys of its own. All settings are in the Insert menu under UI Suite.

## Please know

- **Only the top-level M menu is replaced in this version.** The game's own sub-menus, pages and popups (Items, Equipment, Social, the party pages and so on) still show as the game draws them. NPC windows and the player interact menu are not replaced yet. Custom HUD already replaces the player card/interact menu. Those come next, once this part is tested in game.
- **Optimize Equipment never changes your gear by itself.** Equipping goes through the game and its server, so the Confirm press only opens the Equipment page. It reads your bags through Skill Bar 1.3.1 or later. Be in a town or field with the skill bar showing once, so Skill Bar has found your bags.
- **It can't see what you're wearing yet.** It only knows what is in your bags, so compare its picks with your worn gear on the Equipment page.
- **The scores are a judgement.** The game's eight combat stats come in pairs. Weapons carry one stat of each pair and armour mostly the other. Physical classes weigh the first two pairs most, and Wavemasters the last two. Required levels and class bans ("BAN : Wavemaster", heavy armour) come from the game's own item text.
- **Keys.** UI Suite presses the game's keys for you with ChaosGate's PostKey, one press per click. Defaults: Enter to confirm, Escape to go back, M to open the menu. If your game uses other keys, set them in the settings, or press **Learn** and then the key.

## Compatibility

- **Custom HUD:** UI Suite uses no debug-register slots. It puts a small code cave on the two calls that draw the M menu. None of Custom HUD's, Menu Colours', Interface Link's, Chatbox's or Skill Bar's hooks touch those bytes (all 109 of their signatures were checked).
- **Other clients:** the menu is found by signature. If it isn't found, UI Suite changes nothing and says why under Status and diagnostics.
- **When UI Suite stops** (unloaded, disabled or crashed), the game's menu comes back by itself within a few frames.
- **Other plugins:** `AppDomain` data `UiSuite.MenuOpen` (a `Func<bool>`) is true while the M menu is up, for HUD pieces that should hide with menus.

## Install

Copy `plugins-available/UiSuite` into ChaosGate's `data/plugins` folder, or install it with the ChaosGate plugin manager. Then enable **UI Suite**.

## If something looks wrong

Open Insert, then UI Suite, then **Status and diagnostics**. It shows what was found, the menu's page, popup, cursor and entries, and the colours in use. The **Save a copy of my bags** button writes a small file to `data/pluginConfigs/UiSuite/`, which helps with fixing Optimize Equipment.
