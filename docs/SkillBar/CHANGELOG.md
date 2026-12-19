# Changelog

## 1.3.2 (2026-12-19)

- Fixed: with a saved HUD Layout Editor position, the bar started out shifted (partly off screen at the bottom right)
  until its box was touched in the editor. The editor moved the bar's window itself on top of the bar placing itself,
  because it hadn't yet heard that the bar places itself. Skill Bar now says so as soon as it loads.

## 1.3.1 (2026-12-19)

- For other plugins: `SkillBar.Inventory.Bags` in the AppDomain returns a read-only copy of the two bags. Nothing else
  changed.

## 1.3.0 (2026-12-19)

- With no controller connected, the bar shows keyboard keys instead of controller buttons. It learns which key is which
  from your own shortcut presses; you can also type them in the settings. Pick **Keyboard keys** under **Buttons** to
  always show keys, or untick the new option to always show controller buttons.
- Shortcut Picker: hold the mouse over a skill, item or slot to see the game's description of it (SP cost or count,
  weapon and type for skills, what an item does).

## 1.2.0 (2026-12-19)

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

## 1.1.0 (2026-12-19)

- New Shortcut Picker window (Insert > Skill Bar > Settings > Open the shortcut picker): every slot of a set and page
  on the left, your skills and the items the game accepts on the right, with SP costs, counts and a search box.
- Mouse: click a slot then a skill or item, drag a skill or item onto a slot, or drag one slot onto another to swap.
- Controller: D-pad or stick, A, B, Y, LB/RB, LT/RT. Can be turned off in the settings.
- Stores a change the way the game's own shortcut menu does (the table slot and the game's "shortcuts changed" flag),
  so the game saves its shortcut file itself. Offers only what the game's menu accepts.
- Finds the picker's offsets by the game's shortcut usable check and menu store code; checked on v0.1.704a, v0.1.742a
  and v0.1.825a. The skill bar keeps working if they aren't found.

## 1.0.0 (2026-12-18)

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
