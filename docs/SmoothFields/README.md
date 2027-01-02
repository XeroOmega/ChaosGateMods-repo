# Smooth Fields 1.3.1 for ChaosGate

In fields, the game blurs the distance by redrawing it from a small, low-resolution copy of the picture. The game reads
that copy at a single spot for each of its pixels. Near objects in front of the blurred distance (trees, rocks, your
shadow) then get blocky edges that flicker as the camera moves. This happens with or without Fragment Ultrawide.

Smooth Fields averages each pixel of that copy over the area it covers, so the distance blur is soft and steady and the
edges stop flickering. Everything else the game draws is unchanged.

## Requirements

- ChaosGate **0.8.46** and the **Core Pack 1.8.0** for it (`core/0.8.46/`), or an older pair: 0.8.44 and 1.6.0,
  0.8.38 and 1.5.0, 0.8.37.1 and 1.4.0, 0.8.36 and 1.3.2.
  The same two core files
  serve the HUD Layout Editor. With Core Pack 1.4.0 the settings apply at once.
- The Re-Fragmented client v0.1.825a_1 (or the v0.1.825a before it). A client update that changes the game's shader turns the plugin off by itself.
- **Vulkan only** (the game's default renderer). With the DX12 renderer nothing changes. It works with Fragment
  Ultrawide.

## What's in the Core Pack

- **Core files**: `overlay\chaosgate_overlay.dll` and `framework\ChaosGate.Framework.dll`. They replace two files of
  ChaosGate.
- **The plugins**: `plugins-available\HudEditor` and `plugins-available\SmoothFields`. Install the one you want from
  the Insert menu.

## Install

Only for the official ChaosGate version the pack is built for (0.8.46, 0.8.44, 0.8.38, 0.8.37.1 or 0.8.36). Check your version in the launcher first.

1. Close the game and ChaosGate.
2. Download the Core Pack for your version (`core/index.json` lists them) and unzip it, or use the release bundle,
   where it is already unpacked in `core-pack-optional/`.
3. Windows: double-click `Install Core Pack.cmd`. Linux (Wine/Proton): `./install-core.sh "/path/to/ChaosGate"`.
   It checks both files by SHA-256 and only swaps over that exact version, and keeps the originals in
   `data\core-pack\backup-<version>`.
4. Start ChaosGate and the game. Press Insert, open **All plugins**, install **Smooth Fields** and enable it. It shows
   UNVERIFIED because it isn't signed.
5. With Core Pack 1.4.1 it works at once. With 1.4.0 and older, restart the game once (the hooks go in at start).
6. Add `repo-core.json` to ChaosGate's third-party repositories, so the plugin updates itself in game.

To install by hand instead of with the script: copy the `overlay` and `framework` folders from the Core Pack over your
ChaosGate folder (the folder with `ChaosGate Launcher.exe`), replacing the files when asked, and copy
`plugins-available\SmoothFields` into `plugins-available`. Keep a copy of the two files you replace.

## Settings

In the Smooth Fields card's **Settings**:

- **Softness** (0 to 3): 0 (sharp) turns the distance blur off, so far terrain is drawn at full detail. 1 averages
  the blur's own pixels. Higher is blurrier and steadier.
- **Quality** (2 to 8): samples per side for each pixel of the copy. Higher is smoother and costs more GPU time in
  fields.
- **Defaults** puts both back (Softness 1, Quality 4).

With Core Pack 1.4.0 changes apply at once (the game's own pipeline is kept beside the smoothed one and swapped in).
With Core Pack 1.3.x they apply from the next game start. They're stored in `data\overlay.ini` under `[smoothfields]`.
With Core Pack 1.4.1 turning Smooth Fields on or off applies at once too; with 1.4.0 and older, turning it on the first
time needs one game restart.

## Turning it off

Disable or uninstall Smooth Fields in the Insert menu. With Core Pack 1.4.0 or later it goes off at once; with 1.3.x restart
the game. The plugin card says when a restart is needed.

To remove the core files too, close the game and put your backed-up files back, or run the Core Pack's uninstaller:
`Uninstall Core Pack.cmd` on Windows, `./install-core.sh "/path/to/ChaosGate" --uninstall` on Linux.

To turn the core feature off without uninstalling: `[smoothfields] enabled=0` in `data\overlay.ini`.

## Checking it works

The overlay log (`data\logs\overlay-<number>.log` in your ChaosGate folder) has `smoothfields: on` with the softness
and quality in use after the game starts, plus `with Fragment Ultrawide's scene remap` when Ultrawide is on too.

## Limits

- Vulkan only. With the DX12 renderer nothing changes.
- Made for game client 0.1.825a. A client update that changes this shader turns it off by itself (nothing is swapped)
  until Smooth Fields is updated.
- Each pixel of the copy now takes up to 64 reads instead of 1 (16 at the default Quality). That costs a little GPU time in fields only.
