# Changelog

The Smooth Fields plugin version and the Core Pack version are separate series. The Core Pack (the two patched
ChaosGate files) is what a release carries, and its version for your ChaosGate is in `core/index.json`.

## 1.3.2 — 2027-01-02

- ChaosGate 0.8.48 and later have Smooth Fields built in (Xero's change, merged upstream). There its settings apply at
  once, and turning it on the first time needs one game restart (ChaosGate says so). The Status card and About say
  this; 1.3.1 said no restart was needed.

## 1.3.1 — 2026-12-22

- Works with a ChaosGate release that has Smooth Fields built in (no Core Pack): it finds the live settings in ChaosGate itself, so changes and turning it on or off apply at once there too. The Status card says where the core support comes from (the Core Pack, this ChaosGate release, or neither).
- The settings start with an About page that explains the mod's features in plain words.
- All of Xero's mods share one settings window, Xero's Mods: every mod installed is listed on the left with the open mod's pages under it (a mod turned off stays listed, dimmed and marked OFF, with how to turn it on; an uninstalled one leaves), and the search covers every mod's settings. The Settings button opens it at this mod. overlay.ini is written only when a value changes, not on every frame of a slider drag.
- The settings window can be minimized to its caption strip, like ChaosGate's own (the button left of close; the square on the strip brings it back).
- **Settings in a wide window of their own, in the look of ChaosGate's Insert menu** (pages on the left, cards, one row per setting with help on mouse-over, a mark and Reset when it differs from its default, right-click to reset, and a search over every setting); ChaosGate's Settings button opens it.

- With Core Pack 1.4.1 (ChaosGate 0.8.37.1) turning Smooth Fields on or off needs no game restart either: the
  overlay's pipeline hooks are always in (while it is off they only note the game's GS pipeline; nothing is built or
  swapped), so the smoothed twin is built the moment it is turned on. The settings say so. With Core Pack 1.4.0 it
  works as 1.3.0 did.

## 1.3.0 — 2026-12-22

- With Core Pack 1.4.0 (ChaosGate 0.8.37.1), Softness and Quality apply at once, and turning the plugin off needs no
  restart: the game's own pipeline is kept beside the smoothed one and swapped in. Turning it on the first time still
  needs one restart. With the 1.3.x core files it works as before (settings from the next start).
- The request for Smooth Fields is no longer withdrawn when the game closes (ChaosGate withdraws it itself when the
  plugin is turned off or removed).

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
