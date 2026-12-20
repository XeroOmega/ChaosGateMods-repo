# UI Menu 0.8.3 (testing)

A new main menu for Re-Fragmented, still in testing, for ChaosGate 0.8.36 (API level 18) on client v0.1.825a. It needs no core change.

UI Menu was called **UI Suite** up to 0.3.0. UI Suite is now Skill Bar, Chatbox Replacer, Status Effects Layout and
Title Screen Black Bars in one plugin, and the menu lives on here. Your menu settings are copied from UI Suite 0.3.0 the
first time UI Menu starts.

With UI Suite 1.5.0 or later, the **Window frame** chosen in UI Suite's settings goes round the menu's windows in
place of their plain edge; Default keeps the edge.

## What it does

- **A new M menu.** When you open the menu, UI Menu draws its own window with the game's own entries (Personal, Skills, Items, Equipment, Shortcut, Log Out or Gate Out, and the rest), in the game's order, with the game's cursor lit. The game's own top-level menu is hidden while it shows.
- **Sub-menus too.** When the game opens a sub-menu (a popup list of options, such as the choices for an item, a party action or a Yes/No question), UI Menu shows it in its own window beside the menu. It uses the game's own option texts and cursor, and the game's popup is hidden. Long lists scroll and keep the cursor in view.
- **Keyboard and mouse wheel.** The lit entry follows the game's cursor, so moving up and down with the keyboard or a controller moves the selection box. The mouse wheel over the menu moves the cursor one entry per notch, and the game doesn't zoom the camera while the pointer is over the menu.
- **Clickable.** Clicking an entry moves the game's cursor there and presses your confirm key once, so the game opens that page the normal way. You can set it to only move the cursor instead.
- **Help on mouse-over.** Hold the mouse over an entry to see the game's help for it ("Select an item you are carrying."). The game's own help line under the menu is hidden while UI Menu draws the menu. Turn **Help on mouse-over** off in the settings if you don't want the boxes.
- **Placed with the HUD Layout Editor.** The menu and its button only move in the editor, never by dragging during play. They show up there as **UiMenu / Menu** and **UiMenu / Menu Button**. With HUD Layout Editor 1.4.0 or later, **Lock** keeps them where they are, and **Show hidden game parts and menus** can bring back the game's own main menu while UI Menu is on.
- **Matches your menu colours.** It follows Menu Colours (MenuSkin). When Menu Colours is off or not installed, it uses the vanilla game's teal and silver, so it never breaks. You can also choose "Always vanilla".
- **Shortcut opens the Shortcut Picker (0.7.0).** Clicking **Shortcut** in the menu closes the menu and opens UI Suite's Shortcut Picker instead of the game's shortcut screen. Turn **Shortcut opens the Shortcut Picker** off in the settings to get the game's screen back. Choosing Shortcut with the keyboard or controller does the same (since 0.7.1): UI Menu backs out of the game's shortcut screen as it opens and closes the menu.
- **Menu button.** A small button on screen, shown out of menus, that opens the menu. A click sends the game's menu key as a real key press, which the game reads; move the button with the HUD Layout Editor.
- **Skills, Items, Key Items and Discard screens (new in 0.4.0).** When you open one of these from the menu, UI Menu draws it in its own window: the game's tabs (Physical skills, Magic skills...; Items, Magic Scrolls, Treasures, Equipment, Maps; Event Items, Grunty Food, Virus Cores), the game's list for the open tab in the game's order, one entry per row in a vertical list that scrolls, with names and counts, and the game's cursor lit. The game's own list and its help line are hidden.
  - **Help on mouse-over:** hold the mouse over an entry for the game's own description of it. For a controller, **Show the selected entry's help under the list** puts the help of the entry the cursor is on under the list.
  - **Mouse:** a click selects an entry (or opens a tab); a double-click uses it, which presses your confirm key once on that entry. The mouse wheel scrolls the list.
  - **Keys and controller:** the game's screen is still open underneath, so its keys, tabs, prompts (how many, which target) and actions all work as always. The count and target prompts are still the game's own.
  - Each screen can be turned off in the settings (Screens), and the window is moved and sized with the HUD Layout Editor (**UiMenu / Screens**).
- **Status and Equipment (new in 0.5.0).** UI Menu shows the game's own texts for these screens (level, stats, equipment slots, the item list for a slot), laid out where the game puts them, in UI Menu's window and colours. The game still runs the screen underneath, invisible, so its keys and controller work as always. Coloured texts (the game's highlights) keep their colour.
- **Face picture on Status (new in 0.6.1, automatic since 0.6.2).** Your character's face, the same picture the game's own Status screen shows, in a ring left of your name. UI Menu reads your character's look (class, face and colour, the four values the game keeps for it) and loads that picture from the disc image (Iso folder), like the icons. It works for every character with nothing to set; **Status face picture** in the settings turns it off.
- **Not replaced yet:** Shortcut, Card and Party still open the game's own screens; they come in the next test builds. Area Info (the map) stays the game's own. The screen report that helps build them is in the separate **Mod Tools** plugin.
- No hotkeys of its own. All settings are in the Insert menu under UI Menu.

## Please know

- **Social, Card and Party** (since 0.8.0): their lists are drawn like the main menu, with the same clicks and mouse-over help. **Social, Card and Member Address too** in the settings turns it off.
- **Member Address and the Card's screens** (since 0.8.1): Send Card, Edit Card and Card Requests are drawn from the game's own texts in UI Menu's window; click a row to move there, click again to choose. Other players' portraits aren't shown there yet.
- **What is still the game's own:** the Shortcut screen (Shortcut opens UI Suite's Shortcut Picker), the count and target prompts on the item screens, two popup kinds the game draws another way, and Area Info (the map). NPC windows and the player interact menu aren't replaced either. Custom HUD already replaces the player card/interact menu.
- **How the screens are read:** while a list screen is open, the game builds its list every frame (the entries of the open tab, each pointing at the game's own record of the skill or item). While UI Menu draws that screen, its hook makes that same call, copies the pointers, and frees the list the way the game does. Names and descriptions come from the game's own data in its exe, the same texts its screens and help window show. Nothing the game doesn't show is read or shown.
- **How Status and Equipment are read:** while UI Menu draws one of them, its hook runs the game's own drawing of the screen with its transparency at zero, and a hook on the game's text drawing copies each text it would draw (up to 256 texts, 72 bytes each) instead of drawing it. Only texts the game shows are used.
- **How the sub-menu texts are read:** the game builds a popup's option texts every frame it draws one. While UI Menu hides the popup, its hook makes that same call, copies the texts (up to 48 options, 60 bytes each), and frees them the way the game does. It writes nothing to the game's state.
- **Keys.** UI Menu presses the game's keys for you with ChaosGate's PostKey, one press per click. Defaults: Enter to confirm, Escape to go back, M to open the menu. If your game uses other keys, set them in the settings, or press **Learn** and then the key.

## Compatibility

- **Custom HUD:** UI Menu uses no debug-register slots. It puts one small code cave at the start of the function that draws the M menu and its sub-menus, one at the start of the function that draws the Skills, Items, Key Items, Discard, Status and Equipment screens (and the game's other menu screens, which it leaves alone), one at the start of the game's text drawing (it only acts while UI Menu draws Status or Equipment), and one at the start of the function that draws the menu's help line (it closes the help window the way the game does for an entry without help, only while UI Menu draws the menu), each a 5-byte patch inside one aligned 8-byte block, as ChaosGate requires. None of the hooks in Custom HUD, Menu Colours, Interface Link, UI Suite (and the separate Chatbox Replacer, Skill Bar, Status Effects Layout and Title Screen Black Bars), or HUD Layout touch those bytes.
- **Other clients:** the menu is found by signature. If it isn't found, UI Menu changes nothing and says why in the ChaosGate log (and in Mod Tools).
- **When UI Menu stops** (unloaded, disabled or crashed), the game's menu comes back by itself within a few frames.
- **Other plugins:** `AppDomain` data `UiMenu.MenuOpen` (a `Func<bool>`) is true while the M menu is up, for HUD pieces that should hide with menus.

## Install

Copy `plugins-available/UiMenu` into ChaosGate's `data/plugins` folder, or install it with the ChaosGate plugin manager. Then enable **UI Menu**.

## If something looks wrong

Install the separate **Mod Tools** plugin (diagnostics only, not needed to play) and open its **Plugin status** under UI Menu. It shows what was found, the menu's page, popup, cursor and entries, the open screen's tab, cursor and entries, and the colours in use. If clicks on a screen don't move the cursor, it says "clicks off" there: please send a screenshot of that line. UI Menu itself has no diagnostics in its settings.
