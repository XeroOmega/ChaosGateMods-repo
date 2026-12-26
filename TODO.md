# ChaosGateMods TODO & Status

## Done (2026-12-22)
- [x] Rebased the core patch on ChaosGate 0.8.37.1 (Core Pack 1.4.0): HUD layout and Smooth Fields on, Smooth Fields
      twin pipeline with live settings (the old `smoothfields-hotreload` work, redone on 0.8.37.1).
- [x] HUD Layout Editor 1.6.0: upstream 1.5.0 changes, full window names, one editor at a time, piece places for
      Virtual Hitboxes, Companion commands.
- [x] UI Suite 2.3.0: the items announced for 2.2.0 (see CHANGELOG), one click path with Virtual Hitboxes, Right Ctrl +
      wheel window sizes, show-all-windows preview, more frames, seam fix.
- [x] Virtual Hitboxes 1.1.0: rebuilt (link version 2, no double clicks, editor that doesn't block other plugins).
- [x] Smooth Fields 1.3.0: live settings with Core Pack 1.4.0.

## To test in game (Proton)
- [ ] Core Pack 1.4.0 on 0.8.37.1: HUD Layout Editor moves the game's HUD after one restart; Smooth Fields on, then
      Softness/Quality change live, then off without restart.
- [ ] UI Suite menu moved and scaled in the HUD Layout Editor: clicks land on the rows; highlighted entry picks.
- [ ] Virtual Hitboxes: one click per row (no double Enter); Ctrl+F6 / Ctrl+F7 close each other; nothing clicks through
      the Insert menu or other plugins' windows.
- [ ] Vanilla menu and list screen boxes (UI Suite's menu/screens off): line them up with Shift+drag and note the
      values, so the defaults can be corrected.
- [ ] Item / Key Item / Discard tab clicks (direct write and Left/Right walk).
- [ ] Edit Card: no typing until the text is clicked; Esc and Enter still work.
- [ ] Right Ctrl + wheel over the menu, screens, chat and Shortcut Picker.
- [ ] Chat box gradients at odd window sizes: no seam lines.

## Modular Window framework (docs/ModularWindow/DESIGN.md)
- [x] Phase 1: design (2026-12-25), decisions agreed (tiers A and B, quantity written, display-only boxes, shops
      first, built as Windows+ inside UI Suite).
- [x] Phase 2: framework, modules, Mod Tools test harness ("Windows+ test" card), offline tests (42 ok). In game
      (2026-12-25, World screen): the sample draws (header, glyphs, commands, list with columns, greyed rows,
      inspector following the lit row, footer), tier A with the write kept (one confirm) and not kept (walk, then one
      confirm), roll-up on hide.
- [x] Windows+ only with Xero's ChaosGate changes (CoreHost: Core Pack marker, or NativeApi.SmoothFieldsSet in a
      build with the change). tests/UiSuite/CoreHostTest loads the built UiSuite.dll against vanilla 0.8.37.1 / 0.8.38
      / 0.8.42, Core Pack 1.4.0 / 1.5.0 and the 0.8.42 fork build: ALL OK. Not yet seen in game on vanilla ChaosGate.
- [ ] Windows+ in game, still to check: resizing between presets, list / text scrolling with the wheel, Confirm
      dimming, Quantity, Text reader's Next, tier B, the HUD Layout Editor move, the display-only boxes.
- [ ] Look into: after Mod Tools hot-reloaded, UI Suite's World screen menu drew over Mod Tools' window and a click
      there reached the menu (it chose LOBBY / GUILD). Not Windows+; window order after a reload.
- [x] Phase 3.1, shops (2026-12-25, in game at the Item Shop): talk prompt (Talk click = the Talk key once), Talk /
      Buy / Sell with the greeting, Buy and Sell lists (row click = shop cursor written, one confirm), Money and price
      panels, inspector, help line, "How many will you buy?", the OK / Cancel (Cancel walked, one confirm; nothing
      bought), Escape back to the prompt. Setting "Draw shops and storage with Windows+" (off by default).
- [x] In game (2026-12-25, second run): Talk's pages with Next (each Next one confirm; the last ends the talk), Elf's
      Haven's Account Storage / Storage and Store / Withdraw (each one walk and confirm). The "Item Shop / Talk" box at
      the top is Custom HUD's interaction plate (its setting), not UI Suite's.
- [x] Quantity found: int32 at State + 0x514 (Up / Down +-1, Left / Right +-10, 1 to 99 less what you carry; no
      stored limit found). Windows+ shows it with - / + that press the game's own Up / Down once (not a write: the
      limit isn't readable). To check in game.
- [x] Storage (2026-12-25, third run): its lists have five pages the game turns with Left / Right (Items, Magic
      Scrolls, Treasures, Equipment, Maps; Right wraps forward, Left back); the first page was simply empty. Windows+
      shows the page's name, "Nothing on this page" when it is empty, and Pages: < Previous page / Next page > (one
      Left / Right each). Withdraw and Store Items checked on every page, the inspector on each.
- [x] In game: the reader follows the newest page (2-10 / 10), "GP" / "Have" words, the Quantity row (+, +, - gave 2,
      the game's panel said x2).
- [x] In game (2026-12-25, fourth run): extra items' mark (Shift-JIS 83 A2, "??" before) is drawn as the font's
      triangle ("△ Identified Scroll", rows and help line; ShiftJisMarks); "Nothing on this page" only on empty pages;
      the Weapon Shop and the Magic Shop (Buy lists, inspector).
- [x] In game (2026-12-25, fifth run, new build): Δ drawn from the font ("Δ Identified Scroll"); storage's pages as
      "<  Equipment  >" on the list's heading, each arrow one page; Equipment's rows lit, inspector right.
- [ ] Fixed offline after that run, to check: storage's "30/40  6/99" (bag and storage counts) was taken for a row,
      so empty pages showed it instead of "Nothing on this page" and Maps lit nothing (3 entries for the game's 2): it
      is a detail now; a storage list keeps the counter's name (it showed "SHOP").
- [x] Phase 3.2a, Mistral in Windows+ (2026-12-26, checked in game): Talk / Shop / Identify (steps 0) and its talk
      (step 6) in Windows+' window (Plugin.Mistral, ScreenHook.Mistral: step +0x227, cursor +0x100, words +0x48 drawn
      from +0x7D5666, found by patterns; the box cave "menubox6" skips its words on its own budget, SharpMistralBox).
      Seen: Z opens it with the game's panels hidden; Down walks the lit row; a click on Talk opens its talk (Talk
      lit, its words, Next); Next ends it (no words left behind: an NPC window's u16 at +0x84 is its lines shown); a
      click on Shop opens the game's exchange, Escape comes back with Shop lit. Fixed on the way: its name ("Mistral",
      drawn off the list's column) was taken for a command. The window moved ~45 px after coming back from the
      exchange: Windows+ keeps the place the talk prompt gave its window (ShopFlow anchors once while it stays up),
      while the list was given _cmdBoxMin; now the list takes the prompt's place (_promptAnchor). Checked in game
      (2026-12-26): the same place (228, 248) before Shop and after Escape. Grunty's list takes its place the same old way: check it there too.
- [ ] Phase 3.2b, Mistral's Shop (the exchange list) and Identify in Windows+ (steps 1 to 5, 7 to 10 stay the game's).
- [ ] Phase 3.2, Mistral (notes; path-npc5 didn't reach it on 2026-12-26 with a crowd at the gate): Talk / Shop / Identify, its lists and Yes / No are drawn
      by the "Treasure Dungeon exchange" window function (+0x7D3380 in 0.1.825a; Mistral is that NPC): an 11-step
      state, the step a byte at +0x227 (jump table), Talk / Shop / Identify a static (text, length) table at
      .rdata +0x36F9890, Yes / No at +0x36F98C8. It stays the game's (with the sharp text copy, drawn out of line).
      Next: read its cursor and lists live (UiMenu's Vanilla probe has exchangeState / exchangeStep / exchangeTexts;
      a Mod Tools dump "0 400 vanilla.exchangeState" dumps its state), then a reader like Grunty's.
- [x] The bag's 31/40 to 30/40: Xero moved an item into storage (to fill its pages).
- [x] Virtual Hitboxes' standalone plugin retired (2026-12-25): its code is in source/HudEditor/Hitboxes/, its link
      in source/VirtualHitboxesLink/; no project or plugin.json of its own any more.
- [x] Routes: shops 1 to 4 kept (.work/shop-paths); NPCs 5 and 6 recorded again from Xero's walk (path-npc5.txt from
      the town spawn, path-npc6.txt from NPC 5).
- [x] In game (2026-12-25, sixth run, heavy lag): Grunty on Windows+ works: the prompt, Talk / Feed (clicks walk
      and confirm), the feed list (counts, unfeedable dimmed, "Food for Grunty." in the inspector, the game's line
      under it), Yes / No over the dimmed list (backed out with Escape: nothing fed).
- [x] Grunty's talk (2026-12-26): its words ("Merry Gruntmas", Feed's "I'm so hungry", the line after backing out)
      and the Yes / No's question ("Give 10 Golden Egg to the starving grunty?") are in Windows+' window now, Next
      turns the page. Why they stayed the game's box: the help box hook (HookBox) is written before the sharp hooks
      (HookSharp, last for the patch budget), and Grunty's call of the text window draw is only found in HookSharp
      (FindGrunty), so the box cave was always written without its Grunty branch and its words never counted as drawn.
      The cave now reads Grunty's return place and the sharp buffer from the slot (GruntyRetAt / GruntySharpAt,
      filled by FindGrunty); the cave checks have a "not found yet" case. Found with a dormant Mod Tools tap in the
      box cave (vanilla.boxOtherCaller: the last caller it doesn't know), kept for Mistral's window.
      After a talk the game keeps drawing its last words on Talk / Feed (full fade; a new visit has none), so Windows+
      shows them beside Talk / Feed until the visit ends: as the game does, not yet compared with the game's own box.
      Fixed earlier offline: the feed list lost its Talk / Feed column after a long talk (visit kept 60 s, was 3 s).
- [ ] Phase 3.2, Hungry Grunty (path-npc6; "Noble Grunty" at the prompt): on Windows+ now (as built below). Its
      steps go into GameShop.View (Plugin.Plus PlusGrunty): Talk / Feed as the command list (a click walks its cursor
      and confirms), its words as the talk (page under page, Next), the feed list as the list (counts on the right, the
      ones you can't feed dimmed, the game's line as the help line, the catalog's description in the inspector), Yes /
      No as the confirm over the list. In the run before (Windows+ not taking it): Talk / Feed was the Main menu
      part's, Feed's words the game's box, the feed list the Main menu part's page.
- [x] Phase 3.3, Chaos Gate (2026-12-25, in game, two runs): GameGate.View filled by the Main menu part's gate
      capture (Plugin.GatePlus: panels' rows, the panel with the cursor bar as the list, STATUS gems, the description
      box), drawn by GateFlow. Checked: the prompt (Investigate click = Z once), the menu (Word List dimmed), Warp
      History (8 words, < >), a word's screen (Warp / Cancel / Word List, Part A / B / C, Battle Level / Element on one
      line each, STATUS gems, "Warp to this server?"), Switch Server (Δ Mac Anu / Λ Carmina Gadelica / Σ Fort Ouph /
      Ω Lia Fail, "Warp to Mac Anu."), Back from each, Cancel back to Warp History. Walks: 4 rows down and 1 row exact
      after the fix (the first run walked 2 rows for 1 and wrapped Switch Server to Random Word: the cursor is read
      from the gate's drawing, so KeyWalk's retry is 0.9 s for it).
- [x] Window template and scroll boxes (2026-12-25, in game): WindowTemplate (Framework/Template.cs) with presets in
  Windows+' config (Templates, ActiveTemplate; Default built in), ScrollBox (Framework/ScrollBox.cs) shared by ItemList
  and TextReader, the template editor with a live sample (Plugin.Template.cs). Checked in game: new preset, column
  move (Commands to Right), Shows Both, Rows before scrolling 6, arrows / wheel / row click on the sample, the gate
  window following the active preset. Word List add / remove on the word screen and the menu's Word List checked.
- [x] Windows Basic (2026-12-25, in game): the Main menu part is now "Windows Basic" (only what players see:
  ids, files and keys stay menu / UiMenu / ui-menu.json), painted in the Windows+ look through BasicStyle.cs (lit
  bar with rim and diamond or the classic gradient, hover fill, header band, plate and edge rounding, footer key
  hints, template scroll bars, template motion times, the template's sizes and text size). Its own presets in its
  config (Templates, ActiveTemplate) and the shared editor (Framework/TemplateEditor.cs, no layout card). How it
  reads the game and presses keys is unchanged. Checked in game: M menu, Items (hint, scroll bar), the editor and
  sample, a preset (Gradient, hints off, Window size 1.87, Header 68) on the real M menu, delete.
- [x] Windows+ needs Windows Basic (2026-12-25, in game): with Windows Basic off, a "Windows Basic is off" card with
  "Turn on Windows Basic" tops the Windows+ page, a notice comes in game (3 s grace, once until Windows Basic is on
  again), and Windows Basic's switch notes that Windows+ needs it (ModuleContext.PartOn / TurnPartOn, on only).
- [ ] ImGui assert "SetCursorPos ... extend window boundaries" for ~25 frames each time Windows Basic is switched on
  while the game runs (also in sessions before the Windows Basic work); not found in UiMenu or Windows+ cursor moves
  yet. Harmless (ImGui recovers) but find it.
- [ ] Windows Basic: shops, NPC talk, the gate and character select take the template's look but keep their own
  sizes (they follow the game's panels); check the shop list's new scroll bar in game.
- [ ] Warp History over the whole list: no copy of the history found in memory (not as word-table indices in u8 /
  u16 / u32, not as ASCII or UTF-16 text; the only game-side text is the draw buffer). Next: the game's list scroll
  bar gives the count (thumb / track); find the list's scroll offset or the history array through the gate's draw
  code. New Keyword's word list grows as words are learned: read it the same way, never a fixed list.
- [ ] Lost click check: the new "gate press" probe line (what the overlay made of each system press over a window)
  is in the build after 22:13; confirm with it whether any click is lost, or whether they were clicks in padding.
- [ ] Phase 3.3 left: Warp (gates out; not clicked yet), the Word List pick that got no answer once (Enter from the
      keyboard worked: look at the press probe), New Keyword's Part B / C steps (it is a word picker, no typing: Part
      A/B/C, WORD list, STATUS, "Select word for Part A."; A checked in game), servers the game greys (dim not read for them yet: their grey may be lighter than 0x70), the right
      column's layout with STATUS (gems sit at the far right), the "Back" column beside a long list.
- [ ] Phase 3 next: Mistral's Shop / Identify (its talk and commands done); Personal menu screens and docking.
- [ ] Tier B research (game's own entry handlers), staff sign-off before use.

## Ideas
- Per-client-HUD-size rect sets for the HUD pieces (Coyote's note: built-in rects match only at HUD size 1.0; the looser
  rules cover status, prompts and minimap, not chat, which is the client's own log).
