# ChaosGateMods TODO & Status

## Open
- [ ] Remove `test-pack/` (made 2027-01-01 for the ChaosGate developer's test) after about three releases, or once
      he's done testing. Keep its README true when a mod or the Core Pack changes meanwhile.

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

## Queued by Xero (2026-12-26)
- [ ] Core Pack 1.6.0 for ChaosGate 0.8.44 (built 2026-12-27, core/0.8.44/): HUD layout and Smooth Fields only, on
      the v0.8.44 tag (ChaosGate branch corepack-0.8.44, local). Seen in game: "core patch: hud-layout 1.6.0", both
      on, every plugin loads, auto login works; install-core.sh installs, re-run says already installed, --uninstall
      restores. Not in it, Xero's machine only until ChaosGate has them: TextureSwap.Update, HUD clip overrides, the
      live-change log fix, the auto-login Wine fixes (branch xero-0.8.44). Still to do: Windows installer
      (Install Core Pack.cmd) on a Windows PC. On public ChaosGate UI Suite's character box shows black (Title Bars
      clears the game's grey, no video under the model): decide whether the fallback keeps the grey or the parchment.
- [ ] Login screen in Windows Basic and Windows+ (in progress). Rule: only the Username line is read as text; of the
      Password row only how many characters the game holds (the count of '*'s it shows), never the characters.
  - [x] Found (login function +0x7A93F0, 0.1.825a): one loop draws two rows (Username; Password, or New pass /
        Confirm in Reset Password), each with two calls of +0x7A8020 (label at +0x593, field text at +0x608); the row
        number + 1 at rbp+0x670; the focused row is the 4th argument; Down / Up move the focus; typing is the game's.
  - [x] Step 1, the password fence (run in game and under unicorn): both row calls go through a stub that switches the
        text capture off on the Password row (ScreenHook FenceLoginPassword); without the fence the Login sharp window
        isn't hooked at all. (The login box turned out not to go through the capture at all: it builds a draw list.)
  - [x] Step 2, Windows Basic ("Draw the login box", ReplaceLogin, off by default): drawn from the box's fields (its
        3rd argument: username, '*' count, status line, Players Online, busy flag) and its focused row; the Password
        row shows random runes, one per '*' (a new random rune for each character typed; Backspace and typing again
        gives another). Seen in game: places, focus both ways, the count (one 'q' typed = one mark; shown then as '*',
        the runes not yet seen). The box is passive (no focus, mouse through).
    - [x] Seen in game: keys reach the box at once after a restart; a new rune per character typed.
  - [ ] After a restart (once), no key reached the game until a click on an empty spot. Not UI Suite's windows (all NoNav:
        ImGui claims the keyboard only for an active widget, a modal, or a focused window with keyboard nav): some
        other ImGui window had focus from the start. Seen again on the World screen (Enter not taken until a click on an
        empty spot): the "Display Toggles settings" panel (top right, an ordinary window) was up both times; likely it
        (or Mod Tools' minimised bar). Find which, and make it not take focus on appearing.
  - [ ] Step 3, Windows+ ("Draw the login box with Windows+", Config.Login, off): LoginFlow over the game's box
        (UiMenu.GameLogin view): a row click = one Up / Down, Login = one Enter (through PressInText: the game's text
        input is always on there, and the window's clicks run with it on).
    - [x] Seen in game: Username / Password clicks (one step each, the game's focus follows), typing right after a
          click, Login (the game tried it: Password cleared, "Username does not exist.").
    - [x] It covers the game's box whole (ModularWindow.Opaque, as tall as the box): seen after a restart, keys reach
          the box at once.
    - [x] The game's keys (Xero): Enter on Username moves to Password; Tab, Up and Down switch rows. The client has no
          Reset Password (skipped).
- [ ] Title screens' background hidden (login, character select, World screen; any resolution), the sword and THE
      WORLD logo kept, Windows Basic and Windows+ for every one of these screens. Ways: cheapest, a box over most of it;
      better (memory), the background textures swapped for empty ones (ChaosGate TextureSwap); nicest, the sword drawn
      over UI Suite's windows with the background gone. Step 1: which textures are which (overlay texswap dumps:
      overlay.ini log=1 dump=64 dump_min=128, set 2026-12-26, backup .work/overlay.ini.bak-20261226; take them out after).
  - [x] Found: parchment 512x256 15f5259186696046, World screen landscape 512x300 8815923ddfb62143, character select's
        grey parchment 256x256 aa19aae5a938b844 (sword 256x512 68b5eae500f8da03, logo 512x256 d1a0d81976b58fe6 and the
        menu words are their own textures). Title Bars "Hide the background" (HideBackground, off) swaps them for
        empty ones before the world. Seen in game: parchment and landscape gone, sword and logo kept.
  - [x] The zig-zag band: 512x64 9c012eacae840b44, swapped (seen in game: gone).
  - [ ] The yellow strip under the help bar isn't a texture (still there with the band gone): covered black by UI
        Menu's World menu from right of the sword to the picture's edge while Title Bars hides the background (the
        cheap way). Seen in game: covered except a 1 px line on its top and its end left of the sword; both added
        to the cover (check). Character select: the torn shapes (512x256 cc728c27ac78a58d) swapped, seen gone; a
        plain grey fill and the faint logo stay (a fill: boxes only; asked the user).
  - [x] Clean copies of the sword and logo textures for upscaling: .work/textures-clean/ (PNG with alpha, upright,
        plus the raw dumps). Character select's (grey parchment, torn shapes, faint logo 256x256 07a96b822b7f00c6) in
        .work/textures-clean/character-select/.
  - [ ] Title art (UI Menu Plugin.TitleArt, Config TitleArt, on): the user's upscaled logo, sword and words
        (.work/textures-upscaled, installed as pluginConfigs/UiSuite/TitleArt/{logo,sword,key-of-the-twilight}.png)
        drawn by UI Suite while Windows Basic / Windows+ draws the login box or the World menu, inside Title Bars'
        window after its frame (TitleArtHost; own window otherwise); the game's six textures swapped empty meanwhile.
        Places measured against the game's (sword 424x1388 at (261,-37), words turned clockwise 192x732 at (416,20),
        logo 942x472 at (488,22), all at 1920x1080). Own glows from the art's alpha (the user's idea). Timeline from a
        login recording with sound: the fall starts with the first sound as the World menu appears, even speed, 1.09 s;
        words fade in 1.15-1.45 s, their glow 1.7-2.05 s; flash with the second sound at 2.52 s, 0.5 s; then a 2 s
        triangle pulse 0.58-1. Check in game; check whether the game lets the sword fall coming back from character
        select: it does (recorded), and there its logo fades in with the words: done the same. How the art ships to
        players (zip size): ask.
  - [x] Title art seen in game (login 2026-12-26): places, fall, words, glows, flash all on the game's timing.
  - [ ] World screen video (the user's, no sound): tools/TitleVideo builds world-video.bin (BC1 frames, the end
        crossfaded 1.5 s into the start: seam step 1.32 against 1.2-1.6 between frames); UiMenu TitleVideo plays it
        from disk on a worker thread into one GameTexture, drawn across the picture (cover, cut evenly) behind the
        art from the flash on (Config TitleVideo, on). Texture Packs' StreamedTexturePack only serves art when the
        game uploads a texture, so it can't animate; the video follows its file idea (BC1 read from disk). Check in game.
  - [ ] Character select: the user upscales its textures; then draw them the same way.
  - [ ] CLASS screen textures dumped for upscaling (2026-12-27, `.work/textures/class-screen/`: hexagons 6dabd129,
        shatter mask cc728c27, heading words 2d034bb8; stored upside down). Its cathedral backdrop wasn't dumped (over
        texswap's 512 dump side or past the first 64): raise the fork's kMaxDumpSide to get it.
  - [x] Windows+ World screen menu and character select (WindowsPlus Flows/TitleFlows.cs; Config World / Chars,
        off; UiMenu GameTitleScreens.cs views filled by Plugin.WorldMenu / Plugin.Chars while Windows+ wants them).
        World: the five entries with the game's cursor, help line in the footer; a click walks there and confirms once.
        Character select: the card (name, details, equipment), Start / Delete or Select, Back, the question as a
        Confirm with Confirm / Cancel. Switched on in the user's windows-plus.json (backup .work/windows-plus.json
        .bak-20261226). Seen in game 2026-12-26: both where the game's are, the game's help bar hidden; World LOBBY
        (walked, confirmed), Select (pressed), Start (confirmed), Cancel, Back ("Return to the desktop?"), Confirm
        (walked, confirmed) each one step. My clicks after the restart were missed until a slower press (clk.sh).
  - [ ] Title animation blur / doubling (the user, 2026-12-26), found in a 60 fps recording:
        - the videos' 1.5 s crossfade loop showed two pictures at once (a moving camera): tools/TitleVideo now builds
          ping-pong files (--loop pingpong, the default; header word 7 = loop mode), played forward then backward,
          easing to a stop over 0.6 s at each end; --loop crossfade keeps the old way. Both .bin files rebuilt
          (110.6 MB each); the crossfade ones kept in .work/videos-crossfade/.
        - from character select the logo's glow came in at the logo's alpha, so the soft glow showed through the
          half see-through logo as a second, blurry logo: the glow now goes with the alpha cubed.
          Seen in game: clean. Xero: could be slower, so the logo eases in 1.05 s to 2.3 s now (was 1.15 to 1.45).
        - videos seen in game: ping-pong turns at ~13 s and ~23.5 s smooth, no step larger than the video's own;
          Xero: "much smoother". Character select's open box fits the blue box (no grey strips).
        - the sword's fall is clean: one sword, even steps (~10.3 px a game frame at ~120 fps); the display is 175 Hz.
        Check in game after a restart.
  - [ ] Title art and videos in UI Suite's zip (Xero 2026-12-26: packaged, default on, own setting and Window Control):
        source/UiSuite/TitleArt (PNGs oxipng'd losslessly; videos JPEG quality 14, 1280 x 720, ping-pong, 11.8 / 11.9
        MB), copied to the output and deployed by UiSuite.csproj; found in pluginConfigs/UiSuite/TitleArt first (your
        own), else the plugin's TitleArt. tools/TitleVideo --format jpeg (default) / bc1; UI Suite decodes JPEG frames
        with WIC (UiMenu/WicJpeg.cs, raw COM vtables). Zip 30.7 MB: ChaosGate refuses plugin zips over 32 MiB
        (PluginSignature.MaxZipBytes; make_repo_json.py checks it), 64 MB unpacked. Window Control offers titleart /
        titlevideo (labels added to WindowControl/Windows.cs with the title ids, still 1.0.0). The user's old config
        copies (BC1 videos) moved to .work/titleart-config-backup. Check in game: JPEG playback through WIC on Proton.
        Seen in game 2026-12-26: shipped art loads (config folder empty), the JPEG video plays through WIC on Proton.
        Xero: Windows Basic's login box and World screen menu now on by default (ReplaceLogin / ReplaceWorldMenu = true;
        saved settings unchanged), so the art shows for everyone. Window Control 1.0.1 (the labels): its Title rows
        seen in game with their names.
  - [ ] Window Control's "Now" card warns "Shops and storage: UI Suite and UI Suite both draw it" and the same for the
        Chaos Gate (seen 2026-12-26): Windows Basic (Shop / Gate) and Windows+ (ShopPlus / GatePlus) both report
        drawing while Windows+ draws them (Windows Basic only reads them then). Windows Basic should say "reading for
        Windows+" (not drawing) then, or Window Control should not count two parts of one plugin.
        FIXED in Window Control 1.0.2 (2026-12-29, the second way; M22's first task card, the fix from the local
        helpers' bake-off): a clash only when two different mods draw a window, each mod named once. Offline test
        PASS (WindowControlTest, 2 new checks). To check in game: the Now card with Windows+ drawing the shops.
  - [x] Character select's faint logo: the game draws THE WORLD logo texture d1a0d81976b58fe6 there, grey (not
        07a96b822b7f00c6, which is the battle HUD's atlas). UI Suite draws the user's logo.png in grey at
        CharsLogoRect (296.65,328.7)-(497.15,475.9), tint (0.62,0.68,0.72,0.62), over the video. Seen in game
        2026-12-26: on the game's place exactly, sharper than the game's.
  - [ ] Confirm / Cancel boxes one under the other everywhere (Xero 2026-12-26: as the game's controls): Windows+
        Confirm (shops, Grunty, Mistral, gate, character select) stacked now; Windows Basic's were already. Seen in game at
        character select: Confirm over Cancel; Confirm walked up once and confirmed once.
  - [ ] Character select video (the user's videsso.mp4): built as TitleArt/chars-video.bin (240 frames,
        ping-pong); played behind character select round the character's box (510,281 to 903,906 at 1080p:
        name-relative (-148.5,-1.5) to (-7,+325.5)), fading in 0.4 s. It hides the game's faint logo (256x256
        07a96b822b7f00c6) until the user's upscaled one is drawn over it. Check in game. (256x64 3f2f8892033d18de / 660313b90acaa905 are the sword's "KEY OF THE TWILIGHT": kept.)
  - [ ] TitlePicture.Rect was wrong without Fragment Ultrawide (a 1440 x 1080 picture): the game's is 0.7924 of the
        height and 1.6775 times as wide (1434 x 854 from (243, 113) at 1920 x 1080). Fixed; the World menu's rows and
        help bar come back to the game's places with it; the login box's places converted. Seen in game: the World
        menu and its help bar on the game's, the frame on the picture's edges (top and bottom too), character select's
        card inside the picture. Login box: check.
  - [x] The World menu's glow words beside it (another function draws them): its six word textures swapped for empty
        ones while UI Suite draws the menu. Seen in game: gone.
- [ ] Character select: its windows take ImGui's focus when they come up (CharWindow), which keeps keys from the game
      while focused; may be why an Enter there is sometimes swallowed. Check, and make them passive to keys if so.
      CHECKED offline 2026-12-27: focus does NOT keep keys. The overlay blocks keys only on io.WantCaptureKeyboard
      (ChaosGate/overlay/src/overlay.cpp:1100, :517-521), which ImGui sets only for an active widget (a mouse
      button held on it), a modal, or keyboard nav (imgui.cpp:5855-5858); the overlay never sets NavEnableKeyboard
      (its ConfigFlags: overlay.cpp:554-556, 1055) and CharWindow has NoNav. UI Suite's own key filter
      (Plugin.cs:377-404) leaves Enter alone on character select (CardGuard is the menu pages', the walk takes only
      W / A / S / D). So the swallowed Enter isn't UI Suite's focus. Left to test in game: Enter sent right as a
      dialog opens (the game may still be fading it in) and Mod Tools' posted keys vs the game's own input read.
      The comment at Plugin.Chars.cs:413-414 ("while a UI Suite window has focus the overlay keeps the keys") is
      wrong the same way; fixed 2026-12-27 (comment only).
- [ ] Back arrow on every screen that returns to another (Windows Basic and Windows+): a click goes back one screen
      (one Escape / the game's back key per click), on every window down the chain, all the way back to the
      interaction plate (the NPC's / object's first window).
- [ ] Hot reloading for all of Xero's mods: rebuild and swap a mod's DLL in the running game (no restart) so tests
      are faster. Needs ChaosGate's plugin host to unload / reload a plugin (collectible AssemblyLoadContext, Dispose
      and re-init, code caves and live patches undone and redone, settings windows re-registered); check what the
      host offers today first. A dev feature (Mod Tools unlocked), off for players.
      2026-12-27: the host does it today: a changed DLL in data/plugins reloads the plugin ("reloading UiSuite: files
      changed", unload, load; seen twice). When the copy isn't noticed, Mod Tools' reload-request.txt makes it look
      (drive/reload.sh). Left: nothing for players; close this once a mod with code caves has been reloaded mid-screen.
- [ ] Title Bars at 1920 x 1080 without Fragment Ultrawide: the frame now fits a 4:3 picture (seen in game: on the
      picture's edges). Check the character select card, World menu and title Sharp text at that size too.
- [ ] Chat box: move it into Windows Basic (as a Windows Basic part), then a Windows+ chat box.
- [ ] Skill bar: move it into Windows Basic, then a Windows+ skill bar.
- [ ] Party card, as Custom HUD already draws it (its setting turns it on and off: watch it to learn what the game
      shows), in Windows Basic / Windows+.
      Xero 2026-12-27: UI Suite's own card from our own research (never decompile Custom HUD), with portraits.
      2026-12-27 20:30 (Cyote): the game's card = Epitaph.exe +0x789730, once per member (a ret at its start hides
      it all, portrait and buffs too); data from the HUD object StatusLayout/GameData.cs already reads (h+0x15A0
      members, h+0xE60 0xA8 records with name and portrait). Turn Custom HUD's party card off to test. Notes:
      game-notes "PARTY CARD FOUND".
      Found so far (details: .work/research/game-notes.md "party card research"): the stats record (HP, max HP, SP,
      max SP, level, EXP fill) in the client's heap; party portraits come with the server's party record; the PS2
      side keeps party data at fixed PS2 addresses. Still to find: a stable way to the record (its writer), the
      party list with each member's name and look bytes, and the hide of the game's card (HUD layout "status" group).
      Xero 2026-12-27 (F7 screenshot): the HUD Layout Editor already has the game's card as its "Party status" piece
      (HudEditor/Config.cs:151, HUD units 0,1608 to 1696,3584; red = a game HUD part, not hidden), and UI Suite is
      already in its replacers ("status": PartyHud, StatusLayout, UiSuite, Config.cs:100). So the place and the hide
      are known. Better data path than memory hunting: the card's numbers (482/482, 107/107, 24) are drawn in the
      game's font, as the town card's are: find the card's draw function and capture its texts and sprites the way
      Plugin.Town.cs does (texts captured, sprites recorded and skipped), portrait from Portraits.FromLook.
- [x] HUD Layout Editor (F7): two locks on each window. Lock place: the box can't be moved (drawn faded, no
      outline). Keep in game: a window clicked while the editor is open stays on screen and usable after F7 closes it.
      Xero 2026-12-27, what it means: a lock icon and a stand-in icon on each box. Stand-in: a faded card of the
      window, nothing to click in it, kept in the editor while the window isn't up, to place / size / edit it any
      time (windows that pop up are hard to catch); off = the card goes; the window comes up where it was set.
      BUILT and tested in game by Xero 2026-12-27 ("working well"): PieceSetting / PanelSetting.StandIn, PanelSetting.LastRect
      (its last unmoved rect and the screen size then), ghosts in Elements(), icons in DrawIcons (padlock open /
      shut, window card), icon clicks first in StartDrag, a Stand-in checkbox in the toolbar. To test: lock / unlock
      from the icon; stand-in of a pop-up (notifications) kept, moved while it's away, then where it comes up.
      Release as HUD Layout Editor 1.8.0 (Core Pack).
- [ ] Developer console (F1) under Proton: "Could not open Options / Could not draw options: Could not load Segoe UI:
      failed to read TrueType font file C:\windows\Fonts/segoeui.ttf: File not found (os error 2)", repeated. The
      prefix has no Segoe UI. ChaosGate's overlay already falls back to a Selawik stand-in; whatever draws Options
      doesn't. Find who loads it (client or ChaosGate), and fix it there or have the Companion install a stand-in
      font (licence permitting).
- [x] Mistral to check in game (built 2026-12-26): the inspector's description (catalog, else the game's line for
      the lit row), the window keeping one height down the list (room for two lines), row clicks (walk + confirm,
      stop at the game's Yes / No).
      Checked by Xero 2026-12-27 18:40: Windows+ exchange list good (the inspector shows the lit row's description).
- [ ] Mistral in Windows Basic (Xero 2026-12-27, seen by Claude at 18:49 with Windows+ off): there's no Windows Basic
      window for it. Talk / Shop / Identify: the game's blue panel shows, and the sharp copy of "Mistral / Talk / Shop
      / Identify" is drawn to the LEFT of the panel (x ~130-240 at 1280 wide, the panel from ~240), not in it. Shop:
      the game's EXCHANGE panels with the sharp copy (lined up). Wanted: Windows Basic's NPC window, as Grunty's
      (Plugin.Grunty.cs NpcPage / NpcActions): commands, the exchange list with its description, talk, Yes / No.
- [ ] Windows+ only: glass windows (Xero 2026-12-27). Tinted like the game's windows but clear, looking like glass,
      with less of a frosted look than the current panels (what's behind stays sharp and readable). A look in the
      Windows+ template (its plate settings), not Windows Basic's.

## Ideas
- Per-client-HUD-size rect sets for the HUD pieces (Coyote's note: built-in rects match only at HUD size 1.0; the looser
  rules cover status, prompts and minimap, not chat, which is the client's own log).

- [x] Character select's boxes behind the character (done 2026-12-26, seen in game). The client is a native rewrite,
      not an emulator; the PCSX2 GS dump of the original showed the same layers. Blue / grey gradient (0x60080808 or
      0x60C00808 top, 0x60808080 bottom) and its shadow (0x40202020): vertex colour immediates in +0x30CEE0, alpha
      bytes patched to 0 while the title art shows (Plugin.TitleArt.cs CharsBoxSites). The flat grey under them
      (0x80736E64, the model buffer's clear, as in the PS2 frame): a record in a command list built when character
      select first opens and read each time it opens; CharsViewBackground.cs finds it (sequence numbers and spacing
      vary per run) and clears its 4 alphas from the login on. The view is now see-through: the game's frame is
      black there. Open: the user may want the video behind the character instead of black.
- [x] Character select: the title video behind the character, drawn by the game under the model (Xero 2026-12-26).
      Done 2026-12-26 (seen in game at 1920 x 1080, clean start and after leaving and coming back): ChaosGate fork's
      TextureSwap.Update (local, never pushed; UI Suite finds it by reflection, else the video stays round the box).
      CharsBackdropFreeze.cs holds the parchment still: scroll records (3, 0x10, n / n+1: 0 to +1 and 0 to -1 over
      1000 frames, ends set to 0) and its brightness pulse (5, 0x0C, m after the fade table record, keys 0.5 / 0.65
      set to 1); every copy found is held. CharsVideoUnder.cs maps texels to the picture (512 x 448 units):
      u = 3.9954 X - 1.24, v = 811.93 - 3.6295 Y (wraps), measured with a gradient and matched to the video round the
      box to a quarter pixel (brightness within 1%). The quad held the texture twice each way, so tall models'
      heads (Bastion, Old Man) were cut by a covered band; fixed the same day: its UVs (511, 0), (0, 0), (511, 511),
      (0, 511) times 1/256, in the unpacked vertex list the game builds the vertices from (after the 0x1C colours
      list, 0x1D's header; at +0x261E5D0 this session; exe+0xB586F2 writes the vertices from it, exe+0xB580E1 fills
      the input list, scale 1/256 at exe+0x3560930) are set to 255, so one copy covers the whole 3D view, and the
      mapping halves. The model file's own copy elsewhere isn't read. Every card compared with vanilla at 1920 x 1080
      (Bastion, Doc., Old Man, Stabbity Anne, Granny, Unused): models whole, clipped at the same view edges as vanilla;
      video within a quarter pixel of the one round the box. Fragment Ultrawide still to check.
- [x] Character select's 3D view opened to the game's whole picture (Xero 2026-12-26, step 1 of the full-screen view).
      Done 2026-12-27 (seen in game at 1920 x 1080 and 1920 x 924, fresh start included): the character is drawn with
      its own HUD clip 1088, 824 to 1928, 2968 (HUD units span the window here; found by moving that clip alone with
      Mod Tools' hud-request "test"); the parchment with the picture's 512, 0 to 3584, 3584. ChaosGate fork (local):
      HUD clip overrides (hudlayout::SetClipOverrides, HudLayout.SetClipOverrides, API table hudClipsSet /
      hudClipsHits): a matched HUD scissor gets the given rect, the viewport stays the game's. UI Suite's
      CharsViewOpen sets box -> picture while the video is under the character. Every card compared with vanilla:
      same size and place, long weapons (Old Man's sword, Granny's banner, Bastion's axe) whole. The overlay no longer
      draws the video at character select (the game's parchment shows it over the whole picture). Sharpness: Title
      Bars' empty character select background at 4x (1024), so the texture is promoted to HD and the video's frames
      keep 1024 texels (they were shrunk to 256: effective ~350 columns, now ~1600). 2048 was tried: no sharper, twice
      the CPU. The parchment's lists are matched by shape (record numbers differ per session: 5 / 6, 0x1C / 0x1D).
      Next steps: free movement of the character in a small area (later), character creation like the other title
      screens. To redo on ChaosGate 0.8.44: the fork's TextureSwap.Update, clip overrides and the live-change log fix.
      Not the overlay's hole: every character model has its own shape and size, and the window can be any size, so
      the video must be in the game's own picture beneath the model, never cut round it. Leads: the 3D view is
      see-through now (CharsViewBackground); the game draws its backdrop textures before the model, so a game
      texture it already draws there (or the grey quad's record given a texture) could carry the video's frames,
      updated each frame (TextureSwap / the framework's streamed textures). Then UI Suite's video hole closes and
      the video covers the whole screen behind everything. Check with several models (races, sizes, weapons) and
      window sizes.
      Found 2026-12-26 (seen in game): the carrier is character select's grey parchment (256x256 exact
      aa19aae5a938b844, Title Bars' Background swaps it empty): with "Hide the background" off it shows in the
      character's box, under the model. Blocker: the public texture swap API can't change a swap's pixels; each
      Register copies the art, logs a line and counts toward a 64 MB limit (all swaps together), so 24 frames a second
      can't go through it (240 frames at 256x256 would be 60 MB, and blurry over the whole screen). Needs either an
      updatable swap in ChaosGate (core: a fork-only build wouldn't reach players unless the ChaosGate author takes
      it), or a still frame of the video under the model. Still to learn: how the parchment maps onto the screen
      (a test pattern as its swap art).
- [x] Hot reload (2026-12-26): ChaosGate's own reload works, but under Wine its folder watcher never sees files
      written from Linux. Mod Tools' reload-request.txt runs its rescan (drive/reload.sh after a build). Checked in
      game: Mod Tools and the HUD Layout Editor reload cleanly. Still to check per mod: UI Suite (code patches, texture
      swaps, caves), the others.
- [x] Virtual clicks on overlay windows (2026-12-26, seen in game: Xero's Mods' list and ChaosGate's SETTINGS):
      ChaosGate's overlay (local fork only, uncommitted, never pushed) keeps the place of mouse input posted with
      'CG' in wParam's high word for ImGui; real mouse movement or 3 s idle hands it back. Mod Tools tags its posts.
- [x] Game's F1 Options (2026-12-26, seen in game): OptionsWatch.cs counts calls of its window function (+0x40EBE0);
      the title art, videos and the character card step aside while it's drawn. Its tab names are short in the game
      itself ("Graphi.", "Interfa.", "Contr."): to compare with real Segoe UI on Windows.
- [x] "Black landscape after a UI Suite hot reload" (2026-12-26): not a bug. The new copy plays the World screen's
      intro again (sword falls, flash, then the video), so the picture is dark for a few seconds; it came back on its
      own. texswap handled the swaps correctly (live changes back to the game's pixels, then to the new ids; its 64
      swap log lines ran out after that). Could skip the intro on a reload (keep the intro's start time across
      reloads), not needed.
- [x] Xero's Mods reopens (minimised lost) when UI Suite hot-reloads: fixed by rebuilding the other mods with hub 2
      (2026-12-26, checked in game: stays minimised through two UI Suite reloads with the menu closed and pinned).
- [ ] Character creation (in progress 2026-12-27): bring it in line with the other title screens (title art, video,
      Windows Basic / Windows+ windows, stacked Confirm boxes, the same see-through 3D view as character select).
      Steps: CLASS (hexagons), CHARACTER EDIT (type, colour, height, width, Done), point allocation, name (no way
      back from the name: leave it with Alt+F4 when testing). Video: TitleArt/create-video.bin (Xero's cathedral,
      ffe.mp4), into character select's parchment texture; creation's quad and grey are in the unpacked vertex lists.
- [ ] Full scaling (Xero 2026-12-27): every element of every mod scales right at any window size, from the
      game's minimum 640 x 480 up to 4K, including ultrawide (21:9) and super-ultrawide (32:9): title art, videos,
      Title Bars frame, sharp text, Windows Basic / Windows+ windows, Confirm boxes, HUD layout, settings window.
      Check each screen at 640 x 480, 1280 x 720, 1920 x 1080, 2560 x 1080, 3440 x 1440, 5120 x 1440 and 3840 x 2160,
      with and without Fragment Ultrawide.
      Survey 2026-12-27 (script, .work/research/scaling-unscaled.txt): 69 lines in UI Suite's Plugin.*.cs and HUD Editor
      with a number not next to a scale; most are false hits (array indices, HUD / 512 x 448 units through U() / G(),
      roundings). Real ones: HUD Editor's boxes, labels and new lock icons (fixed px: tiny at 4K), its toolbar widths
      (180 / 160), Windows Basic's icon frame rounding (Plugin.Draw.cs:442). Windows+ / Modules not surveyed yet.
- [ ] Character creation: Windows Basic ("Windows B") and Windows+ plan (2026-12-27, from the name screen).
      The steps and their own strings (client 0.1.825a): CLASS (six hexagons, a description bar from a table),
      CHARACTER EDIT (TYPE A-H, COLOR six, HEIGHT T/A/S, WIDTH B/N/S, Done; a feather cursor, arrows only, the mouse
      isn't read), point allocation (Points, P./M. Atk Def Acc Eva, Done / Cancel), name ("NAME", the name field with
      a blinking caret, "16 English Char Limit", INFO; then "Character name:", "Is this okay?" OK / Cancel and
      "Create this character." Yes / Cancel; the on-screen keyboard xskeybo0 is the login's, already sharp).
      Windows Basic (the game's own screens, made sharp and lined up):
      - [x] Sharp text on CLASS (description bar), point allocation and the name hint (game's 4:3 space).
      - [x] Panels over the game's for every step (2026-12-27, verified at 1920x1080 and 3440x1440: CLASS < > Choose,
            look, points + / - / Cancel, name panel with our caret; no name typed).
      - [ ] Name field: the typed name sharp in the field, and our own caret after it (the game puts its caret by its
            fixed-width font, which the HD font isn't: hide the game's caret sprite, draw ours at the sharp text's end,
            blinking at the game's rate, about 0.6 s). Never logged (the window keeps no texts).
      - [ ] "Is this okay?" / "Create this character." boxes: sharp, their two choices stacked (Confirm boxes rule).
            Both hosts leave these to the game for now (2026-12-27): their cursor (OK / Cancel, Yes / Cancel) isn't
            read yet; find it (as CLASS's +0xB08) before drawing clickable choices.
      - [ ] CHARACTER EDIT labels (TYPE, COLOR, HEIGHT, WIDTH, Done) are sprites, not text: leave them.
      - [x] Model spin with A / D on CHARACTER EDIT and point allocation (the entry below; buttons checked in game).
      Windows+ (UI Suite's own windows, mouse and keys, as TitleFlows does for login / World / character select):
      - [ ] One "Create a character" window with the steps as tabs (Class, Look, Points, Name), the current one lit;
            going back a tab is Escape (the game's own back), forward only by its Done (no skipping steps).
      - [x] One window per step, opaque over the game's panel, fitted above the 4:3 picture's bottom (built
            2026-12-27; verified look Height / Width / Type, Done, points + + -, Done, the name panel). Tabs not built.
      - [ ] Class: six buttons (name + description), click = the game's cursor walk to it, double click / Enter = pick.
            (2026-12-27: a 3 x 2 grid of the six, verified in game. Open: the first click of a round was lost twice.)
      - [x] Look: rows TYPE / COLOR / HEIGHT / WIDTH as button rows (each a walk of the feather cursor: Down to the
            row, Left / Right to the choice), Done at the bottom. (Proofread 2026-12-27: the turn buttons and A / D
            were NOT built; no turn code exists. They come with the model turn entry below.)
      - [x] Points: each stat a row with - / + (walk to the row, Left / Right), Points left shown, Done / Cancel.
      - [ ] Name: a text box (typed into the game's field as key presses, 16 ASCII characters, the game's own check),
            OK / Back; then the two questions stacked (Confirm boxes rule). Testing: never type a name or confirm the
            create; leave the name step with Alt+F4.
      - [ ] Every click shown and checked against the game's cursor (as character select's flows), and a step that
            doesn't respond stops the flow (ask the user, as the driving rules say).
- [x] Character edit (Xero 2026-12-27): turn the character model round (spin horizontally) with A and D. Plus
      Windows Basic ("Windows B") and Windows+ buttons on that screen. BUILT 2026-12-27 (ModelTurn.cs, Plugin.Create
      TurnModel, Config.CreateTurn): A / D checked in game on both steps (turns, game's Left / Right kept from it,
      points unchanged, both sites back to 0 on CLASS). The < Turn / Turn > buttons checked in game too
      (2026-12-27 14:21, Windows Basic on CE1: two clicks = a quarter turn, both taken). Key-up now reaches the game.
      Research 2026-12-27 (game-notes): no turn key in the game (Q / E / J / L do nothing). FOUND (from the PS2 study):
      the model placement 0x14031DC30 takes a base turn (float radians, 5th argument). CHARACTER EDIT passes 0 at
      0x1402F3716 (`C7 44 24 20` + imm32), point allocation its own 0 at 0x140306A96; both byte patterns unique in
      the exe, both proven in game (pi/2 = profile, pi = back). Plan: one 8-byte patch per site to a cave that loads
      the turn from a slot UI Suite writes each frame (rax is free there), signature-checked, undone on Dispose;
      A / D turn while on either step, Windows Basic / Windows+ turn buttons, turn reset on leaving creation.
- [ ] Character select walking (Xero 2026-12-27), gated: not past the picture's west / south border, not onto the
      first stair step, not into THE WORLD logo. FOUND 2026-12-27 (game-notes): character select places its model
      itself every frame (0x14030CEE0; turn from the table 0x14346E890 at 0x14030D8F2, position from the per-class
      table 0x143470AC0 into xmm11 / xmm12, sin / cos at 0x14030D975 / D980); turn proven by poking the table.
      Next: one 5-byte call hook at 0x14030D980 adding UI Suite's turn and x / y / z offsets; then measure the
      limits (which axis is "west" / "south", the stair's edge) and the walk keys (W / S, A / D as in town).
- [ ] Seen in game 2026-12-26: empty slots (card, video over the whole picture), Mod Tools window state kept
      (window.txt). Still to see: Xero's Mods "Keep on screen" and its state after a restart, Window Control's
      Shops / Chaos Gate warning gone, F1 Options with the Selawik stand-in, Mistral.
