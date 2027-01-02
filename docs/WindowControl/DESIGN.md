# Window Control: design and status

Status (2027-01-01): built and released, Window Control 1.0.4 (see `README.md` in this folder), with UI Suite and the
HUD Layout Editor taking part. Steps 1 and 2 below are done; step 3 (Custom HUD adopting the keys) waits on ChaosGate.
The rest of this page is the design as proposed on 2026-12-23.

One place that lists every game window that some installed mod can draw its own way, shows who draws each one now,
and lets the player pick one per window: the game's own, UI Suite's, Custom HUD's, the HUD Layout Editor's
look-alike... It decides **who draws** a window. Placement stays with the HUD Layout Editor.

## Why

Several mods replace the same game windows, and nothing coordinates them:

| Game window | UI Suite | Custom HUD (ChaosGate, closed source) | HUD Layout Editor |
|---|---|---|---|
| Chat | Chatbox Replacer | | Game chat copy |
| Shortcut prompt | Skill Bar | Shortcuts (`ShortcutsEnabled`) | |
| Main menu (M) | Windows Basic | | Game-look menu |
| Item / skill lists, Status, Equipment | Windows Basic screens | Item menu, Status pages | |
| Character select | Windows Basic (Character select), Windows+ | Character select | |
| Shop, talk box, command list | Windows Basic, Windows+ | Shop, shop list | |
| Help box, message bar, NPC dialog | Windows Basic | Message window | |
| Choice lists (OK / Cancel...) | Windows Basic | Choice window | |
| Trade, treasure maps, Hungry Grunty, exchange | Sharp game text (game's panels) | Trade, Treasure, Grunty, Exchange windows | |
| Chaos Gate, warp words, gate out | Windows Basic (Chaos Gate), Windows+ | Warp menu, Warp words, Gate Out | |
| Target box / prompts | Sharp game text | Target window (`TargetEnabled`, `TargetHideGame`) | |
| Party status | | Party plates (`Enabled`) | |
| Notifications | Sharp game text | Notify (`NotifyEnabled`) | |
| Login, keyboard, character creation | Sharp game text | Server list / confirm | |
| BBS, RANKING | Sharp game text (2.5.0) | | |

Custom HUD replaces most of its windows whenever it is on (only Shortcuts, Target, Personal menu and Notify have their
own switches). So with both installed, two mods can try to take one window: whichever patches the game first wins
(ChaosGate refuses the second patch of the same bytes), or both draw over each other. Players can't see this or
choose.

## What exists to build on

- **HudEditorLink** (ours, now also in ChaosGate's `examples/`): a plugin announces a game part it hides,
  `HudEditor.Vanilla:<plugin>/<id>` = label (list under `HudEditor.Vanilla:<plugin>`), and checks
  `HudEditor.ShowVanilla:<plugin>/<id>` before hiding it. UI Suite announces `chat`, `prompt`, `menu`, `screens`.
- **HudEditor.Replaces:<plugin>**: string[] of the built-in HUD pieces a plugin made of parts replaces now.
- **ChaosGate's enabled-plugin list** (the editor already reads it): tells whether Custom HUD is on at all.
- Custom HUD itself publishes no keys (only `ChaosGate.HudContext` and Interface Link's). Its `config.json` holds
  the switches above.

## Protocol: `WindowControl` (AppDomain keys, additive)

Window ids are fixed strings, the same in every mod: `chat`, `prompt`, `menu`, `screens`, `charselect`, `shop`,
`talk`, `helpbox`, `messagebar`, `choices`, `trade`, `treasure`, `grunty`, `exchange`, `gate`, `gateout`, `target`,
`party`, `notify`, `login`, `keyboard`, `charcreate`, `bbs`, `ranking`, `guild` (more are only ever added).

1. **Offers.** Each mod lists what it can draw now: `WindowControl.Offers:<plugin>` = string[] of
   `"<window>|<part>|<label>"` (e.g. `"charselect|UiMenu|UI Suite: character select windows"`). Only what was found in
   this client: a part whose hook failed isn't offered.
2. **Choice.** Window Control writes `WindowControl.Owner:<window>` = `"<plugin>/<part>"`, `"game"`, or nothing.
3. **Obeying.** A mod draws or hooks a window only when the owner is itself, or there is no owner and its own setting
   is on (so without Window Control, everything works as today). A mod that is not the owner lets go: releases its
   patches for that window (so the owner's patch can go in) and stops drawing. `"game"` = everyone lets go.
4. **State.** `WindowControl.State:<plugin>/<part>` = `"drawing"`, `"waiting"` or `"not found: <why>"`, shown in the
   list so a screenshot explains everything.
5. `HudEditor.ShowVanilla` keeps working: the editor's "show the game's part" becomes owner `"game"` for that window.

Version key `WindowControl.Version` = 1; keys are only ever added, never changed.

## Mods that don't speak it (Custom HUD)

Window Control knows them from a small table (plugin internal name and version → the windows it replaces and the
config switch for each, if any). For those windows it shows Custom HUD as "draws it (its own setting)" and warns when
another mod offers the same window. It never writes another plugin's files or memory: the row offers "Open Custom
HUD's settings" and explains which switch to turn off. If ChaosGate (Coyote) adopts the keys, the table entry is
simply no longer needed.

## Player view

In the shared Xero's Mods window, a "Windows" page:

- One row per game window that anyone offers: the game's own, then one choice per offer (radio buttons), and a state
  dot (drawing / waiting / not found, with why on hover).
- A conflict line at the top when two mods draw the same window now ("Character select: UI Suite and Custom HUD both
  replace it; pick one").
- Rows grouped as HUD (chat, prompt, party, target, notify), Menus (menu, screens, item/status), Town (shop, talk,
  trade, treasure, Grunty, exchange), Gate (gate, gate out, warp), Title (login, character select, BBS, RANKING,
  guild).
- No diagnostics (those stay in Mod Tools).

## Steps

Status: 1 and 2 are done (Window Control 1.0.0 to 1.0.4); 3 isn't yet (Custom HUD is still listed with advisory
warnings only).

1. **Read-only overview** (no behaviour change): list offers from UI Suite's and the HUD Layout Editor's
   announcements and Custom HUD's table, show conflicts. Low risk, useful at once.
2. **UI Suite and the HUD Layout Editor obey `Owner`**: per-part release of hooks (UI Suite's screen hooks already
   unhook as a whole; this needs it per window), offers published from the same places that announce
   `HidesGamePart` today.
3. **Ask ChaosGate** to adopt the keys in Custom HUD (they took HudEditorLink and the `##` window names before).

## Decided (Xero, 2026-12-23)

- Window Control is a mod of its own.
- It only changes what other mods draw when they opt in through HudEditorLink (the `WindowControl` keys are added to
  HudEditorLink, so a mod opts in by using it). Everything else, Custom HUD included, is listed with advisory warnings
  only; Window Control never edits another plugin's files or memory.
