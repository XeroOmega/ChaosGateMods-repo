# Status Effects Layout 1.2.1 for ChaosGate

Your status effects box in Re-Fragmented, drawn with the game's own icons, where and how you like:

- Anywhere in the game window, including the sides of a wide screen.
- Any icon size, from 8 to 256 pixels.
- Rows or columns, with 1 to 21 icons per row (or column). Rows grow up or down; columns grow right or left.
- Your own order, and icons you never want to see hidden.
- Timers: numbers (seconds left, `1:05` from a minute up), bars, both, or neither. The number turns red in the last
  seconds.

It reads your status from the game's HUD and changes nothing the game does.

## Install

Works on ChaosGate 0.8.36 (plugin API level 18, so ChaosGate 0.8.33 or later), on client 0.1.825.

1. Close the game and ChaosGate.
2. Copy the `plugins-available` folder from this zip into your ChaosGate folder (the folder with
   `ChaosGate Launcher.exe`). If an older Status Effects Layout is there, let it be replaced.
3. Start ChaosGate and the game. Press Insert, open **All plugins**, and install or update **Status Effects Layout**.
   It shows UNVERIFIED because it isn't signed. Then enable it.
4. With **Custom HUD**: open its settings and turn off **Buffs and debuffs**, so the icons don't show twice.

For timers, turn on **Buff Timers** in the game's own Options. The game only gets the timers then.

## Moving and sizing it

Press Insert, open Status Effects Layout's settings and tick **Edit on screen**. Every icon shows, so you can see the
whole box, and a small toolbar opens.

- Drag the box to move it. Hold Shift to snap to an 8-pixel grid.
- Drag the corner handle, or scroll the mouse wheel over the box, to change the icon size.
- Click an icon to pick it, then use **Earlier**, **Later**, **First**, **Last** or **Hide** on the toolbar. Hidden
  icons show faded and crossed out at the end while you edit. Pick one and press **Show** to bring it back.
- Rows, columns, icons per line, the way they grow, size and gap are on the toolbar too.
- Press **Done**, or untick **Edit on screen**, to finish. Settings save by themselves.

Icons are numbered #1 to #21 in the game's own order, because ChaosGate can't read the effects' names.

## Timers

The game gets each buff's time left as a number from 0 to 255, not in seconds. The plugin learns how fast each one
counts down. For the first couple of ticks of a new buff it shows a percentage (`80%`), then seconds.

## Settings

- **Show my status box**: turns the box on or off.
- **Layout**: icons per row or column, rows or columns, which way they grow, icon size, gap, position across and down
  the window, and opacity.
- **Icon order**: the full list with up, down and hide buttons. Icons on you right now are lit.
- **Timers**: numbers, bars, both or neither; where the number goes (under the icon, over its lower half, or in the
  middle); its size; `m:ss`; the warn time and colours; the bar colour.
- **Details**: what the plugin reads, for bug reports.

## Good to know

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
