# Testing Xero's mods on stock ChaosGate (temporary)

A short guide for testing the mods on an unpatched ChaosGate 0.8.46 (stock `ChaosGate.Framework.dll` and overlay),
Epitaph client 0.1.825a_1, on Windows. The mods themselves come from this repository's normal lists (`repo.json`,
`repo-core.json`). This folder is temporary and is removed after a few releases.

## What runs on stock ChaosGate

Nothing extra is needed for these; they don't patch or depend on ChaosGate's own files:

| Mod | On stock ChaosGate |
|---|---|
| UI Suite | Everything except Windows+ and the video under your character at character select (both need the Core Pack; its settings page says so and the rest carries on) |
| Mouse Look | Everything |
| Window Control | Everything |
| Display Toggles | Everything |
| Far View | Everything |
| Mod Tools (diagnostics) | Everything except the HUD report (needs the developer key, below) |

Checked for this release: they call no patched framework or overlay code. Where UI Suite can use a Core Pack feature
it looks for it first and does without it when it isn't there. They use only standard Windows libraries (user32,
kernel32, ole32, XInput), and the game and ChaosGate's overlay are DPI-aware, so display scaling above 100% is fine.

## What needs the Core Pack

HUD Layout Editor, Smooth Fields (Vulkan only), UI Suite's Windows+ and the video under your character at character select
(with the spear or axe not cut off at the box edge) need Xero's Core Pack, which swaps two
ChaosGate files for patched ones and keeps the originals:

- `core/0.8.46/ChaosGate-CorePack-1.8.0-for-0.8.46.zip`
- It replaces `framework\ChaosGate.Framework.dll` and `overlay\chaosgate_overlay.dll`. Both are checked against the
  stock 0.8.46 SHA-256 before anything changes (listed in the `.json` next to the zip), and the source patch is
  inside (`hud-layout-source.patch`, MPL-2.0). 1.8.0 adds two framework features on top of the HUD layout and Smooth
  Fields switches: `TextureSwap.Update` (a swap's pixels change while the game runs) and `HudLayout.SetClipOverrides`
  (a plugin widens a scissor rect the game sets). Both are opt-in API additions; nothing changes until a plugin asks.
- Install: close ChaosGate, unzip, run `Install Core Pack.cmd`. Undo: `Uninstall Core Pack.cmd` puts the stock files
  back.
- The pack brings HUD Editor 1.8.1; update it to 1.8.2 from `repo-core.json` afterwards.
- A ChaosGate update replaces the patched files; the Core Pack mods then turn themselves off until a matching pack
  exists, and the rest keep working.

Skip the Core Pack entirely to test only the stock-ChaosGate set above.

## Title screen videos (in this folder)

UI Suite's title screen videos aren't in its zip (ChaosGate caps a plugin zip at 32 MB) and aren't downloaded
automatically. All six are in two zips here, split to keep each download small (the same files as the packs in `packs/UiSuite/`):
`XeroMods-TitleVideos-1.zip` (character select, GUILD, RANKING) and `XeroMods-TitleVideos-2.zip` (the World screen,
character creation, BBS).

| File | Screen |
|---|---|
| `world-video.bin` | the World screen, behind the sword and the menu |
| `chars-video.bin` | character select (and under your character with Core Pack 1.8.0) |
| `create-video.bin` | character creation |
| `ranking-video.bin` | RANKING |
| `guild-video.bin` | GUILD, every page |
| `bbs-video.bin` | BBS, every page |

To install:
1. Unzip both zips into ChaosGate's `data\pluginConfigs\UiSuite` folder, so the files end up as
   `data\pluginConfigs\UiSuite\TitleArt\<name>-video.bin` (each zip already holds the `TitleArt` folder).
2. No restart needed: UI Suite finds them within a few seconds.
3. Check: UI Suite's settings page (Windows Basic, under the title art) lists which videos it found.

To turn them off: UI Suite's settings (Play the title screen videos) or Window Control (Title screen videos). To remove
one, delete its file. On stock ChaosGate they all play; only character select's video under the character needs the
Core Pack.

## Developer key

Only Mod Tools needs a `developer.key` signed by Xero now (Windows+ and Mouse Look 2.0 are open to everyone; Windows+
still needs the Core Pack). It is sent privately, never put in this repository. It goes in `data\pluginConfigs\ModTools\developer.key` and is picked up
within 2 seconds, no restart needed.

## Worth testing

- The World screen's GUILD, BBS and RANKING: each with its own video behind the game's lists (GUILD on every page).

- Character select on client 0.1.825a_1: no blue gradient box behind the character. With the Core Pack 1.8.0 and the
  character select video pack, the video plays under the character and long weapons show whole; on stock ChaosGate the
  character keeps the game's own grey box behind them (the features the video needs aren't in stock ChaosGate).

- Next to other mods that change the same menus (Gear Specific Shortcuts, Word List Notes, Trade Tabs, Flash Mail,
  Chaos KBM): UI Suite hooks the game's calls, not the functions' first bytes, so theirs should report "added".
- The skill bar's shortcut picker on client 0.1.825a_1 (hold a shoulder button in town).
- Chaos Gate: servers above your level greyed out and not clickable.
- Windows+ and Mouse Look 2.0 without a developer key: both should be on offer (Windows+ with the Core Pack).
- RANKING in UI Suite's window (Windows Basic), and in Windows+ (its RANKING card, off by default).
- Mouse Look with Chaos KBM on: Mouse grab "Auto" leaves the mouse to KBM.

## Reporting

A screenshot of the mod's own settings page (each one shows what it found in the game and why not) and
`data\logs\overlay-*.log` are all that's needed.
