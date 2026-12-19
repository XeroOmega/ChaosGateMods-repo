# Changelog

## 1.2.1

- The HUD hook now saves and restores the one register it uses, so it leaves every register as it found it.

## 1.2.0

- Fixes Custom HUD not starting properly while Status Effects Layout is on. Both needed one of ChaosGate's four memory
  watch slots, and other plugins use the rest. Status Effects Layout now finds the HUD with a tiny hook before the
  game's HUD draw calls instead, and leaves the slots alone.
- Needs plugin API level 18 (ChaosGate 0.8.33 or later).

## 1.1.2

- Hides while a game menu is open, like the game's own HUD (and shows while you edit it).

## 1.1.1

- Finds the game's `Iso` folder and disc image whatever the case of their names, as under Wine and Proton.
- A size limit when unpacking the icons from the disc image.

## 1.1.0

- The plugin now draws your status box itself, with the game's own icons, instead of moving the game's. Your box is
  drawn by Custom HUD, which 1.0 couldn't reach, and 1.0's code hooks kept Custom HUD from hiding the game's own
  party panel.
- The box can go anywhere in the window, including the sides of a wide screen, at any size.
- No more code hooks and no more lining up: the numbers sit on the icons by themselves.
- Bars are drawn by the plugin too, in a colour you pick.
- 1.0.1's plugin file had an error, so ChaosGate kept 1.0.0. That is fixed.

## 1.0.1

- No more Ctrl+F9 hotkey (it clashed with another key). Edit mode is only the **Edit on screen** toggle in the
  plugin's settings (Insert menu).

## 1.0.0

- First version: moved, resized and rearranged the game's own status box, with buff timers as numbers.
