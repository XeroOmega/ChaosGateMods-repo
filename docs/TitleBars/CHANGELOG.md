# Changelog

## 1.0.2

- The bars now show. 1.0.0 and 1.0.1 drew them outside any window, so they went into ImGui's empty "Debug" box
  instead of onto the screen.
- The bars go away in the world: the plugin now watches the game draw its HUD (as Status Effects Layout does), so it
  knows when you're in a town or field even when the game's log doesn't say so. It also sees when you're back at the
  login box.
- The settings show the HUD watch and text box state too, for bug reports.
- Needs plugin API level 16 (ChaosGate 0.8.32 or later).

## 1.0.1

- No hotkey. Showing or hiding the bars on the current screen is now the **Bars on this screen** toggle in the
  plugin's settings (Insert menu).

## 1.0.0

- First version: black bars over the sides of a screen wider than 16:9 on the title screen, sized from the window
  (440 pixels each side at 3440x1440).
- Modes: title screen, every menu before the world, always, never. Picture shape 16:9, 16:10 or 4:3. Opacity and fade.
- Ctrl+F11 showed or hid the bars on the current screen.
