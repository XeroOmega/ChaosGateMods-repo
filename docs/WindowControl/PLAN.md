# Window Control: build plan

Builds on DESIGN.md (the protocol and the decisions of 2026-12-23). This file says what gets built, in what order, and
how each step is checked. Steps 1 to 3 are built (2026-12-24); step 4 (Custom HUD advice) is mostly in step 1's conflict line.

## What changed since the design

- **Custom HUD is `PartyHud`** (ChaosGate's, 0.17.3 in the test game). It has two looks, chosen by `Theme` in its
  `config.json`. Theme 0 (the default) draws only the HUD: party plates (`Enabled`), target plate (`TargetEnabled`,
  `TargetHideGame`), shortcuts (`ShortcutsEnabled`), notifications (`NotifyEnabled`), marker (`MarkerEnabled`),
  Personal menu (`PersonalMenu`). The Classic theme also draws the game's menus: Status, Equipment, item lists,
  Discard, character select, Chaos Gate menu, New Keyword, Area Info, NPC shops, Yes/No and OK/Cancel, treasure maps,
  Mistral's exchange. Since 0.16.0 it "steps aside while another plugin such as UI Suite hooks the game menu".
  So the design's table is too broad for Theme 0 and right for Classic; the advisory table keys on Theme.
- **UI Suite's parts let go cheaply.** Almost everything UI Suite hides is asked for again every frame (HideBoxFor,
  DrawChoicesFor, CaptureShopFor, the chat's HideGameChat flag, the menu's publish). "Letting go" of a window is
  "stop asking", so the game draws its own the next frame. No hook needs to be removed. The exceptions are checked in
  step 3.
- **Mod Tools link and the shared settings window exist** (ModToolsLink.cs, SettingsKit), so Window Control gets its
  diagnostics and its page for free.

## The mod

- `source/WindowControl/`, InternalName `WindowControl`, version 1.0.0, ApiLevel 18 (no core needed), so it ships in
  `plugins/WindowControl/` and in `repo.json`.
- Its settings are in the shared Xero's Mods window (About page first, then **Windows**, then **Found**), following
  docs/SettingsWindow.md. Diagnostics go through ModToolsLink only.
- It writes nothing outside its own config, and never another plugin's files or memory. It reads Custom HUD's
  `plugin.json` and `config.json` (read only) to say what Custom HUD draws.

## Protocol (added to HudEditorLink.cs, keys only added)

A mod opts in by using HudEditorLink, as decided. New members:

```
link.Offers(window, part, label)        // every frame (or on change) while the part can draw the window here
link.MayDraw(window, part, ownSetting)  // true: draw / hide the game's; false: let go this frame
link.State(part, "drawing" | "waiting" | "not found: <why>")
```

Keys (as in DESIGN.md): `WindowControl.Offers:<plugin>` (string[] `"<window>|<part>|<label>"`),
`WindowControl.Owner:<window>` (`"<plugin>/<part>"`, `"game"`, or unset), `WindowControl.State:<plugin>/<part>`,
`WindowControl.Version` = 1. `MayDraw` is `ownSetting` when no owner is set (today's behaviour without Window
Control), true when the owner is this part, false otherwise. `HudEditor.ShowVanilla` still wins (shows the game's).

Window ids: `chat`, `prompt`, `menu`, `screens`, `charselect`, `shop`, `talk`, `helpbox`, `messagebar`, `choices`,
`trade`, `treasure`, `grunty`, `exchange`, `gate`, `gateout`, `target`, `party`, `notify`, `login`, `keyboard`,
`charcreate`, `bbs`, `ranking`, `guild` (only ever added).

## Steps

### 1. Link and Window Control, read-only (no behaviour change anywhere) — built

- HudEditorLink: the three members and keys above. Unit tests in `tests/WindowControl` (owner resolution, offers
  list, the "no owner = own setting" rule, ShowVanilla winning), like tests/ModToolsLink.
- Window Control: scans offers every half second from the enabled plugins; builds the rows; adds Custom HUD's rows
  from its table (plugin version, Theme and switches → windows it draws). Windows page: grouped rows (HUD, Menus,
  Town, Gate, Title), who draws each now, a conflict line at the top when two draw one window. No choices yet.
- Found page (for players' bug reports): which plugins it found, Custom HUD's version and Theme, offers per plugin.
- Check: build, unit tests, then in the game the page lists UI Suite's chat / prompt / menu / screens (from their
  existing HudEditor.Vanilla announcements until step 2 adds offers) and Custom HUD's party / target / shortcuts /
  notify.

### 2. UI Suite and the HUD Layout Editor offer their windows — built

- UI Suite: each part offers what it found in this client, from the places that announce HidesGamePart today, and
  more finely for UI Menu: `menu`, `screens`, `charselect`, `shop`, `talk`, `helpbox`, `messagebar`, `choices`,
  `gate`, `gateout`, `bbs`, `ranking`, `trade` / `treasure` / `grunty` / `exchange` (sharp text). Chat → `chat`, Skill
  Bar → `prompt`. A part whose hook failed isn't offered; its state says why.
- HUD Layout Editor: its game-look menu (`menu`), screens (`screens`) and chat copy (`chat`).
- Built as: `ModuleContext.OffersWindow` (UI Suite, taken back when a part turns off), `UiMenu/Plugin.WindowOffers.cs`,
  `HudEditor/Plugin.cs` PublishWindows. `notify` and `target` aren't offered: UI Suite only sharpens their text.
- Check: the Windows page shows every part with "drawing"; nothing behaves differently yet.

### 3. Choices, and the mods obey them — built

- Windows page: per row, radio buttons for the game's own and each offer; saved in Window Control's config and
  written to `WindowControl.Owner:<window>`; unset rows keep today's behaviour. A "Reset all" button.
- UI Suite gates each part with `MayDraw` where it already checks its own switch (ReplaceShops, ReplaceHelpBox,
  ReplaceShopChoices, ReplaceCharSelect, the sharp masks, the chat's HideGameChat, the skill bar's prompt, the menu).
  Letting go = stop asking the game to hide it, stop drawing.
- To check one by one (the exceptions): the menu's own hook (UI Menu publishes the menu; letting go must also stop
  the menu cave), the character select card, the chat hook (it hides the game's log by a flag; letting go clears it),
  and the shop's frozen snapshot.
- HUD Layout Editor: game-look copies obey the same way.
- Built as: Window Control's config `Owners`, published at start and on each change, taken back when it stops. UI Suite:
  `ModuleContext.MayDraw` / `Picked` / `DrawState`; UI Menu's `Replace...` properties (Plugin.WindowOffers.cs) replace
  the config reads in the drawing code; chat box and skill bar stop drawing (and taking keys) when let go. A part
  waiting for another mod (the editor's game-look menu while UI Menu holds the game's menu) or not found can't be
  picked. The talk prompt goes with `shop` (its capture is the shop's) and the command window with `choices`.
- Check: in the game, for each window, pick "game" and see the game's own come back at once, then UI Suite's.

### 4. Custom HUD advice

- Rows Custom HUD draws show "Custom HUD (its own setting)". When UI Suite and Custom HUD both draw a window, the
  conflict line names the Custom HUD switch to turn off (or Theme to change). Window Control can't turn it off itself.
- Optional, later: a short request to ChaosGate to adopt the keys in Custom HUD (they took HudEditorLink before).

### 5. Ship

- About page, CHANGELOG (docs/WindowControl), README entry, `.work/package.sh` builds it, repo.json and SHA256SUMS,
  the Companion's Xero mod list (if it lists every mod).
- UI Suite and the HUD Layout Editor changelogs: "works with Window Control".

## What needs you

- Step 1 can start now (no behaviour change).
- Step 3 changes when UI Suite draws: test each window in the game with "game" and with UI Suite's.
- Step 4: test with Custom HUD's Classic theme on, to see the conflicts it reports.
