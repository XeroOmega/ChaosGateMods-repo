# Changelog

## 1.2.1 (2026-12-19)

- Comes with the HUD Layout 1.3.2 core files, which no longer let plugins raise the character draw distance past the
  game's own limit. Smooth Fields itself is unchanged.

## 1.2.0 (2026-12-19)

- Softness 0 (sharp) turns the distance blur off: far terrain at full detail.
- Comes with the HUD Layout 1.3.1 core files.

## 1.1.0 (2026-12-19)

- Softness and Quality settings, applied from the next game start.
- Comes with the HUD Layout 1.3.0 core files.

## 1.0.0 (2026-12-19)

- First version: averages the game's low-resolution copies of the picture (the blurred distance in fields) instead
  of point-sampling them, so near objects stop showing blocky, flickering edges. Vulkan, with or without Fragment
  Ultrawide.
- Comes with the HUD Layout 1.2.2 core files, which add plugin API level 24 for it.
