# UI Suite 2.5.0 for ChaosGate

Interface mods for Re-Fragmented in one plugin, released against ChaosGate 0.8.44 (API level 18, ChaosGate 0.8.33 or
later) on client v0.1.825a. Every part works on plain ChaosGate except **Windows+** (beta), which needs the Core Pack and, until it is approved,
a developer key from Xero.

| Part | Was | What it does |
|---|---|---|
| Status effects | Status Effects Layout 1.2.1 | Your status effects with the game's icons, anywhere, any size, with timers |
| Skill bar | Skill Bar 1.3.2 | A skill bar instead of the A/B/X/Y prompt, plus a Shortcut Picker |
| Chat box | Chatbox Replacer 1.0.5 | A cleaner, clickable, collapsible chat box with channel tabs |
| Title screen edges | Title Screen Black Bars 1.0.2 | A rune frame (or black bars) round the title screens' picture on wide screens |
| Windows Basic | Main menu (UI Menu 0.8.3) | The game's windows in UI Suite's look at the game's own places: the M menu and its screens, shops and storage, NPC talk, Hungry Grunty, the Chaos Gate, the town player card, and the screens before login (login box, World screen menu, character select, character creation) |
| Windows+ (beta) | new in 2.5.0 | UI Suite's new windows: one window that fits each step, every button one click = one game step (shops, Hungry Grunty, Mistral, the Chaos Gate, login, World screen menu, character select, character creation). Needs the Core Pack |
| Title art and videos | new in 2.5.0 | Sharp, upscaled title art and looping videos behind the World screen, character select, character creation, RANKING and BBS |
| Sharp game text | new in 2.5.0 | The texts of the game windows UI Suite doesn't draw itself, drawn again sharp in the HD font |

Each part works as the plugin it came from did. Since 2.0.0 the main menu that was the separate **UI Menu** plugin is
a part too; since 2.5.0 that part is called **Windows Basic** (it was "Main menu"). Its settings file and its windows'
names in the HUD Layout Editor are unchanged, so nothing needs setting again. Turn UI Menu off in the Insert menu and
your menu settings come along.

## Requirements

- ChaosGate 0.8.33 or later (plugin API level 18); it is released against 0.8.44.
- The Re-Fragmented client v0.1.825a. The parts that hook the game's code find it by the game's own code and texts;
  on a build they do not recognise they stay off and say why on the plugin card, and the other parts keep working.
- Windows, or Linux under Wine or Proton. Vulkan or DX12.
- No core files, no other mod, no restart needed, except for **Windows+** (beta): it runs only on ChaosGate with Xero's
  changes to its core files, the **Core Pack** (from Xero's `repo-core.json`) or a ChaosGate build with Xero's HUD
  layout change. On vanilla ChaosGate its page says "unavailable" and what was found, and it can't be turned on; every
  other part, Windows Basic included, works as usual.
- **Character select's and character creation's videos under your character** need a ChaosGate build that can change a
  texture's pixels while the game runs (`TextureSwap.Update`, in ChaosGate builds with Xero's changes; not in the Core
  Pack). On other builds character select's video plays round the character's box instead, and creation shows the
  game's own background.
- The HUD Layout Editor is optional, but the parts that draw their own windows move, resize and lock with it.
- Virtual Hitboxes is optional. With it, every click of the menu, screens and pages goes through one place (it can be
  rebound or moved there), and the game's own menu and list screens can be clicked too.

## New in 2.5.0

- **Windows Basic** is the new name of the Main menu part, painted in the Windows+ look (a lit bar with a bright rim,
  key hints in a footer such as "Escape: Back", scroll bars and motion), with its own **window template** editor and
  presets. It now also draws shops and storage, NPC talk, Hungry Grunty, the Chaos Gate, the town player card, the
  login box, the World screen menu, character select and (off by default) character creation's panels.
- **Windows+ (beta)**, a new part: one window that fits what each step shows, every button one click = one game step,
  with a window template and presets of its own. Testers only for now (a developer key from Xero). See **Windows+
  (beta)** below.
- **Title art and videos**: sharp art on the login, the World screen and character select, and videos behind the title
  screens (see **Title art and videos** below).
- **Sharp game text** for the windows UI Suite doesn't draw, and **rune frame** title screen edges.
- **Confirm boxes** list their answers one under the other, as the game's own lists.

## New in 2.3.0

- **Clicks once, where it's drawn.** The menu's window has its full name (`UiSuite / Main Menu` in the HUD Layout
  Editor), so moving or scaling it keeps its clicks under it. Each row, tab and button runs once: through Virtual
  Hitboxes when it runs UI Suite's clicks, else by UI Suite. Clicking the highlighted entry picks it.
- **Tabs** of Items, Key Items and Discard are clickable.
- **The game's own menu and screens** (when UI Suite's are off) get boxes in Virtual Hitboxes: Windows Basic settings,
  Clickable game menu and screens, with "Where the game draws them" to line them up.
- **Status and Equipment fit their content** (Windows Basic settings, Screens).
- **Card**: your face picture; Edit Card takes typing only after you click its text; Back and Save are clickable.
  **Member Address** rows are the names only.
- **Right Ctrl + mouse wheel** over a window makes it bigger or smaller (saved per window; also under Windows, Each
  window, Window size).
- **Insert menu**: "Show every window while this Insert menu is open" (UI Suite's settings, Windows). Off: the menu and
  screens show there only if they were open before you pressed Insert.
- **36 window frames** (10 new simple ones), no seam lines across the chat box or frames, and title screen black bars
  from the first frame.

Every part works on its own and shows players what they need on its settings page (whether it found the game's
chat, skill bar, status effects or menu, and why not). The developer tools (the chat channel numbers, the screen report
and the HUD report) are in **Mod Tools**, a locked developer plugin players don't need (see `diagnostics/README.md`).
For a bug report, send a screenshot of the part's settings page and the newest log in `data\logs`.

## Shortcut targeting (since 1.6.0)

Each shortcut slot has the game's Targeting Mode, **Active** or **Selectable**, as the game asks when you set a
skill or item. In the Shortcut Picker change it under **Choose for**, or press **T** (controller: View/Select) on the
chosen slot. Selectable slots show a gold flag in the picker and on the skill bar; Active slots show none.

## Each window's own look (since 2.1.0)

Every UI Suite window can have its own **Frame** (Same as all windows, Default for none, or one of the 26), **Frame
size**, **Frame position** (+ moves the frame out from the window's edge, - moves it in) and **Text size**: the chat box,
pulled-out chat tabs, Shortcut Picker, main menu, menu sub-menus, menu screens and menu pages. The skill bar and status
effects have a Text size too. Set them under **Windows, Each window** in UI Suite's settings, or open the Insert menu and
press the small **Look** button at the top right of the window itself. **Reset** puts a window back to the settings for
all windows.

Each skill bar slot can have its own **Border** and border size: in the Shortcut Picker, choose the slot, then pick
Border (Same as the bar, Plain, or one of the 43) and its size.

## Window frames (since 1.5.0)

UI Suite's own settings (**Windows**) have **Window frame**: Default, or one of 36 frames (Circuit, Neon, Ornate and
Pixel styles, and since 2.3.0 simple Thin, Double, Glow, Bevel and Brackets frames), with **Frame size** for how thick the edge is. The corners keep their shape and each side's plain stretch
stretches or shrinks, so one frame fits every window: the chat box and its pulled-out tabs, the Shortcut Picker, and
the main menu's windows. Default keeps each window's own look.

## Install

1. In ChaosGate, press Insert, then Settings, Plugins, Third-party repositories: add
   `https://raw.githubusercontent.com/XeroOmega/ChaosGateMods-repo/main/repo.json`, then press Insert, open All plugins
   and install **UI Suite**. It shows THIRD-PARTY because it comes from a third-party list.
2. Or by hand: copy `plugins-available/UiSuite` from the release bundle (or unzip
   `plugins/UiSuite/UiSuite-2.5.0.zip` into `plugins-available/UiSuite`) into your ChaosGate folder (the folder with
   `ChaosGate Launcher.exe`), then install it from the Insert menu. It shows UNVERIFIED because it isn't signed.

Then enable it.

## Coming from the separate plugins

- **Turn the separate plugins off** (Skill Bar, Chatbox Replacer, Status Effects Layout, Title Screen Black Bars, UI Menu) in
  the Insert menu, or uninstall them. While one of them is on, its part in UI Suite waits and says so, so the two never
  hook the game at the same time. A toast tells you once which ones to turn off.
- **Your settings come with you.** The first time a part starts, it reads the separate plugin's settings
  (`data/pluginConfigs/<Plugin>/config.json`) and keeps its own copy in `data/pluginConfigs/UiSuite/`. The old files
  are left where they are.
- **HUD Layout Editor:** the windows are now **UiSuite / Skill Bar**, **UiSuite / Shortcut Button** and
  **UiSuite / Chat**. HUD Layout Editor 1.3.2 moves your saved places over by itself; with 1.3.1, place them again.
  The main menu's windows are now **UiSuite / Main Menu**, **UiSuite / Main Menu Button**, **UiSuite / Menu Sub-menu**
  and **UiSuite / Screens**: if you had moved UI Menu's menu or screens, place them once more.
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
- **Windows Basic** (and the separate UI Menu 0.7.0 or later): clicking **Shortcut** in its menu opens the skill bar's
  Shortcut Picker, as its Shortcuts button did before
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

Source is in `source/UiSuite/`. See `source/UiSuite/BUILDING.md`.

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
- **Window colours**: **Automatic** (the default): while Menu Colours is installed, enabled and not set to Off, the
  chat window takes its menus' look (the window colour from its menu art, its edge colour and accent, with its own
  background opacity, 0.85); otherwise the game's black window and white highlights at 0.55. **Vanilla**: always the
  game's own. **My own**: always your colours (background, title strip, border, highlight, tab labels).
- **Colours**: the colours for Area, Party, World, Tell and System chat.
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
  line lands in the wrong tab, send a screenshot of the chat box and the newest log in `data\logs`.
- The text uses ChaosGate's font, so it looks like the ChaosGate menus rather than the game's own font.

## Sharp game text (since 2.5.0)

The game's windows UI Suite doesn't draw itself keep their own panels, cursor and colours, and their texts are drawn
again sharp in the HD font in the same places: the discard count, trade, the Treasure Dungeon exchange, Hungry Grunty,
the treasure maps, the notification window, the target box over who you face (name, HP / SP, "A : Interact"), and the
login, on-screen keyboard, character creation and point allocation screens. The Chaos Gate's texts are drawn the same
way (its own card). The game keeps every key and action.

Settings, under **Windows Basic > Sharp game text**: on or off, **Sharp text size** and **Sharp text height** (if the text
sits off the game's panels), and each window on or off ("(not found)" after a window this game client doesn't have).
The **Game** card says how many were found.

## Title screen edges (was Title Screen Black Bars 1.0.2)

On a wide screen the game shows its title, login and character screens as a picture in the middle with black round it,
and draws things past the picture's edges that you normally never see. Since 2.5.0 UI Suite fills those edges with a
**rune frame**: a dark glow of the frame's colour, columns of runes drifting up with a light passing over them, a
border and corner marks round the picture, and a line of runes above and below it (gold, teal or silver). The sides
are covered, so what the game draws past the picture there stays hidden; above and below the picture only the art is
drawn, so the title's sword still reaches over the edge. Or choose plain **black bars** at the sides, as before. Once
you log in, the edges fade out and you get your full wide screen back.

- **Picture height** and **Picture width** fit the frame to the picture. With Fragment Ultrawide at 3440 x 1440 the
  picture is 1914 x 1141 (the defaults); turn on the preview and adjust them if the border isn't on its edge.

- The bar size comes from your window: at 3440x1440 (21:9) each bar is 440 pixels wide and the picture in the middle is
  2560x1440. It works the same at 2560x1080, 3840x1600, 5120x1440 (32:9) and any other size wider than 16:9, up to the
  largest the game runs at, and follows the window when it's resized.
- At 16:9 or narrower it draws nothing.
- Made for Fragment Ultrawide, and needs nothing else. It changes nothing in the game.

### Settings

Press Insert, open the UI Suite card's **Settings** and open **Title screen black bars**.

- **Show bars on**: *Title screen* (default), *Every menu before the world* (title, login, desktop and character
  select, until you're in a town or field), *Always*, or *Never*.
- **Edges**: *Rune frame* (default) or *Black bars*.
- With the rune frame: **Frame colour** (gold, teal, silver), **Drifting runes**, **Picture height**, **Picture width**.
- With black bars: **Picture shape**: 16:9 (default), 16:10 or 4:3, the shape left visible in the middle.
- **Opacity** and **Fade in and out**.
- **Bars on this screen** shows or hides the bars on the screen you're on, if the plugin guessed wrong. It goes back to
  automatic at the next screen change. There is no hotkey.
- **Preview the bars while this menu is open**, to see them right away.
- At the bottom: your window size and shape and the bar size. Include a screenshot of this page and the newest log
  in `data\logs` in a bug report.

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

## Title art and videos (2.5.0)

UI Suite can draw the login, the World screen and character select with sharp, upscaled art in place of the game's
low-resolution sword, THE WORLD logo and "KEY OF THE TWILIGHT", at the game's own places at any window size.

- **On the World screen** the sword falls as the game's does, timed to its sound. Then the words come in with their
  glow, a flash, and after it a slow pulse of the glows. Coming back from character select the logo eases in. The glows
  are made from the art itself.
- **Videos**: a looping video behind the World screen (from the flash on) and behind character select (round your
  character's box, which stays open so your character shows). They cover the game's picture at any size and are read
  from disk a frame at a time, so they need little memory. They play forward, then backward, slowing to a stop at each
  end, so you never see two pictures blended.
- **Background**: Title Bars > Background > *Hide the background* hides the parchment, the World screen's landscape,
  band and yellow strip, and character select's grey parchment. The sword, the logo and the menus stay.

The art comes with UI Suite (its `TitleArt` folder). The videos are downloads of their own, one pack per screen
(the World screen, character select, character creation: see [packs/UiSuite](../../packs/UiSuite/README.md)), unzipped
into `pluginConfigs/UiSuite`. To use your own, put files of the same names in `pluginConfigs/UiSuite/TitleArt`:
`logo.png`, `sword.png`, `key-of-the-twilight.png`, `world-video.bin`, `chars-video.bin`, `create-video.bin`,
`ranking-video.bin` and `bbs-video.bin`; those are used instead. Without a file, the game's own art (or no video) shows there, and the
settings say what's missing. Turn them off in their settings or in Window Control (Title art, Title screen videos). A video file is made from any video with `tools/TitleVideo` (see `tools/README.md`).

Settings: Windows Basic > *Draw the title art* and *Play the title screen videos* (both on). The art shows while UI
Suite draws the login box or the World screen menu (*Draw the login box*, *Draw the World screen menu*, on from the
start).

## Windows+ (beta)

UI Suite's new way to draw the game's interactive windows: one window that fits what each step shows, with every
button clickable as one game step (it walks the game's cursor there and confirms once; **Back** is your back key once).
The game keeps every key and controller button; Virtual Hitboxes gets a display-only box for each button, for key
binds (**Buttons in Virtual Hitboxes**).

- **Not open to every player yet.** Until the way it reads the game is approved, Windows+ runs only with a developer
  key signed by Xero (the one that unlocks Mod Tools: `developer.key` in `pluginConfigs/UiSuite` or
  `pluginConfigs/ModTools`). Without one its page says "not available yet: it is waiting for approval", and every other
  part, Windows Basic included, works as usual.
- **Needs the Core Pack** (or a ChaosGate build with Xero's HUD layout change) and **Windows Basic** on: Windows Basic
  reads the game's shops and Chaos Gate for it. On vanilla ChaosGate its page says "unavailable" and what was found,
  and it can't be turned on; with Windows Basic off its page starts with a warning and a **Turn on Windows Basic** button.
- **Its windows**, each off by default (testing) and each also selectable in Window Control:
  - **Shops and storage** (*Draw shops and storage with Windows+*): the talk prompt, Talk / Buy / Sell with the
    shopkeeper's words, the Buy and Sell lists with money, price and each item's description, storage's bag and
    storage counts. **Hungry Grunty** (Talk / Feed, the feed list, the Yes / No with its question) and **Mistral** by
    the canal (Talk / Shop / Identify and her talk, with Next for the next page; *Mistral in Windows+*) are drawn the
    same way.
  - **The Chaos Gate** (*Draw the Chaos Gate with Windows+*): the Investigate prompt, the gate's menu (the entries the
    game won't take now dimmed), Warp History, the word lists, the server list and the word screen. A click the game
    didn't take within 5 seconds says so in the footer; nothing is pressed again on its own.
  - **Before login**: the login box (*Draw the login box with Windows+*), the World screen menu (LOBBY / GUILD / BBS /
    RANKING / QUIT) and character select (the card with name, details, equipment, Start / Delete or Select, Back;
    "Start this character?" and "Return to the desktop?" as a Confirm box).
  - **Character creation** (*Draw character creation with Windows+*): CLASS as a grid of the six classes with the lit
    class's description and **Choose**; CHARACTER EDIT with Type A-H, the six colours, Height **T / A / S** (Tall,
    Average, Short), Width **B / N / S** (Big, Normal, Small) and Done; point allocation with the points left and
    + / - per stat; the name step. The name questions stay the game's own for now.
- **Window template**: every Windows+ window follows one template, with presets ("Default" is built in and can't be
  changed; make your own from the one shown, rename it, delete it with a second click). The **Template editor** has
  every setting with a live sample window: where each kind of part sits, sizes and spacing, scroll boxes (bar, arrows,
  both or none; rows per wheel notch), colours on top of Menu Colours, the lit row (Bar or Gradient) and motion.
- **Scroll boxes**: long lists and texts scroll inside the window. The wheel, the arrows and the bar move the view only;
  the game's cursor stays until you click a row, and the view follows the cursor when it moves.
- Windows+ draws inside the game's 4:3 picture at any window size.

## Windows Basic (was Main menu / UI Menu 0.8.3)

The game's windows in UI Suite's look, still where the game puts them. Its settings are in the Insert menu under UI
Suite, **Windows Basic**. Since 2.5.0 it has the Windows+ look (a lit bar with a bright rim and a diamond, rows under
the mouse filled faintly, key hints in a footer from your Back key, scroll bars and motion as the template sets) and a
**Window template** editor of its own with presets ("Default" built in; the classic gradient lit row is one setting
away). Clicks and keys reach the game exactly as before.

### Also drawn since 2.5.0

- **Shops and storage, NPC talk and Hungry Grunty** (Shops and storage): the command window, the lists with the game's
  money and price panels, the NPC's words page by page (a click is the next page; a small pip blinks while a page waits).
- **The Chaos Gate** (Chaos Gate): the gate's menu, Warp History and the word screen at the game's places, with the
  STATUS grid drawn as jewels in the colours of the game's own gems.
- **The town player card** (Town player card): the card of the player you face (name, HP / SP gauges, the key with
  ": Interact") and its menu (Send / Receive Card, Party Invite, Inspect, Trade). The game keeps every key.
- **Before login**: the login box and the World screen menu (on from the start, so the title art shows),
  character select's card with Start / Delete and its questions on the card, and empty slots ("Unused") drawn like
  your character's.
- **Character creation** (off by default; *Draw character creation's panels*): each step's panel over the
  game's own: CLASS with < > and Choose, CHARACTER EDIT (Type, colours, Height T / A / S, Width B / N / S, Done),
  point allocation, and the name step.
- **Turn your character on character creation** (on; *Turn the model with A / D*): on CHARACTER EDIT and point
  allocation hold **A** or **D** to turn your character round and see it from every side (the game doesn't take them
  as Left / Right there then). With creation's panels (Windows Basic or Windows+) **< Turn** and **Turn >** beside
  Done turn it an eighth of a turn a click. It faces front again when you leave creation; the settings page says
  whether the model's turn was found in your client.
- **Custom HUD:** with Custom HUD 0.18.0 or later and its "Draw the game menus" switch on, Custom HUD draws the shops,
  command lists and talk boxes itself; Windows Basic's page says so and which switch to turn off.

### The M menu and its screens

- **A new M menu.** When you open the menu, Windows Basic draws its own window with the game's own entries (Personal, Skills, Items, Equipment, Shortcut, Log Out or Gate Out, and the rest), in the game's order, with the game's cursor lit. The game's own top-level menu is hidden while it shows.
- **Sub-menus too.** When the game opens a sub-menu (a popup list of options, such as the choices for an item, a party action or a Yes/No question), Windows Basic shows it in its own window beside the menu. It uses the game's own option texts and cursor, and the game's popup is hidden. Long lists scroll and keep the cursor in view.
- **OK / Cancel too.** The game's yes/no confirm (Gate Out's "Return to Town.", Log Out's) is hidden and drawn as a box out of the bottom of the menu: the question, OK and Cancel, in the menu's colours turned over, with a box around the option the game's cursor is on. Turn it off with **Replace the game's OK / Cancel**.
- **Diagnostics: Name the game's own screens and popups** (off by default) tags every menu state, popup and screen the game draws itself, with its ids, and lists the ones seen this session.
- **Keyboard and mouse wheel.** The lit entry follows the game's cursor, so moving up and down with the keyboard or a controller moves the selection box. The mouse wheel over the menu moves the cursor one entry per notch, and the game doesn't zoom the camera while the pointer is over the menu.
- **Clickable.** Clicking an entry moves the game's cursor there and presses your confirm key once, so the game opens that page the normal way. You can set it to only move the cursor instead.
- **Help on mouse-over.** Hold the mouse over an entry to see the game's help for it ("Select an item you are carrying."). The game's own help line under the menu is hidden while Windows Basic draws the menu. Turn **Help on mouse-over** off in the settings if you don't want the boxes.
- **Placed with the HUD Layout Editor.** The menu and its button only move in the editor, never by dragging during play. They show up there as **UiSuite / Main Menu** and **UiSuite / Main Menu Button**. With HUD Layout Editor 1.4.0 or later, **Lock** keeps them where they are, and **Show hidden game parts and menus** can bring back the game's own main menu while Windows Basic is on.
- **Matches your menu colours.** It follows Menu Colours (MenuSkin). When Menu Colours is off or not installed, it uses the vanilla game's teal and silver, so it never breaks. You can also choose "Always vanilla".
- **Shortcut opens the Shortcut Picker (0.7.0).** Clicking **Shortcut** in the menu closes the menu and opens UI Suite's Shortcut Picker instead of the game's shortcut screen. Turn **Shortcut opens the Shortcut Picker** off in the settings to get the game's screen back. Choosing Shortcut with the keyboard or controller does the same (since 0.7.1): Windows Basic backs out of the game's shortcut screen as it opens and closes the menu.
- **Menu button.** A small button on screen, shown out of menus, that opens the menu. A click sends the game's menu key as a real key press, which the game reads; move the button with the HUD Layout Editor.
- **Skills, Items, Key Items and Discard screens (new in 0.4.0).** When you open one of these from the menu, Windows Basic draws it in its own window: the game's tabs (Physical skills, Magic skills...; Items, Magic Scrolls, Treasures, Equipment, Maps; Event Items, Grunty Food, Virus Cores), the game's list for the open tab in the game's order, one entry per row in a vertical list that scrolls, with names and counts, and the game's cursor lit. The game's own list and its help line are hidden.
  - **Help on mouse-over:** hold the mouse over an entry for the game's own description of it. For a controller, **Show the selected entry's help under the list** puts the help of the entry the cursor is on under the list.
  - **Mouse:** a click selects an entry (or opens a tab); a double-click uses it, which presses your confirm key once on that entry. The mouse wheel scrolls the list.
  - **Keys and controller:** the game's screen is still open underneath, so its keys, tabs, prompts (how many, which target) and actions all work as always. The count and target prompts are still the game's own.
  - Each screen can be turned off in the settings (Screens), and the window is moved and sized with the HUD Layout Editor (**UiSuite / Screens**).
- **Status and Equipment (new in 0.5.0).** Windows Basic shows the game's own texts for these screens (level, stats, equipment slots, the item list for a slot), laid out where the game puts them, in UI Suite's window and colours. The game still runs the screen underneath, invisible, so its keys and controller work as always. Coloured texts (the game's highlights) keep their colour.
- **Face picture on Status (new in 0.6.1, automatic since 0.6.2).** Your character's face, the same picture the game's own Status screen shows, in a ring left of your name. Windows Basic reads your character's look (class, face and colour, the four values the game keeps for it) and loads that picture from the disc image (Iso folder), like the icons. It works for every character with nothing to set; **Status face picture** in the settings turns it off.
- **Still the game's own:** Shortcut (opens UI Suite's Shortcut Picker), Area Info (the map), the count and target prompts on the item screens, and some popups; see **Please know** below.
- No hotkeys of its own. All settings are in the Insert menu under UI Suite, Windows Basic.

### Please know

- **Social, Card and Party** (since 0.8.0): their lists are drawn like the main menu, with the same clicks and mouse-over help. **Social, Card and Member Address too** in the settings turns it off.
- **Member Address and the Card's screens** (since 0.8.1): Send Card, Edit Card and Card Requests are drawn from the game's own texts in UI Suite's window; click a row to move there, click again to choose. Other players' portraits aren't shown there yet.
- **What is still the game's own:** the Shortcut screen (Shortcut opens UI Suite's Shortcut Picker), the count and target prompts on the item screens, two popup kinds the game draws another way, Area Info (the map), and Mistral's Shop and Identify lists.
- **How the screens are read:** while a list screen is open, the game builds its list every frame (the entries of the open tab, each pointing at the game's own record of the skill or item). While Windows Basic draws that screen, its hook makes that same call, copies the pointers, and frees the list the way the game does. Names and descriptions come from the game's own data in its exe, the same texts its screens and help window show. Nothing the game doesn't show is read or shown.
- **How Status and Equipment are read:** while Windows Basic draws one of them, its hook runs the game's own drawing of the screen with its transparency at zero, and a hook on the game's text drawing copies each text it would draw (up to 256 texts, 72 bytes each) instead of drawing it. Only texts the game shows are used.
- **How the sub-menu texts are read:** the game builds a popup's option texts every frame it draws one. While Windows Basic hides the popup, its hook makes that same call, copies the texts (up to 48 options, 60 bytes each), and frees them the way the game does. It writes nothing to the game's state.
- **Keys.** Windows Basic presses the game's keys for you with ChaosGate's PostKey, one press per click. Defaults: Enter to confirm, Escape to go back, M to open the menu. If your game uses other keys, set them in the settings, or press **Learn** and then the key.

### Compatibility

- **Custom HUD:** Windows Basic uses no debug-register slots. It puts one small code cave at the start of the function that draws the M menu and its sub-menus, one at the start of the function that draws the Skills, Items, Key Items, Discard, Status and Equipment screens (and the game's other menu screens, which it leaves alone), one at the start of the game's text drawing (it only acts while Windows Basic draws Status or Equipment), and one at the start of the function that draws the menu's help line (it closes the help window the way the game does for an entry without help, only while Windows Basic draws the menu), and one at the start of the function that draws the Equipment screen's "△ button: view status." box (it skips the box only while Windows Basic draws Equipment), each a 5-byte patch inside one aligned 8-byte block, as ChaosGate requires. None of the hooks in Custom HUD, Menu Colours, Interface Link, UI Suite (and the separate Chatbox Replacer, Skill Bar, Status Effects Layout and Title Screen Black Bars), or HUD Layout touch those bytes.
- **Other clients:** the menu is found by signature. If it isn't found, Windows Basic changes nothing and says why on its settings page (the Game card) and in the ChaosGate log.
- **When Windows Basic stops** (unloaded, disabled or crashed), the game's menu comes back by itself within a few frames.
- **Other plugins:** `AppDomain` data `UiMenu.MenuOpen` (a `Func<bool>`) is true while the M menu is up, for HUD pieces that should hide with menus.

### If something looks wrong

Open Windows Basic's settings page: its **Game** card says whether the game's menu and screens were found and hooked, and why not for each part that stays the game's own. Send a screenshot of it with the newest log in `data\logs` (every hook writes what it found there).
