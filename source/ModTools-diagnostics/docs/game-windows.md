# The game's own windows (research notes)

Reference for replacing the game's interface with UI Suite. Client **0.1.825a** (Re-Fragment, `Epitaph.exe`, image
base `0x140000000`, `.text` at RVA `0x1000`). Addresses are RVAs (`+0x...` = image base + offset). Found by static
analysis (scripts in `tests/research/`) and checked live with Mod Tools' "Game screens and popups" text sampling.
Mod Tools' **Developer → Game windows** card holds the same catalog (`ModTools/GameWindows.cs`) and can hide any of
these windows in game, to see which is which.

## How the game draws a window

Every window is one function the HUD calls each frame from a dispatcher. Hiding that call hides the window; the
game's state, cursor and keys are mostly handled elsewhere (the list screens, shop and help box keep working with
their drawing skipped).

| Building block | Address | Notes |
|---|---|---|
| Panel piece | `+0x7EC800` | A window's frame is three calls (top, middle, bottom): `lea rcx,[rbp+d]; lea r9,[rbp+d]; mov edx,1/3/2; xor/mov r8d; call`. Called 209 times from about 40 functions. |
| Cursor bar | `+0x7E46F0` | The lit row of a list. Its 6th argument (`[rsp+0x28]` at the call) is the cursor index in the two-entry list. |
| Text helper | `+0x703D60` | Draws one text at x, y (xmm args) with a colour; calls the text function from `+0x703E87`. Lists call it in a loop. |
| Text function | found by `SigText` (ScreenHook) | Every menu text goes through it: draw list, font, layout (x `+0x38`, y `+0x40`, scale `+0x48`, colour `+0x4C`), text pointer and length as the 6th and 7th arguments. UI Suite's text cave captures and samples here. |
| Text window draw | `+0x5FD8A0` | The game's "text windows" (title and three lines). Each is laid out first (`movabs r9,0x8080808080808080; mov r8d,2; call layout`), then drawn by this. |
| Message window open | `+0x5FCCA0` | Opens a text window with up to four strings (`{ptr,len}` x4), sets kind `+0x8A`, state `+0x84`/`+0x86`, timer `+0x98`. |

**Text window layout** (0xA0 bytes, in the HUD state): `+0x00` title (Rust String: cap, ptr, len), `+0x18`,
`+0x30`, `+0x48` lines, `+0x68` line widths (u16 x4), `+0x84`/`+0x86` state, `+0x8A` kind, `+0x92` fade
(0..0x80), `+0x98` timer.

**Dispatchers** (the HUD's per-frame callers): `+0x6D2D00` (74 functions) and `+0x377B00` (65) call almost every
in-game window; `+0x6A5A60` (102) draws the field HUD and the message bar; `+0x3B3150` the Chaos Gate; `+0x6E75F0`
the Treasure Dungeon / Grunty windows.

## In-game windows

| Window | Draw function | Pieces (panel / bar / helper / text window calls) | Identified by | UI Suite |
|---|---|---|---|---|
| Menu (M) and its sub-menus | MenuHook (signature) | | | Replaced |
| Skills, Items, Key Items, Discard, Status, Equipment | `+0x6BAB90` | 15 / 3 / 18 / 0 | "Select a button Combination", "Loading status... Level:" | Replaced |
| Shop and storage | `+0x6F6380` | 9 / 4 / 12 / 1 | "Buy", "Sell", "Sell junk items", "How many will you..." | Replaced (list, choices, dialog) |
| Talk box (NPC) | `+0x6FA730` (capture) | | | Replaced |
| Equipment comparison | `+0x695C10` | 3 / 1 / 4 / 0 | "Equipment:", "Equipped"; called by the shop and `+0x6F0960` | Game's |
| Trade | `+0x6E8840` | 9 / 2 / 2 / 1 | "Trade OK", "Offer OK", "Revise Offer"; text window `+0x1D8` | Game's |
| Unnamed (storage or player interaction?) | `+0x6F0960` | 9 / 1 / 2 / 1 | text window `+0x18C0`; calls the comparison | Game's |
| **Chaos Gate menu, area server warp, Investigate, statues** | `+0x6851F0` | 15 / 4 / 5 / 1 | title "Chaos Gate" (`lea` at `+0x688C88`), "Warp to Mac Anu.", "Area Server", "OK", "Cancel", "Remove", `idol.rs`. Called by the dispatchers `+0x377B00`, `+0x6D2D00`; ends with `pop rbp; jmp +0x689ED0` | UI Suite's windows (sprites recorded and skipped, see below); off: texts sharp over the game's panels |
| **Chaos Gate word screen and STATUS** | `+0x689ED0` | 18 / 1 / 7 / 0 | "WORD", "STATUS", "Part A/B/C", "Area Info", "Battle Level:", "Element:". Never called: reached by tail jumps from the gate (`+0x685C51`) and the menu screen draw (`+0x6BB044`). Reads its mode from HUD state `+0x5384` (9 = word entry) | UI Suite's windows (inside the gate's capture) |
| OK / Cancel (two entries) | `+0x6CC990` | 3 / 1 / 1 / 0 | loop `cmp r13, 2`; cursor = 4th argument (r9) | Replaced (choices) |
| Two-choice list | `+0x6CF7B0` | 3 / 1 / 1 / 0 | same build; called by `+0x6A5A60`, `+0x6F0420` | Game's |
| Discard quantity | `+0x6810F0` | 6 / 1 / 2 / 0 | "Discard", "Choose how many to discard." | Game's (its help text is UI Suite's help box) |
| Equipment hint | `+0x692600` | 3 / 0 / 1 / 1 | "button: view status.", "Attack power." | Hidden on Equipment |
| Notification | `+0x6A10D0` | 3 / 0 / 3 / 0 | "NOTIFICATION", "No recent items." | Game's |
| Social, Member Address, card | `+0x6D6840` | 6 / 4 / 1 / 0 | "About me:", "Member Address:", "Change group" | Replaced (pages) |
| Treasure Dungeon exchange | `+0x7D3380` | 9 / 3 / 11 / 1 | "EXCHANGE", "Item", "Quantity", "Required"; text window `+0x1B0` | Game's |
| Hungry Grunty | `+0x7D8840` | 3 / 1 / 2 / 1 | "Yes", "No", "Feed", "Please select a quantity of 10 Gruntyfeed" | Game's |
| Treasure maps list | `+0x7DB3B0` | 3 / 1 / 1 / 0 | "No revealed Treasure Maps." | Game's |
| Treasure map | `+0x7DE380` | 6 / 0 / 14 / 0 | "Part A/B/C", "Check Map" | Game's |
| Unnamed | `+0x67F540`, `+0x698A30`, `+0x7DBE50`, `+0x693640` | | no strings; find them with Game windows | Game's |

The menu items' strings ("Random WordNew KeywordWord ListWarp HistorySwitch ServerChaos Gate: Investigate", then
"Warp to this server?") are packed at `0x14356EF08`; the item names are not referenced by any `lea` (built from a base
and lengths), only the title is. `+0x689D90` (called by `+0x3B3150`) is a small helper that resets state, not a window.

**Panel geometry**: the panel piece (`+0x7EC800`, `rcx` = a layout object, `edx` = part 1 top / 3 middle / 2 bottom,
`r9` = 5 tile bytes, 5th argument = 5) writes the layout's x, y, w, h floats at `+0x28`, `+0x2C`, `+0x30`, `+0x34` for each tile
and calls the sprite push (`+0x76F9C0`) with it, which adds `+0x30` to `+0x28` after each tile. The gate's first panel
starts at (39, 32) with 14 x 16 tiles (constants at `0x14356D9B0`, `0x14346E450`). A recording of those rects at the
sprite push would give every panel's real outline (for redrawing the game's windows in UI Suite's own panels).

## Chaos Gate sprites (UI Suite 2.5.0, 2026-12-25)

Recorded with Mod Tools' "Chaos Gate sprites" (Developer page), which records every call of the sprite push
(`+0x76F9C0`) made inside the gate's capture: the draw list's state from `+0x18` (x, y, w, h as floats at state
`+0x10..+0x1C`, alpha byte at `+0x44`, tint rgb at `+0x57..+0x59`), the 24 bytes at r8, dl, r9b.

- The gate draws in a 512 x 448 space shown on the 4:3 picture in the middle: x' = centre + (x - 256) * H*4/3/512,
  y' = y * H/448. Its texts use the same space (UI Suite's HUD mapping, x * W/512, put them left of their panels).
- Panels: nine pieces of one image, dl 1..9 (2 6 3 / 8 1 9 / 4 7 5). Cursor bar: dl 0, 1, 2, 20 high, one row
  (its text at bar y + 1). Pointer (feather): dl 0x0A, 20 x 20, six of them (its trail). Warp History's scroll bar:
  8 wide, track dl 3 4 5, thumb dl 0 1 2.
- STATUS plate: dl 0x1A, its letters (A = 0, space 0x26), dl 0x1B; each 10 wide, 9 on from the last.
- STATUS columns: eight pieces (dl 0..7, no middle), 42 wide, at x 336 / 380 / 424, y 148..348. Rows: the labels
  at x 220, y 160 + 20 n; a gem's place is (column x + 21, label y + 8).
- A gem the game shows is two sprites at its place: the stone (16 x 12, dl 0, alpha 0x70, offset -w/2, -h/2) and its
  glow (dl 1, alpha 0x40, pulsing size) tinted red `80 18 14`, green `10 80 10` or blue `30 50 80`. A spot with no
  gem draws nothing.
- "Lv." and the level ("15") are strings of the sprite font: r8 = { length, pointer to the characters, length },
  12 wide a character. Element icon: one sprite (14 x 16, dl = the element).
- Skipping a push (UI Suite's own windows) keeps the game's pen where it was: the pieces after the first of a row,
  the plate's letters and the second string report the row's first x (widths and rows' y stay right).
- The rank marks in Warp History and on the word screen are Shift-JIS texts (`83 A2` = Δ, the Greek capitals
  `83 9F..83 B6`).
- The description box under the word screen ("Δ word word word" / "Warp to this server?") is the description
  window (`+0x2BC8`) drawn by the shared window draw `+0x5FD8A0` from the gate's own code: from the draw function
  (return `+0x686EFE`) and from the state code that builds the question (return `+0x68D3BF`; it copies
  " Warp to this server?" from `.rdata` with movups). UI Suite skips both while it draws the gate.
- The menu's "Chaos Gate" name tab is not in the capture: it is the gate's card, its own function (`+0x688AE0`, 0.1.825a),
  which both callers of the gate (`+0x37888C`, `+0x6D5979`) call just before `cmp word [rdi+0x51C0], 0` (the menu open?)
  and the gate. Closed, it draws "Chaos Gate" + ": Investigate" (lea of the text at `+0x688C8B`, title helper
  `+0x703D60`); open, the name alone as a tab. UI Suite captures it while it draws the gate (cave `menugatecard2`: texts kept, sprites skipped):
  "Chaos Gate" at (60, 102), ": Investigate" at (59, 126) in the HUD's units (x from the left, 448 high).
- Town player card and menu (Receive Card / Party Invite / Inspect / Trade, ": Interact"): one function, `+0x6EF0F0`
  (found from its lea of ": Interact", which only it loads; "Inspect" / "Trade" are loaded by the menu's key code
  `+0x6EED9E` too). Arguments rcx (HUD state), rdx, r8; its result al is read by its callers (`+0x3783F5`,
  `+0x6D5458`: they stop when it drew the card), so a hook must keep rax. It calls the target box `+0x7F5540`.
  UI Suite captures it (cave `menutown3`: texts kept and copied to their own buffer "UiMenu.TownTexts.v1" when it
  ends, since the sharp text and help box captures later in the frame reuse the shared text area; sprites recorded
  and skipped). One frame of it (town-sprites, a card with no menu): texts name at (60, 101), ": Interact" at
  (59, 168) in the HUD's units (as the gate's card); sprites in the game's 512 x 448 over a 4:3 box at the picture's
  left (x / 512 of 4/3 the height, y / 448; measured against the game's card): the key glyph 20 x 20 at (47, 176)
  (anchor -10, -10), the name tab six pieces (dl 0..5, widths 16 56 16 16 42 16) at (35, 96) 24 high, the HP and
  SP frames (white, with their labels) 84 x 16 at (59, 120) and (59, 142), their fills 56 x 8 at (85, 124) and
  (85, 146) tinted 308050 / 305080 (full at the frame's right less 2), and the numbers as sprite-font strings
  ("137", "/", "137") 10 x 12 under each frame at (65, 132) and (75, 154).
  With its menu open (Z next to the player; X / Escape backs out) ": Interact" goes and the menu is drawn over the
  card: a nine-piece panel (dl 1..9) at (39, 129) to (193, 257), its lit row a three-piece bar (16 + 112 + 16) 20 high
  at x 45 over the cursor's entry, a small sparkle trail (dl 0x0A, 20 x 20) near (24, 152), and the entries' texts at
  x 53, y 169 / 189 / 209 / 229 ("Send Card", "Party Invite", "Inspect", "Trade"; a greyed one in 0x484848, which the
  cursor skips).

### Custom HUD's game windows (PartyHud 0.18.1, read from its strings)

Its "Hide game target windows" switch takes these over by signature (match in 0.1.825a): target window
`+0x7F5390` (`partyhud-targetwindow`), its body `+0x7F5540`, the talk card `+0x6FA730`, the gate card `+0x688AE0`
(`partyhud-gatecard`), the target cursor `+0x7F7840`, the Interact text `+0x6EF5C9` and glyph `+0x6EF5A5`, and the town
player card's menu (`partyhud-cardmenu-*`: text `+0x6EFA26`, cursor `+0x6EFA5F`, body `+0x6EFA81`, frame `+0x6EFB3D`).
Its names for them: target window, town player card, shop and NPC prompts, Chaos Gate prompt, Interact button, Interact
text, target cursor, Chaos Gate menu, town player menu. With it on, UI Suite's hooks of the same functions find them
changed and leave them.

## Sharp game text (UI Suite 2.5.0)

Windows UI Suite leaves to the game but redraws the texts of, sharp, over the game's own panels. Each is found by a
string only its function points at (`lea`), so a new client finds it again or not at all; the stack arguments are what
the cave copies when it calls the function (counted from the reads above the function's frame).

| Window | Function | Key string | Stack args | Placement |
|---|---|---|---|---|
| Discard quantity | `+0x6810F0` | "Choose how many to d" | 0 | HUD |
| Trade | `+0x6E8840` | "Trade OKOffer OKRevi" | 0 | HUD |
| Treasure Dungeon exchange | `+0x7D3380` | "Exchange:ItemQuantit" | 0 | HUD |
| Hungry Grunty | `+0x7D8840` | "KEY ITEMSHUNGRY GRUN" | 0 | HUD |
| Treasure maps list | `+0x7DB3B0` | "No revealed Treasure" | 0 | HUD |
| Treasure map | `+0x7DE380` | "Element:EarthWaterFi" | 2 | HUD |
| Notification | `+0x6A10D0` | "No recent items." | 0 | HUD |
| Target box | `+0x7F5540` | "Physical Tol.Magic T" | 1 | HUD |
| Login | `+0x7A93F0` | "Username:Password:Ne" | 3 | title picture |
| On-screen keyboard | `+0x7AAEE0` | "OKCancelxskeybo0TEX_" | 0 | title picture |
| Character creation | `+0x2FFF30` | "Character name:Is th" | 0 | title picture |
| Point allocation | `+0x306560` | "PointsP. Atk   Def  " | 0 | title picture |

Left out: `+0x6CF7B0` (6 stack arguments) and `+0x698A30` (8), `+0x693640` (its start can't be hooked), and the unnamed
windows (no string of their own to find them by). The cave moves each window's captured texts out of the shared
capture area into a buffer of its own (AppDomain `UiMenu.Sharp`) and puts the shared count back, so a shop or screen
captured in the same frame keeps its texts.

## HUD pieces

| Piece | Function | Notes |
|---|---|---|
| Target box: name, HP / SP, "A : Interact" / "Investigate", monster info | `+0x7F5540` | Party HUD hooks it (`partyhud-targetbody`). Texts sampled from `+0x7F626E`. Called by `+0x6EF0F0`, `+0x7F5390`. |
| Player name tags | `+0x787C30` | "[GM]", "[Mod]", "[ADM]"; texts from `+0x7886FB`. |
| Minimap name ("Default Map") | `+0x104D010` | texts from `+0x104D25A`. |

## Text windows (calls of `+0x5FD8A0`)

| Window | Call | Window offset | UI Suite |
|---|---|---|---|
| Help box (descriptions, "How many will you buy?") | `+0x6D1EBA` (return `+0x6D1EBF`) | HUD state `+0x2BC8` | Replaced |
| Message bar ("Can't use this skill in town.", "Return to Town.", trap messages) | `+0x6B130D` (return `+0x6B1312`) in `+0x6B0CB0` | HUD state `+0x2C68` (help box + 0xA0) | Popup |
| NPC dialog in shops | `+0x6F8AD7` (return `+0x6F8ADC`) | shop state `+0x240` | Replaced |
| Trade | `+0x6EA401` | `+0x1D8` | Game's |
| `+0x6F0960`'s | `+0x6F226C` | `+0x18C0` | Game's |
| Treasure exchange | `+0x7D5661` | `+0x1B0` | Game's |

The messages are Rust string slices packed without terminators in `.rdata` (e.g. "Can't use this skill in
town.Not enough SP!This item can't be used in town..." at `0x1435718C8`); code loads them with SSE moves or
`lea` + a length, so search for any rip-relative reference (`riprefs.py`), not only `lea`.

## Title screen and others

| Window | Function |
|---|---|
| Character select (the card, Start / Delete, INFO questions) | `+0x30CEE0`: 3 stack arguments (reads the 7th); every text through the helper `+0x3091D0` (text return `+0x3092F8`); formats `"\xC0\x17: Start this character?"` (`lea` at `+0x310D51`) |
| Character select's lists (CHOICE tag, panel, cursor bar) | `+0x30A2B0`: called twice by character select (`xor r8d,r8d` for Start / Delete with shown flag state `+0x11FA`, `mov r8b,1` for the question's with `+0x11F9`); cursor `r9b`, shown = 5th argument; the entries' texts are the caller's |
| Title menu (LOBBY / GUILD / BBS / RANKING / QUIT, "Join a Lobby") | not text: drawn from images (nothing sampled); cursor not in .data or the blocks it points at (Mod Tools' title cursor finder, 2026-12-25: 0 candidates; 40+ bytes at `+0x3C9B020..` are 0 only while it shows), whole-memory search (2026-12-25, 9 snapshots, all 5 entries): one int equal to the entry (0 LOBBY .. 4 QUIT) at heap 0x2485240, pointed at by the qword at `exe+0x3CEE548` with its top bit set (`0x8000000002485240`; mask it off), confirmed in a second session (cursor then at heap 0x22C1590, the same two .data qwords: `exe+0x3CEE548` points at it, `exe+0x3CEE540` at 0x22C0051, both with the top bit set); its scene is `titleo.cmp` in `DATA.BIN` (`xdt` objects, textures `TEX_xgtmen00..04`, `TEX_xgtwin00`, not in any texture pack Mod Tools' finder reads) | **Found 2026-12-25 with Mod Tools' write watch:** the menu is one function, `+0x657560` (rdx = the menu's object), which moves the cursor `(cursor + step) mod 5` and stores it as a qword at `[obj+0x920]` (`mov [rdi+0x920], rcx` at `+0x657964`). UI Suite hooks it ("menuworld1", signature: the mod-5 sequence) and draws its own menu; the heap-pointer search's earlier `exe+0x3CEE548` was a false match (signed compare). Its pictures aren't drawn by the calls inside it: hiding calls 3 and 4 of `+0x61EAA0` and call 1 of `+0xC17D40` changed nothing; hiding call 1 of `+0x6523E0` (`+0x657BAA`) closes the game at once (don't); holding back the sprite push (UI Suite's sprites flag) doesn't hide them either. Next: the title scene's picture objects (titleo.cmp, `xdt`).
| Title menu's GUILD (character pick, GUILD: Guild Roster / Create Guild, the guild list "All", a guild's list, the guild page MAIN INFO / EMBLEM / COMMENT with "Y Guild Application") | guild list `+0x772000` ("Select from the list of Guilds." `lea` at `+0x773547`, "Choose a guild to view." at `+0x77341A`); guild page `+0x70C3B0` ("Guild Application" at `+0x70CA34`); the menu entries come from a string table (no direct `lea`). None of their texts reaches UI Suite's text hook (0 sampled, 2026-12-23) |
| Title menu's BBS (character pick, Board Select: General ... Trading, a board's TOP COMMAND: Thread list / New Thread, the thread list, a thread: posts list and the post with its portrait) | board select `+0x75B810` ("Board Select" at `+0x75BCA6`, "Select a board." at `+0x75C1F7`); "Thread list", "New Thread", "Select thread to view." from tables. Not sampled by UI Suite's text hook |
| Title menu's RANKING (Level, Treasures, Hours Played, Portals Opened, All Field / Dungeon Portals, Chests Opened, Treasure Dungeons, Bosses Slain; a ranking "Level - All" with LB / RB and 9 rows "1位 name Lv 99") | not found yet; not sampled by UI Suite's text hook |
| Character creation (name, class) | `+0x2FFF30` |
| Point allocation | `+0x306560` |
| Login, password reset | `+0x7A93F0` |
| On-screen keyboard | `+0x7AAEE0` |
| Guild main info / setup / emblem edit / confirm | `+0x718D60`, `+0x738340`, `+0x72F9B0`, `+0x73AE30` |
| Yes / No "Discard changes. Are you sure?" | `+0x742670` |
| Player card / PLAYER INFO | `+0x773750`, `+0x7BC9A0` |

### Title menu screens' texts (recorded 2026-12-23)

- **BBS** draws every text through `+0x7667B0` (called only by `+0x75B810` x21 and `+0x756ED0` x8): `rcx` a context,
  `rdx` a layout, `r8` flags, `r9` the text, `[rsp+0x20]` its length (not NUL-ended: "GeneralQuestionsRumors..." is one
  run in .rdata), `[rsp+0x28]` x and `[rsp+0x30]` y as floats (Board Select: x 84, y 20; the help line: x 28, y 348).
  Call sites seen: title `+0x75BE51`, help line `+0x75C143`, character name `+0x75D5FF`, thread rows `+0x75E620` /
  `+0x75E6E8`, the post's author and time `+0x757263` / `+0x757C7F`, the post body `+0x7582E9`. Menu rows
  ("TOP COMMAND", "Thread list", "New Thread") go through `+0x755C40` (`+0x75BF87`).
- **GUILD** and **RANKING** never call `+0x7667B0`. The guild list `+0x772000` only copies its message table in
  (`+0x7736FB` -> memcpy `+0xC0EBC0`); the guild page `+0x70C3B0` calls `+0x5FB360` itself.
- **`+0x5FB360`** is called once by each of 16 text routines: `+0x61E230`, `+0x61E450` (UI Suite's text function),
  `+0x707C30`, `+0x70C3B0`, `+0x718D60`, `+0x7287B0`, `+0x72DC80`, `+0x72F9B0`, `+0x741FE0`, `+0x7667B0`, `+0x76FBF0`,
  `+0x786C70`, `+0x7876E0`, `+0x7A8020`, `+0x7AAEE0`, `+0x7BF670`; each also calls `+0x74C720` and `+0x6049D0` once.
  It gets `rcx` an output, `rdx` a layout (reads `+0x10`, `+0x18`), `r8d` a font value, `r9` an array of 32-bit values
  (`[r9+8]` data, `[r9+0x10]` count) made from the text by `+0x5FA990` (glyphs or code points: to be read off with Mod
  Tools' glyph recorder). Its start (`push rbp; push r15; push r14; push r13`) takes a 5-byte jump.
- ChaosGate allows **128 live code patches** across all plugins (`kMaxPatches`, overlay `codewrite.cpp`); a patch per
  call site runs out fast (91 of 190 went in), so hook a shared function's start instead.

## Method

1. `windows.py`: every function (call targets after int3 padding) that calls the panel piece, with its counts, its
   callers and its strings (rip-relative `lea` into `.rdata`). Strings and the game's own Rust source paths
   (`client\interface\src\UI\idol.rs`) name most windows.
2. Mod Tools' "Game screens and popups": the texts the game draws, by the return address of the text call; a
   text from `+0x703E87` is the text helper (the window is its caller).
3. Mod Tools' Game windows: hide one to see which window it is; `checkcat.py` checks the catalog against a new client.

### Every text through +0x5FA990 (Mod Tools "Record every text", 2026-12-23)

`+0x5FA990` turns an ASCII text into glyphs (r9 = text, first stack argument = length, rdx = the text layout:
x +0x38, y +0x40, scale +0x48, colour +0x4C, in the game's 640x448-style screen units). One hook there reads, as plain
text with its place: the BBS (boards, thread rows: author / ID / title / date, the post header and every body line,
the help line), RANKING (category names, every row "Name<spaces>score" from `+0x7BF670` called by `+0x7BD0AD`, the
title from `+0x7BCCC6`), the guild roster tabs ("All", "Staff" via the menu-row routine `+0x76FBF0`), the guild page
title ("Guild Application", `+0x70CA4A`) and its COMMENT lines (`+0x70CB11`).
Not through it: the guild page's MAIN INFO block (class counts, Guild Assets, GP, coins); that is drawn another way
(still to find). Each text is drawn several times per frame by different callers (`+0xA5D324`, `+0xBC0F85`: shadow
and fade passes, colour alpha 0x80 / 0x64 / 0x00); the first caller below `+0x61326E` names the field.
Log extract of the run: `.work/texts-log.txt` (292 distinct texts).
