# UI Suite 1.6.0 for ChaosGate

Four interface mods for Re-Fragmented in one plugin, for ChaosGate 0.8.36 (API level 18, ChaosGate 0.8.33 or later) on
client v0.1.825a. It needs no core change.

| Part | Was | What it does |
|---|---|---|
| Status effects | Status Effects Layout 1.2.1 | Your status effects with the game's icons, anywhere, any size, with timers |
| Skill bar | Skill Bar 1.3.2 | A skill bar instead of the A/B/X/Y prompt, plus a Shortcut Picker |
| Chat box | Chatbox Replacer 1.0.5 | A cleaner, clickable, collapsible chat box with channel tabs |
| Title screen black bars | Title Screen Black Bars 1.0.2 | Black bars at the sides of the title screen on wide screens |

Each part works as the plugin it came from did. The main menu (M) that was UI Suite up to 0.3.0 is now its own
plugin, **UI Menu**.

## Shortcut targeting (since 1.6.0)

Each shortcut slot has the game's Targeting Mode, **Active** or **Selectable**, as the game asks when you set a
skill or item. In the Shortcut Picker change it under **Choose for**, or press **T** (controller: View/Select) on the
chosen slot. Selectable slots show a gold flag in the picker and on the skill bar; Active slots show none.

## Window frames (since 1.5.0)

UI Suite's own settings (**Windows**) have **Window frame**: Default, or one of 26 frames (Circuit, Neon, Ornate and
Pixel styles), with **Frame size** for how thick the edge is. The corners keep their shape and each side's plain stretch
stretches or shrinks, so one frame fits every window: the chat box and its pulled-out tabs, the Shortcut Picker, and
UI Menu's windows (UI Menu 0.8.3 or later). Default keeps each window's own look.

## Install

Install **UI Suite** from the Insert menu (All plugins), or copy `plugins-available/UiSuite` into ChaosGate's
`plugins-available` folder and install it there. Then enable it.

## Coming from the separate plugins

- **Turn the separate plugins off** (Skill Bar, Chatbox Replacer, Status Effects Layout, Title Screen Black Bars) in
  the Insert menu, or uninstall them. While one of them is on, its part in UI Suite waits and says so, so the two never
  hook the game at the same time. A toast tells you once which ones to turn off.
- **Your settings come with you.** The first time a part starts, it reads the separate plugin's settings
  (`data/pluginConfigs/<Plugin>/config.json`) and keeps its own copy in `data/pluginConfigs/UiSuite/`. The old files
  are left where they are.
- **HUD Layout Editor:** the windows are now **UiSuite / Skill Bar**, **UiSuite / Shortcut Button** and
  **UiSuite / Chat**. HUD Layout Editor 1.3.2 moves your saved places over by itself; with 1.3.1, place them again.
- The separate plugins are no longer updated; their fixes come in UI Suite.

## Settings

Insert, then UI Suite, then Settings. At the top, tick the parts you want; each part that is on has its own section
below with the settings it always had. A part you turn off stops at once and gives the game back what it hid (the
game's prompt, chat and status icons). If a part ever stops after an error, the others keep running, and **Try again**
starts it again.

## Compatibility

- **Memory watch slots:** UI Suite takes none of ChaosGate's four. The title bars used to take one to see the game's
  HUD; they now share the status effects' small HUD hook, which is installed when either part is on.
- **Custom HUD:** as before, the chat, skill bar and HUD hooks leave the bytes Custom HUD looks for alone.
- **HUD Layout Editor:** hiding the game's chat, party status or prompts there is undone by itself while the UI Suite
  part that replaces it is off (HUD Layout Editor 1.3.2 or later). The editor knows which parts are on.
- **UI Menu:** clicking **Shortcut** in its menu opens the skill bar's Shortcut Picker (0.7.0 and later), as its
  Shortcuts button did before
  (`SkillBar.Picker.Open`, `.Toggle` and `.IsOpen` in the AppDomain are unchanged).

## Safety

Every part reads only what the game shows and changes only what is drawn. No game files are changed, no network is
used, and nothing plays for you. The code hooks are found by the game's own code and texts, go in only when the whole
instruction sequence matches, and are removed when the part or the plugin is turned off.

## Status effects (was Status Effects Layout 1.2.1)

Your status effects box in Re-Fragmented, drawn with the game's own icons, where and how you like:

- Anywhere in the game window, including the sides of a wide screen.
- Any icon size, from 8 to 256 pixels.
- Rows or columns, with 1 to 21 icons per row (or column). Rows grow up or down; columns grow right or left.
- Your own order, and icons you never want to see hidden.
- Timers: numbers (seconds left, `1:05` from a minute up), bars, both, or neither. The number turns red in the last
  seconds.

It reads your status from the game's HUD and changes nothing the game does.

### Moving and sizing it

Press Insert, open UI Suite's settings, open **Status effects** and tick **Edit on screen**. Every icon shows, so you can see the
whole box, and a small toolbar opens.

- Drag the box to move it. Hold Shift to snap to an 8-pixel grid.
- Drag the corner handle, or scroll the mouse wheel over the box, to change the icon size.
- Click an icon to pick it, then use **Earlier**, **Later**, **First**, **Last** or **Hide** on the toolbar. Hidden
  icons show faded and crossed out at the end while you edit. Pick one and press **Show** to bring it back.
- Rows, columns, icons per line, the way they grow, size and gap are on the toolbar too.
- Press **Done**, or untick **Edit on screen**, to finish. Settings save by themselves.

Icons are numbered #1 to #21 in the game's own order, because ChaosGate can't read the effects' names.

### Timers

The game gets each buff's time left as a number from 0 to 255, not in seconds. The plugin learns how fast each one
counts down. For the first couple of ticks of a new buff it shows a percentage (`80%`), then seconds.

### Settings

- **Show my status box**: turns the box on or off.
- **Layout**: icons per row or column, rows or columns, which way they grow, icon size, gap, position across and down
  the window, and opacity.
- **Icon order**: the full list with up, down and hide buttons. Icons on you right now are lit.
- **Timers**: numbers, bars, both or neither; where the number goes (under the icon, over its lower half, or in the
  middle); its size; `m:ss`; the warn time and colours; the bar colour.

### Good to know

- It shows your own status only. Party members' buffs stay with Custom HUD, or with the game.
- It reads your status from the same HUD fields as Custom HUD. To find the HUD it puts a tiny hook just before the
  game's calls to the HUD draw: the few instructions there are moved into a code cave that also notes the HUD's
  address, then carries on as before. The hook is found by the game's code, goes in only when the instructions match,
  and comes out when the plugin is disabled. It doesn't use one of ChaosGate's four memory watch slots, so Custom HUD
  always gets the one it needs.
- The icons come from the game's disc image in its `Iso` folder, which is only read. If they can't be read, numbered
  boxes show instead and the settings say why.
- The box hides while a game menu is open and while the game's HUD isn't drawn, such as on loading screens, like the game's own HUD.

Source is in `source/`. See `source/BUILDING.md`.

## Skill bar (was Skill Bar 1.3.2)

A cleaner shortcut bar for Re-Fragmented, in place of the game's A/B/X/Y prompt in the bottom-right corner.

- Each face button is a slot: the button, the skill, item or message on it, and its SP cost (or item count).
- A slot greys out (name in red) when the game says you can't use it right now, for example when your SP is too low.
- A slot lights up while the game animates its button, as when you use it.
- A line on top shows the set, the shoulder button whose shortcuts you're seeing (LB, RB, LT, RT) and the page.
- Layouts: a row, a column, a cross like the game's, or two by two. Pick the slot order for the row, column and grid.
- **Slot border** (since 1.4.0): Default, or one of 43 borders. The SP cost goes in the border's diamond, the button and name on its wide side; the border stretches or shrinks with Slot width and Size.
- Optional: show all four shoulder buttons' slots at once, the one the game is showing lit.
- Size from 40% to 400%, slot width, gap, opacity, Xbox letters, PlayStation shapes or plain letters.
- Move it by dragging (in the settings) or with HUD Layout Editor, where it gets its own box.
- With no controller connected it shows your keyboard keys instead of controller buttons (see below).

Since 1.1.0: the **Shortcut Picker**, a window for setting your shortcuts from a list (see below). You can still set
them in the game's own shortcut menu as always, and the bar follows either way.

### Settings

Press Insert, open the UI Suite card's **Settings** and open **Skill bar**. There are no hotkeys.

- **Hide the game's button prompt**: on by default. Turn it off to see both, for example to compare them.
- **Show the skill bar**.
- **Layout**, **Buttons** (Xbox, PlayStation or plain), **Show every shoulder button's slots**.
- **Size**, **Slot width**, **Gap**, **Opacity**.
- **Set and shoulder line on top**, **SP cost and item count**, **Text shadow**, **Hide empty slots**.
- **Slot order** (row, column and two by two): Earlier and Later move a button.
- **Move on screen**: shows the bar with an outline; drag it with the mouse, then untick. **Reset position** puts it
  back in the bottom-right corner.
- **Status** says whether it found the game's prompt, and how many skill and item names it read.

While the Insert menu is open the bar stays on screen, so you can see your changes.

Settings are saved in `data\pluginConfigs\UiSuite\skill-bar.json`.

### Shortcut Picker

Click the small button next to the skill bar (a two-by-two grid of squares, just above the bar's top-right corner)
to open or close the picker. **Drag** that button to put it anywhere; it then stays at that spot relative to the bar, so it
follows the bar when you move it. With HUD Layout Editor it also has its own box, `UiSuite/Shortcut Button`, where you
can move, resize or hide it. In the settings, **Show the picker button by the bar** hides it and **Reset button place**
puts it back. You can also open the picker from the settings with **Open the shortcut picker**, or with UI Menu 0.7.0
or later by clicking **Shortcut** in the menu. It opens in the middle of the screen. Close it with the button, its X,
or the settings.

Since 1.2.0 the picker is laid out more simply: **Set** and **Page** are buttons in one row at the top with **Follow
the game** beside them, presets sit behind a **Presets...** button, the chosen slot has a bright frame, empty slots say
"empty", and the right side says which slot you're choosing for and what is on it now.

- **Left:** every slot of one set and page: a row per shoulder button (LB, RB, LT, RT), a column per face button, each
  showing what is on it. Pick the **Set** and **Page** at the top, or leave **Follow the game** on to see the set and
  page the game is on now.
- **Right:** what can go on the chosen slot: your character's **Skills** (with SP cost; greyed when it costs more SP
  than you have now) and the **Items** the game's own shortcut menu accepts (with how many you carry), sorted by name,
  with a search box and **Skills**/**Items** buttons to switch. Hold the mouse over a skill, item or slot to see the game's own description of it. Skills are grouped under headings in the same list: weapon arts first (1H Sword, 2H Spear, Twin
  and so on), then spells (Tornado spells, Converge spells and so on), then healing and support. **Empty it**
  clears the slot.

**Presets:** click **Presets...**, type a name and click **Save** to keep all your shortcuts (every set and page) under that
name; saving with a name you already used asks **Save over**. Pick a preset in the list and click **Load** to put it
back, or tick **Load only the shown set and page** first to load just the 16 slots you're looking at. **Delete** asks once more
before it removes one. Presets are kept in Skill Bar's settings file, so they work for any character; loading one is
the same as setting each changed slot by hand, and the game saves it as usual.

**Mouse:** click a slot, then click a skill or item. Or drag a skill or item onto any slot. Drag one slot onto another to
swap them. **Right-click** a slot to clear it.

**Keyboard (and Steam Deck), since 1.3.0, on by default:** pick something up and drop it on a slot. In the list,
**Up/Down** choose and **Enter** (or your Cross key, Z) picks the skill or item up; the arrows then move around the
slots and **Enter** again drops it on the slot you're on. On the slots, **Enter** on a filled slot picks it up to move
it (it swaps with the slot you drop it on), and on an empty slot opens the list for it. **Right** from the last column
or **Tab** goes to the list, **Left** goes back to the slots, **Escape** (or your Circle key, X) drops what you carry, then
leaves the list, then closes the picker. **Delete** (or your Square key) empties a slot, your **L1/R1** keys switch
between skills and items, **Page Up/Down** scroll the list. What you carry shows on the slot it would land on. The
letter keys are ignored while you type in the search box. A Steam Deck sends the game's keys, so its buttons work the
same way. Since 1.3.2 the game ignores key presses while the picker is open, and since 1.3.5 the controller's D-pad and buttons too, as with its own menus: the D-pad only moves the picker's selection and the left stick still moves the character. **Keyboard in the picker** in the
settings turns it off.

**Controller (XInput, on by default since 1.3.1):** the same pick-up and drop: the D-pad moves (the left stick stays the character's), **A** picks
up and drops, **B** goes back, **Y** empties a slot, **X** switches between the slots and the list, **LT/RT** switch
skills and items, **LB/RB** step through the sets and pages. The keyboard and controller start in the list, and the
list's cursor follows the mouse. Since 1.3.4 Cross (Z) and **A** confirm and Circle (X) and **B** go back, like the game's menus; **Circle confirms in the picker** swaps them. **Use a controller in the
picker** turns the controller off; then the picker doesn't read it at all.

How a change is stored: exactly the way the game's own shortcut menu stores one. The picker writes the slot in the
game's shortcut table and raises the game's "shortcuts changed" flag, and the game then saves its shortcut file itself,
as it does after you change a shortcut in its menu. It offers only what the game's menu accepts: skills from your skill
list, and items in categories the game allows on a shortcut. Chat-message shortcuts are shown but set them in the game.

The picker needs the game to have drawn its shortcut prompt once since the plugin started: in a town or field, hold a
shoulder button once and the picker fills in.

### Keyboard keys

While no controller is plugged in, each slot shows the keyboard key you press for it, and the rows show the key that
switches to them. The game has no key settings file to read, so Skill Bar learns the keys as you play: when the game
reacts to one of your shortcut presses, it notes the key you are holding at that moment. Until a key is learned its
slot shows the game's default key: Circle X, Cross Z, Square F, Triangle M, L1 Q, R1 E, L2 1, R2 2. If you changed
the game's keys, use each shortcut once and the bar learns yours. Skill Bar only checks the keyboard at those moments,
while the game window is focused, and it keeps just the key's name.

In the settings under **Keyboard keys when no controller is connected** you can see the keys, type them in yourself, or
**Back to the game's default keys**. Untick the option to always see controller buttons, or pick **Keyboard keys** under **Buttons** to
always see keys. Plugging in a controller switches back to its buttons within a couple of seconds.

### Colours

**Colours** in the settings, under Look, picks how the bar, its button and the picker are coloured:

- **Game menus** (the default): the colours of the game's menus. With the Menu Colours plugin (MenuSkin) running, they
  follow the colour you picked there, including "linked to the ChaosGate theme", and change when you change it. With
  Menu Colours off or not installed, they match the vanilla menus' teal and silver, so nothing looks broken.
  The line under the setting says which one is in use.
- **Neutral dark**: the dark grey look of earlier versions.

Skill Bar only reads the small file Menu Colours writes for this (`data\pluginConfigs\MenuSkin\shown.json`); it never
changes Menu Colours or its settings.

### For other plugins

While Skill Bar runs, another plugin can open the picker through the AppDomain:

```csharp
(AppDomain.CurrentDomain.GetData("SkillBar.Picker.Open") as Action<bool>)?.Invoke(true);   // false closes it
(AppDomain.CurrentDomain.GetData("SkillBar.Picker.Toggle") as Action)?.Invoke();
var open = (AppDomain.CurrentDomain.GetData("SkillBar.Picker.IsOpen") as Func<bool>)?.Invoke() ?? false;
```

Each is null when Skill Bar isn't running. They only set a flag the next frame reads, so they can be called from any
thread.

### With HUD Layout Editor

With HUD Layout Editor 1.1.0 or later, the bar gets its own box in edit mode, named `UiSuite/Skill Bar`. Move and
resize it there like any other piece; it stays sharp at any size because it redraws itself instead of being stretched.
Hide there hides the bar too. With HUD Layout Editor 1.4.0 or later, **Lock** there also stops the bar and the
shortcut button from being dragged here, and **Show hidden game parts and menus** can bring back the game's own prompt. The editor's own "Prompts" piece has nothing to show while the game's prompt is hidden.

### How it works

ChaosGate never changes game files, and neither does this plugin. It writes no files but its own settings and uses no
network. While it runs:

- It puts two small jumps inside the game's shortcut prompt drawing code (through ChaosGate's own code patch
  service), well after its first bytes, so Custom HUD and the other plugins that look at that code still find it.
- The first jump notes where the game keeps your shortcuts and, while **Hide the game's button prompt** is on, sets the
  prompt's fade to zero. The game still runs all of its shortcut code; it just draws the prompt invisibly. Turning the
  plugin off, or the setting off, brings the game's prompt back at once.
- The second jump copies the text the game makes for each button ("SP10: Double Sweep", "3x Health Drink", a message)
  and its colour, so the bar shows exactly what the game would.
- For the shoulder buttons the game isn't showing right now, it reads your shortcut table and takes the names and SP
  costs from the game's own data in its exe.
- The bar itself never writes to game memory. The only write is the Shortcut Picker's, and only when you pick something:
  one shortcut slot plus the game's own "shortcuts changed" flag, the same two things the game's menu writes. It never
  presses anything for you.

It finds the game's prompt by two texts that belong to it, not by fixed addresses, so it should keep working after most
game updates. It only hooks when the code around both jumps is exactly the expected run of instructions, which also
proves that the registers the jumps use are free there; and the picker only writes when the game's own shortcut menu code
is found and points at the same table. If an update changes any of that, **Status** says why, nothing is hooked or
written, and the game's own prompt stays as it was. Turning the plugin off, uninstalling it or a hot reload restores the
game's code.

### Limits

- The shoulder names (LB, RB, LT, RT) follow the order the game's code uses. If a row says LT where your game shows
  RB, tell me and send a screenshot.
- Item counts and the red "can't use" state are exact for the shoulder the game is showing. For the other rows the count
  shows once you've seen that row, and "can't use" only checks SP.
- The Shortcut Picker has been checked against the game's code and in a test harness, not yet in a live game. If a
  change doesn't stick after a relog, tell me what you set.
- Some items in category 13 have no name in the game's data, so they show as "Item 13/31" and similar.
- The text uses ChaosGate's font, so it looks like the ChaosGate menus rather than the game's own font.

## Chat box (was Chatbox Replacer 1.0.5)

A cleaner chat box for Re-Fragmented, in place of the game's own chat log. It looks like the game's chat by default, with a cleaner text layout. You can click it, scroll it and collapse
it, and it has tabs for each channel.

- Tabs: All, Area, Party, World, Tell and System.
- Scroll with the mouse wheel. When you scroll up, a "new" button shows how many lines came in. Click it to jump back
  to the newest line.
- Collapse it to a slim bar at its bottom edge with the arrow at the top right, a click on the bar, or a key you pick. The bar shows the
  newest line and how many lines you haven't read.
- Click the input line, or press Enter, to chat. The A, P, W and T buttons type the channel command
  (`/a`, `/p`, `/w`, `/t`) for you.
- Drag the tab bar to move it and the bottom-right corner to resize it. It can go anywhere in the game window, also into the black bars beside a 16:9 picture on a wide screen.
- **Tabs you can move**: drag a tab along the tab bar to re-sort it. Drag it out of the chat box and let go to give it a
  window of its own, which you move by its header and size by its corner. Drag its header back onto the chat box's
  tab bar, or press its dock button, to put it back. The order and the pulled-out windows are saved.
- **Looks**: by default it looks like the game's chat: square, black, a gradient that fades from the bottom up, and
  shadowed text. Choose from:
  - Shape: Square, Rounded, Bubbly, Cut corners, Angled, Trapezoid (top smaller), Slanted, with a corner size.
  - Gradient: None, Bottom up, Top down, Left to right, Right to left, Corners in, Centre out, Diagonal, and how strong
    it fades.
  - Background opacity, a title strip, a border and its opacity, and game-style or clean tabs.
  - Text: font (body, display, mono), size, style (plain, shadow, outline, glow, bold) and opacity.
  - **Game look** puts all of these back to the game's chat look.
- **Colours**: follows **Menu Colours** (MenuSkin) for its background, edge and highlights while that plugin is on, and
  uses the game's own chat colours when it is off or not installed. Tick **Custom colours** to pick the background,
  title strip, border, accent and label colours yourself (Menu Colours then still sets the rest). Channel colours too.
- Collapse when idle, timestamps, channel tags, and lock position.

### With HUD Layout Editor

With HUD Layout Editor 1.1.0 or later, the chat box gets its own box in edit mode, named `UiSuite/Chat`.
Move and resize it there like any other piece. It stays clickable where it is drawn. The editor's own "Chat" piece
(the game's chat) has nothing to show while the chat box is on. Each pulled-out tab gets a box too, named
`UiSuite/Chat: <tab>`. With HUD Layout Editor 1.4.0 or later, **Lock** there stops the chat box (or a tab window)
from being dragged or resized here as well, and **Show hidden game parts and menus** can bring back the game's own
chat while the chat box is on.

### Settings

Press Insert, open the UI Suite card's **Settings** and open **Chat box**.

- **Hide the game's own chat**: on by default. Turn it off to see both, for example to check that every line is there.
- **Collapsed**, **Collapse down to the bottom edge**, **Collapse key** (F5 to F12), **Collapse when idle** after some seconds without new lines.
- **Lock position and size**, **Reset position and size**.
- **Look**: shape, corner size, gradient and fade, background opacity, title strip, border, tab style.
- **Text**: font, size, style, opacity, **Timestamps**, **Channel tags**, **Names in their channel's colour**, **Game look**.
- **Tabs**: move each tab up or down, pull it out or put it back, **Put every tab back**.
- **Follow Menu Colours**: on by default. While Menu Colours is enabled and not set to Off, the chat window takes its
  menus' look: the window colour from its menu art, its edge colour and accent, with its own background opacity (0.85).
  Otherwise it uses the game's black window and white highlights at 0.55.
- **Colours**: **Custom colours** for the window, and colours for Area, Party, World, Tell and System.
- **Status** says whether it's connected to the game's chat.

Settings are saved in `data\pluginConfigs\UiSuite\chat-box.json`.

### How it works

ChaosGate never changes game files, and neither does this plugin. While it runs:

- It reads the messages the game already keeps in memory: names, text, channel and time. It never writes to them.
- It puts a small jump just inside the game's chat log drawing code (through ChaosGate's own code patch service),
  so the game skips drawing its chat window. Turning the plugin off, or **Hide the game's own chat** off, puts the
  game's chat back at once.
- It doesn't send anything by itself. The A, P, W and T buttons only type the channel command into the chat input after
  you click them. You still press Enter to send.

It finds the game's chat code by a text that belongs to it, not by a fixed address, so it should keep working after
most game updates. If an update breaks it, the box shows "Chat is not connected" with the reason, and the game's own
chat stays as it was.

### Limits

- Typing shows in the box's input line. If the game also lets you paste or move the cursor in ways the box can't
  follow, the line can be off for a moment; what you send is always what the game has.
- Tells (`/t name message`) need **Direct Input** on in the game's Chat options. That's the game's rule.
- The tabs come from the channel number each line carries (0 Area, 1 Party, 2 World, 3 Tell, and System lines). If a
  line lands in the wrong tab, turn on **Show channel numbers** in the separate **Mod Tools** plugin and send a screenshot.
- The text uses ChaosGate's font, so it looks like the ChaosGate menus rather than the game's own font.

## Title screen black bars (was Title Screen Black Bars 1.0.2)

On a screen wider than 16:9, the game's title screen draws things past the edges of its 16:9 picture that you normally
never see. This plugin covers the sides with black bars on the title screen, so it looks the way it does on a 16:9
screen. Once you log in, the bars fade out and you get your full wide screen back.

- The bar size comes from your window: at 3440x1440 (21:9) each bar is 440 pixels wide and the picture in the middle is
  2560x1440. It works the same at 2560x1080, 3840x1600, 5120x1440 (32:9) and any other size wider than 16:9, up to the
  largest the game runs at, and follows the window when it's resized.
- At 16:9 or narrower it draws nothing.
- Made for Fragment Ultrawide, and needs nothing else. It changes nothing in the game.

### Settings

Press Insert, open the UI Suite card's **Settings** and open **Title screen black bars**.

- **Show bars on**: *Title screen* (default), *Every menu before the world* (title, login, desktop and character
  select, until you're in a town or field), *Always*, or *Never*.
- **Picture shape**: 16:9 (default), 16:10 or 4:3, the shape left visible in the middle.
- **Opacity** and **Fade in and out**.
- **Bars on this screen** shows or hides the bars on the screen you're on, if the plugin guessed wrong. It goes back to
  automatic at the next screen change. There is no hotkey.
- **Preview the bars while this menu is open**, to see them right away.
- At the bottom: your window size and shape and the bar size. What the plugin sees (HUD reader, game log, text box)
  is in the separate **Mod Tools** plugin; include it in a bug report.

### How it knows you're on the title screen

ChaosGate can't tell plugins which screen the game shows, so the plugin goes by things the game does anyway:

- **The game's HUD.** It sees the game draw its in-world HUD through the status effects' small HUD hook, shared
  inside UI Suite (no memory watch slot, only read, nothing changed). Once the HUD is drawn with your character
  in it, you're in the world and the bars go away.
- **The login box.** The game starts on the title screen, and the login box has the keyboard. Once the keyboard has
  been off for 1.5 seconds after the login box had it, you've logged in and the bars fade out.
- **Back at the title.** When the HUD has been gone for 3 seconds and a text box has the keyboard, you're back at the
  login box and the bars come back. A disconnect line in the game's own log
  (`Logs\Public\client-<number>.log` in the Re-Fragmented folder) does the same.

### Good to know

- The bars are drawn over the game but under every window, so the ChaosGate menu, notifications and other plugins'
  windows stay on top.
- While the game's UI is hidden with F12, ChaosGate hides everything plugins draw, the bars too.
- If you turn the plugin on while you're already logged in but not yet in the world, it thinks you're on the title
  screen until you enter a town or field. Untick **Bars on this screen** in the settings to hide them.
- If the HUD hook can't go in on a client, the bars go by the login box and the log only. The settings say so under
  **HUD reader**.
- If a wrong password message takes the keyboard away from the login box for more than 1.5 seconds, the bars go away
  early. Tick **Bars on this screen** to bring them back.
