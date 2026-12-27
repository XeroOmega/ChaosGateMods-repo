# Mod Tools (diagnostics)

Mod Tools is the developer tooling of this repository: every diagnostic, debug log and report lives here, so the mods
stay small and carry none. It is **not** in the plugin lists, players don't need it (every mod works and shows its own
status without it), and it is locked unless its developer unlock file exists (see Install).

It changes nothing in the game, uses no network and writes only its own report files in
`data\pluginConfigs\ModTools`.

- **Package**: `diagnostics/ModTools-1.5.1.zip` (also released as `ChaosGateMods-tools-<date>.zip`).
- **Source**: sealed. `source/ModTools-diagnostics/` holds it only encrypted (`ModTools.vault`, `tests.vault`), with
  a key only Xero holds, so it can't be built from this repository; see its `BUILDING.md`.
- **Version**: 1.5.1, plugin API level 18 (ChaosGate 0.8.33 or later). It runs on a plain ChaosGate 0.8.36; only the
  HUD report needs the Core Pack files.
- **Licence**: MIT, like the rest of the plugins.

## Requirements

- ChaosGate 0.8.33 or later (0.8.36 for the game client v0.1.825a it is used with).
- The game running, for the parts that read the game (plugin status, screen report, screen snapshot, textures).
- The HUD Layout core files, only for the HUD report.
- The mod you want to look at: a probe is answered only by a mod that is running.

## Install

1. Unzip `diagnostics/ModTools-1.5.1.zip`.
2. Copy `plugins-available/ModTools` into your ChaosGate folder's `plugins-available` (or `data/plugins`) folder.
3. Start ChaosGate and the game, press Insert, open **All plugins**, install **Mod Tools** and enable it. It shows
   UNVERIFIED because it isn't signed.
4. Unlock it with a developer key from Xero: put the `developer.key` file you were sent in
   `data\pluginConfigs\ModTools`. Keys are signed by Xero and checked by Mod Tools, so only keys Xero issued work:
   an empty or home-made file doesn't. Without a valid key Mod Tools does nothing at all (no window, no switches, it
   calls no mod), so a player who installs it by mistake gets none of the tooling. While locked, its entry in the
   Insert menu says why the key isn't accepted. Delete the file to lock it again (within two seconds, no restart).
   A key may have an end date, and Xero can withdraw a key in a later Mod Tools build.

It is not in the ChaosGate plugin lists on purpose, so it never updates itself. Take the new zip from a release when
you need a newer one.

## What it has (Insert, then Mod Tools)

### Plugin status

For each part of UI Suite (Windows Basic, the part that was UI Menu, included): what was found in the game (hooks, addresses), what the plugin reads now and
why something is off. Send a screenshot of it with a bug report.

### Chat

Show channel numbers on each line of UI Suite's chat box, for lines that land in the wrong tab.

### Windows Basic screen report (was UI Menu's)

Press **Start**, walk through the menu screens with the keyboard or a controller, then **Save** and send
`menu-report.txt`. It notes only which navigation keys or controller buttons were pressed while the game window had
focus and no text box was open, and which numbers of the menu's state changed. It reads through UI Suite's Windows Basic
(or the old separate UI Menu), so that must be running.

### Windows Basic screen snapshot (was UI Menu's)

Open a screen, move the cursor off the first entry, press **Add snapshot**; repeat for each screen (Status,
Equipment, Skills, Items) and send `screen-snapshot.txt`. It holds the screen as Windows Basic reads it (cursor, entries,
the texts it shows) and the cursor numbers next to it.

### Game windows (developer)

Every window of the game's own interface found so far (menu screens, shop, trade, Chaos Gate, treasure windows, text
windows, title screen and more), grouped, each with a **Hide** switch: the window's draw function returns at once until
you switch it back, so you can see which window is which. Mouse-over shows its address and calls. Nothing is kept
between sessions, and locking Mod Tools shows them all again. Research notes:
`source/ModTools-diagnostics/docs/game-windows.md`.

### Game textures (developer)

Press **Find textures**; it lists the textures in the game's disc image (the `Iso` folder) and saves the small ones as
PNG in `data\pluginConfigs\ModTools\textures`, to find the icons and pictures UI Suite should draw. Reads the disc
image only. Takes a minute or two.

### Text recorder, title screen texts, title cursor finder (developer)

- **Text recorder**: records every text the game's shared glyph step draws (all title menu screens: GUILD, BBS,
  RANKING, the on-screen keyboard, menu rows), with place, size, colour and which routine drew it. **Save** writes
  `texts.txt`.
- **Title menu screens' texts**: records what the GUILD, BBS and RANKING draw functions pass to each call, per call
  site. Saved to `title-screens.txt`.
- **Title menu cursor finder**: take a snapshot with the cursor on each entry of the menu after login, and one on
  another screen. It lists where the game may keep that cursor, in `title-cursor.txt`.

### Linked mods (for any mod author)

Any plugin can show its own diagnostics on this page by copying one file, `source/ModToolsLink/ModToolsLink.cs` (MIT;
see `source/ModToolsLink/README.md`). It gets live readouts, debug switches, buttons and a trace view, through the same
`ModTools.*` keys Xero's mods use. Without Mod Tools, or while it is locked, the plugin behaves the same and the trace
costs nothing.

### HUD report

Press **Start**, walk around with the HUD part that has no box on screen, then **Save** and send `hud-report.txt`. It
lists every HUD rect the game draws while it collects, for adding HUD pieces to the HUD Layout Editor. Needs the HUD
Layout core files (it says so when they're missing).

### Requests by file (developer)

For scripted testing, Mod Tools also reads request files in `data\pluginConfigs\ModTools`. Each is taken once (the
file is deleted) and its result goes to `dumps\index.txt`:

| File | What it does |
|---|---|
| `dump-request.txt` | Dumps a block of the game's memory (base: a probe key, `exe` or `abs`) |
| `find-request.txt` | Finds a text or byte pattern (`??` = any byte) in memory; a 4th line `writable` skips read-only memory |
| `snap-request.txt` | A snapshot of all writable memory to `<label>.snap`, for comparing two moments |
| `watch-request.txt` | A write watch on one address for a few seconds: which instructions wrote it |
| `poke-request.txt` | Test writes, only where the old bytes are still there; a 4th word `code` allows the exe's code pages (protection put back afterwards) |
| `input-request.txt` | Virtual input: clicks, presses, wheel and the allowed keys posted to the game window, with the AI HUD (pointer, key strip, a `STOP` file stops it) |
| `ai-status.txt` | A message box at the top of the screen (`done`, `help` or `question`, then the lines), until the file is deleted |
| `session-request.txt` | `start <phase>` / `stop` the session recorder (its privacy rules apply) |
| `plugin-request.txt` | `<InternalName> on` / `off` switches a plugin as ChaosGate's list does |
| `hud-request.txt` | Starts, stops or saves the HUD clip report, or tests one clip rect |
| `reload-request.txt` | Runs ChaosGate's plugin rescan, so changed plugins reload (needed under Wine) |

## How the mods hand it their status

A mod puts a `Func<Dictionary<string, object>>` in the AppDomain under `ModTools.Probe:<name>` (`UiMenu`,
`UiSuite/Chat`, `UiSuite/Skill Bar`, `UiSuite/Status Effects`, `UiSuite/Title Bars`). Mod Tools calls it only while its
settings are open or a report records. Switches for the mods go under `ModTools.Flag:<key>`
(`UiSuite.ChatChannelNumbers`). Without Mod Tools nothing calls them, so a mod that doesn't have Mod Tools installed
behaves the same. Plugins by anyone can do the same, with discovery, switches, buttons and a trace, through
`ModToolsLink.cs` (see Linked mods above).

## Files it writes

All of them are under `data\pluginConfigs\ModTools`:

| File | What is in it |
|---|---|
| `menu-report.txt` | The Windows Basic screen report |
| `screen-snapshot.txt` | The Windows Basic screen snapshots |
| `hud-report.txt` | The HUD report (the editor's HUD rects) |
| `textures\` | PNGs of the small game textures (developer) |
| `texts.txt` | The text recorder |
| `title-screens.txt` | The title menu screens' texts |
| `title-cursor.txt` | The title menu cursor finder |
| `trace.txt` | Linked mods' trace lines, when you save them or turn on writing them |
| `keep-open.flag`, `hitbox-debug.on`, `vanilla-ids.on` | Switches kept between sessions |

## Developer tests (source/tests)

Offline tests that check the hooks of UI Menu and UI Suite against a client exe on disk and run their code caves under
an emulator. They are sealed with Mod Tools' source (`source/ModTools-diagnostics/tests.vault`). See `source/ModTools-diagnostics/BUILDING.md` for how to run them.

## History

`diagnostics/CHANGELOG.md`, and the copy inside the package. The diagnostics that were in UI Suite 1.1.1, UI Menu
0.5.1 and HUD Layout Editor 1.4.0 moved here in 1.0.0.
