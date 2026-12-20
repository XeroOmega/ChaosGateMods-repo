# Display Toggles 1.0.0

A small test plugin. It switches the game's hidden display settings live, which the game's options menu doesn't show:
distant LOD, deflicker, HDR, presentation filter, SSAO, shadow distance and exposure. Use it to find which one causes a
graphics problem, such as the doubling in fields with Fragment Ultrawide.

## Requirements

- ChaosGate 0.8.0 or later (plugin API level 5); it is released and tested against 0.8.36.
- The Re-Fragmented client v0.1.825a. On a client ChaosGate does not recognise, the display settings can't be reached
  and the settings say so; nothing changes.
- Windows, or Linux under Wine or Proton.
- No core files, no other mod. Nothing is saved: the game's own values come back when the game restarts.

## Install

1. In ChaosGate, Settings, General, Sources, Third-party repositories: add
   `https://raw.githubusercontent.com/XeroOmega/ChaosGateMods-repo/main/repo.json`, then press Insert, open All plugins
   and install **Display Toggles**. It shows THIRD-PARTY because it comes from a third-party list.
2. Or by hand: copy `plugins-available/DisplayToggles` from the release bundle (or unzip
   `plugins/DisplayToggles/DisplayToggles-1.0.0.zip` into `plugins-available/DisplayToggles`) into your ChaosGate
   folder (the folder with `ChaosGate Launcher.exe`), then install it from the Insert menu. It shows UNVERIFIED because
   it isn't signed.

## Use

Stand in a field where the doubling shows. Switch one setting at a time and watch whether it goes away. The toggles
start from guesses, not from the game's current values, so a first click may set what is already there; click again.
Nothing is saved: the game's own values come back when you restart it.

## Settings

| Setting | Game command | What it changes |
|---|---|---|
| Distant LOD | `distant_lod on\|off` | Whether far things are drawn at a lower detail level |
| Deflicker | `deflicker on\|off` | The game's own flicker reduction |
| HDR | `hdr on\|off` | High dynamic range |
| Nearest presentation filter | `presentation_filter nearest\|linear` | Nearest or linear scaling |
| SSAO | `ssao 1\|0` | Screen space ambient occlusion |
| Shadow distance | `shadow_distance 0-24000` | How far away things still cast shadows |
| Exposure | `exposure 0.5-2` | The brightness of the picture |

The line under them shows the display console's state. The last line says whether the game took the command.

## Limits

- Only the settings above are accepted: they are the ones on ChaosGate's own list of settings plugins may change.
- Nothing is saved and nothing survives a restart.
- Far View sets distant LOD and shadow distance too. If both are on, whichever changed last wins.
