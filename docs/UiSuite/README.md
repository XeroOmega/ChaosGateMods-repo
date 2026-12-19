# UI Suite 0.3.0

A new main menu for Re-Fragmented, for ChaosGate 0.8.36 (API level 18) on client v0.1.825a. It needs no core change.

## What it does

- **A new M menu.** When you open the menu, UI Suite draws its own window with the game's own entries (Personal, Skills, Items, Equipment, Shortcut, Log Out or Gate Out, and the rest), in the game's order, with the game's cursor lit. The game's own top-level menu is hidden while it shows.
- **Sub-menus too.** When the game opens a sub-menu (a popup list of options, such as the choices for an item, a party action or a Yes/No question), UI Suite shows it in its own window beside the menu. It uses the game's own option texts and cursor, and the game's popup is hidden. Long lists scroll and keep the cursor in view.
- **Keyboard and mouse wheel.** The lit entry follows the game's cursor, so moving up and down with the keyboard or a controller moves the selection box. The mouse wheel over the menu moves the cursor one entry per notch, and the game doesn't zoom the camera while the pointer is over the menu.
- **Clickable.** Clicking an entry moves the game's cursor there and presses your confirm key once, so the game opens that page the normal way. You can set it to only move the cursor instead.
- **Movable.** Drag the menu by its title, or place it with the HUD Layout Editor. It shows up there as **UiSuite / Menu**, and its on-screen button as **UiSuite / Menu Button**.
- **Matches your menu colours.** It follows Menu Colours (MenuSkin). When Menu Colours is off or not installed, it uses the vanilla game's teal and silver, so it never breaks. You can also choose "Always vanilla".
- **Shortcuts button.** Opens Skill Bar's Shortcut Picker. This needs Skill Bar 1.2.0 or later.
- **Menu button.** A small button on screen, shown out of menus, that opens the menu. Drag it to move it.
- No hotkeys of its own. All settings are in the Insert menu under UI Suite.

## Please know

- **What is still the game's own:** screens that aren't lists of options (any page that still looks like the game's own is one of these), two popup kinds the game draws another way, and the party and social pages (page lists 9, 10, 12 and 98). NPC windows and the player interact menu aren't replaced yet either. Custom HUD already replaces the player card/interact menu.
- **How the sub-menu texts are read:** the game builds a popup's option texts every frame it draws one. While UI Suite hides the popup, its hook makes that same call, copies the texts (up to 48 options, 60 bytes each), and frees them the way the game does. It writes nothing to the game's state.
- **Keys.** UI Suite presses the game's keys for you with ChaosGate's PostKey, one press per click. Defaults: Enter to confirm, Escape to go back, M to open the menu. If your game uses other keys, set them in the settings, or press **Learn** and then the key.

## Compatibility

- **Custom HUD:** UI Suite uses no debug-register slots. It puts one small code cave at the start of the function that draws the M menu and its sub-menus, a 5-byte patch inside one aligned 8-byte block, as ChaosGate requires. None of the hooks in Custom HUD, Menu Colours, Interface Link, Chatbox, Skill Bar, Status Layout, HUD Layout or Title Screen Black Bars touch those bytes.
- **Other clients:** the menu is found by signature. If it isn't found, UI Suite changes nothing and says why under Status and diagnostics.
- **When UI Suite stops** (unloaded, disabled or crashed), the game's menu comes back by itself within a few frames.
- **Other plugins:** `AppDomain` data `UiSuite.MenuOpen` (a `Func<bool>`) is true while the M menu is up, for HUD pieces that should hide with menus.

## Install

Copy `plugins-available/UiSuite` into ChaosGate's `data/plugins` folder, or install it with the ChaosGate plugin manager. Then enable **UI Suite**.

## If something looks wrong

Open Insert, then UI Suite, then **Status and diagnostics**. It shows what was found, the menu's page, popup, cursor and entries, and the colours in use.
