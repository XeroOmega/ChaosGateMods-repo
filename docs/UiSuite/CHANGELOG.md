# Changelog

## 2.3.0 (2026-12-22)

- **Works with the HUD Layout Editor 1.6 and Virtual Hitboxes 1.1.** The main menu window has its full ImGui name again
  (`Main Menu##UiMenu`; 2.2.0 doubled it), so the editor finds it, moves it, and its clicks land where it is drawn. The
  Shortcut Button has its full name too (`Shortcut Button##SkillBar`). The editor moves saved places to the new names.
- **Every click once.** Each row, tab and button of the menu, sub-menus, screens and pages is published to Virtual
  Hitboxes where it is drawn (after moves and scaling). Virtual Hitboxes runs the click while it runs UI Suite's clicks;
  otherwise UI Suite does. Clicking the highlighted entry picks it.
- **Tabs**: Items, Key Items and Discard tabs are clickable; when the tab can't be set directly, the game's Left/Right
  keys walk there.
- **The game's own menu and screens clickable** (Clickable game menu and screens, with Virtual Hitboxes): when UI
  Suite's menu or screens are off, their entries and tabs get boxes. The places are approximate; line them up under
  "Where the game draws them" or in Virtual Hitboxes' editor.
- **Status and Equipment fit their content** (setting, on by default).
- **Card**: your face picture top right; Edit Card takes typing only after you click its text (so keys pressed as it
  opens don't type), Back and Save are clickable; Member Address rows are the names only.
- **Right Ctrl + mouse wheel** over a window makes it bigger or smaller, saved per window (also Windows, Each window,
  Window size). The menu, sub-menus, screens and pages scale whole; the other windows' text grows.
- **Insert menu**: new "Show every window while this Insert menu is open". With it off, the menu and screens show there
  only when they were open before Insert.
- **10 more window frames**: thin, double, glow, bevel and brackets, in two colours each (36 in all).
- **No more seam lines** across the chat box gradient and between window frame pieces (edges on whole pixels).
- **Title screen black bars** show from the first frame and go 1 s after login (was 1.5 s).
- The chat collapse key no longer fires with Ctrl, Alt or Shift held; the Shortcut Picker's key block lets Ctrl+F6 and
  Ctrl+F7 through to the editors.

## 2.2.0 (2026-12-20)

This version's notes listed more than it contained. What it had:

- **Each window has its own look.** Frame (Same as all windows, Default for none, or any of the 26), Frame size, Frame
  position (moves the frame out from the window's edge, or in, to fix a frame that covers text or sticks out) and
  Text size, for the chat box, pulled-out chat tabs, Shortcut Picker, main menu, menu sub-menus, menu screens and
  menu pages. The skill bar and status effects get their own Text size too.
- Set them in UI Suite's settings under **Windows, Each window**, or from the window itself: while the Insert menu is
  open, each of these windows shows a small **Look** button at its top right with the same settings.
- **Each skill bar slot can have its own border and size.** In the Shortcut Picker, choose the slot, then **Border**
  (Same as the bar, Plain, or any of the 43) and its size. The skill bar settings can put all slots back on the bar's
  border.
- First Virtual Hitboxes publishing for the main menu, sub-menus, screens and chat box. Its main menu window name was
  wrong (`##UiMenu` twice), so the HUD Layout Editor didn't find it; fixed in 2.3.0, along with the Title Bars,
  Insert-menu, tab, Status/Equipment, Card and Member Address items that were announced for 2.2.0.

## 2.0.1 (2026-12-20)

- Main menu, Equipment and Status: the game's element icons (earth, water, fire, wood; thunder, darkness, recovery,
  support) beside the two number columns under Parameters, as on the game's own screen.
- The game's "△ button: view status." box no longer shows over UI Suite's Equipment screen (a small hook on the
  function that draws it, found by the game's own code; it draws as always when the game's screen is shown).

## 2.0.0 (2026-12-20)

- **UI Menu is now a part of UI Suite** (Main menu, testing): the themed main menu (M), the Skills, Items, Key Items,
  Discard, Status and Equipment screens, the Social, Card and Party pages and Member Address, as in UI Menu 0.8.3.
  It turns on and off with the other parts, and UI Suite's window frame goes round its windows.
- Your UI Menu settings are copied the first time (`data/pluginConfigs/UiMenu/config.json` to
  `data/pluginConfigs/UiSuite/ui-menu.json`). Turn the separate UI Menu plugin off: until it is, the part waits.
- HUD Layout Editor: the windows are now UiSuite / Main Menu, Main Menu Button, Menu Sub-menu and Screens; place them
  once more if you had moved them. Its "Show hidden game parts" list offers the game's main menu and screens under UI Suite.
- Mod Tools keeps working as before (the menu's diagnostics still show under UI Menu there).

## 1.6.0 (2026-12-20)

- **Shortcut Picker: Targeting per slot.** Each slot has the game's Targeting Mode, **Active** or **Selectable**,
  as the game asks when you set a skill or item (the game keeps it in the slot: a Selectable skill or item is stored
  as kind 4 or 5 instead of 2 or 3). Change it under **Choose for** with Active / Selectable, or press **T** (the
  controller's View/Select button) on the chosen slot. Selectable slots show a **gold flag** in the picker and on the
  skill bar; Active slots have none. A skill or item dropped on a slot keeps that slot's mode; an empty slot takes
  the mode last chosen in the picker. Swapping slots moves each one's mode with it.
- 1.5.1's single Targeting switch is removed: it changed a setting the game only uses for its question, not the
  slots.

## 1.5.1 (2026-12-20)

- **Shortcut Picker: Targeting** (Active or Selectable) in the top row. It is the game's own Targeting Mode for
  shortcuts, which the game asks for once, the first time you set a shortcut. The game keeps one mode for every
  shortcut (it decides how input works while a shoulder button is held, before a slot is pressed), so this is one
  switch, not one per slot. Unlike the game's question it can also switch back to Selectable; the game saves the
  change in its own settings.

## 1.5.0 (2026-12-20)

- **Window frames**: 26 frames (Xero's pictures: Circuit, Neon, Ornate and Pixel styles) under **Window frame** in UI
  Suite's own settings (Windows), with < > to step through them, a picture of a wide and a tall window, and **Frame
  size**. The corners keep their shape and the plain stretch of each side stretches or shrinks, so the frame fits any
  window; on a very small window the whole frame shrinks. It goes round the chat box (and chat tabs pulled out into
  their own windows) and the Shortcut Picker, and UI Menu 0.8.3 or later puts it round its windows too. **Default**
  keeps each window's own look. Other plugins can use it through AppDomain `UiSuite.WindowFrame.Draw`
  (`Func<Vector2, Vector2, float, bool>`: min, max, alpha; true when a frame was drawn).

## 1.4.0 (2026-12-20)

- **Slot borders** for the skill bar: 43 borders (Xero's pictures) under **Slot border** in the settings, with a
  picture of the one chosen and < > to step through them. Each slot gets the border: the SP cost (just the number;
  an item's count) in its small diamond, the button and the skill's name on its wide side. The border's ends keep
  their shape and its plain middle stretches or shrinks with **Slot width** and **Size**. **Default** keeps the plain
  look.

## 1.3.5 (2026-12-20)

- The controller's D-pad and buttons now really stay out of the game while the Shortcut Picker is open; the left
  stick still moves the character, as in the game's own menus. 1.3.4's hold was in place but never took effect: the
  game's window is made by winit, not SDL, so SDL's check stopped before the part 1.3.4 changed. Now that check also
  hears "SDL has a window" while the picker is open.

## 1.3.4 (2026-12-20)

- The controller works in the Shortcut Picker like in the game's own menus: the D-pad and buttons drive the picker
  only, and the left stick still moves the character. The game reads the controller through SDL, which already
  ignores controller presses while its window isn't focused; while the picker is open, that check answers "ignore"
  for the D-pad and buttons (not the stick). Replaces 1.3.3's XInput stub, which didn't reach the game's controller.
- B (or Escape) closes the picker straight away when it opens; it goes back to the slots only from a list opened
  from a slot.
- Confirm and back now match the game's menus: Cross (key Z) and A confirm, Circle (key X) and B go back. The setting
  is renamed **Circle confirms in the picker** for anyone who wants them the other way round.

## 1.3.3 (2026-12-20)

- The controller is held back from the game too while the Shortcut Picker is open: the character no longer walks
  with the D-pad or stick. The game reads the controller through SDL's XInput; while the picker is open SDL's call
  goes through a small stub that hands the game a controller at rest (the picker reads the controller itself). Put
  back as soon as the picker closes. Same setting as the keyboard: **The game ignores keys while the picker is open**.

## 1.3.2 (2026-12-20)

- **The game ignores keys while the Shortcut Picker is open**, like its own menus and chat box: the character doesn't
  walk and Enter doesn't open the map or other menus. Key presses and controller input go only to the picker; the
  mouse and key releases still reach the game. **The game ignores keys while the picker is open** in the settings
  turns it off.

## 1.3.1 (2026-12-20)

- Shortcut Picker: one confirm picks a skill or item up. The keyboard and controller start in the list, and the
  list's cursor follows the mouse, so Enter takes the entry you're looking at.
- The controller (XInput) now drives the picker by default too (it was off). **Cross confirms in the picker** in the
  settings swaps confirm and back if your buttons are the other way round. The log says whether a controller was found.

## 1.3.0 (2026-12-20)

- **Shortcut Picker by keyboard and controller**: pick a skill or item up in the list (Enter or your Circle key),
  move to a slot with the arrows and confirm again to drop it there; a filled slot can be picked up and dropped on
  another to swap them. Escape or your Cross key goes back, Delete or your Square key empties a slot, your L1/R1 keys
  switch skills and items, Tab switches between the slots and the list. On by default (**Keyboard in the picker**);
  a Steam Deck's buttons send these keys, so they work too. An XInput controller does the same with A/B/X/Y.
  Mouse clicks and dragging are unchanged.

## 1.2.0 (2026-12-20)

- **Shortcut Picker, cleaner**: Set and Page are buttons in one row at the top with Follow the game beside them;
  presets moved behind a Presets... button; the chosen slot gets a bright frame and empty slots say "empty"; the right
  side says which slot you're choosing for and what is on it now, with Skills and Items buttons and a search box; a
  short how-to line at the bottom. The picker opens in the middle of the screen.
- With UI Menu 0.7.0 or later, clicking Shortcut in the menu opens the picker.

## 1.1.2 (2026-12-19)

- Diagnostics moved out to the separate **Mod Tools** plugin: hook addresses, the chat's channel numbers, the status
  effects Details and the title bars' HUD reader and game log lines. The parts only hand their status to Mod Tools
  when Mod Tools asks. The offline tests moved there too.

## 1.1.1 (2026-12-19)

- The skill bar no longer offers other plugins a copy of your bags (`SkillBar.Inventory.Bags`); nothing uses it any more.

## 1.1.0 (2026-12-19)

Chat box:
- New looks: seven shapes (Square, Rounded, Bubbly, Cut corners, Angled, Trapezoid with the top smaller, Slanted),
  eight gradients (bottom up by default, top down, left to right, right to left, corners in, centre out, diagonal, or
  none) with a fade strength, title strip, border, and a **Game look** button. The default now looks more like the
  game's own chat.
- Text: font, style (plain, shadow, outline, glow, bold) and opacity.
- **Custom colours** for background, title strip, border, accent and labels, with opacity. Menu Colours still sets the
  look while it is on and Custom colours is off.
- Tabs: drag to re-sort, drag one out of the box for its own window, drag it back in to dock it. Saved.
- Your old style carries over: Clean becomes Rounded.

Skill bar:
- On the keyboard it shows the game's default keys (Circle X, Cross Z, Square F, Triangle M, L1 Q, R1 E, L2 1, R2 2)
  instead of "?" until it learns yours.

With HUD Layout Editor 1.4.0:
- A lock set in the editor stops dragging of the skill bar, shortcut button, chat box and tab windows here too.
- The game's chat and prompt that UI Suite hides are listed under **Show hidden game parts and menus**, so you can show
  them again from there.

## 1.0.0 (2026-12-19)

- UI Suite is now four mods in one plugin: Status Effects Layout 1.2.1, Skill Bar 1.3.2, Chatbox Replacer 1.0.5 and
  Title Screen Black Bars 1.0.2. Each is a part you turn on or off in the settings, with the settings it always had.
- Settings of the separate plugins are copied the first time each part starts (the old files are left in place).
- A part waits while its separate plugin is still on, so they never hook the game twice; a toast says which to turn off.
- An error in one part stops only that part, with a **Try again** button.
- The title bars now see the game's HUD through the status effects' HUD hook, shared by both parts, so UI Suite takes
  none of ChaosGate's four memory watch slots (Title Screen Black Bars took one).
- HUD Layout Editor windows are now **UiSuite / Skill Bar**, **UiSuite / Shortcut Button** and **UiSuite / Chat**.
  HUD Layout Editor 1.3.2 carries saved places over and knows which parts are on.
- The main menu (M) that was UI Suite 0.1.0 to 0.3.0 is now its own plugin, **UI Menu** 0.1.0. Its history is in
  UI Menu's changelog.

## History of the parts before they joined UI Suite

### Status Effects Layout

#### Status Effects Layout 1.2.1

- The HUD hook now saves and restores the one register it uses, so it leaves every register as it found it.

#### Status Effects Layout 1.2.0

- Fixes Custom HUD not starting properly while Status Effects Layout is on. Both needed one of ChaosGate's four memory
  watch slots, and other plugins use the rest. Status Effects Layout now finds the HUD with a tiny hook before the
  game's HUD draw calls instead, and leaves the slots alone.
- Needs plugin API level 18 (ChaosGate 0.8.33 or later).

#### Status Effects Layout 1.1.2

- Hides while a game menu is open, like the game's own HUD (and shows while you edit it).

#### Status Effects Layout 1.1.1

- Finds the game's `Iso` folder and disc image whatever the case of their names, as under Wine and Proton.
- A size limit when unpacking the icons from the disc image.

#### Status Effects Layout 1.1.0

- The plugin now draws your status box itself, with the game's own icons, instead of moving the game's. Your box is
  drawn by Custom HUD, which 1.0 couldn't reach, and 1.0's code hooks kept Custom HUD from hiding the game's own
  party panel.
- The box can go anywhere in the window, including the sides of a wide screen, at any size.
- No more code hooks and no more lining up: the numbers sit on the icons by themselves.
- Bars are drawn by the plugin too, in a colour you pick.
- 1.0.1's plugin file had an error, so ChaosGate kept 1.0.0. That is fixed.

#### Status Effects Layout 1.0.1

- No more Ctrl+F9 hotkey (it clashed with another key). Edit mode is only the **Edit on screen** toggle in the
  plugin's settings (Insert menu).

#### Status Effects Layout 1.0.0

- First version: moved, resized and rearranged the game's own status box, with buff timers as numbers.

### Skill Bar

#### Skill Bar 1.3.2 (2026-12-19)

- Fixed: with a saved HUD Layout Editor position, the bar started out shifted (partly off screen at the bottom right)
  until its box was touched in the editor. The editor moved the bar's window itself on top of the bar placing itself,
  because it hadn't yet heard that the bar places itself. Skill Bar now says so as soon as it loads.

#### Skill Bar 1.3.0 (2026-12-19)

- With no controller connected, the bar shows keyboard keys instead of controller buttons. It learns which key is which
  from your own shortcut presses; you can also type them in the settings. Pick **Keyboard keys** under **Buttons** to
  always show keys, or untick the new option to always show controller buttons.
- Shortcut Picker: hold the mouse over a skill, item or slot to see the game's description of it (SP cost or count,
  weapon and type for skills, what an item does).

#### Skill Bar 1.2.0 (2026-12-19)

- A small button next to the skill bar opens and closes the Shortcut Picker. Drag it to move it (it follows the bar);
  hide it in the settings, or move, resize and hide it with HUD Layout Editor as `SkillBar/Shortcut Button`.
- Right-click a slot in the picker to clear it.
- Shortcut presets: save all your shortcuts under a name and load them back, all at once or one set and page.
- The picker no longer reads the controller unless **Use a controller in the picker** is turned on. Settings saved by
  1.1.0 are switched to off once.
- The picker no longer needs the Insert menu to be open.
- Skills in the picker are grouped under headings (weapon arts, spells, healing and support) in the same list.
- New **Colours** setting, default **Game menus**: the bar, its button and the picker follow the Menu Colours plugin's
  colour, and match the vanilla menus when it is off. **Neutral dark** keeps the earlier look.
- Other plugins can open, close or toggle the picker (`SkillBar.Picker.Open`, `.Toggle`, `.IsOpen` in the AppDomain).
- The label hook now requires the full run of instructions around it, so on any game build it only goes in where the
  registers it uses are free.

#### Skill Bar 1.1.0 (2026-12-19)

- New Shortcut Picker window (Insert > Skill Bar > Settings > Open the shortcut picker): every slot of a set and page
  on the left, your skills and the items the game accepts on the right, with SP costs, counts and a search box.
- Mouse: click a slot then a skill or item, drag a skill or item onto a slot, or drag one slot onto another to swap.
- Controller: D-pad or stick, A, B, Y, LB/RB, LT/RT. Can be turned off in the settings.
- Stores a change the way the game's own shortcut menu does (the table slot and the game's "shortcuts changed" flag),
  so the game saves its shortcut file itself. Offers only what the game's menu accepts.
- Finds the picker's offsets by the game's shortcut usable check and menu store code; checked on v0.1.704a, v0.1.742a
  and v0.1.825a. The skill bar keeps working if they aren't found.

#### Skill Bar 1.0.0 (2026-12-18)

First version, for Re-Fragmented v0.1.825a and ChaosGate 0.8.33 or later.

- Replaces the game's A/B/X/Y shortcut prompt with a skill bar: one slot per face button with the skill, item or
  message on it, its SP cost or item count, greyed out when it can't be used, and lit while the game animates its button.
- Row, column, cross or two-by-two layout; slot order; all four shoulder buttons at once; size, slot width, gap,
  opacity; Xbox, PlayStation or plain buttons.
- Hides the game's prompt by fading it to zero while the game's shortcut code keeps running as before.
- Moves by dragging (from the settings) or with HUD Layout Editor 1.1.0 or later, as `SkillBar/Skill Bar`.
- Finds the game's prompt by its "SP{}: {}" and "Set {}" texts, so it doesn't depend on fixed addresses. Checked on
  client builds v0.1.704a, v0.1.742a and v0.1.825a.
- Leaves the bytes Custom HUD looks for in the prompt code untouched.

### Chatbox Replacer

#### Chatbox Replacer 1.0.5 (2026-12-19)

- With Menu Colours on, the chat box now really looks like its menus. 1.0.4 only used Menu Colours' near-black
  background value, which at the chat's see-through opacity looked the same as the plain game chat. It now takes the
  window colour from the menu art Menu Colours made (for crimson, a dark red-brown), draws a lighter title strip and the
  menus' edge colour around it, and lights the chosen tab and the line under the tabs in the accent colour.
- While following Menu Colours the background has its own opacity, 0.85 by default, like the nearly solid menus. The
  **Background** slider changes that one while Menu Colours is in use, and the game-style 0.55 otherwise.
- The log notes which Menu Colours it is following, for bug reports.

#### Chatbox Replacer 1.0.4 (2026-12-19)

- Follows **Menu Colours** (the MenuSkin plugin): the chat box background and its highlights (the chosen tab, the
  typing outline, the unread count) use the menu background and accent you picked there, and change when you switch
  colours. When Menu Colours is turned off, set to Off, or not installed, the chat box goes back to the game's own
  chat colours (black window, white highlights), so nothing is left half-styled. Chat text keeps its channel colours.
  **Follow Menu Colours** in Settings, Colours, turns this off.
- The Clean style no longer uses the ChaosGate theme accent by default; it uses the same game colours, or Menu Colours.
- Safer hook: the hook's own code now saves and restores the register it borrows, so it is correct whatever game
  instruction it moves aside.

#### Chatbox Replacer 1.0.3 (2026-12-18)

- New **Original** style, now the default: closer to the game's own chat window. Flat black background at the game's
  55% opacity, square corners, the tabs as a row of boxes with the chosen one lit, and the game's default colours
  (Area white, Party blue, World red, Tell yellow, yellow timestamps). The 1.0.2 look is still there as **Clean**
  (Settings, Style). Colours you changed yourself are kept.
- Collapsing now folds the box down: the bar stays at the bottom edge, next to where you type. **Collapse down to the
  bottom edge** in Settings switches back to the top.

#### Chatbox Replacer 1.0.2 (2026-12-18)

- Works alongside Custom HUD. Custom HUD finds the same game code by its first bytes, and 1.0.1 put its hook there,
  so Custom HUD didn't start when Chatbox Replacer loaded first. The hook now sits a little further in and leaves those
  bytes as they are.
- Tested against game builds v0.1.704a, v0.1.742a and v0.1.825a.

#### Chatbox Replacer 1.0.1 (2026-12-18)

- The chat box can now be dragged anywhere in the game window, including the black bars beside a 16:9 picture on
  21:9 and other wide screens. 1.0.0 stopped it at the edge of the picture. A position you set in 1.0.0 is kept.

#### Chatbox Replacer 1.0.0 (2026-12-18)

First version, for Re-Fragmented v0.1.742a and ChaosGate 0.8.33 or later.

- Replaces the game's chat log with a cleaner chat box: tabs for All, Area, Party, World, Tell and System, mouse wheel
  scrolling with a jump-to-newest button, and wrapped lines.
- Collapses to a slim bar with an unread count and the newest line, by button, click, a key (F5 to F12) or after some
  idle time.
- Click the input line or press Enter to chat; A, P, W and T buttons type the channel command.
- Move by dragging the tab bar, resize from the corner, or with HUD Layout Editor 1.1.0 or later, where it stays
  clickable.
- Settings for text size, background, text shadow, timestamps, channel tags and colours.
- Finds the game's chat by a text in the game's chat code, so it doesn't depend on fixed addresses.

### Title Screen Black Bars

#### Title Screen Black Bars 1.0.2

- The bars now show. 1.0.0 and 1.0.1 drew them outside any window, so they went into ImGui's empty "Debug" box
  instead of onto the screen.
- The bars go away in the world: the plugin now watches the game draw its HUD (as Status Effects Layout does), so it
  knows when you're in a town or field even when the game's log doesn't say so. It also sees when you're back at the
  login box.
- The settings show the HUD watch and text box state too, for bug reports.
- Needs plugin API level 16 (ChaosGate 0.8.32 or later).

#### Title Screen Black Bars 1.0.1

- No hotkey. Showing or hiding the bars on the current screen is now the **Bars on this screen** toggle in the
  plugin's settings (Insert menu).

#### Title Screen Black Bars 1.0.0

- First version: black bars over the sides of a screen wider than 16:9 on the title screen, sized from the window
  (440 pixels each side at 3440x1440).
- Modes: title screen, every menu before the world, always, never. Picture shape 16:9, 16:10 or 4:3. Opacity and fade.
- Ctrl+F11 showed or hid the bars on the current screen.
