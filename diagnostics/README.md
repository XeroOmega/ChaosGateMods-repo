# Mod Tools (diagnostics)

Mod Tools is the diagnostics plugin of this repository: it keeps the bug report helpers out of the mods themselves, so
the mods stay small and the diagnostics are in one place. It is **not** in the plugin lists and players don't need it:
install it only to send a bug report or to help build a new screen.

It changes nothing in the game, uses no network and writes only its own report files in
`data\pluginConfigs\ModTools`.

- **Package**: `diagnostics/ModTools-1.2.0.zip` (also released as `ChaosGateMods-tools-<date>.zip`).
- **Source**: `source/ModTools-diagnostics/`.
- **Version**: 1.2.0, plugin API level 18 (ChaosGate 0.8.33 or later). It runs on a plain ChaosGate 0.8.36; only the
  HUD report needs the Core Pack files.
- **Licence**: MIT, like the rest of the plugins.

## Requirements

- ChaosGate 0.8.33 or later (0.8.36 for the game client v0.1.825a it is used with).
- The game running, for the parts that read the game (plugin status, screen report, screen snapshot, textures).
- The HUD Layout core files, only for the HUD report.
- The mod you want to look at: a probe is answered only by a mod that is running.

## Install

1. Unzip `diagnostics/ModTools-1.2.0.zip`.
2. Copy `plugins-available/ModTools` into your ChaosGate folder's `plugins-available` (or `data/plugins`) folder.
3. Start ChaosGate and the game, press Insert, open **All plugins**, install **Mod Tools** and enable it. It shows
   UNVERIFIED because it isn't signed.

It is not in the ChaosGate plugin lists on purpose, so it never updates itself. Take the new zip from a release when
you need a newer one.

## What it has (Insert, then Mod Tools)

### Plugin status

For UI Menu and each part of UI Suite: what was found in the game (hooks, addresses), what the plugin reads now and
why something is off. Send a screenshot of it with a bug report.

### Chat

Show channel numbers on each line of UI Suite's chat box, for lines that land in the wrong tab.

### UI Menu screen report

Press **Start**, walk through the menu screens with the keyboard or a controller, then **Save** and send
`menu-report.txt`. It notes only which navigation keys or controller buttons were pressed while the game window had
focus and no text box was open, and which numbers of the menu's state changed. It reads through UI Menu, so UI Menu
must be running.

### UI Menu screen snapshot

Open a screen, move the cursor off the first entry, press **Add snapshot**; repeat for each screen (Status,
Equipment, Skills, Items) and send `screen-snapshot.txt`. It holds the screen as UI Menu reads it (cursor, entries,
the texts it shows) and the cursor numbers next to it.

### Game textures (developer)

Press **Find textures**; it lists the textures in the game's disc image (the `Iso` folder) and saves the small ones as
PNG in `data\pluginConfigs\ModTools\textures`, to find the icons and pictures UI Menu should draw. Reads the disc
image only. Takes a minute or two.

### HUD report

Press **Start**, walk around with the HUD part that has no box on screen, then **Save** and send `hud-report.txt`. It
lists every HUD rect the game draws while it collects, for adding HUD pieces to the HUD Layout Editor. Needs the HUD
Layout core files (it says so when they're missing).

## How the mods hand it their status

A mod puts a `Func<Dictionary<string, object>>` in the AppDomain under `ModTools.Probe:<name>` (`UiMenu`,
`UiSuite/Chat`, `UiSuite/Skill Bar`, `UiSuite/Status Effects`, `UiSuite/Title Bars`). Mod Tools calls it only while its
settings are open or a report records. Switches for the mods go under `ModTools.Flag:<key>`
(`UiSuite.ChatChannelNumbers`). Without Mod Tools nothing calls them, so a mod that doesn't have Mod Tools installed
behaves the same.

## Files it writes

All of them are under `data\pluginConfigs\ModTools`:

| File | What is in it |
|---|---|
| `menu-report.txt` | The UI Menu screen report |
| `screen-snapshot.txt` | The UI Menu screen snapshots |
| `hud-report.txt` | The HUD report (the editor's HUD rects) |
| `textures\` | PNGs of the small game textures (developer) |

## Developer tests (source/tests)

Offline tests that check the hooks of UI Menu and UI Suite against a client exe on disk and run their code caves under
an emulator. They are in the package under `source/tests/` and in this repository under
`source/ModTools-diagnostics/tests/`. See `source/ModTools-diagnostics/BUILDING.md` for how to run them.

## History

`diagnostics/CHANGELOG.md`, and the copy inside the package. The diagnostics that were in UI Suite 1.1.1, UI Menu
0.5.1 and HUD Layout Editor 1.4.0 moved here in 1.0.0.
