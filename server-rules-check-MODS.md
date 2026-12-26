# ChaosGate Mods: server rules check

Checked 2026-12-19 against the Re-Epitaph server rules (agreed with Ojiisan; ChaosGate is endorsed by the server).

## Result

No mod breaks a rule. Three grey areas are open (a fix is ready to make once approved), and the Core Pack still needs
sign-off.

| Mod | Version | Result | Notes |
|---|---|---|---|
| UI Menu | 0.5.2 (testing) | Pass | Shows only what the game lists for each screen; Status and Equipment are the game's own texts, copied from an invisible draw. Menu button presses the menu key once per click; double-click confirms once. No diagnostics. |
| UI Suite | 1.1.2 | Pass, 2 grey areas | Skill bar stores shortcuts only as the game's own shortcut menu allows. Chat sends only what the player typed. Chat tab pop-out is display only. See grey areas 1 and 2. |
| HUD Layout Editor | 1.4.1 (HUD Layout 1.3.6) | Pass | Moves, resizes and hides HUD pieces and plugin windows. Layout only. |
| Smooth Fields | 1.2.1 | Pass | Smooths the game's distance blur. Graphics only. |
| Far View | 1.1.0 | Pass | Keeps far players and monsters animated and casts shadows farther. Draw distance stays the game's own (max 8000). |
| Display Toggles | 1.0.0 | Pass | Test helper for the game's display settings. |
| Mod Tools | 1.0.0 | Pass (developer only) | Diagnostics only: reads, never writes to the game, writes only its own report files, not in the plugin lists. Its screen report saves raw menu numbers, so it stays a developer tool. |
| Core Pack | 1.3.2 | Needs sign-off | Replaces two ChaosGate DLLs (not game files) to add the HUD layout and Smooth Fields APIs. Goes away once the upstream PR is merged. |

No plugin reads the login, uses the network or changes game files. Code hooks live in memory only, are found by the
game's own code and are removed when the plugin is turned off.

## Fixed earlier today

- Far View: the 24000 draw distance (past the game's 8000 Options maximum) was removed; the Core Pack no longer
  unlocks draw distance.
- UI Suite: Optimize Equipment removed (it used equipment values the game doesn't show), and the bags API it used.
- All diagnostics moved out of the mods into Mod Tools. The UI Menu screen report now notes keys only while the game
  window has focus and no text box is open.
- The login fix in proton-fixes stays upstream-only and is never shipped as a mod.

## Open grey areas

1. **UI Suite status effect timer numbers (rule 2).** The game shows each buff's time as a bar only. The timer numbers
   turn that bar into estimated seconds left, which the game never shows, and numbers are the default. Proposed fix:
   bars only.
2. **UI Suite title bars read the client log (rule 4).** To tell the title screen from the world, it reads the game
   client's whole log file and acts only on world and disconnect lines, but the file may also contain connection or
   server lines. Proposed fix: use the HUD watch alone and stop opening the log.
3. **README Safety wording.** "Plugins change only what's drawn" overstates it: the skill bar stores shortcuts the way
   the game's shortcut menu does, and UI Menu's button presses the menu key. Proposed fix: reword to say exactly that.

## To sign off before release: Windows+ direct actions (tier B)

UI Suite's Windows+ part (docs/ModularWindow/DESIGN.md) runs each button as one game step. Tier A (the game's cursor
written, then its confirm key once) is what UI Suite's clicks already do. Tier B calls the game's own handler for an
entry once, as its confirm key would, so the game's own checks run; it never writes outcomes or sends packets. No tier
B action exists yet. Each one will be listed here (window, entry, the handler, what the game checks) with its own
setting, off by default, and needs sign-off from **dothackEpitaphDev** before a release that uses it.

| Window | Entry | Handler | Setting | Signed off |
|---|---|---|---|---|
| (none yet) | | | | |

## Core Pack

The HUD layout and Smooth Fields APIs were packaged as an upstream ChaosGate pull request (branch
`hud-layout-smooth-fields`, pushed to XeroOmega/ChaosGate). Once Ojiisan merges it, the Core Pack is no longer needed;
until then it needs staff sign-off.
