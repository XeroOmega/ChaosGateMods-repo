# Mouse Look & Buttons

The ReFragmented Linux Companion's mouse and keyboard controls as a ChaosGate plugin. It runs inside the game, so it
works the same on Windows and on Linux under Wine or Proton, and on Linux it needs neither the Companion's X11 helper
(python-xlib, XTEST) nor its Wayland input worker (evdev, uinput, sudo).

## What it does

- **F8: mouse look.** The mouse turns the camera left and right (the game's `J` / `L`) and zooms it in and out
  (`I` / `K`). The cursor is hidden and held in the middle of the game window while it is on.
- **F9: scroll zoom.** The scroll wheel zooms instead, so the mouse only turns. **Shift+F9** / **Ctrl+F9** make
  scrolling faster / slower (x 1.25, 0.1 to 10).
- **Buttons:** left mouse is Circle (`X`), right mouse and Space are Cross (`Z`), middle mouse is Square (`F`), Tab
  is Triangle (`M`). L1, R1, L2, R2, L3 and R3 (`Q`, `E`, `1`, `2`, `C`, `V`) can be put on any free key or mouse
  button, including the side buttons.
- **Remapping** in the settings: **+ Add** and press a key or click a mouse button, or **List** to pick one (handy on
  a Steam Deck). A key the game uses is refused with the reason; an input another action had moves over.

The timing is the Companion's: each pixel of mouse movement holds the camera key for sensitivity x 3 ms (at most
0.12 s pending), every movement holds it at least 50 ms, and with **Camera keys: Hold** (default) the key stays down
through gaps under 40 ms, so steady movement turns smoothly. One wheel notch holds the zoom key for 0.1 s x
sensitivity x scroll speed. **Tap** taps 30 ms down, 30 ms up, for older game builds. The game's own **Camera rotation
sensitivity** (Controls menu) scales how fast held camera keys turn.

## Mouse Look 2.0

For every player since 2.0.1 (2.0.0 had it for testers only). In the settings' **Mouse Look 2.0** card:

- **Move the camera directly** (off: the camera keys are pressed, as in 1.0): the mouse turns and tilts the game's
  camera itself, inside its own camera update and smoothed, and the wheel zooms it.
- **Look whenever no menu is up**: no F8 needed. Open any of the game's menus, shops, talk or questions and the mouse
  is yours; close the last one and the camera follows the mouse again. F8 still turns it off and on. It knows the menus
  from the game itself and from UI Suite 2.6.1 or later (which also knows Options and the title screens).
- **Mouse grab**: who holds the mouse: **Auto** (default: a mouse mod you already have on, such as Chaos KBM, keeps it
  and Mouse Look leaves it alone, so the two never fight), **Mouse Look**, or **Never**.
- **R** toggles mouse look too (next to W, E and F; not while chatting); T, G and ` can be chosen.

## When it holds off

- Mouse look turns off when the game window loses focus (after 0.3 s, so brief flicker is ignored).
- Everything is let go, and the cursor is free, while chat or the login box has the keyboard, and while the ChaosGate
  menu (Insert) is open; mouse look carries on after.
- Mouse buttons and the wheel do something only while mouse look is on. Bound keys (Tab, Space...) work whenever the
  game has focus, as on the Companion's X11 backend; **Bound keys work while mouse look is off too** off makes them
  work only during mouse look (its Wayland way).
- With **A bound key reaches only its button** (on), the game doesn't also get the key itself.

## Server rules

One input of yours gives one of the game's own keys, for as long as you hold it or move. Nothing is pressed unless
you press or move something, there are no macros, sequences or repeats, and it reads nothing from the game. It is the
Companion's input, which was checked against the Re-Epitaph modding rules (no automation).

## The Linux Companion

- **Your settings come along.** At the first start under Wine or Proton the mod reads the Companion's
  `~/.config/refragmented-linux/config.json` (through drive `Z:`) and takes sensitivity, invert, scroll zoom, scroll
  speed, camera keys and your key bindings, with the same names. **Import from the Linux Companion** reads it again;
  on Windows, give the path of a `config.json` and press **Import this file**. `camera_feel stick` (the Steam Deck
  trackpad as a stick) and `block_real_keys` are Companion-only and are not taken.
- **The Companion steps aside.** Companion 4.24.0 doesn't start its X11 helper or Wayland worker while the game
  starts through ChaosGate with this plugin installed and on, so nothing is pressed twice and Wayland needs no worker
  or password. `--helper-input` starts the helper anyway. With an older Companion, turn its key and mouse bindings
  off (Keys tab, or `--no-x11-input --no-wayland-input`).

## How it reads the mouse

The mouse comes from the game window's raw input (`WM_INPUT`): the mod asks for it when the game hasn't, and gives it
back when it unloads. That is relative movement straight from the mouse, which Wine also delivers on XWayland, where
warping the pointer (what the Companion's X11 helper does) can fail. If no raw movement arrives, the cursor's
movement from the window's middle is used instead. Keys are pressed with `SendInput` by scan code, the same way UI
Suite presses the game's keys, and are tagged so the mod never mistakes its own presses for yours.

## Settings

Saved in `data\pluginConfigs\MouseLook\config.json`. **Sensitivity** (0.05 to 10 in the slider, up to 100 in the
file), **Invert zoom**, **Scroll zoom**, **Scroll speed**, **Camera keys**, **Mouse look is on when the game starts**,
**Show "Mouse look"** (a small tag at the top of the screen while it is on), the two key options above, and the
bindings. Keep ChaosGate's own menu key (Insert by default) off the toggles.
