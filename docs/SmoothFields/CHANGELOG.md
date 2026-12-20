# Changelog

The Smooth Fields plugin version and the Core Pack version are separate series. The Core Pack (the two patched
ChaosGate files) is what a release carries, and its version for your ChaosGate is in `core/index.json`.

## 1.2.0 — 2026-12-19

- Softness 0 (sharp) turns the distance blur off: far terrain at full detail.
- Ships with the Core Pack 1.3.2 core files, which no longer let plugins raise the character draw distance past the
  game's own limit. (An earlier build of 1.2.0 shipped with the Core Pack 1.3.1 files; the plugin itself is unchanged
  by either.)

## 1.1.0 — 2026-12-19

- Softness and Quality settings, applied from the next game start.
- Ships with the Core Pack 1.3.0 core files.

## 1.0.0 — 2026-12-19

- First version: averages the game's low-resolution copies of the picture (the blurred distance in fields) instead
  of point-sampling them, so near objects stop showing blocky, flickering edges. Vulkan, with or without Fragment
  Ultrawide.
- Ships with the Core Pack 1.2.2 core files, which add plugin API level 24 for it.
