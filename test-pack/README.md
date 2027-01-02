# Testing Xero's mods on stock ChaosGate (temporary)

A short guide for testing the mods on an unpatched ChaosGate 0.8.46 (stock `ChaosGate.Framework.dll` and overlay),
Epitaph client 0.1.825a_1, on Windows. The mods themselves come from this repository's normal lists (`repo.json`,
`repo-core.json`). This folder is temporary and is removed after a few releases.

## What runs on stock ChaosGate

Nothing extra is needed for these; they don't patch or depend on ChaosGate's own files:

| Mod | On stock ChaosGate |
|---|---|
| UI Suite | Everything except Windows+ (its settings page says "needs the Core Pack"; the rest carries on) |
| Mouse Look | Everything |
| Window Control | Everything |
| Display Toggles | Everything |
| Far View | Everything |
| Mod Tools (diagnostics) | Everything except the HUD report (needs the developer key, below) |

Checked for this release: they call no patched framework or overlay code. Where UI Suite can use a Core Pack feature
it looks for it first and does without it when it isn't there. They use only standard Windows libraries (user32,
kernel32, ole32, XInput), and the game and ChaosGate's overlay are DPI-aware, so display scaling above 100% is fine.

## What needs the Core Pack

HUD Layout Editor, Smooth Fields (Vulkan only) and UI Suite's Windows+ need Xero's Core Pack, which swaps two
ChaosGate files for patched ones and keeps the originals:

- `core/0.8.46/ChaosGate-CorePack-1.7.1-for-0.8.46.zip`
- It replaces `framework\ChaosGate.Framework.dll` and `overlay\chaosgate_overlay.dll`. Both are checked against the
  stock 0.8.46 SHA-256 before anything changes (listed in the `.json` next to the zip), and the source patch is
  inside (`hud-layout-source.patch`, MPL-2.0).
- Install: close ChaosGate, unzip, run `Install Core Pack.cmd`. Undo: `Uninstall Core Pack.cmd` puts the stock files
  back.
- The pack brings HUD Editor 1.8.0; update it to 1.8.1 from `repo-core.json` afterwards.
- A ChaosGate update replaces the patched files; the Core Pack mods then turn themselves off until a matching pack
  exists, and the rest keep working.

Skip the Core Pack entirely to test only the stock-ChaosGate set above.

## Developer key

Windows+, Mouse Look 2.0's direct camera and Mod Tools run only with a `developer.key` signed by Xero. It is sent
privately, never put in this repository. It goes in `data\pluginConfigs\ModTools\developer.key` and is picked up
within 2 seconds, no restart needed.

## Worth testing

- Next to other mods that change the same menus (Gear Specific Shortcuts, Word List Notes, Trade Tabs, Flash Mail,
  Chaos KBM): UI Suite hooks the game's calls, not the functions' first bytes, so theirs should report "added".
- The skill bar's shortcut picker on client 0.1.825a_1 (hold a shoulder button in town).
- Chaos Gate: servers above your level greyed out and not clickable.
- Mouse Look with Chaos KBM on: Mouse grab "Auto" leaves the mouse to KBM.

## Reporting

A screenshot of the mod's own settings page (each one shows what it found in the game and why not) and
`data\logs\overlay-*.log` are all that's needed.
