# ChaosGate Mods

Free plugins for [ChaosGate](https://github.com/dotChaosGate/ChaosGate), the plugin launcher for the game, by Xero.
Install and update them in game from this repository, from Re-Fragmented Companion, or by hand.

Seven mods: five that need nothing but ChaosGate (UI Suite's Windows+ part also needs the Core Pack), two that need an
optional Core Pack, and a separate diagnostics plugin that is not in the lists at all.

## The mods

| Mod | Version | What it does | Needs the Core Pack | Readme |
|---|---|---|---|---|
| Display Toggles | 1.1.0 | Test helper: switches the game's hidden display settings live | No | [`docs/DisplayToggles/README.md`](docs/DisplayToggles/README.md) |
| Far View | 1.2.0 | Keeps far players and monsters fully animated and casts their shadows farther (draw distance stays the game's own) | No | [`docs/FarView/README.md`](docs/FarView/README.md) |
| UI Suite | 2.6.3 | Skill bar, chat box, status effects layout, title screen edges, title art and videos, Windows Basic (the game's windows in UI Suite's look) and Windows+ (beta) in one, each part on or off | Only its Windows+ part | [`docs/UiSuite/README.md`](docs/UiSuite/README.md) |
| Mouse Look & Buttons | 2.0.2 | The Linux Companion's mouse look, scroll zoom and button bindings, in game, for Windows and Linux (no helper or Wayland worker); 2.0 moves the camera directly and looks whenever no menu is up | No | [`docs/MouseLook/README.md`](docs/MouseLook/README.md) |
| HUD Layout Editor | 1.8.3 | Move, resize and hide each piece of the HUD and other plugins' windows; includes Virtual Hitboxes (clickable boxes, Ctrl+F6) | Yes | [`docs/HudEditor/README.md`](docs/HudEditor/README.md) |
| Smooth Fields | 1.3.2 | Smooths the blurred distance in fields so near edges stop flickering (Vulkan) | Yes | [`docs/SmoothFields/README.md`](docs/SmoothFields/README.md) |
| Window Control | 1.0.4 | Pick who draws each game window mods replace (the game's own or a mod), and see where two mods draw one (testing) | No | [`docs/WindowControl/README.md`](docs/WindowControl/README.md) |

Versions and history: `CHANGELOG.md` and `docs/<Mod>/CHANGELOG.md`.

Skill Bar, Chatbox Replacer, Status Effects Layout, Title Screen Black Bars and (since UI Suite 2.0.0) UI Menu (now
Windows Basic) are now
parts of **UI Suite** and are no longer listed on their own: install UI Suite and turn the separate plugins off; your
settings come along.

**UI Suite's title screen videos** (the World screen, character select, character creation, RANKING, GUILD and BBS) are downloads of their
own, one zip per screen in [`packs/UiSuite`](packs/UiSuite/README.md): unzip one into `data/pluginConfigs/UiSuite`.
UI Suite works without them.

**Diagnostics and tools** are not in the table and not in the plugin lists. **Mod Tools** (the diagnostics plugin) and
the repository's own scripts have their own readmes: [`diagnostics/README.md`](diagnostics/README.md) and
[`tools/README.md`](tools/README.md).

## Requirements

What all of them need:

- **ChaosGate**: 0.8.46 on Windows, or ChaosGate on Linux under Wine or Proton. Display Toggles, Far View and Mouse Look & Buttons work
  with 0.8.18 or later, UI Suite and Window Control with 0.8.33 or later; the Core Pack mods need the exact ChaosGate
  version a Core Pack is built for (0.8.46, 0.8.44, 0.8.38, 0.8.37.1 or 0.8.36) and that Core Pack.
- **The game**: the Re-Fragmented client v0.1.825a_1 (from UI Suite 2.6.0 and HUD Layout Editor 1.8.0; the older v0.1.825a works too). The code hooks are found by the game's own code and texts, so
  they stay off on a build they do not recognise and the plugin card says why.
- **Vulkan** (the game's default renderer) for Smooth Fields. The other mods work on Vulkan and DX12.
- Nothing else. No network, no game files changed, no other mod needed.

| Mod | ChaosGate | Plugin API level | Extra |
|---|---|---|---|
| Display Toggles | 0.8.18 or later | 13 | - |
| Far View | 0.8.18 or later | 13 | - |
| UI Suite | 0.8.33 or later | 18 | Windows+ (beta) and the video under your character at character select need the Core Pack (1.8.0 on 0.8.46); the other parts don't |
| Mouse Look & Buttons | 0.8.18 or later | 13 | - |
| HUD Layout Editor | 0.8.46 + Core Pack 1.8.0 (or 0.8.44 + 1.6.0, 0.8.38 + 1.5.0, 0.8.37.1 + 1.4.0, 0.8.36 + 1.3.2) | 23 | - |
| Smooth Fields | 0.8.46 + Core Pack 1.8.0 (or 0.8.44 + 1.6.0, 0.8.38 + 1.5.0, 0.8.37.1 + 1.4.0, 0.8.36 + 1.3.2) | 24 | Vulkan only; live settings with 1.4.0, on and off live with 1.5.0 |
| Window Control | 0.8.33 or later | 18 | - |
| Mod Tools (diagnostics) | 0.8.33 or later | 18 | the HUD report needs the Core Pack |

A ChaosGate that does not offer the API level keeps the installed version and says the plugin needs a newer
ChaosGate.

## Install

### Install in game (recommended)

1. Copy the address of the list you want:
   - Plugin-only mods, for everyone: `https://raw.githubusercontent.com/XeroOmega/ChaosGateMods-repo/main/repo.json`
   - Core Pack mods (only after installing the Core Pack, below): `https://raw.githubusercontent.com/XeroOmega/ChaosGateMods-repo/main/repo-core.json`
2. **ChaosGate:** press Insert, then Settings, Plugins, Third-party repositories: paste it and press Add.
   **Re-Fragmented Companion:** ChaosGate, Third-party plugin lists: paste it and add it, or
   `refragmented-linux.py --chaosgate-add-repo <address>`.
3. In game, press Insert, open All plugins, and install the ones you want. They show THIRD-PARTY.

Updates are announced in game when this repository publishes a new version.

### The Core Pack (opt-in, for HUD Layout Editor, Smooth Fields and UI Suite's Windows+)

ChaosGate has the HUD layout and Smooth Fields code but ships it switched off, and plugins can't switch it on. The Core
Pack swaps in two ChaosGate files with it on, with a script that checks your ChaosGate version first, keeps the
originals and can put them back. Re-Fragmented Companion 4.24.0 or later can do this for you (Mods, Core Pack):

1. Download `core/<your ChaosGate version>/ChaosGate-CorePack-…zip` (`core/index.json` lists them) and unzip it. In
   the release bundle it's already unpacked in `core-pack-optional/`.
2. Windows: `Install Core Pack.cmd`. Linux (Wine/Proton): `./install-core.sh "/path/to/ChaosGate"`.
3. Add `repo-core.json` (above) for updates.

**ChaosGate 0.8.48 and later need no Core Pack:** ChaosGate took Xero's change (pull request #8), so HUD layout,
Smooth Fields, live texture updates and clip overrides are built in. The Core Pack is only for older ChaosGate.

| ChaosGate | Core Pack | Folder | What it has |
|---|---|---|---|
| 0.8.48 and later | none needed | | all of 1.8.0, built into ChaosGate |
| 0.8.46 | **1.8.0** (current) | `core/0.8.46/` | HUD layout and Smooth Fields on; the layout works with client 0.1.825a_1; live texture updates (`TextureSwap.Update`) and clip overrides, so UI Suite's character select video plays under your character and long weapons aren't cut off |
| 0.8.44 | 1.6.0 | `core/0.8.44/` | HUD layout and Smooth Fields on |
| 0.8.38 | 1.5.0 | `core/0.8.38/` | the same, for 0.8.38 |
| 0.8.37.1 | 1.4.0 | `core/0.8.37.1/` | the same; Smooth Fields' settings apply at once |
| 0.8.36 | 1.3.2 | `core/0.8.36/` | the same |

Core Pack 1.8.0 ships HUD Layout Editor 1.8.1 (update it to 1.8.3 from `repo-core.json`) and Smooth Fields 1.3.1. After installing it the overlay log says
`core patch: hud-layout 1.8.0`.

When ChaosGate updates itself it replaces the two files; the two mods then wait, with your settings kept, and UI
Suite's Windows+ says it is unavailable (the rest of UI Suite carries on), until a Core Pack for the new version is
here. From ChaosGate 0.8.48 that no longer happens: the features are built in.

### Install by hand

Copy `plugins-available/<Mod>` folders from a release bundle (or unzip `plugins/<Mod>/<Mod>-<version>.zip` into
`plugins-available/<Mod>`) in your ChaosGate folder, then install them from the Insert menu.

## Using the mods

Every mod is off until you install and enable it. Its settings are in the Insert menu: press Insert, open the mod's
card, press Settings. Each mod writes only its own settings, in `data/pluginConfigs/<Name>`.

All of the mods' settings are in one window, **Xero's Mods**. Pressing Settings on any mod's card opens it at that
mod. The list on the left has every mod installed, with the open mod's pages under it. A mod you turn on joins the
list. A mod you turn off stays in the list, dimmed and marked OFF, with how to turn it back on. A mod you uninstall
leaves the list, and with none installed the window is gone. The search box searches every mod's settings. Mod Tools
keeps its own window. How a mod joins the window: [docs/SettingsWindow.md](docs/SettingsWindow.md).

### Display Toggles 1.1.0

A test helper. It switches the game's hidden display settings live, the ones its own options menu doesn't show:
distant LOD, deflicker, HDR, presentation filter, SSAO, shadow distance and exposure.

- **Use it** to find which one causes a graphics problem, such as the doubling in fields with Fragment Ultrawide.
  Stand where the problem shows, switch one setting at a time and watch.
- The toggles start from guesses, not from the game's current values, so a first click may set what is already there:
  click again.
- Nothing is saved. The game's own values come back when you restart it.

### Far View 1.2.0

Keeps far players and monsters fully animated and draws their shadows farther out. It only uses display settings the
game client already has, both on ChaosGate's own list of settings plugins may change.

- **Animate far players and monsters fully** (on by default): the game moves far characters at a lower rate to save
  time; this keeps them as smooth as near ones. It costs a little CPU in busy towns.
- **Shadow distance** (on, 24000): how far away characters still cast shadows.
- **Apply again** sends every setting again, for example after you change the game's own Options.
- How far characters are *drawn* stays the game's own setting (Options, Player draw distance, at most 8000), so nobody
  sees farther than the game allows.
- Settings are saved and sent to the game at every start, and again 10, 30 and 60 seconds later, in case the game
  applies its own options after loading.

### UI Suite 2.6.3

Interface mods in one plugin. Each part is on or off on its own, with the settings it always had, and an error
in one part stops only that part.

| Part | What it does |
|---|---|
| Status effects | Your status effects with the game's icons, anywhere, any size, with timers |
| Skill bar | A skill bar instead of the A/B/X/Y prompt, plus a Shortcut Picker |
| Chat box | A cleaner, clickable, collapsible chat box with channel tabs |
| Title screen edges | A rune frame (or black bars) round the title screens' picture on wide screens |
| Windows Basic | The game's windows in UI Suite's look at the game's own places: the M menu and its screens, shops, NPC talk, Hungry Grunty, the Chaos Gate, the town player card, login, the World screen menu, RANKING, character select and character creation |
| Windows+ (beta) | UI Suite's new windows, one click = one game step: shops, Grunty, Mistral, the Chaos Gate, login, World screen menu, RANKING, character select, character creation. Needs the Core Pack |
| Title art and videos | Sharp title art, and videos behind the World screen, character select, character creation, RANKING, GUILD and BBS (video packs in `packs/UiSuite`) |
| Sharp game text | The game windows UI Suite doesn't draw get their texts drawn again sharp |

- **Skill bar**: one slot per face button with the skill, item or message on it and its SP cost, greyed out when the
  game says you can't use it now. Row, column, cross or two-by-two layout, 43 slot borders to choose from, and the
  game's default keyboard keys when no controller is plugged in.
- **Shortcut Picker**: a window for setting your shortcuts from a list, by mouse, keyboard (Steam Deck too) or
  controller. It stores a change exactly the way the game's own shortcut menu does. Each slot has the game's own
  Targeting Mode, Active or Selectable.
- **Chat box**: tabs for All, Area, Party, World, Tell and System, mouse wheel scrolling with a jump-to-newest button,
  collapsing to a slim bar, tabs you can re-sort and pull out into their own windows, seven shapes, eight gradients,
  and text styles.
- **Status effects**: rows or columns of the game's own icons, anywhere in the game window, with timers as numbers,
  bars, both or neither. Edit them on screen in the settings.
- **Title screen edges**: a rune frame round the title, login and character screens' picture (or black bars at the
  sides, sized from your window). They fade out once you log in.
- **Windows Basic** (was Main menu): the game's windows drawn by UI Suite where the game puts them, with the game's own
  entries and cursor, clickable, with help on mouse-over, your menu colours and a window template with presets.
- **Windows+** (beta, needs the Core Pack and Windows Basic): one window that fits each step, every button one game
  step, with its own template editor. Each of its windows is off until you turn it on.
- **Title art and videos**: sharp art on the login, the World screen and character select; videos behind the title
  screens. With Core Pack 1.8.0 (ChaosGate 0.8.46) character select's video also plays under your character.
- **Windows and looks**: every window can have its own frame (36 of them), frame size, frame position, text size and
  size (Right Ctrl + mouse wheel over it), set under Windows, Each window, or with the Look button each window shows
  while the Insert menu is open.
- **Clicks**: every row, tab and button is clicked once, where it is drawn, also after the HUD Layout Editor moved or
  scaled it. With Virtual Hitboxes, the game's own menu and list screens can be clicked too.

Coming from the separate plugins? Turn them off in the Insert menu (UI Suite waits for one to be off, so the two never
hook the game at the same time) and your settings come with you. See the readme for the details.

### Mouse Look & Buttons 2.0.2

The Linux Companion's mouse and keyboard controls inside the game, for Windows and Linux (no X11 helper or Wayland
worker needed): **F8** mouse look (the mouse turns and zooms the camera), **F9** scroll zoom, and mouse buttons and keys
for the pad's buttons, remappable in the settings.

- **Mouse Look 2.0** (for everyone since 2.0.1): the mouse turns, tilts and zooms the game's camera directly, smoothed,
  and looks whenever none of the game's menus, shops, talk or questions is up; open one and the mouse is yours again.
- **Mouse grab**: Auto, Mouse Look or Never. On Auto a mouse mod you already use (Chaos KBM) keeps the mouse.
- **R** toggles mouse look too (T, G and ` can be chosen). See [`docs/MouseLook/README.md`](docs/MouseLook/README.md).

### Window Control 1.0.4

One list of the game's windows that mods draw their own way, who draws each now, and a choice per window: each mod's
own settings, the game's own, or one of the mods that can draw it. Two mods drawing one window are named, with the
setting to turn off. See [`docs/WindowControl/README.md`](docs/WindowControl/README.md).

### Virtual Hitboxes (part of the HUD Layout Editor)

Retired as a plugin of its own: from HUD Layout Editor 1.7.3 it runs inside the editor (its settings and boxes carry
over). Remove the separate Virtual Hitboxes plugin: it is retired (no longer built or published). One place for the clickable boxes on screen. See [`docs/VirtualHitboxes/README.md`](docs/VirtualHitboxes/README.md).

- Runs the clicks of UI Suite's menu, screens and pages (once), and gives the game's own menu and list screens boxes
  when UI Suite's are off.
- Boxes over the game's HUD that you can give a key, and your own boxes anywhere (single or double click, pinned to a
  window or not).
- **Ctrl+F6** opens the editor: drag to move, corners to resize, Shift+drag moves a whole screen's boxes, click a box
  to bind a key.

### How the editors work together

- **HUD Layout Editor (Ctrl+F7)** places windows and HUD pieces. **Virtual Hitboxes (Ctrl+F6)** places the clickable
  boxes on them. Only one is open at a time: opening one closes the other.
- Boxes follow their windows: move or scale a UI Suite window in the HUD Layout Editor and its boxes go with it.
- Neither editor swallows other plugins' clicks; a click never goes through another plugin's window or the Insert menu.
- Re-Fragmented Companion 4.24.0 or later has a Mods page with a button for each: open the settings, open or close the
  editor, back up, reset.

### HUD Layout Editor 1.8.3

Move, resize and hide each piece of the game's HUD (chat, minimap, party status, prompts) and the windows of other
plugins (Custom HUD, Area Map, Ping and the rest), one by one, on screen.

- Turn on **Edit layout on screen** in its settings (Ctrl+F7 does the same in game). Every piece gets a box: drag it
  to move, drag a corner or scroll over it to resize, right-click to reset. Boxes snap to the screen edges, the centre
  and each other; hold Shift to stop snapping.
- **Presets**: save the current layout under a name and load it back later. Undo takes a load back.
- **Unlock all (1.8.0)**: unlocks every piece and window at once, also ones off the screen; Undo brings the locks back.
- **Lock**: a locked piece or window can't be dragged, resized, reset or loaded over by a preset, in edit mode too.
- **Show hidden game parts and menus**: bring back any game HUD piece you hid, and the game's own chat, prompts or
  main menu that UI Suite hides.
- **Find more HUD pieces**: give a box to game HUD parts that have none yet.
- **Every screen size (1.7.3)**: a move is kept as a share of the screen tied to the edge or centre it was dropped
  nearest, so switching resolution and back puts every window exactly where it was.
- A hidden game HUD piece shows again by itself while the plugin that replaces it is off, so you're never left without
  chat, party status, minimap or prompts.
- **Game-look windows (1.7.0)**: the game's menu, pages, popups, Skills/Items/Key Items/Discard/Status/Equipment
  screens and chat redrawn by the editor in the game's look, in the same place, so you can move and size them; Virtual
  Hitboxes' boxes follow them.

### Smooth Fields 1.3.2

In fields, the game blurs the distance by redrawing it from a small, low-resolution copy of the picture, read at a
single spot for each of its pixels. Near objects in front of it (trees, rocks, your shadow) then get blocky edges that
flicker as the camera moves. Smooth Fields averages each pixel of that copy over the area it covers, so the distance
blur is soft and steady and the edges stop flickering.

- **Softness** (0 to 3): 0 (sharp) turns the distance blur off, so far terrain is drawn at full detail.
- **Quality** (2 to 8): samples per side for each pixel of the copy. Higher is smoother and costs more GPU time.
- Vulkan only, and it works with Fragment Ultrawide. With Core Pack 1.4.0 changes apply at once (turning it on the
  first time needs one restart); with 1.3.x they apply from the next game start.
- Settings are stored in `data\overlay.ini` under `[smoothfields]`.

## Diagnostics and tools

Every mod works without Mod Tools and shows players on its own settings page whether it found what it needs in the
game, and why not. For a bug report, send a screenshot of that page and the newest log in `data\logs`.

- **Mod Tools** is the developer tooling (status probes, debug logs, the Windows Basic (UI Menu) screen report, the HUD report). It is
  not in the plugin lists, players don't need it, and it is locked unless its developer unlock file exists. See
  [`diagnostics/README.md`](diagnostics/README.md).
- The repository's own scripts (the plugin lists and the Core Pack build) are in [`tools/README.md`](tools/README.md).

## Safety

- Plugins change only what's drawn, through ChaosGate's plugin API. No game files are changed, no network is used,
  and each plugin writes only its own settings in `data/pluginConfigs/<Name>`.
- Code hooks (UI Suite's chat box, skill bar, status effects and Windows Basic) are found by the game's own code and texts,
  applied only when the whole instruction sequence matches, and removed when the plugin or part is turned off. On an unknown game build they stay off and
  say why on the plugin card.
- Every zip in the lists has its size and SHA-256 checked by ChaosGate before install. `SHA256SUMS.txt` covers the
  whole repository.
- Works on Windows and on Linux under Wine or Proton (the P/Invokes used, user32 and XInput, are Wine built-ins).
- The Core Pack changes two ChaosGate files. The installer checks both by SHA-256 and only swaps over the exact
  version it was built for, keeps the originals in `data\core-pack\backup-<version>`, and can put them back.

## Licence

Free for anyone. Plugins, tools and scripts: MIT (`LICENSE`). The core patch and Core Pack DLLs: MPL-2.0, like
ChaosGate itself (`LICENSES/MPL-2.0.txt`). See `NOTICE.md`.

## For maintainers

- `plugins/` and `plugins-core/` hold one folder per plugin with `<InternalName>-<Version>.zip` (plugin.json at the
  top). Add a new version's zip, then run `tools/make_repo_json.py --repo XeroOmega/ChaosGateMods-repo --branch main`
  to rewrite `repo.json` and `repo-core.json` with the right addresses, sizes and hashes, and regenerate
  `SHA256SUMS.txt` (see `tools/README.md`).
- `source/` has each plugin's source; `core/patch/` the ChaosGate patch, `core/CORE-BUILD.md` how to build it.
- A new ChaosGate release needs a new Core Pack: rebase `core/patch/hud-layout-source.patch` on the new tag, rebuild,
  and run `tools/make_core_pack.py` (steps in `core/CORE-BUILD.md`). There is no automatic workflow for this.
- `source/Shared/XeroInput.cs` is compiled into UI Suite and the HUD Layout Editor (with its Virtual Hitboxes): one editor at a time,
  the windows that take the mouse, and the Companion command file.
- Plugin-only mods use API levels 5 to 18 and declare no `Clients`, so a ChaosGate update doesn't stop them.
- `docs/<Mod>/README.md` is the readme of each mod; `docs/<Mod>/CHANGELOG.md` its history. The core pack version and
  the plugin version are separate series: the Core Pack is `core/index.json`.
