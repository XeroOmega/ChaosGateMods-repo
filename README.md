# ChaosGate Mods

Free plugins for [ChaosGate](https://github.com/dotChaosGate/ChaosGate), the plugin launcher for the game, by Xero.
Install and update them in game from this repository, from Re-Fragmented Companion, or by hand.

| Mod | Version | What it does | Needs the Core Pack |
|---|---|---|---|
| Display Toggles | 1.0.0 | Test helper: switches the game's hidden display settings live | No |
| Far View | 1.1.0 | Keeps far players and monsters fully animated and casts their shadows farther (draw distance stays the game's own) | No |
| UI Menu | 0.8.2 | Testing: a themed main menu (M) and Skills, Items, Key Items, Discard, Status and Equipment screens in place of the game's | No |
| UI Suite | 1.3.5 | Skill bar, chat box, status effects layout and title screen black bars in one, each part on or off | No |
| HUD Layout Editor | 1.4.1 | Move, resize and hide each piece of the HUD and other plugins' windows | Yes |
| Smooth Fields | 1.2.0 | Smooths the blurred distance in fields so near edges stop flickering (Vulkan) | Yes |

Versions and history: `CHANGELOG.md` and `docs/<Mod>/CHANGELOG.md`. How to use each: `docs/<Mod>/README.md`.

Skill Bar, Chatbox Replacer, Status Effects Layout and Title Screen Black Bars are now parts of **UI Suite** and
are no longer listed on their own: install UI Suite and turn the separate plugins off; your settings come along. The
main menu that was UI Suite 0.3.0 is now **UI Menu** (testing).

## Install in game (recommended)

1. Copy the address of the list you want:
   - Plugin-only mods, for everyone: `https://raw.githubusercontent.com/XeroOmega/ChaosGateMods-repo/main/repo.json`
   - Core Pack mods (only after installing the Core Pack, below): `https://raw.githubusercontent.com/XeroOmega/ChaosGateMods-repo/main/repo-core.json`
2. **ChaosGate:** Settings, General, Sources, Third-party repositories: paste it and press Add.
   **Re-Fragmented Companion:** ChaosGate, Third-party plugin lists: paste it and add it, or
   `refragmented-linux.py --chaosgate-add-repo <address>`.
3. In game, press Insert, open All plugins, and install the ones you want. They show THIRD-PARTY.

Updates are announced in game when this repository publishes a new version.

## The Core Pack (opt-in, for HUD Layout Editor and Smooth Fields)

These two need a small change to two ChaosGate files that plugins can't make on their own. The Core Pack swaps them in
with a script that checks your ChaosGate version first, keeps the originals and can put them back:

1. Download `core/<your ChaosGate version>/ChaosGate-CorePack-…zip` (`core/index.json` lists them) and unzip it. In
   the release bundle it's already unpacked in `core-pack-optional/`.
2. Windows: `Install Core Pack.cmd`. Linux (Wine/Proton): `./install-core.sh "/path/to/ChaosGate"`.
3. Add `repo-core.json` (above) for updates.

When ChaosGate updates itself it replaces the two files; the two mods then wait, with your settings kept, until a
Core Pack for the new version is here. This repository checks for new ChaosGate releases every day and builds one
(see "For maintainers"). The aim is to get the change merged into ChaosGate so no Core Pack is needed at all.

## Install by hand

Copy `plugins-available/<Mod>` folders from a release bundle (or unzip `plugins/<Mod>/<Mod>-<version>.zip` into
`plugins-available/<Mod>`) in your ChaosGate folder, then install them from the Insert menu.

## Diagnostics (Mod Tools)

The mods carry no diagnostics. For a bug report, install **Mod Tools** from `diagnostics/` (or the
`ChaosGateMods-tools-<date>.zip` release): it shows each plugin's status and writes the UI Menu screen report and the
HUD report. It is not in the plugin lists, and players don't need it.

## Safety

- Plugins change only what's drawn, through ChaosGate's plugin API. No game files are changed, no network is used,
  and each plugin writes only its own settings in `data/pluginConfigs/<Name>`.
- Code hooks (UI Suite's chat box, skill bar and status effects, UI Menu) are found by the game's own code and texts,
  applied only when the whole instruction sequence matches, and removed when the plugin or part is turned off. On an unknown game build they stay off and
  say why on the plugin card.
- Every zip in the lists has its size and SHA-256 checked by ChaosGate before install. `SHA256SUMS.txt` covers the
  whole repository.
- Works on Windows and on Linux under Wine or Proton (the P/Invokes used, user32 and XInput, are Wine built-ins).

## Licence

Free for anyone. Plugins, tools and scripts: MIT (`LICENSE`). The core patch and Core Pack DLLs: MPL-2.0, like
ChaosGate itself (`LICENSES/MPL-2.0.txt`). See `NOTICE.md`.

## For maintainers

- `plugins/` and `plugins-core/` hold one folder per plugin with `<InternalName>-<Version>.zip` (plugin.json at the
  top). Add a new version's zip, push, and the **lists** workflow rewrites `repo.json` and `repo-core.json` with the
  right addresses, sizes and hashes (`tools/make_repo_json.py`, which you can also run yourself).
- `source/` has each plugin's source; `core/patch/` the ChaosGate patch, `core/CORE-BUILD.md` how to build it.
- The **core-watch** workflow runs daily: when dotChaosGate/ChaosGate publishes a release newer than the Core Packs
  here, it applies the patch to it, builds the overlay and framework, checks them, makes a Core Pack and opens a pull
  request. If the patch no longer applies or the build fails, it opens an issue instead.
- Plugin-only mods use API levels 16 to 18 and declare no `Clients`, so a ChaosGate update doesn't stop them.
