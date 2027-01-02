# Changelog

## 2.6.3 (2027-01-01)

- Built on **Simple-ModLink** (`source/Shared/ModLink`, docs/ModLink.md). Its hooks at the game's calls go through the
  shared hooker and are published in the hook list (`ModLink.Hooks.v1`), for Mod Tools and other modders. A function
  another Xero mod already hooks is left alone, with both mods named in the log, instead of failing silently.

## 2.6.2 (2027-01-01)

- **Windows+ is open to every player**: no developer key needed any more. It still needs the Core Pack.
- **RANKING in UI Suite's windows**: Windows Basic (*Draw RANKING*, on) and Windows+ (its RANKING card, off by default).
  You get the nine categories with the game's cursor (click one to open it), then its Top 100 with each place, name and
  score. The game's boxes are hidden meanwhile, and the keys work as always.
- **GUILD** plays a video on every page (the new GUILD video pack, or RANKING's) instead of a black screen. BBS and
  GUILD have video packs of their own (`packs/UiSuite`).
- **Character select on client 0.1.825a_1**: the gradient box behind your character is gone. With Core Pack 1.8.0 the
  video plays under your character again; on stock ChaosGate the character keeps the game's grey box.
- The skill bar's shortcut picker works on client 0.1.825a_1 and frees the mouse while it's open.
- The town player card works next to Flash Mail.
- Chaos Gate servers above your level are greyed out, as in the game. Windows+' gate screens no longer add a Back row
  the keyboard can't reach.

## 2.6.1 (2027-01-01)

- **Works next to other mods that change the same menus** (Gear Specific Shortcuts, Word List Notes, Trade Tabs, Chaos
  KBM). UI Suite now hooks the game's calls to the menu screens, the gate list and the command lists, not the start of
  those functions, so the other mods find them as the game has them and both work.
- Tells other mods when one of the game's menus is up (`XeroMods.GameMenu`), for Mouse Look.

## 2.6.0 (2027-01-01)

- Works with the Epitaph update v0.1.825a_1 (and still the client before it): the World screen's menu and the personal
  menu (M) are found again (the game's code keeps its menu state in another register now); the game's window panels
  can be hidden again, so Windows Basic / Windows+ shops, Hungry Grunty and Mistral are UI Suite's again; Mistral's step
  is found; the Options window (F1) is found by its "Reset defaults" text instead of a fixed place (title art steps
  aside again); the login box's password row is kept out of the sharp text in the new client's layout too (each layout
  is checked whole first; an unknown client still leaves the login box the game's). The sharp text status no longer
  blames ChaosGate's live patches when it's the login box's layout that's unknown.
- Windows+ item descriptions (shops, Hungry Grunty, Mistral) without the game's colour codes ("#YPhysical
  Accuracy#W" showed as typed).
- Town player card (another player targeted): no more flicker. It was drawn only on frames with a new copy of the
  game's card, so when UI Suite drew more often than the game it went missing in between; it now keeps the last copy
  for a quarter second.
- Windows+ shop: an item's description shows once on Buy and Sell (the game's description box was shown under the
  inspector's as well); Character Edit offers types A to J as the game (it stopped at H). (Found by Coyote.)
- Party card: laid out as the game's, members side by side along the bottom left (it sat over the chat box and the
  skill bar); it and the gate / NPC prompt step aside while the game's Options window (F1) is open (the prompt sat over
  it). (Found by Coyote.)
- The UI Suite 2.5.0 zip carries its title art and font licence again (a rebuild had left them out: the World menu lost
  its art and video). (Found by Coyote.)
- Party card (testing, off by default; Windows Basic > "Party card in UI Suite's look"): the game's party card is left
  out and UI Suite draws one from the party the game keeps (each member's name, HP and SP gauges with numbers; yours out
  of a party), only while the game shows its card; moved or hidden in the HUD Layout Editor ("Party card"). Level, EXP
  and portraits come later. (The game's card function and the idea from Cyote.)
- Mistral in Windows Basic: with Windows+ off, its Talk / Shop / Identify, talk and exchange list (with the lit
  exchange's description) are Windows Basic's windows, as Hungry Grunty's; the setting is now "Mistral as a shop".
- Hungry Grunty and Mistral in Windows Basic: the game's text box no longer flashes for a frame when their next words
  start (Feed's words before the list, Talk again); its skip stays armed on their own steps.
- The template editors (Windows+ and Windows Basic): "New from this" and "Rename" no longer run off the editor's
  edge; the name box beside them takes what the button leaves.
- Windows+: a Back arrow left of the title on the shop, Mistral, Grunty, Chaos Gate and character select windows.
- Windows Basic's shop command / choice window ("Shop choices") moved in the HUD Layout Editor: its clicks and Virtual
  Hitboxes boxes now move with it (they stayed at the old place); the shop window opening out of it follows the move. The NPC windows (Mistral's
  and Hungry Grunty's lists) open out of the command window again, rather than jumping to the shop window's saved spot.
- The town player card (another player targeted in town) and the Chaos Gate's windows no longer flash the game's own card for a frame now and then: UI Suite now hides the game's for 8 of its frames after each of its own draws, as the shop already did (it was 3, too few when UI Suite draws less often than the game).
- Turn your character on character creation (Windows Basic > "Turn the model with A / D", on): on CHARACTER EDIT and point allocation, hold A or D to turn your character round and see it from every side; the game doesn't also take them as Left / Right there (they moved the cursor and put points in before). With creation's panels (Windows Basic or Windows+), "< Turn" and "Turn >" beside Done turn it an eighth of a turn a click. Only the 4-byte turn the game passes when it places the model is changed (0 in the game, on each of the two steps; checked against the bytes round it first, so on another client nothing changes), and only while you're on those steps: it faces front again when you leave creation, and nothing is changed when it faces front. The settings page says whether the turn was found.
- Walk your character on character select (experimental, off by default: Windows Basic > "Walk your character on character select (experimental)"): with your character's card up (not Start / Delete, a question, an empty slot or the game's Options), W / S walk it forward and back at the town's walking speed and A / D turn it; the game doesn't also take those keys there. It's back at its place when you pick another slot or leave character select. Works with or without UI Suite drawing character select; the settings page says whether the game's model placement was found. For now it only keeps within a box round its place (the picture's edges, the stairs and the logo aren't measured yet) and has no walking animation.
- Starts about 2 s sooner: its parts (the menus, login box, title art, chat box and the rest) no longer wait 2 s at every game start. That wait is only for when one of the separate plugins they came from was on, so its hooks are gone first; it still happens then.
- The World screen's video now plays from the login box on, carries on under the falling sword and the flash on the World screen, and gives way to character select's video.
- Character select: Back can be picked with the keyboard (Down from the last entry lights it, Up goes back, Enter presses it), on the first page and under Start / Delete. On the first page Select is lit and the footer names the keys.
- Title screen frame and side patterns come back after logging out on client 0.1.825a_1 (it writes no client log; UI Suite now goes by its own view of character select and the World screen).
- The game's yellow "Join a Lobby" help line no longer shows for a frame behind the sword as the World screen opens.
- Login box on client 0.1.825a_1: the password row is kept out at its row routine (the new client's row calls can't be patched safely).
- Party card (testing, off by default): works on client 0.1.825a_1, and starts where you moved the game's card in the HUD Layout Editor ("Party status"), rather than at the game's original spot under the chat box (needs HUD Layout Editor 1.8.0; with an older one it starts at the game's spot as before). The log says once whether it could read the party.
- Starts about another second sooner from the second start on: the places it finds in the game's code (menus, shops, character select, the sharp text windows) are kept in data\pluginConfigs\screen-sites.txt for that client build, rather than the whole code being scanned each start. A new client, or a UI Suite that finds places differently, scans again.

## 2.5.0 (2026-12-23)

- Windows+ is for testers only until the way it reads the game is approved for every player: it runs only with a developer key signed by Xero (the one that unlocks Mod Tools, as developer.key in pluginConfigs/UiSuite or pluginConfigs/ModTools; only the file is read, Mod Tools needn't be installed). Without one its page says "not available yet: it is waiting for approval", its switch is gone (a saved "on" does nothing) and the log says so; every other part works as before. Adding or removing the key takes effect within a few seconds.
- Windows Basic is no longer marked beta, and its settings cards no longer say "testing".
- Title art (Windows Basic > Draw the title art, on): the login, the World screen and character select can show UI Suite's own sharp, upscaled art instead of the game's: the sword, THE WORLD logo and "KEY OF THE TWILIGHT", at the game's places at any resolution. On the World screen the sword falls as the game's does, timed to its sound, then the words and their glow come in, a flash, and a slow pulse of the glows. The glows are made from the logo and the words. Coming back from character select the logo eases in over 1.25 s and its glow follows once it is nearly solid (a glow showing through a half see-through logo looked like a second, blurry logo). The art is read from pluginConfigs/UiSuite/TitleArt (logo.png, sword.png, key-of-the-twilight.png; missing art is looked for again every 5 s); without it the game's own art shows.
- Title screen videos (Play the title screen videos, on, with the title art): TitleArt/world-video.bin plays behind the World screen from the flash on, and TitleArt/chars-video.bin behind character select, round your character's box (left open so the character shows), fading in. They cover the game's picture at any resolution, cropped evenly, and are read from disk a frame at a time by a worker thread (little memory; nothing while not shown). Built with tools/TitleVideo from any video: by default they play forward, then backward, easing to a stop at each end, so every picture shown is one of the video's (a crossfaded loop showed two pictures at once while the camera moved; --loop crossfade still makes one).
- Character select's video plays under your character too, on ChaosGate builds that can change a texture's pixels while the game runs (TextureSwap.Update, in builds with Xero's changes): the game's parchment behind the model is held still (its scroll and brightness pulse, found in the game's lists and put back when you leave) and gets each video frame, lined up with the video round the box, so your character stands in the video whatever its shape or size. It's made ready on the login and the World screen (the video's first frame included), so it shows from character select's first frame, and the video round the box is then whole at once instead of fading in. The parchment is made to hold the video once across the whole 3D view (it held it twice, repeating behind tall characters' heads), so every character stands whole in the video, head included, as tall as in the game's own box. On ChaosGate builds that can also change one of the game's clip rects (HudLayout.SetClipOverrides, in builds with Xero's changes) the character's 3D view opens to the game's whole picture as well: the character keeps its size and place, but a long sword, a banner or a wide axe is no longer cut off at the box's edges (the clip is in the game's own HUD units, so it holds at any window size). On other builds the character stays cut at its box as in the game; the settings page says which and why. The parchment's lists are found whatever their record numbers (they differ from one session to the next). The video under the character is as sharp as round it: Title Bars' empty character select background is registered at four times its size there, so ChaosGate gives the texture an HD image and the video's frames aren't shrunk to the game's 256 x 256. On other ChaosGate builds the video plays round the box as before; the settings page says which and why.
- The title art comes in UI Suite's zip (its TitleArt folder). The three videos (World screen, character select, character creation) are packs of their own on Xero's repo (packs/UiSuite; together they're too big for ChaosGate's 32 MB zip limit): unzip one into pluginConfigs/UiSuite and it shows within a few seconds, no restart; without it the screen shows the game's own background and the settings page says which pack to get. Their frames are JPEGs, decoded with Windows' own image decoder (WIC). Files of your own in pluginConfigs/UiSuite/TitleArt are used instead. Art and videos are on from the start and can be turned off in their settings or in Window Control (Title art, Title screen videos). Windows Basic's login box and World screen menu are on from the start too (they were testing), so the art shows for everyone; a setting you saved stays as you set it.
- Character creation has its own video (TitleArt/create-video.bin, a cathedral) under the game's buttons and your character on every step (CLASS, CHARACTER EDIT, point allocation, the name), on the same ChaosGate builds as character select's video under the character. The game's own background there is made ready for it while creation shows and put back after: its flat grey and a haze layer hidden, the picture held at full brightness (the game pulses it between half and two thirds, in several copies), the texture once over the whole picture. The game's own faint logo stays (UI Suite draws none of its own there). Creation is known from its first step: when character select's "Create a new character?" is confirmed. Point allocation's panel reaches past the picture as in the game, and Title Bars leaves its bottom border out under it.
- Sharp text on character creation: CLASS's description bar (its strings are in a table, now followed), point allocation and the name step's hint, at the game's places (the game's full-height 4:3 space; the description bar's own size and centring).
- Character select's video is a new one (TitleArt/chars-video.bin, Xero's "theone").
- RANKING and BBS have a video too (TitleArt/ranking-video.bin, an arena; BBS plays TitleArt/bbs-video.bin instead when there is one), the same way as character creation: they draw the same background. Before, UI Suite left them black (Title Bars hides the parchment they share with the other title screens). Their faint logo is the game's.
- Character creation in UI Suite's windows (testing, off by default; Window Control can pick them): Windows Basic > "Draw character creation's panels" puts each step's panel over the game's own, in the Windows Basic look, and Windows+ > "Draw character creation with Windows+" shows the same steps in a Windows+ window. CLASS: < > and Choose with the lit class's description (Windows+ lists all six). CHARACTER EDIT: Type A-H, the six colours, Height T / A / S (Tall, Average, Short) and Width B / N / S (Big, Normal, Small), Done. Point allocation: points left, each stat with its value and the points you put in ("+2"), - and + for one point each, Done and Cancel. The name: what you type, with a blinking caret, and the letter limit. A click walks the game's own cursor there with its keys and confirms once where the game would, so your keys keep working as always; the settings pages say whether creation was found.
- Character select's empty slots ("Unused") look like your character's slot: the same card (Unused, Name / Level / Class with the game's "----"), the video behind it (covering the empty character box) and none of the game's grey folder or parchment. They showed the game's screen before: UI Suite only knew a slot by its "Name:" line. Mod Tools can record character select's pieces (Developer > Chaos Gate sprites > Record character select's sprites).
- Character select's boxes behind your character are gone while the title art shows: the blue (or grey, on an empty slot) gradient, its shadow and the flat grey the 3D view is filled with, so only your character is drawn there. The gradient and shadow are colours in the game's code, the grey a record in a list the game makes when character select first opens; UI Suite finds both, checks them first and says on its settings page (Windows Basic, under the title art) whether it found them and why not. They come back when the title art is off (from the next time character select opens).
- The game's Options window (F1) shows whole at character select and on the title screens: the title art, the videos and UI Suite's character card step aside while it's open (the game's own card shows under it, as the game draws it). Before, they covered all of it but the part in the character's box. UI Suite's settings page says whether it found the Options window.
- Windows+' Confirm boxes (shops, Grunty, Mistral, the Chaos Gate, character select) show their answers one under the other, as the game's own lists (Up / Down move between them).
- Title Bars > Background > Hide the background: the parchment behind the login box and the World screen, its landscape, band and yellow strip, and character select's grey parchment are hidden at any window size; the sword, the logo and the menus stay.
- Windows+ World screen menu and Character select (testing, off by default; Window Control can pick them): LOBBY / GUILD / BBS / RANKING / QUIT in a Windows+ window with the game's cursor and its help line, and character select in one window where the game's card is (name, details, equipment, Start / Delete or Select, Back), the questions ("Start this character?", "Return to the desktop?") as a Confirm box. Each click is one game step: it walks the game's cursor there and confirms once; Back is the game's back key once.

- Windows+ runs only on ChaosGate with Xero's changes to its core files: the Core Pack (from Xero's repo-core.json), or a ChaosGate build with Xero's HUD layout change built in. On vanilla ChaosGate its switch is replaced by "unavailable: needs ChaosGate with Xero's changes (the Core Pack)" with what was found, it never starts (also with "on" saved in suite.json), and Windows Basic draws the game's windows itself as without Windows+. The log names what was found at start ("UI Suite: ChaosGate core: ...").

- Windows+ Hungry Grunty: its words (Talk's, Feed's, the line after backing out) and the Yes / No's question are in its window now, with Next for the next page; they came in the game's own box before (the hook that hides that box was set up before Grunty's part of it was known).
- Windows+ Mistral (by the canal): its Talk / Shop / Identify is Windows+' command list (click one, or use your keys as always) and its talk is in that window with Next for the next page, where the game drew its own panels and blue box. Its Shop and Identify stay the game's own for now. Shops and storage > "Mistral in Windows+" (on) turns it off.

- "Main menu" is now Windows Basic: the game's windows (the M menu and its screens, shops, NPC talk, Hungry Grunty, the Chaos Gate, character select and more) in the Windows+ look, still where the game puts them: the lit row is a bar with a bright rim and the diamond, rows under the mouse fill faintly, footers show the key hint ("Escape: Back", from your Back key), scroll bars follow the template (bar, arrows, both or none; the arrows on the Skills / Items screens move the view only, like the wheel), and windows open, close and resize at the template's times. How the windows reach the game is unchanged: clicks are Virtual Hitboxes boxes and the game's own keys, one at a time, as before.
- Windows Basic's template editor (its settings page, "Window template"): presets as Windows+ has ("Default" built in, read-only; your own new from it, rename, delete with a second click), with a live sample window. Sizes (window size, text size, header, footer, padding, row spacing, corner rounding), colours on top of Menu Colours, the lit row ("Bar" or the classic "Gradient"), the hover fill, the header band, key hints in a footer, scroll bars and motion. Windows+'s editor gets the "Lit row" choice too.
- Windows+ needs Windows Basic (it reads the game's shops and Chaos Gate for Windows+): with Windows Basic off, the Windows+ page starts with a warning and a "Turn on Windows Basic" button, a notice says so in game, and Windows Basic's own switch notes that Windows+ needs it.
- Windows+ (beta): a window template every Windows+ window follows, with presets: "Default" (the look so far, can't be changed) and your own (new from the one shown, rename, delete with a second click, pick the one used by every window), kept in Windows+' settings. Its editor (Windows+ page, "Template editor") has every setting with a live sample window beside it whose buttons only move a pretend cursor: where each kind of part sits (column, order, shown), sizes and spacing, scroll boxes, colours on top of Menu Colours (plate opacity, own plate, edge, lit row, text and heading colours, the lit row's diamond, the hover fill, the header band) and motion (opening, closing and resize times, unrolling, fading).
- Windows+ (beta): scroll boxes are part of every window: long lists and texts scroll inside it with a bar, arrows, both or neither, the bar's width, rows per wheel notch, the most rows before a list scrolls and the fewest it keeps, all from the template. The wheel, the arrows and dragging the bar (or clicking its track) move the view only; the game's cursor stays until you click a row, and the view follows the game's cursor when it moves.
- Windows+ Chaos Gate: on New Keyword, STATUS is read right (it took the box round the Part being picked for a gem column) and the Part A / B / C panel shows; a list shows every row it has room for (one could be cut by a rounding slip). A pick the gate's list didn't take within 5 seconds says so in the footer ("The game didn't take that click: click it again"); nothing is pressed again on its own.
- UI Suite's font (BIZ UD Gothic) has Greek, Cyrillic, maths, box drawing and more symbols now, so the game's marks and any text in those scripts show instead of "?".
- Windows+ (beta): the Chaos Gate can be drawn in its window too (setting "Draw the Chaos Gate with Windows+", testing, off by default; Window Control can pick it): the Investigate prompt (a click is the Talk key once), the gate's menu (Random Word / New Keyword / Word List / Warp History / Switch Server, the ones the game won't take now dimmed), Warp History and the word lists (with < > for the game's Up / Down at the list's ends), the server list (its marks Δ Λ Σ Ω shown as the game means them), and the word screen: Warp / Cancel / Word List, Part A / B / C, Battle Level and Element, STATUS with a gem per column in the game's colours, and "Warp to this server?" under them. A click on a row walks the game's cursor there with its keys and confirms once; Back is the game's back key once. UI Suite's Main menu part reads the gate (it must be on). A walk waits for each press to show before the next, so it doesn't step past the row clicked.
- Windows+ (beta): Hungry Grunty is drawn in its window too, as a shop is: Talk / Feed, the feed list (how many you have, the ones you can't feed dimmed, each item's description) and the Yes / No. Storage's bag and storage counts are shown as details instead of as a row of the list, so an empty page says "Nothing on this page", and storage keeps its name over the list.

- Windows+ (beta), a new part: the framework UI Suite's new versions of the game's shops, NPC talk, Hungry Grunty, Chaos Gate and Personal menu windows will be built on (one window that fits what each step shows, every button clickable as one game step, display-only Virtual Hitboxes boxes for key binds). Its first window is the shops (setting "Draw shops and storage with Windows+", testing, off by default; Window Control can pick it): the talk prompt, Talk / Buy / Sell with the shopkeeper's words, the Buy and Sell lists with the game's money and price panels, the item's description beside the list (the row under the mouse, else the lit one) and the help line, then the OK / Cancel over the list, all in one window that changes with each step. Each click is one game step: Talk is the Talk key once, Buy or Sell walks the game's cursor there and confirms once, a list row moves the shop's cursor there and confirms once, OK / Cancel walks and confirms once. In "How many will you buy?" the window shows the game's count with - / +, each one press of the game's Up / Down (so the game keeps its limit), and the list takes no picks meanwhile. The shopkeeper's words page under page, the view following the newest page. Marks the game writes in Shift-JIS (storage's extra items start with Δ) are shown as the game means them instead of "??", in UI Suite's shop window and help box too. Storage's lists keep their pages (Items, Magic Scrolls, Treasures, Equipment, Maps): the page's name is the list's heading between "<" and ">" (each one press of the game's Left / Right, as those keys do), and an empty page says so. Keys go to the game only once the mouse button is up (the game drops a key pressed while it is held). UI Suite's Main menu part still reads the shop (it must be on); it draws nothing of the shop while Windows+ does. Its settings page also has "Buttons in Virtual Hitboxes" and "Largest window height", and the Windows page has its look ("Windows+ windows"). For Mod Tools' Windows+ test card there is a dormant tap (nothing without an unlocked Mod Tools).

- Town player card (new setting "Town player card in UI Suite's windows" on Main menu, on): when you face another player in town, their card is UI Suite's, where the game's is, opening as it comes up: a name tab with their name, and under it on a plate their HP and SP gauges (filled as the game's, with its numbers) and the key with ": Interact". The game's card is hidden while UI Suite draws it; the game keeps every key. Its menu (Z next to them: Send / Receive Card, Party Invite, Inspect, Trade) is UI Suite's too: a panel over the card where the game's is, the lit row following the game's cursor and an entry the game greys (Party Invite when it can't be used) dim; X or Escape backs out as always. The settings' card says what it found.
- Chaos Gate in UI Suite's windows: the gate's card is UI Suite's too: before the menu opens, its prompt (the name tab "Chaos Gate" and "A : Investigate" on a plate under it, opening as it comes up) where the game's is; over the open menu, its name tab on the top left panel. The settings' Chaos Gate card says if the tab couldn't be taken over (Custom HUD's "Hide game target windows" may have it).
- Shared screen places: the gate's card is passed on to the other Xero plugin that reads the game's screens (a plugin from before this finds the places again).
- Chaos Gate STATUS jewels: smaller and cut in five shapes (round, hexagon, emerald cut, marquise, trillion; a gem's colour picks between two), each faceted and lit from the top left, with a rim, a soft glow and a sparkle that twinkles; a spot without a gem is an empty setting. A rune line snakes between them in one closed loop (down a column, up the next, then back on the other side, so its two strands weave round every jewel) with small runes drifting along it, and where it passes a gem it takes on that gem's colour.
- Character select: Start / Delete, "Start this character?" / "Return to the desktop?" and their Confirm / Cancel are on the character's card, as the shop's OK / Cancel are on its window: small buttons in its bottom right corner with the game's cursor (clickable), the question written in the card's blank space at its top right (wrapped there), the card dimming while a question is up and dimming back after the pick. The card is a plain card beside the character's picture (nothing of it left of or under the picture), and the game's own frames round the picture (its question panel among them) are no longer drawn.
- Chaos Gate in UI Suite's windows (new setting "Chaos Gate in UI Suite's windows", on; under "Sharp Chaos Gate text"): the gate's menu, Warp History and the word screen are drawn by UI Suite in the menu's colours at the game's own places, with the game's panels hidden: each panel, the lit row (it follows your cursor), Warp History's scroll bar and its words' rank marks (Δ), the STATUS plate, Battle Level and Element, and the "Warp to this server?" box under it. The STATUS grid is a set of jewels, one per spot: lit in the colour of the game's own gem there (red, green or blue, read from the game each frame, so a different word lights different spots) and dim where the game has none. The gate's texts now sit where the game puts them (they were drawn a little left of its panels). The game keeps every key; the settings' Chaos Gate card says what was found.
- Gate Out's OK / Cancel: the lit one's text is white like the menu's lit row (it read dim), and the question's plate is solid, so the dimmed rows under it don't show through. The World screen menu covers all of the game's own entries.
- The World screen's menu after login (LOBBY / GUILD / BBS / RANKING / QUIT) can be drawn by UI Suite (Before login (testing): "Draw the World screen menu", off until switched on): its entries in a UI Suite window with the game's cursor lit and the help line under them, clickable, with your keys working as always; the game's panels for it are held back while it's on. Mod Tools' UI Menu readout shows the picture rect character select was really drawn across, for the card that sat too far right.
- Gate Out's OK / Cancel is on the main menu itself: Cancel over the menu's Close button and OK rising out of it just above, with "Return to Town." over them, while the rest of the menu dims and takes no clicks. They move and scale with the menu, and each is a Virtual Hitboxes box on the screen "Gate Out" (Confirm0 OK, Confirm1 Cancel). This also works where the game closes its menu or uses its shared OK / Cancel list for the question (it used to come up as a separate message and list in the middle of the screen).
- Sharp game text hooks only the windows switched on, and lets go of one switched off after a few seconds, so it takes fewer of ChaosGate's live patches (128 shared by every plugin; Custom HUD uses many). Its hooks go in after the shop, talk and command hooks, so those get theirs first. A window that couldn't be hooked is tried again every 10 s, and the settings say when the live patches may be used up by other mods instead of only "5 of 14 windows ready".
- No more textures left behind on unload: the HD font's glyph textures are freed, and every UI Suite texture goes through one list that frees whatever a worker finished just as its owner closed, and a font size still being built is waited for a moment and freed by its owner.
- Custom HUD's "Draw the game menus" clash is shown for Hungry Grunty, Trade, treasure maps, the exchange and Gate Out too (its author lists those as taken by that switch).
- Chat box: the HUD Layout Editor's box for it follows its size now (collapsed, three lines, growing on a new message) instead of always showing the full box. Its tabs stay inside the box as it changes shape: they shrink a little, then wrap onto a second (or third) row with the header growing to fit, and rounded or bubbly corners move them in from the curve.
- Hungry Grunty as a shop (Shops and storage, on by default), drawn as the shop window is: its Talk / Feed is the command window (where the talk prompt was); Talk keeps it with Talk lit and the Grunty's words in its text column, page under page; Feed opens the feed list out of it with Talk / Feed on its left (Feed lit; a click on Talk goes back and talks), the list with how many you have (the ones you have too few of dimmed) and the game's line about it in the right column; the Yes / No rises into the right column's bottom corner with its question ("Give 10 Golden Egg to the starving grunty?") over it, while the list dims. The game's own panels and text boxes are hidden while it is drawn, and its colour marks (#Y...#W) are never shown as text. Click a row, a command, Yes / No or the header's Back, or use your keys; each is a Virtual Hitboxes box on the "Hungry Grunty" screen, so a key can be bound to any of them (Ctrl+F6). The settings' Game card says whether it was found in your client.
- Smoother shop windows: the frame they share moves on a spring (it keeps its speed when a step comes mid-move, never overshoots) and fades in when opened fresh; in the NPC windows the cursor bar slides between rows with the lit text following it, the confirm rises and the dim fades with it, new words fade in, and the window rolls back up into its header when it closes.
- An NPC's words in the shop and Grunty windows' text column: a click on them is the next page (the Confirm key; a Virtual Hitboxes box, "Text", so a key can be bound to it), and each page is set apart from the one before by a blank line with a thin divider, so a long talk reads page by page. While a page waits for your key (written out and holding still), a small pip blinks in the column's bottom right corner, as the game's own ▼ does: in Menu Colours' trim when it is on, the game's red pip with the vanilla menus.
- Character select's dialogs ("Start this character?", Start / Delete, Confirm / Cancel, "Return to the desktop?") are always drawn over the character's card: a click on the card used to raise it over them, so they showed behind it. They are solid now, so the card's lines don't read through them. The card (and the World menu) can't be moved by a layout saved in the HUD Layout Editor any more: a move saved for the card (a drag that caught it) put it off the right of the screen until the layout was applied again.
- Character select and the shop window hold the game's own window back for longer (about 130 ms in the game's frames instead of 50), so a short stall no longer lets the game's character select texts, "Start this character?" or its shop flash through for a frame.
- With Custom HUD 0.18.0 or later and its "Draw the game menus" switch on, Custom HUD draws the shops, command lists and talk boxes itself and UI Suite's get nothing from the game. The main menu part's settings now say so (and which Custom HUD switch to turn off), and Window Control is told these parts are waiting. Custom HUD's files are only read.
- The menu part's status shows the key that opens the menu as you set it (it always said M), and keys such as , and . are named as themselves.
- Mod Tools: the UI Menu session probe also gives the help box / NPC talk box UI Suite read (title and lines) and the sharp text windows' texts with their places, for the session recorder. Nothing changes without an unlocked Mod Tools.
- For Mod Tools 1.5.1's session recorder (developers only; it does nothing unless an unlocked Mod Tools records): a dormant tap that notes which of UI Suite's windows it drew each frame and how long each part took, a readout of the game's window counters, cursors and hooks, and a larger text sample buffer (`UiMenu.Samples.v2`, with each text's place, size, colour and the calls that drew it, and a count of texts missed when it is full).
- While the HUD Layout Editor edits the layout (Ctrl+F7), UI Suite's windows let the mouse through to its boxes, so they can be grabbed and a drag never clicks a menu entry or button.
- Window Control: UI Suite follows its choice per window. With the game's own (or another mod) picked, that part lets go at once and the game draws its window; with UI Suite picked, it draws even with its own switch off. Windows with no choice follow UI Suite's own settings as before. Each part's settings page says when Window Control decides for one of its windows.
- Window Control: UI Suite tells it which game windows its parts can draw in this client (chat, skill bar, main menu, screens, shop, talk, command lists, help box, message bar, Chaos Gate, Gate Out, character select, and the sharp-text windows) and what each does now (drawing, off, or not found and why). It changes nothing in what UI Suite draws.
- Shop window: the commands in its first column are clickable: another command (Sell while in Buy) goes back to the list and picks it, with the game's own keys. Mod Tools: UI Suite's readouts go through the shared ModToolsLink, so they also show on Mod Tools' Linked mods page (same keys as before).
- Chat box: the tabs' text follows the box's size, getting smaller as it narrows so every tab still fits. Collapsing has a step before the bar: the box at three lines of chat (setting "Three lines before collapsing", on); the collapse button and key go full, three lines, bar, and the bar opens it in full. New, off by default: "Grow on new messages", where a new line makes the box bigger for 3 seconds before it eases back.
- The settings start with an About page that explains the mod's features in plain words.
- Skill bar: Break apart (Look) splits the bar into four buttons, each placed on its own: dragged with Move on screen, or moved and sized in the HUD Layout Editor (Skill Button Right / Top / Left / Bottom). Until moved, each sits where it is in the bar; with every shoulder button's slots shown, each button keeps its four slots stacked. Reset position puts them back.
- Shop windows grow out of each other: the talk prompt, the Talk / Buy / Sell window and the shop window share one frame that eases to each one's size (opened fresh, it unrolls from its header), and the contents are uncovered as it grows. No more frame of the old-style command list when going into Buy or Sell, or when coming back.
- Shop window, first step: the talk prompt at the counter (the shop's name, "[icon] : Talk") is the shop window with only Talk, the key that talks shown before it (Z; a new "Talk key" setting beside the confirm, back and menu keys; the game's icon isn't drawn), the same size and shape as the Talk / Buy / Sell window it turns into. That window's greeting, and the NPC's words after Talk (the game hides the list meanwhile; the window stays, Talk lit), go in a text column growing out of its right side, every page.
- Shop window: the Talk / Buy / Sell list (Deposit / Withdraw) is the shop window's first column: on its own it's that window with only the column (the shop's name, the commands as tabs, the cursor's lit), sized to its text; picking one opens the shop window from there, the column staying on its left with the pick lit and the list growing out to the right. Talk shows the NPC's words in a text column growing out of it, the same way as an item's description. Each page of the talk goes under the ones before, so the column keeps the whole talk so far; a new page scrolls into view at its first line, and the column steps through it all line by line. Setting: "Keep Talk / Buy / Sell on the shop window" (on).
- Text slots: a UI Suite window can offer a place for the game's help box text, which then goes there instead of the box at the bottom, printed whole at once. The shop's right column is the first: while it shows the price and how many, "How many will you buy?" and an OK / Cancel's question appear in it, fitted inside its border. While browsing the list, an item's description pops out of the shop window's right side in a column of its own, and folds back when the description closes. Text too long for its place scrolls by itself in whole lines, as the game's lists do (a pause at the top and the end), with a thin bar in the menu's colours; no mouse needed, and a click on the bar steps a line. Setting: "Help box text inside the shop window" (on).
- Shop window: the money line is just the amount and its coin (no "Money"); a gold coin stands where "GP" was, and the price panel shows the price with the amount ("300 coin x6"); "Possess" is a bag with its number, beside the price at the top of the right column. The question of an OK / Cancel shrinks its text until it all fits its box.
- OK / Cancel opens out of a small plain closed tab at the bottom right of the window that asks: the main menu (Gate Out in fields and dungeons), and the help box with a question. While it is open, that window dims and takes no clicks (nor Virtual Hitboxes boxes) until you pick an option. A shop's OK / Cancel (buying, selling) is drawn in three layers: the shop window stays as it was when the game asked (from a snapshot of its texts and cursor, though the game switches to a screen of its own), dimmed; the question the help box would show ("Health Drink x1", "Buy for 100 GP.") goes in a box in that window's right column, under the price, wrapped to fit inside its border, its text fading in when the game writes it; and the OK / Cancel are small buttons one under the other in the shop window's bottom right corner, inside its border, under the question (the shop window has no tab). The confirm is noticed before the shop is drawn, and the shop window keeps its last texts for a moment while the game draws none, so nothing blinks between the screens.
- Main menu, Chat box, Title bars and Status effects are marked Beta and grouped together in the settings.
- The screens before login (character select, and sharp text on login, the keyboard, character creation, BBS and RANKING) are grouped as "Before login (testing)" on the Main menu page, and start off for new players. Players who had them keep their settings.
- Character select: nothing is drawn where the character model reaches (the card is open to its left side), so a spear or staff held out past the picture shows whole.
- Sharp game text covers the title menu's BBS (boards, thread lists, a thread and its posts) and RANKING (every category's rows): their texts are drawn sharp in the HD font over the game's own panels and cursor, each screen on or off under Main menu > Sharp game text.
- All of Xero's mods share one settings window, Xero's Mods: every mod installed is listed on the left with the open mod's pages under it (a mod turned off stays listed, dimmed and marked OFF, with how to turn it on; an uninstalled one leaves), and the search covers every mod's settings. The Settings button opens it at this mod.
- Character select: the card's lines are spaced for UI Suite's font (they ran into each other at the game's spacing), the card is solid so the game's own box and icons under it no longer show through (the character's picture stays), a click on the card is the game's confirm (a Virtual Hitboxes box too), and its windows stay where the game's are: the HUD Layout Editor no longer lists or moves them.
- Title Bars: the frame shows on every menu before the world now (the title menu after login and character select too); settings from before move from "title screen" to that once. Going into the world it stays until your character is in, then fades out from the centre.
- Character select is drawn in UI Suite's windows by default (Main menu > Character select), and its entries are Virtual Hitboxes boxes on a "Character select" screen.
- Clicks move the game's cursor faster: a shorter wait after the cursor is set and before the confirm.
- The settings window's box in the HUD Layout Editor fits the window (shapes on a long page past the visible part are no longer drawn out of sight, which stretched the box to the bottom of the screen).
- Sharp game text and the Chaos Gate are steadier: no flicker while the game redraws them, never another window's texts for a moment, no text cut off at large sizes or with the height setting, and their size no longer changes when the help box or message bar shows.
- Character select: a click on Start / Delete or a question's answer is left to the game's own keys when its list cursor can't be read (it pressed up / down without arriving).
- The text size and height settings are checked when loaded (a bad value in the file can't reach the font).
- When ChaosGate refuses the screen hook, the settings no longer say "connected", and UI Suite stops asking for texts after another plugin takes the game's screens over.
- Chat box: with a tab pulled out, the messages are no longer wrapped again every frame.
- Title Bars: a settings file that can't be written (locked by a sync tool or antivirus) is logged instead of stopping Title Bars.
- A rare out-of-range read in the item-name finder fixed.
- Title Bars draws a rune frame round the game's picture on the title, login and character screens (art in the edges the game leaves black: a dark glow, drifting runes, a border and corner marks, in gold, teal or silver; picture height and width settings to fit it), with plain black bars still a choice.
- Character select can be drawn in UI Suite's windows (Main menu > Character select, testing, off by default): the character's card with icons (the character stays in view), Start / Delete, and the INFO and CHOICE windows with the game's cursor, clickable.
- Sharp game text (Main menu > Sharp game text, testing): the texts of the game's discard count, trade, Treasure Dungeon exchange, Hungry Grunty, treasure maps, notification, the target box (name, HP / SP, Interact), the login, on-screen keyboard, character creation and point allocation screens are drawn sharp in the HD font over the game's own panels, in its colours, each window on or off.

## 2.4.0 (2026-12-23)

- The Chaos Gate's texts (its menu, word screen, STATUS, server warp and Investigate) are drawn sharp in the HD font at the game's own places and in its own colours, over the game's own panels, cursor and gems (Main menu > Chaos Gate, with text size and height).
- The Game card says whether the Chaos Gate was found.

## 2.3.2 (2026-12-23)

- The game's OK / Cancel lists ("Return to Town.", warps and its other two-choice questions) are drawn by UI Suite like the shops' choices, clickable, with the game's cursor (Main menu > Help box: Draw the game's choice lists).
- The game's message bar across the middle of the screen ("Can't use this skill in town.", "Return to Town.") is shown as a small UI Suite popup instead (Main menu > Help box: Show the game's messages as a popup).
- Status and Equipment: a skill's, item's or equipment's description on mouse-over, and their texts a size bigger.
- Main menu part: a Game card on its settings page says whether the game's menu and screens were found and hooked, and why not for each part that stays the game's own (no Mod Tools needed).
- Its diagnostics moved to Mod Tools: UI Suite no longer collects, groups or logs the game's screens, popups and texts itself (only a dormant tap Mod Tools switches on).
- Skill bar: each skill's name is sized to fill the room beside its button (one line, or two when that reads bigger), and the bar's default size is 160%.
- The settings window can be minimized to its caption strip, like ChaosGate's own (the button left of close; the square on the strip brings it back).
- Sharp text: UI Suite's windows draw their text in BIZ UD Gothic, the font HD Text uses, at each window's own size (crisp when made bigger; the overlay's text where it can't, or with the setting off), with a slight shadow (Windows, Text and headers).
- Chat box colours on Automatic follow the menu's colours as UI Suite's other windows do: Menu Colours' while it is on, else the game's menu teal; Vanilla is the game's own see-through teal chat box (both were black and white).
- Header glyphs: a line of runes with a moving light after each window's title, as in the settings window, in the menu's colours, the settings window's or your own, or off for the flat look.
- The big box at the bottom of the screen (an item's or screen's description, "How many will you buy?", an NPC's words in shops and storage) is drawn by UI Suite in the menu's colours (testing, under Main menu, Help box); the game still opens, pages and closes it.
- The shops' small choice list (Talk / Buy / Sell, Deposit / Withdraw, OK / Cancel) is drawn by UI Suite too, with the game's cursor lit (testing, same card); click a choice to pick it (the game's cursor is walked there with its own keys, then confirm), or use your keys as always.
- Shops and storage (the item lists, prices, Money, Possess) are drawn in one UI Suite window (testing, on again): a header, the lists in columns sized to their texts (prices as one number, right-aligned), each item's icon, the game's cursor lit, and a click on an item walks the game's cursor there and picks it; the game's own panels, cursor bar and icons are hidden while it does.
- The shop window (with a smaller title bar), its choices and the help box have their own looks (frame, size; Right Ctrl + mouse wheel) and can be moved with the HUD Layout Editor.
- Status and Equipment: the game's own description box (e.g.
- "Affects Fire Element attack and defense." when the mouse is on a parameter or element icon) no longer shows under UI Suite's screens; UI Suite shows the same text in a box in the menu's colours when you hover a parameter (Atk, Def, Acc, Eva) or element icon.
- The screens and popups diagnostic moved to Mod Tools 1.4 (Game screens and popups), which now also lists the game's help box, the Shortcut and Chaos Gate screens, and every text the game itself draws on screen.

## 2.3.1 (2026-12-22)

- **Settings in a wide window of their own, in the look of ChaosGate's Insert menu** (pages on the left, cards, one row per setting with help on mouse-over, a mark and Reset when it differs from its default, right-click to reset, and a search over every setting); ChaosGate's Settings button opens it.

- **Menu clicks work again.** In 2.3.0 a click on the menu, its sub-menu, screens or pages ran only through Virtual
  Hitboxes; when Virtual Hitboxes didn't run it, nothing happened. Now UI Suite runs the click itself when Virtual
  Hitboxes ran none of its boxes within a moment of it (Virtual Hitboxes 1.1.1 tells it). Still once per click.
- **Clickable game menu: the boxes sit on the game's Personal menu.** The default place (Vanilla menu left/top/row/
  width, and the Screen list ones) are measured on the game's windows; 2.3.0's guess put them off to the right (it is replaced; a place you set
  yourself is kept). The boxes follow the menu at any window size, and with Fragment Ultrawide (Menu edge / Screen
  list edge: which edge it keeps).
- **Mouse-over help fits the screen**: wrapped to fit a 4:3 screen instead of one line across the whole window.
- **A part turned on while another plugin holds the game's menu finds it.** It used to scan the menu's code after that
  plugin's hook had changed it and say "not supported on this client"; now the places found first are shared.
- **The game's menu is read by one plugin at a time.** Virtual Hitboxes 1.2 reads the game's menu and screens itself
  when UI Suite's main menu part isn't running; when that part starts, it takes the menu over (Virtual Hitboxes lets
  go), instead of failing with "already changed".
  The HUD Layout Editor 1.7.0 (its game-look copies of the game's menu) joins the hand-off, after UI Suite and before
  Virtual Hitboxes.
- **The game's OK / Cancel confirm is drawn by the menu.** Gate Out's "Return to Town." (and Log Out's) OK / Cancel used
  to replace UI Suite's menu with the game's own popup. Now the game's confirm is hidden and a box pops out of the bottom
  of UI Suite's menu: the question, then OK and Cancel, in the menu's colours turned over (vanilla or Menu Colours),
  with a box around the option the game's cursor is on. Keys work as always; a click on OK moves the cursor there and
  confirms, a click on Cancel presses back. "Replace the game's OK / Cancel" in the menu settings (on by default).
- **Names and descriptions for Re-Fragmented's new items** (Santa Hat, Torch, Present, Golden Grunty, Fairy Codex,
  Treasure Bag, Fairy Tracer, Inventory Expansion, Magic Powder) instead of "Item 6:64": the client defines them in its
  code, not in its item catalog, and they are now read from there too.
- **Chat box colours: one choice.** **Window colours**: Automatic (Menu Colours while it is installed and on, else
  the game's own black and white; the default), Vanilla (always the game's own) or My own (always your colours, which
  now win over Menu Colours). Your earlier switches carry over.
- **The chat box collapses down** to its bottom edge, toward the input line, as it was meant to: settings saved by
  older versions kept the bar at the top; that is turned back on once (Collapse down to the bottom edge).
- **Diagnostic: name the game's own screens.** "Name the game's own screens and popups" (Diagnostics, off by default)
  puts a tag at the top of the screen whenever the game draws a menu state, popup or screen itself instead of UI Suite,
  with the page, popup and screen ids the hooks read, and lists every one seen this session. It is for finding the
  game's screens UI Suite doesn't hide yet.
- **Chat box hidden on ChaosGate 0.8.37.1: investigating.** The chat box shows only while the game runs its own chat log
  draw, and under 0.8.37.1 UI Suite never saw it run. The game log now says whether and when the game runs it
  (`chat log draw: ...`), so the next test tells where it stops.

## 2.3.0 (2026-12-22)

- **Works with the HUD Layout Editor 1.6 and Virtual Hitboxes 1.1.** The main menu window has its full ImGui name again
  (`Main Menu##UiMenu`; 2.2.0 doubled it), so the editor finds it, moves it, and its clicks land where it is drawn. The
  Shortcut Button has its full name too (`Shortcut Button##SkillBar`). The editor moves saved places to the new names.
- **Every click once.** Each row, tab and button of the menu, sub-menus, screens and pages is published to Virtual
  Hitboxes where it is drawn (after moves and scaling). Virtual Hitboxes runs the click while it runs UI Suite's clicks;
  otherwise UI Suite does. Clicking the highlighted entry picks it.
- **Tabs**: Items, Key Items and Discard tabs are clickable; when the tab can't be set directly, the game's Left/Right
  keys walk there.
- **The game's own menu and screens clickable** (Clickable game menu and screens, with Virtual Hitboxes): when UI
  Suite's menu or screens are off, their entries and tabs get boxes. The places are approximate; line them up under
  "Where the game draws them" or in Virtual Hitboxes' editor.
- **Status and Equipment fit their content** (setting, on by default).
- **Card**: your face picture top right; Edit Card takes typing only after you click its text (so keys pressed as it
  opens don't type), Back and Save are clickable; Member Address rows are the names only.
- **Right Ctrl + mouse wheel** over a window makes it bigger or smaller, saved per window (also Windows, Each window,
  Window size). The menu, sub-menus, screens and pages scale whole; the other windows' text grows.
- **Insert menu**: new "Show every window while this Insert menu is open". With it off, the menu and screens show there
  only when they were open before Insert.
- **10 more window frames**: thin, double, glow, bevel and brackets, in two colours each (36 in all).
- **No more seam lines** across the chat box gradient and between window frame pieces (edges on whole pixels).
- **Title screen black bars** show from the first frame and go 1 s after login (was 1.5 s).
- The chat collapse key no longer fires with Ctrl, Alt or Shift held; the Shortcut Picker's key block lets Ctrl+F6 and
  Ctrl+F7 through to the editors.

## 2.2.0 (2026-12-20)

This version's notes listed more than it contained. What it had:

- **Each window has its own look.** Frame (Same as all windows, Default for none, or any of the 26), Frame size, Frame
  position (moves the frame out from the window's edge, or in, to fix a frame that covers text or sticks out) and
  Text size, for the chat box, pulled-out chat tabs, Shortcut Picker, main menu, menu sub-menus, menu screens and
  menu pages. The skill bar and status effects get their own Text size too.
- Set them in UI Suite's settings under **Windows, Each window**, or from the window itself: while the Insert menu is
  open, each of these windows shows a small **Look** button at its top right with the same settings.
- **Each skill bar slot can have its own border and size.** In the Shortcut Picker, choose the slot, then **Border**
  (Same as the bar, Plain, or any of the 43) and its size. The skill bar settings can put all slots back on the bar's
  border.
- First Virtual Hitboxes publishing for the main menu, sub-menus, screens and chat box. Its main menu window name was
  wrong (`##UiMenu` twice), so the HUD Layout Editor didn't find it; fixed in 2.3.0, along with the Title Bars,
  Insert-menu, tab, Status/Equipment, Card and Member Address items that were announced for 2.2.0.

## 2.0.1 (2026-12-20)

- Main menu, Equipment and Status: the game's element icons (earth, water, fire, wood; thunder, darkness, recovery,
  support) beside the two number columns under Parameters, as on the game's own screen.
- The game's "△ button: view status." box no longer shows over UI Suite's Equipment screen (a small hook on the
  function that draws it, found by the game's own code; it draws as always when the game's screen is shown).

## 2.0.0 (2026-12-20)

- **UI Menu is now a part of UI Suite** (Main menu, testing): the themed main menu (M), the Skills, Items, Key Items,
  Discard, Status and Equipment screens, the Social, Card and Party pages and Member Address, as in UI Menu 0.8.3.
  It turns on and off with the other parts, and UI Suite's window frame goes round its windows.
- Your UI Menu settings are copied the first time (`data/pluginConfigs/UiMenu/config.json` to
  `data/pluginConfigs/UiSuite/ui-menu.json`). Turn the separate UI Menu plugin off: until it is, the part waits.
- HUD Layout Editor: the windows are now UiSuite / Main Menu, Main Menu Button, Menu Sub-menu and Screens; place them
  once more if you had moved them. Its "Show hidden game parts" list offers the game's main menu and screens under UI Suite.
- Mod Tools keeps working as before (the menu's diagnostics still show under UI Menu there).

## 1.6.0 (2026-12-20)

- **Shortcut Picker: Targeting per slot.** Each slot has the game's Targeting Mode, **Active** or **Selectable**,
  as the game asks when you set a skill or item (the game keeps it in the slot: a Selectable skill or item is stored
  as kind 4 or 5 instead of 2 or 3). Change it under **Choose for** with Active / Selectable, or press **T** (the
  controller's View/Select button) on the chosen slot. Selectable slots show a **gold flag** in the picker and on the
  skill bar; Active slots have none. A skill or item dropped on a slot keeps that slot's mode; an empty slot takes
  the mode last chosen in the picker. Swapping slots moves each one's mode with it.
- 1.5.1's single Targeting switch is removed: it changed a setting the game only uses for its question, not the
  slots.

## 1.5.1 (2026-12-20)

- **Shortcut Picker: Targeting** (Active or Selectable) in the top row. It is the game's own Targeting Mode for
  shortcuts, which the game asks for once, the first time you set a shortcut. The game keeps one mode for every
  shortcut (it decides how input works while a shoulder button is held, before a slot is pressed), so this is one
  switch, not one per slot. Unlike the game's question it can also switch back to Selectable; the game saves the
  change in its own settings.

## 1.5.0 (2026-12-20)

- **Window frames**: 26 frames (Xero's pictures: Circuit, Neon, Ornate and Pixel styles) under **Window frame** in UI
  Suite's own settings (Windows), with < > to step through them, a picture of a wide and a tall window, and **Frame
  size**. The corners keep their shape and the plain stretch of each side stretches or shrinks, so the frame fits any
  window; on a very small window the whole frame shrinks. It goes round the chat box (and chat tabs pulled out into
  their own windows) and the Shortcut Picker, and UI Menu 0.8.3 or later puts it round its windows too. **Default**
  keeps each window's own look. Other plugins can use it through AppDomain `UiSuite.WindowFrame.Draw`
  (`Func<Vector2, Vector2, float, bool>`: min, max, alpha; true when a frame was drawn).

## 1.4.0 (2026-12-20)

- **Slot borders** for the skill bar: 43 borders (Xero's pictures) under **Slot border** in the settings, with a
  picture of the one chosen and < > to step through them. Each slot gets the border: the SP cost (just the number;
  an item's count) in its small diamond, the button and the skill's name on its wide side. The border's ends keep
  their shape and its plain middle stretches or shrinks with **Slot width** and **Size**. **Default** keeps the plain
  look.

## 1.3.5 (2026-12-20)

- The controller's D-pad and buttons now really stay out of the game while the Shortcut Picker is open; the left
  stick still moves the character, as in the game's own menus. 1.3.4's hold was in place but never took effect: the
  game's window is made by winit, not SDL, so SDL's check stopped before the part 1.3.4 changed. Now that check also
  hears "SDL has a window" while the picker is open.

## 1.3.4 (2026-12-20)

- The controller works in the Shortcut Picker like in the game's own menus: the D-pad and buttons drive the picker
  only, and the left stick still moves the character. The game reads the controller through SDL, which already
  ignores controller presses while its window isn't focused; while the picker is open, that check answers "ignore"
  for the D-pad and buttons (not the stick). Replaces 1.3.3's XInput stub, which didn't reach the game's controller.
- B (or Escape) closes the picker straight away when it opens; it goes back to the slots only from a list opened
  from a slot.
- Confirm and back now match the game's menus: Cross (key Z) and A confirm, Circle (key X) and B go back. The setting
  is renamed **Circle confirms in the picker** for anyone who wants them the other way round.

## 1.3.3 (2026-12-20)

- The controller is held back from the game too while the Shortcut Picker is open: the character no longer walks
  with the D-pad or stick. The game reads the controller through SDL's XInput; while the picker is open SDL's call
  goes through a small stub that hands the game a controller at rest (the picker reads the controller itself). Put
  back as soon as the picker closes. Same setting as the keyboard: **The game ignores keys while the picker is open**.

## 1.3.2 (2026-12-20)

- **The game ignores keys while the Shortcut Picker is open**, like its own menus and chat box: the character doesn't
  walk and Enter doesn't open the map or other menus. Key presses and controller input go only to the picker; the
  mouse and key releases still reach the game. **The game ignores keys while the picker is open** in the settings
  turns it off.

## 1.3.1 (2026-12-20)

- Shortcut Picker: one confirm picks a skill or item up. The keyboard and controller start in the list, and the
  list's cursor follows the mouse, so Enter takes the entry you're looking at.
- The controller (XInput) now drives the picker by default too (it was off). **Cross confirms in the picker** in the
  settings swaps confirm and back if your buttons are the other way round. The log says whether a controller was found.

## 1.3.0 (2026-12-20)

- **Shortcut Picker by keyboard and controller**: pick a skill or item up in the list (Enter or your Circle key),
  move to a slot with the arrows and confirm again to drop it there; a filled slot can be picked up and dropped on
  another to swap them. Escape or your Cross key goes back, Delete or your Square key empties a slot, your L1/R1 keys
  switch skills and items, Tab switches between the slots and the list. On by default (**Keyboard in the picker**);
  a Steam Deck's buttons send these keys, so they work too. An XInput controller does the same with A/B/X/Y.
  Mouse clicks and dragging are unchanged.

## 1.2.0 (2026-12-20)

- **Shortcut Picker, cleaner**: Set and Page are buttons in one row at the top with Follow the game beside them;
  presets moved behind a Presets... button; the chosen slot gets a bright frame and empty slots say "empty"; the right
  side says which slot you're choosing for and what is on it now, with Skills and Items buttons and a search box; a
  short how-to line at the bottom. The picker opens in the middle of the screen.
- With UI Menu 0.7.0 or later, clicking Shortcut in the menu opens the picker.

## 1.1.2 (2026-12-19)

- Diagnostics moved out to the separate **Mod Tools** plugin: hook addresses, the chat's channel numbers, the status
  effects Details and the title bars' HUD reader and game log lines. The parts only hand their status to Mod Tools
  when Mod Tools asks. The offline tests moved there too.

## 1.1.1 (2026-12-19)

- The skill bar no longer offers other plugins a copy of your bags (`SkillBar.Inventory.Bags`); nothing uses it any more.

## 1.1.0 (2026-12-19)

Chat box:
- New looks: seven shapes (Square, Rounded, Bubbly, Cut corners, Angled, Trapezoid with the top smaller, Slanted),
  eight gradients (bottom up by default, top down, left to right, right to left, corners in, centre out, diagonal, or
  none) with a fade strength, title strip, border, and a **Game look** button. The default now looks more like the
  game's own chat.
- Text: font, style (plain, shadow, outline, glow, bold) and opacity.
- **Custom colours** for background, title strip, border, accent and labels, with opacity. Menu Colours still sets the
  look while it is on and Custom colours is off.
- Tabs: drag to re-sort, drag one out of the box for its own window, drag it back in to dock it. Saved.
- Your old style carries over: Clean becomes Rounded.

Skill bar:
- On the keyboard it shows the game's default keys (Circle X, Cross Z, Square F, Triangle M, L1 Q, R1 E, L2 1, R2 2)
  instead of "?" until it learns yours.

With HUD Layout Editor 1.4.0:
- A lock set in the editor stops dragging of the skill bar, shortcut button, chat box and tab windows here too.
- The game's chat and prompt that UI Suite hides are listed under **Show hidden game parts and menus**, so you can show
  them again from there.

## 1.0.0 (2026-12-19)

- UI Suite is now four mods in one plugin: Status Effects Layout 1.2.1, Skill Bar 1.3.2, Chatbox Replacer 1.0.5 and
  Title Screen Black Bars 1.0.2. Each is a part you turn on or off in the settings, with the settings it always had.
- Settings of the separate plugins are copied the first time each part starts (the old files are left in place).
- A part waits while its separate plugin is still on, so they never hook the game twice; a toast says which to turn off.
- An error in one part stops only that part, with a **Try again** button.
- The title bars now see the game's HUD through the status effects' HUD hook, shared by both parts, so UI Suite takes
  none of ChaosGate's four memory watch slots (Title Screen Black Bars took one).
- HUD Layout Editor windows are now **UiSuite / Skill Bar**, **UiSuite / Shortcut Button** and **UiSuite / Chat**.
  HUD Layout Editor 1.3.2 carries saved places over and knows which parts are on.
- The main menu (M) that was UI Suite 0.1.0 to 0.3.0 is now its own plugin, **UI Menu** 0.1.0. Its history is in
  UI Menu's changelog.

## History of the parts before they joined UI Suite

### Status Effects Layout

#### Status Effects Layout 1.2.1

- The HUD hook now saves and restores the one register it uses, so it leaves every register as it found it.

#### Status Effects Layout 1.2.0

- Fixes Custom HUD not starting properly while Status Effects Layout is on. Both needed one of ChaosGate's four memory
  watch slots, and other plugins use the rest. Status Effects Layout now finds the HUD with a tiny hook before the
  game's HUD draw calls instead, and leaves the slots alone.
- Needs plugin API level 18 (ChaosGate 0.8.33 or later).

#### Status Effects Layout 1.1.2

- Hides while a game menu is open, like the game's own HUD (and shows while you edit it).

#### Status Effects Layout 1.1.1

- Finds the game's `Iso` folder and disc image whatever the case of their names, as under Wine and Proton.
- A size limit when unpacking the icons from the disc image.

#### Status Effects Layout 1.1.0

- The plugin now draws your status box itself, with the game's own icons, instead of moving the game's. Your box is
  drawn by Custom HUD, which 1.0 couldn't reach, and 1.0's code hooks kept Custom HUD from hiding the game's own
  party panel.
- The box can go anywhere in the window, including the sides of a wide screen, at any size.
- No more code hooks and no more lining up: the numbers sit on the icons by themselves.
- Bars are drawn by the plugin too, in a colour you pick.
- 1.0.1's plugin file had an error, so ChaosGate kept 1.0.0. That is fixed.

#### Status Effects Layout 1.0.1

- No more Ctrl+F9 hotkey (it clashed with another key). Edit mode is only the **Edit on screen** toggle in the
  plugin's settings (Insert menu).

#### Status Effects Layout 1.0.0

- First version: moved, resized and rearranged the game's own status box, with buff timers as numbers.

### Skill Bar

#### Skill Bar 1.3.2 (2026-12-19)

- Fixed: with a saved HUD Layout Editor position, the bar started out shifted (partly off screen at the bottom right)
  until its box was touched in the editor. The editor moved the bar's window itself on top of the bar placing itself,
  because it hadn't yet heard that the bar places itself. Skill Bar now says so as soon as it loads.

#### Skill Bar 1.3.0 (2026-12-19)

- With no controller connected, the bar shows keyboard keys instead of controller buttons. It learns which key is which
  from your own shortcut presses; you can also type them in the settings. Pick **Keyboard keys** under **Buttons** to
  always show keys, or untick the new option to always show controller buttons.
- Shortcut Picker: hold the mouse over a skill, item or slot to see the game's description of it (SP cost or count,
  weapon and type for skills, what an item does).

#### Skill Bar 1.2.0 (2026-12-19)

- A small button next to the skill bar opens and closes the Shortcut Picker. Drag it to move it (it follows the bar);
  hide it in the settings, or move, resize and hide it with HUD Layout Editor as `SkillBar/Shortcut Button`.
- Right-click a slot in the picker to clear it.
- Shortcut presets: save all your shortcuts under a name and load them back, all at once or one set and page.
- The picker no longer reads the controller unless **Use a controller in the picker** is turned on. Settings saved by
  1.1.0 are switched to off once.
- The picker no longer needs the Insert menu to be open.
- Skills in the picker are grouped under headings (weapon arts, spells, healing and support) in the same list.
- New **Colours** setting, default **Game menus**: the bar, its button and the picker follow the Menu Colours plugin's
  colour, and match the vanilla menus when it is off. **Neutral dark** keeps the earlier look.
- Other plugins can open, close or toggle the picker (`SkillBar.Picker.Open`, `.Toggle`, `.IsOpen` in the AppDomain).
- The label hook now requires the full run of instructions around it, so on any game build it only goes in where the
  registers it uses are free.

#### Skill Bar 1.1.0 (2026-12-19)

- New Shortcut Picker window (Insert > Skill Bar > Settings > Open the shortcut picker): every slot of a set and page
  on the left, your skills and the items the game accepts on the right, with SP costs, counts and a search box.
- Mouse: click a slot then a skill or item, drag a skill or item onto a slot, or drag one slot onto another to swap.
- Controller: D-pad or stick, A, B, Y, LB/RB, LT/RT. Can be turned off in the settings.
- Stores a change the way the game's own shortcut menu does (the table slot and the game's "shortcuts changed" flag),
  so the game saves its shortcut file itself. Offers only what the game's menu accepts.
- Finds the picker's offsets by the game's shortcut usable check and menu store code; checked on v0.1.704a, v0.1.742a
  and v0.1.825a. The skill bar keeps working if they aren't found.

#### Skill Bar 1.0.0 (2026-12-18)

First version, for Re-Fragmented v0.1.825a and ChaosGate 0.8.33 or later.

- Replaces the game's A/B/X/Y shortcut prompt with a skill bar: one slot per face button with the skill, item or
  message on it, its SP cost or item count, greyed out when it can't be used, and lit while the game animates its button.
- Row, column, cross or two-by-two layout; slot order; all four shoulder buttons at once; size, slot width, gap,
  opacity; Xbox, PlayStation or plain buttons.
- Hides the game's prompt by fading it to zero while the game's shortcut code keeps running as before.
- Moves by dragging (from the settings) or with HUD Layout Editor 1.1.0 or later, as `SkillBar/Skill Bar`.
- Finds the game's prompt by its "SP{}: {}" and "Set {}" texts, so it doesn't depend on fixed addresses. Checked on
  client builds v0.1.704a, v0.1.742a and v0.1.825a.
- Leaves the bytes Custom HUD looks for in the prompt code untouched.

### Chatbox Replacer

#### Chatbox Replacer 1.0.5 (2026-12-19)

- With Menu Colours on, the chat box now really looks like its menus. 1.0.4 only used Menu Colours' near-black
  background value, which at the chat's see-through opacity looked the same as the plain game chat. It now takes the
  window colour from the menu art Menu Colours made (for crimson, a dark red-brown), draws a lighter title strip and the
  menus' edge colour around it, and lights the chosen tab and the line under the tabs in the accent colour.
- While following Menu Colours the background has its own opacity, 0.85 by default, like the nearly solid menus. The
  **Background** slider changes that one while Menu Colours is in use, and the game-style 0.55 otherwise.
- The log notes which Menu Colours it is following, for bug reports.

#### Chatbox Replacer 1.0.4 (2026-12-19)

- Follows **Menu Colours** (the MenuSkin plugin): the chat box background and its highlights (the chosen tab, the
  typing outline, the unread count) use the menu background and accent you picked there, and change when you switch
  colours. When Menu Colours is turned off, set to Off, or not installed, the chat box goes back to the game's own
  chat colours (black window, white highlights), so nothing is left half-styled. Chat text keeps its channel colours.
  **Follow Menu Colours** in Settings, Colours, turns this off.
- The Clean style no longer uses the ChaosGate theme accent by default; it uses the same game colours, or Menu Colours.
- Safer hook: the hook's own code now saves and restores the register it borrows, so it is correct whatever game
  instruction it moves aside.

#### Chatbox Replacer 1.0.3 (2026-12-18)

- New **Original** style, now the default: closer to the game's own chat window. Flat black background at the game's
  55% opacity, square corners, the tabs as a row of boxes with the chosen one lit, and the game's default colours
  (Area white, Party blue, World red, Tell yellow, yellow timestamps). The 1.0.2 look is still there as **Clean**
  (Settings, Style). Colours you changed yourself are kept.
- Collapsing now folds the box down: the bar stays at the bottom edge, next to where you type. **Collapse down to the
  bottom edge** in Settings switches back to the top.

#### Chatbox Replacer 1.0.2 (2026-12-18)

- Works alongside Custom HUD. Custom HUD finds the same game code by its first bytes, and 1.0.1 put its hook there,
  so Custom HUD didn't start when Chatbox Replacer loaded first. The hook now sits a little further in and leaves those
  bytes as they are.
- Tested against game builds v0.1.704a, v0.1.742a and v0.1.825a.

#### Chatbox Replacer 1.0.1 (2026-12-18)

- The chat box can now be dragged anywhere in the game window, including the black bars beside a 16:9 picture on
  21:9 and other wide screens. 1.0.0 stopped it at the edge of the picture. A position you set in 1.0.0 is kept.

#### Chatbox Replacer 1.0.0 (2026-12-18)

First version, for Re-Fragmented v0.1.742a and ChaosGate 0.8.33 or later.

- Replaces the game's chat log with a cleaner chat box: tabs for All, Area, Party, World, Tell and System, mouse wheel
  scrolling with a jump-to-newest button, and wrapped lines.
- Collapses to a slim bar with an unread count and the newest line, by button, click, a key (F5 to F12) or after some
  idle time.
- Click the input line or press Enter to chat; A, P, W and T buttons type the channel command.
- Move by dragging the tab bar, resize from the corner, or with HUD Layout Editor 1.1.0 or later, where it stays
  clickable.
- Settings for text size, background, text shadow, timestamps, channel tags and colours.
- Finds the game's chat by a text in the game's chat code, so it doesn't depend on fixed addresses.

### Title Screen Black Bars

#### Title Screen Black Bars 1.0.2

- The bars now show. 1.0.0 and 1.0.1 drew them outside any window, so they went into ImGui's empty "Debug" box
  instead of onto the screen.
- The bars go away in the world: the plugin now watches the game draw its HUD (as Status Effects Layout does), so it
  knows when you're in a town or field even when the game's log doesn't say so. It also sees when you're back at the
  login box.
- The settings show the HUD watch and text box state too, for bug reports.
- Needs plugin API level 16 (ChaosGate 0.8.32 or later).

#### Title Screen Black Bars 1.0.1

- No hotkey. Showing or hiding the bars on the current screen is now the **Bars on this screen** toggle in the
  plugin's settings (Insert menu).

#### Title Screen Black Bars 1.0.0

- First version: black bars over the sides of a screen wider than 16:9 on the title screen, sized from the window
  (440 pixels each side at 3440x1440).
- Modes: title screen, every menu before the world, always, never. Picture shape 16:9, 16:10 or 4:3. Opacity and fade.
- Ctrl+F11 showed or hid the bars on the current screen.
