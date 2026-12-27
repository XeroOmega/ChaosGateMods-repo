# Changelog

## 1.5.1 (2026-12-24, not published yet)

- Memory snapshots (snap-request.txt: label, optional folder): all of the game's writable memory to <label>.snap in
  about half a second, for comparing what changed between two moments on the Linux side. Reads only.
- Test writes to code (poke-request.txt, a fourth word "code"): the exe's read-only / executable page is made writable
  for the write, its protection put back and the instruction cache flushed. As before, only where the old bytes match.
- Find requests can skip read-only and mapped memory (a fourth line "writable").
- AI HUD message box (ai-status.txt: "done", "help" or "question", then the lines): a box at the top of the screen
  until the file is deleted, so the person can see from across the room that the AI is waiting for them.
- Session recorder by request (session-request.txt: "start <phase>" or "stop"), the same as its page's Start / Stop.

- plugin-request.txt ("<InternalName> on|off"): switches a plugin on or off as ChaosGate's own plugin list does
  (saved in plugins.json), e.g. to compare a screen with the game's own look. Mod Tools can't switch itself off.
- hud-request.txt: "start" / "stop" / "clear" / "save" the HUD clip report without its buttons, and "test L T R B dx
  scale hide|show" / "untest": one HUD layout group for exactly that clip rect, moved, scaled or hidden, to see what
  the game draws with it (only while no other plugin owns the layout). Results in dumps/index.txt.
- Virtual clicks reach overlay windows (Xero's Mods, the ChaosGate menu) with a ChaosGate overlay that knows Mod
  Tools' tagged mouse input; with an older overlay only the game sees them, as before.
- Hot reload under Wine (reload-request.txt): ChaosGate reloads changed plugins, but its folder watcher never hears
  of files written from the Linux side, so a deploy never reloaded. The request runs ChaosGate's own rescan; every
  plugin whose files changed reloads in about a second (Mod Tools and the HUD Layout Editor checked in game). The
  log names the running build ("Mod Tools build <id> running").
- State dumps take "exe" (from the exe's start) and "abs" (the offset is the address) as their base.
- Virtual input (input-request.txt): clicks, presses, wheel and the allowed keys posted to the game window, so the
  real mouse and focus stay where they are; a pointer, click rings and a strip of the last keys are drawn over the
  game; a STOP file in Mod Tools' folder stops it. Steps are logged to dumps/input.txt.
- Write watch by request (watch-request.txt: label, address, seconds; report in dumps/<label>.watch.txt) and test
  writes (poke-request.txt: address, old bytes, new bytes, written only while the old bytes are there).

- Write watch on ChaosGate 0.8.44: there a root is armed by entry hook where it can be (its slot is 4 or more), a
  hardware breakpoint (slot 0 to 3) only where it can't. The write watch parks on an int3 byte, which takes no hook,
  so it still gets a breakpoint; should it ever get a hook, it hands it back and says so instead of setting a debug
  register that isn't there.

- State dumps can start at any address a probe gives: a third word on the request's second line names the probe key
  ("0 400 vanilla.exchangeState" dumps Mistral's window state from UI Suite's game screens probe, which also has its
  step and texts now, and Hungry Grunty's state as npcState).

### Windows+ test

- While unlocked, a request file `dump-request.txt` in Mod Tools' settings folder (a label, optionally "offset size" in hex) saves a block of UI Suite's Main menu part's screen state to `dumps/<label>.bin` and its readouts to `dumps/<label>.probe.txt`, with a line in `dumps/index.txt`: dumps taken between key presses find where the game keeps a value (the shop's quantity was found this way). Reads only.
- While unlocked, UI Suite's Windows+ readout (windows, the shop's step, the button under the mouse, the action running and the last one done) is added to `windows-plus-probe.txt` in Mod Tools' settings folder each time it changes, so a test in game can be followed from outside it.
- Developer page, "Windows+ test": shows UI Suite's sample Windows+ window with the modules chosen (commands, item list, inspector, text reader, quantity, confirm; or a preset such as "Shop: Buy"), the number of rows and commands and the text length, to check its layout, resizing, scrolling and open / close motion in game. Its buttons act on a pretend cursor in UI Suite (tier A with the write kept or not, the fallback walk, tier B), never on the game; the card lists the window's state and regions and each finished action.

### Chaos Gate sprites

- Developer page, "Chaos Gate sprites": records every panel, bar, gem and sprite-font string the game draws for the Chaos Gate (its menu, Warp History, the word screen) for one frame, with that frame's texts (and the bytes of any that aren't UTF-8), to `gate-sprites-*.txt`. Needs UI Suite 2.5.0's sprite buffer; reads only.
- Same card: "Record the town player card's sprites" does the same for the card of another player you face in town (and its menu), to `town-sprites-*.txt`.

### Developer keys

- Mod Tools unlocks only with a developer key issued by Xero: a small signed `developer.key` file (ECDSA P-256), checked
  by Mod Tools against the public key built into it. An empty or home-made file no longer unlocks it. Each key carries
  the holder's name (shown on Mod Tools' settings), may have an end date, and can be withdrawn in a later build. While
  locked, the Insert menu entry says why the key isn't accepted, and the log says once whose key unlocked it.

### For other mod authors

- **ModToolsLink** (`source/ModToolsLink/ModToolsLink.cs`, MIT): one file any ChaosGate plugin can copy to show its own
  diagnostics in Mod Tools, through the same `ModTools.*` AppDomain keys Xero's mods use. A plugin gets:
  - probes (live readouts),
  - switches for its debug code,
  - buttons (one-shot actions),
  - a trace (timestamped lines from any thread).

  It works unchanged without Mod Tools and costs nothing while Mod Tools is locked: `Trace()` returns at once, and the
  lazy overload doesn't even build its text. New keys (only ever added): `ModTools.Registry.v1`, `ModTools.Action:<key>`,
  `ModTools.Trace.v1`, `ModTools.Active`. The existing `ModTools.Probe:` and `ModTools.Flag:` keys are unchanged.
- **Linked mods** page: one card per linked plugin with its probes, switches and buttons, then the trace (kept lines,
  Clear, Save to `trace.txt`, and optionally every line to the log or to `trace.txt` as it comes). Probes are read only
  while the page is open. Locking or unloading Mod Tools turns off every switch it set and marks it inactive, so the
  plugins' taps go dormant again.
- Offline test for the link: `tests/ModToolsLink`.

### Session recorder (new Session page)

- **Session** page: a session recorder for playing through the game in phases (0 check, 1 pre-login, 2 town, 3 field
  and dungeon, 4 mod interplay, 5 long run), each with a checklist. While it records, it writes, a second at a time, to
  `data/pluginConfigs/ModTools/session/<date>-<phase>/`:
  - `events.log`: menu, screen, choices, help box and hook changes, UI Suite's windows opening and closing, focus, the
    navigation keys pressed (by name), checklist ticks, and markers (Ctrl+F8 in game, or the page's Mark button);
  - `texts.log` (each text of the game's once per window, with place, size, colour, flags and the chain of calls that
    drew it) and `missed.txt` (the game's texts drawn while UI Suite drew one of its windows);
  - `windows.log` and `windows-summary.txt`: the game's own windows, named from the Game windows catalog where known
    and by the functions that drew them where not, and UI Suite's windows, each with when and how often;
  - `timing.log`: frame times each second, hitches with what was open, each UI Suite part's time, and the delay
    between the game opening a window and UI Suite drawing its own;
  - `memory.log`: the process's memory, handles, threads and the .NET heap each second;
  - `dialog.log`: each page of an NPC's talk, the key that turned it, and its lines' flags;
  - `hitboxes.log` and `hitbox-proposals.json`: Virtual Hitboxes' clicks, boxes and clips, and proposed boxes for the
    lists on screens that have none (proposals only).

  It never records chat, anything typed, or the texts of the login screen and its keyboard, notes no key but the
  navigation keys, and records nothing while a text box has the keyboard. Each log rolls over at 10 MB. It reads only:
  UI Suite's dormant session tap (new in UI Suite 2.5.0), its text samples, Virtual Hitboxes' debug probe and the
  process's counters. Optionally it runs the title menu screens' text recorder with it (for phase 1). Offline tests in
  `tests/Session` (also checked against the game's exe when given its path).
- Game screens and popups reads UI Suite's new sample buffer (`UiMenu.Samples.v2`), shared with the session recorder.
- Session recorder, after the first runs:
  - logs UI Suite's sharp text windows (BBS, RANKING, Grunty, the exchange, the title screens): when each opens and
    closes, and each text once with its place, size and colour. Login, its keyboard and character creation: the window
    only, and no keys for two seconds after;
  - logs the NPC talk box and the help box page by page as UI Suite reads them (title and lines), with the key that
    turned each page;
  - logs screen size changes, mouse clicks with where, keys a click pressed ("from the click"), and the game's command
    keys Z, X, C, M, Q, E and F; Ctrl+F8 marks even while a text box is open;
  - what other players wrote (BBS threads and posts, names in lists, guild pages, player cards, the target box's name) is kept only as its
    length, `<player text, N chars>`; the game's own labels and numbers are kept (looked up in the game's own strings);
  - `dialog.log` writes each fade as one line, and a page is its words (the fading colour no longer makes a new page);
  - the open delays and missed texts count only UI Suite's menu windows; empty texts are logged once with their bytes'
    place; summaries carry the real start time;
  - the Start button names the phase it records ("Start 1 Pre-login").
- Title menu screens' text recorder: takes at most 24 of ChaosGate's 128 live patches (it took every one left, so a plugin
  patching later was refused), and with the session only in phase 1. At most about 1 ms a frame (it made the BBS stall for up to 0.7 s a frame), and
  while the session recorder runs it, it writes nothing to the game log and saves through the same player-text filter.

### New tools (Developer page)

- **Text recorder**: one patch at the start of the game's `+0x5FA990`, the step that turns a text into glyphs for seven
  of its text routines (BBS `+0x7667B0`, RANKING `+0x7BF670`, the guild page `+0x741FE0`, menu rows `+0x76FBF0`,
  `+0x7876E0`, `+0x7A8020`, and the on-screen keyboard `+0x7AAEE0`), so it sees the text of every title menu screen.
  - For each call it records the text, its place, size and colour from the text layout, and the chain of return
    addresses.
  - Texts are grouped by the routine and screen that drew them, and saved to `texts.txt`. The log line reads
    "Text recorder: ...".
  - Off puts the 5 bytes back. A first try at `+0x5FB360` only got colour tables.
- **Title menu screens' texts**: while on, every direct call in the GUILD, BBS and RANKING draw functions goes through a
  small recorder first (each call is checked before it is changed). The text arguments are kept per call site, with the
  numbers that look like a place, and saved to `title-screens.txt`.
- **Title menu cursor finder**: snapshots of the exe's data while the cursor is on each entry of the menu after login
  (LOBBY / GUILD / BBS / RANKING / QUIT), and on another screen. They list where the game may keep that cursor and the
  bytes that tell the title menu from the rest, saved to `title-cursor.txt`. Reads only.

### Other changes

- **Game windows**:
  - the title menu's list screens, the BBS's threads, the guild page and the guild list, each with a Hide switch;
  - character select's lists (the CHOICE tag, panel and cursor bar of Start / Delete and Confirm / Cancel).
- **Keep open in game** (Status page): the window stays on screen with the Insert menu closed, so the game takes its
  keys while you watch. It is kept between sessions in `keep-open.flag`.
- The settings start with an **About** page.
- Its window's box in the HUD Layout Editor fits the window, and the editor no longer moves or lists it.
- Keeps its own settings window, outside the shared Xero's Mods window the other mods now use.
- Notes on character select (its texts, lists and cursor), the title menu (drawn from images, not text), and the GUILD,
  BBS and RANKING texts as recorded, in `docs/game-windows.md`.
- Tests:
  - for the shared settings window (`tests/SettingsHub`);
  - for the sharp game text hooks' frame tag;
  - UI Suite's BBS and RANKING text hooks in `tests/UiMenu`.

## 1.5.0 (2026-12-23)

- Game windows (Developer page): a catalog of every window of the game's own interface found so far (menu screens,
  shop, trade, Chaos Gate, treasure windows, text windows, title screen...), each with a switch that hides it: the
  start of its draw function jumps to a stub that returns at once (or, where another plugin already hooks that start,
  each call of it is sent there), and showing it puts the bytes back. Mouse-over shows its address and calls. Nothing
  is kept between sessions; locking Mod Tools shows them all again.
- Research notes on how the game draws its windows: `source/ModTools-diagnostics/docs/game-windows.md`, with the scan
  scripts in `tests/research/`.

## 1.4.0 (2026-12-23)

- Locked unless `data\pluginConfigs\ModTools\developer.key` exists: without it Mod Tools does nothing (no window, no
  switches, no probe calls). Deleting the file locks it again and takes back every switch.
- All the mods' debugging now lives here; the mods keep only dormant taps that Mod Tools switches on:
  - Game screens and popups: the collecting, the game text sampling (Mod Tools reads UI Suite's sample buffer and asks
    its text hook for it), the grouping and the log lines, and the shop, talk box and shop choice texts, are done
    here. The tag now always shows a status line (UI Suite's text hook, game texts sampled in the last second), also
    written to the log when it changes.
  - Virtual Hitboxes (new card): the click log (every press and what became of it), where the game menu's boxes went
    and the clip rects of each screen, moved out of Virtual Hitboxes, which no longer logs them on its own.
- The settings window can be minimized to its caption strip.

## 1.3.0 (2026-12-22)

- Settings in a wide window of their own, in the look of ChaosGate's Insert menu (pages on the left, cards, one row per setting with help on mouse-over, a mark and Reset when it differs from its default, right-click to reset, and a search over every setting); ChaosGate's Settings button opens it.

## 1.2.0 (2026-12-19)

- Game textures (developer): lists the textures in the game's disc image (Iso folder) and saves the small ones as PNG
  in `textures\`, to find the icons and pictures UI Menu should draw. Reads the disc image only.

## 1.1.0 (2026-12-19)

- UI Menu screen snapshot: the open screen as UI Menu reads it (cursor, entries, texts) and the cursor numbers beside
  it, added to `screen-snapshot.txt`, to give Status and Equipment a selection box.

## 1.0.0 (2026-12-19)

- First version: the diagnostics that were in UI Suite 1.1.1, UI Menu 0.5.1 and HUD Layout Editor 1.4.0, moved into
  one separate plugin (plugin status, chat channel numbers, UI Menu screen report, HUD report), and the offline tests.
- The screen report now notes keys only while the game window has focus.
