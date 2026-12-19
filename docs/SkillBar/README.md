# Skill Bar 1.3.2 for ChaosGate

A cleaner shortcut bar for Re-Fragmented, in place of the game's A/B/X/Y prompt in the bottom-right corner.

- Each face button is a slot: the button, the skill, item or message on it, and its SP cost (or item count).
- A slot greys out (name in red) when the game says you can't use it right now, for example when your SP is too low.
- A slot lights up while the game animates its button, as when you use it.
- A line on top shows the set, the shoulder button whose shortcuts you're seeing (LB, RB, LT, RT) and the page.
- Layouts: a row, a column, a cross like the game's, or two by two. Pick the slot order for the row, column and grid.
- Optional: show all four shoulder buttons' slots at once, the one the game is showing lit.
- Size from 40% to 400%, slot width, gap, opacity, Xbox letters, PlayStation shapes or plain letters.
- Move it by dragging (in the settings) or with HUD Layout Editor, where it gets its own box.
- With no controller connected it shows your keyboard keys instead of controller buttons (see below).

Since 1.1.0: the **Shortcut Picker**, a window for setting your shortcuts from a list (see below). You can still set
them in the game's own shortcut menu as always, and the bar follows either way.

## Install

Works on the official ChaosGate 0.8.36 (it needs plugin API level 18, so ChaosGate 0.8.33 or later). HUD Layout is not
needed. Made on client v0.1.825a; it finds what it needs by looking at the game's code, and the same search also works
on v0.1.704a and v0.1.742a.

1. Close the game and ChaosGate.
2. Copy the `plugins-available` folder from this zip into your ChaosGate folder (the folder with
   `ChaosGate Launcher.exe`). Nothing is replaced.
3. Start ChaosGate and the game. Press Insert, open **All plugins**, and install **Skill Bar**. It shows UNVERIFIED
   because it isn't signed. Then enable it.

The bar shows up in a town or field, wherever the game would show its prompt.

## Settings

Press Insert and open the Skill Bar card's **Settings**. There are no hotkeys.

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

Settings are saved in `data\pluginConfigs\SkillBar\config.json`.

## Shortcut Picker

Click the small button next to the skill bar (a two-by-two grid of squares, just above the bar's top-right corner)
to open or close the picker. **Drag** that button to put it anywhere; it then stays at that spot relative to the bar, so it
follows the bar when you move it. With HUD Layout Editor it also has its own box, `SkillBar/Shortcut Button`, where you
can move, resize or hide it. In the settings, **Show the picker button by the bar** hides it and **Reset button place**
puts it back. You can also open the picker from the settings with **Open the shortcut picker**. Close it with the
button, its X, or the settings.

- **Left:** every slot of one set and page: a row per shoulder button (LB, RB, LT, RT), a column per face button, each
  showing what is on it. Pick the **Set** and **Page** at the top, or leave **Follow the game** on to see the set and
  page the game is on now.
- **Right:** what can go on the chosen slot: your character's **Skills** (with SP cost; greyed when it costs more SP
  than you have now) and the **Items** the game's own shortcut menu accepts (with how many you carry), sorted by name,
  with a search box. Hold the mouse over a skill, item or slot to see the game's own description of it. Skills are grouped under headings in the same list: weapon arts first (1H Sword, 2H Spear, Twin
  and so on), then spells (Tornado spells, Converge spells and so on), then healing and support. **Clear this slot**
  empties it.

**Presets:** type a name in the top row and click **Save** to keep all your shortcuts (every set and page) under that
name; saving with a name you already used asks **Save over**. Pick a preset in the list and click **Load** to put it
back, or tick **Only this set and page** first to load just the 16 slots you're looking at. **Delete** asks once more
before it removes one. Presets are kept in Skill Bar's settings file, so they work for any character; loading one is
the same as setting each changed slot by hand, and the game saves it as usual.

**Mouse:** click a slot, then click a skill or item. Or drag a skill or item onto any slot. Drag one slot onto another to
swap them. **Right-click** a slot to clear it.

**Controller (off by default):** turn on **Use a controller in the picker** in the settings first. Then D-pad or left stick moves around the slots, **A** opens the list for that slot, up and down choose,
**A** sets it, **B** goes back (and closes the picker from the slots). **Y** clears the slot, **LB/RB** step through the
sets and pages (in the list they scroll a page), **LT/RT** or left and right switch between skills and items. Your game
also sees these presses, as ChaosGate does not take the controller away from it, so use it while standing somewhere
safe. While it is off, the picker doesn't read the controller at all.

How a change is stored: exactly the way the game's own shortcut menu stores one. The picker writes the slot in the
game's shortcut table and raises the game's "shortcuts changed" flag, and the game then saves its shortcut file itself,
as it does after you change a shortcut in its menu. It offers only what the game's menu accepts: skills from your skill
list, and items in categories the game allows on a shortcut. Chat-message shortcuts are shown but set them in the game.

The picker needs the game to have drawn its shortcut prompt once since the plugin started: in a town or field, hold a
shoulder button once and the picker fills in.

## Keyboard keys

While no controller is plugged in, each slot shows the keyboard key you press for it, and the rows show the key that
switches to them. The game has no key settings file to read, so Skill Bar learns the keys as you play: when the game
reacts to one of your shortcut presses, it notes the key you are holding at that moment. Until a key is learned its
slot shows "?". Use each shortcut once and the bar fills in. Skill Bar only checks the keyboard at those moments,
while the game window is focused, and it keeps just the key's name.

In the settings under **Keyboard keys when no controller is connected** you can see the keys, type them in yourself, or
**Forget the keys**. Untick the option to always see controller buttons, or pick **Keyboard keys** under **Buttons** to
always see keys. Plugging in a controller switches back to its buttons within a couple of seconds.

## Colours

**Colours** in the settings, under Look, picks how the bar, its button and the picker are coloured:

- **Game menus** (the default): the colours of the game's menus. With the Menu Colours plugin (MenuSkin) running, they
  follow the colour you picked there, including "linked to the ChaosGate theme", and change when you change it. With
  Menu Colours off or not installed, they match the vanilla menus' teal and silver, so nothing looks broken.
  The line under the setting says which one is in use.
- **Neutral dark**: the dark grey look of earlier versions.

Skill Bar only reads the small file Menu Colours writes for this (`data\pluginConfigs\MenuSkin\shown.json`); it never
changes Menu Colours or its settings.

## For other plugins

While Skill Bar runs, another plugin can open the picker through the AppDomain:

```csharp
(AppDomain.CurrentDomain.GetData("SkillBar.Picker.Open") as Action<bool>)?.Invoke(true);   // false closes it
(AppDomain.CurrentDomain.GetData("SkillBar.Picker.Toggle") as Action)?.Invoke();
var open = (AppDomain.CurrentDomain.GetData("SkillBar.Picker.IsOpen") as Func<bool>)?.Invoke() ?? false;
```

It also offers a read-only copy of the two bags, for the menu replacer's equipment optimiser:

```csharp
var bags = (AppDomain.CurrentDomain.GetData("SkillBar.Inventory.Bags") as Func<byte[][]?>)?.Invoke();
// bags[0], bags[1]: 0xA0-byte entries (category at +0x99, id at +0x86); null when no character is in the world.
```

Each is null when Skill Bar isn't running. They only set a flag the next frame reads, so they can be called from any
thread.

## With HUD Layout Editor

With HUD Layout Editor 1.1.0 or later, the bar gets its own box in edit mode, named `SkillBar/Skill Bar`. Move and
resize it there like any other piece; it stays sharp at any size because it redraws itself instead of being stretched.
Hide there hides the bar too. The editor's own "Prompts" piece has nothing to show while the game's prompt is hidden.

## How it works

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

## Limits

- The shoulder names (LB, RB, LT, RT) follow the order the game's code uses. If a row says LT where your game shows
  RB, tell me and send a screenshot.
- Item counts and the red "can't use" state are exact for the shoulder the game is showing. For the other rows the count
  shows once you've seen that row, and "can't use" only checks SP.
- The Shortcut Picker has been checked against the game's code and in a test harness, not yet in a live game. If a
  change doesn't stick after a relog, tell me what you set.
- Some items in category 13 have no name in the game's data, so they show as "Item 13/31" and similar.
- The text uses ChaosGate's font, so it looks like the ChaosGate menus rather than the game's own font.

## Uninstall

Uninstall the plugin in the Insert menu. The game's prompt comes back right away.

Source is in `source/`. See `source/BUILDING.md`.
