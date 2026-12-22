# ChaosGate Mods Core Pack (opt-in)

HUD Layout Editor and Smooth Fields need two ChaosGate files with a small change: ChaosGate has the HUD layout and
Smooth Fields code but ships it switched off. This pack swaps in the two files with it on (and Smooth Fields settings
that apply at once), and puts the originals back when you want. The other mods (UI Suite, Virtual Hitboxes, Far View,
Display Toggles) don't need it.

The pack is built for one ChaosGate version (see the zip's name). It checks both files by SHA-256 and only swaps over
that exact version. When ChaosGate updates itself it replaces the two files; HUD Layout Editor and Smooth Fields then
wait (your layout stays saved) until you install the Core Pack built for the new version.

## Install

Close the game and ChaosGate first.

- **Windows:** double-click `Install Core Pack.cmd`. It finds ChaosGate when this folder sits inside the ChaosGate
  folder (or one folder deeper); otherwise it asks for the path.
- **Linux (Wine / Proton):** `./install-core.sh "/path/to/ChaosGate"` (the Linux path of the folder with
  `ChaosGate Launcher.exe`).

It backs up the originals to `data\core-pack\backup-<version>` in your ChaosGate folder, swaps in the two files from
`files\`, and copies HUD Layout Editor and Smooth Fields into `plugins-available`. Then press Insert in game, open All
plugins, and install them. Add the `repo-core.json` list to get their updates in game.

## Undo

- **Windows:** `Uninstall Core Pack.cmd`.  **Linux:** `./install-core.sh "/path/to/ChaosGate" --uninstall`.
- Add `-Status` / `--status` to only see what's installed.
- Reinstalling the official ChaosGate also restores the originals.

To turn the features off without uninstalling: `[hudlayout] enabled=0` or `[smoothfields] enabled=0` in
`data\overlay.ini`.

## What's in here

`files\` (the two DLLs), `core-pack.json` / `core-files.tsv` (versions and hashes), the installer scripts,
`hud-layout-source.patch` (the source change), `CORE-BUILD.md`, `MPL-2.0.txt` and `THIRD-PARTY-NOTICES.txt`.
