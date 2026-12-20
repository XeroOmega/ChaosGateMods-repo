# Changelog

## 0.8.3 (test build)

- With UI Suite 1.5.0 or later: the **Window frame** chosen in UI Suite's settings goes round the menu, its sub-menus,
  screens and pages, in place of the plain edge and trim. Default (or no UI Suite) keeps the edge.

## 0.8.2 (test build)

- Member Address and the Card screens: the lit row follows the game's own highlight, so the selection box sits on the
  player the game has chosen; a list with one player can be chosen; rows are only the list (not its heading or the
  keys under it); the window fits its text (Send Card is smaller).
- Edit Card: no selection box; **Save** and **Back** buttons press Enter and Escape, which don't type into the
  description.
- Mod Tools' screen snapshot also records these screens (their texts and which are rows), for bug reports.

## 0.8.1 (test build)

- **Member Address** and the Card's **Send Card**, **Edit Card** and **Card Requests** screens are drawn by UI Menu:
  the game's own texts, where the game puts them, in UI Menu's window and colours. The game draws them invisibly
  underneath and keeps every key, prompt and action. Click a row to move the game's cursor there, click it again to
  choose it.
- Other players' portraits on these screens aren't shown yet; they come in the next build.

## 0.8.0 (test build)

- **Social, Card and Party** are drawn by UI Menu like the main menu: the entries the game shows on each page, in
  its order (Social: Card, Member Address, Party when you're in one, Party Request when one waits; Card: Send Card,
  Edit Card, Card Requests; Party: the leader's or member's choices), the game's cursor lit, click to choose,
  mouse-over help, and Back. The game's keys work as always.
- Member Address, the Card's player lists and Card requests, and the Card's text box stay the game's own in 0.8.0.
- **Social, Card and Member Address too** in the settings turns this off.

## 0.7.4 (test build)

- Fixes 0.7.3: UI Menu's own screens (Skills, Items, Status, Equipment and the rest) didn't open and only the game's
  showed, and Shortcut opened the Shortcut Picker only some of the time. The screen code had grown past the space it
  asked the game for, so it never started. It now asks for more, and the tests check the size.

## 0.7.3 (test build)

- The game's shortcut screen no longer flashes when Shortcut is chosen with the keyboard or controller: UI Menu runs
  its drawing invisibly (as for Status) while it backs out of it and opens the Shortcut Picker.

## 0.7.2 (test build)

- Shortcut opens the Shortcut Picker once the menu has closed (UI Suite 1.3.2 keeps key presses from the game while
  the picker is open, so the menu's Back press goes first).

## 0.7.1 (test build)

- **Shortcut by keyboard or controller** opens the Shortcut Picker too: when the game opens its shortcut screen, UI
  Menu opens the picker, presses Back to leave the game's screen and Back again to close the menu, the same result as
  a click.

## 0.7.0 (test build)

- **Shortcut opens the Shortcut Picker**: clicking Shortcut in the menu closes the menu and opens UI Suite's Shortcut
  Picker (cleaner in UI Suite 1.2.0) instead of the game's shortcut screen. **Shortcut opens the Shortcut Picker** in
  the settings turns it off.
- The **Shortcuts** button at the bottom of the menu is gone; **Close** fills the footer.

## 0.6.3 (test build)

- **Double-click on the selected entry**: a double-click on the entry the game's cursor is already on now uses it,
  in Skills, Items, Key Items, Discard and Equipment. UI Menu presses the confirm key once the mouse button is up,
  the same as after a click that walks the cursor (that case already worked).

## 0.6.2 (test build)

- **Status face picture, automatic**: the picture is the same one the game's own Status screen shows, for every
  character. UI Menu reads your character's look (class, face and colour, as the game keeps them) and builds the
  picture's name the way the game does. The face picker is gone from the settings; only the on/off switch stays.

## 0.6.1 (test build)

- **Status face picture**: the Status screen shows your character's face, the game's own portrait art (from the disc
  image) for your class, in a ring left of your name. The game doesn't say which face and colour you chose at
  creation, so open Status once, then pick yours under **Status face picture** in UI Menu's settings (a grid of every
  face and colour for your class). It's kept per character name. Can be turned off there.

## 0.6.0 (test build)

- **The game's icons**: each entry in Items, Key Items and Discard shows the game's icon for its kind (the six weapon
  types, head, body, arms and legs, potions, scrolls, treasures and so on), and so does each piece of equipment named
  on Status and Equipment. Skills show their element (earth, water, fire, wood, thunder, darkness), or a heart for
  recovery, a figure for support, or their weapon. The icons come from the game's own icon sheet on its disc image
  (Iso folder), the same way UI Suite's status effect icons do; without the disc image the lists show names only.

## 0.5.6 (test build)

- **Status and Equipment spacing**: the texts are sized with the same scale as their places, so the layout keeps the
  game's proportions and no text runs into another. A larger window (HUD Layout Editor) makes everything larger.

## 0.5.5 (test build)

- **Clicks no longer jump tabs**: the cursor walk uses only Up and Down. In the game, Left and Right switch tabs on
  every list screen.
- **Equipment, mouse-over**: resting the mouse on an item moves the game's cursor to it, and a box by the mouse shows
  the game's own Parameters and Added Effects for it, in the game's colours for higher and lower than what you wear.
  Click selects, double-click equips.

## 0.5.4 (test build)

- **Clicks in sub-menus and screen lists**: the arrow keys UI Menu presses to walk the game's cursor reached the game
  as number pad keys. They're now sent as the real arrow keys.
- **Equipment selection box**: the item the game's cursor is on (the equipped one, or one in the list below it) is
  highlighted and outlined. The game's Status screen has no cursor, so it has no selection to show.

## 0.5.3 (test build)

- **Mouse clicks** on the menu, its sub-menus and the screen lists: UI Menu sets the game's cursor, checks a moment
  later that the game kept it, and if not, moves it there with the game's own arrow keys, one press at a time.
  Double-click still uses the entry. Every key UI Menu presses (confirm, arrows) is now a real key press while the
  game has focus, as the menu button's already was.
- **Selection box**: the selected entry on the list screens has a bright outline as well as the highlight.
- Status and Equipment don't show a selection yet: Mod Tools 1.1.0 has a screen snapshot to find their cursors.

## 0.5.2 (test build)

- Diagnostics moved out: the Screen report and the Status and diagnostics section are now in the separate **Mod
  Tools** plugin. UI Menu only hands its status to Mod Tools when Mod Tools asks. The offline tests moved there too.

## 0.5.1 (test build)

- Settings and README brought up to date: the Screen report is now for the Shortcut, Card and Party screens, and the
  list of what is still the game's own is current.

## 0.5.0 (test build)

- **Status and Equipment** are drawn by UI Menu: the game's own texts for them, where the game puts them, in UI
  Menu's window and colours. The game's picture of them is hidden; its keys and controller work as always.
- Settings: Status and Equipment can be turned off on their own under Screens (they start on).
- Shortcut, Card and Party come in the next test builds.

## 0.4.1 (test build)

- The Skills, Items, Key Items and Discard screens list their entries in one column, a vertical list that scrolls.
  The tabs stay as they are.

## 0.4.0 (test build)

- UI Menu draws the **Skills, Items, Key Items and Discard** screens itself: the game's tabs and the list for the open
  tab (names and counts, in the game's order), with the entry the game's cursor is on lit. The game's own list and its
  help line are hidden while UI Menu draws the screen.
- The game's description of each entry shows on mouse-over. Optional: the selected entry's help under the list, for a
  controller.
- A click selects an entry or opens a tab; a double-click uses the entry (one press of your confirm key). The wheel
  scrolls the list. The game's keys, prompts and actions work as always.
- Settings: Screens, with each screen on or off, and the window's size. Move it with the HUD Layout Editor
  (UiMenu / Screens); "Show hidden game parts" can bring back the game's screens.
- Status, Equipment, Shortcut, Card and Party come in the next test builds.

## 0.3.2

- Screen report: also notes controller buttons (the first report was empty because it only watched the keyboard) and
  every change of the menu's page, popup or cursor, and writes what the hook sees.

## 0.3.1

- **Screen report** (settings): press Start, walk through the game's Items, Key Items, Skills, Status, Equipment,
  Shortcut, Area Info, Card and Party screens with the keyboard, then Save. The file
  (`data\pluginConfigs\UiMenu\menu-report.txt`) lists which navigation keys you pressed and which of the menu's
  numbers changed, so UI Menu can draw those screens itself next. It only reads, and pauses while you type in chat.

## 0.3.0

- The game's help line under the menu is hidden while UI Menu draws the menu. Hold the mouse over an entry to see the
  same help in a box instead (**Help on mouse-over**, on by default).
- The menu button opens the menu again: a click now sends the game's menu key as a real key press while the game has
  focus, because the game reads that key from the keyboard, not from window messages.
- The menu and the menu button no longer move by dragging during play. Move them with the HUD Layout Editor. Your
  current places are kept, and Reset menu place / Reset button place still work.
- The places found in the game are looked up again once, for the help line.

## 0.2.0

- Works with HUD Layout Editor 1.4.0: a lock set in the editor stops the menu and the menu button from being dragged,
  and the game's own main menu is listed under **Show hidden game parts and menus**, so you can show it again from
  there while UI Menu is on.

## 0.1.0 (UI Menu)

- The main menu that was UI Suite 0.3.0 is now its own plugin, UI Menu, with a low version number while it is tested.
  UI Suite is now Skill Bar, Chatbox Replacer, Status Effects Layout and Title Screen Black Bars in one plugin.
- Your menu settings are copied from UI Suite 0.3.0 (`data/pluginConfigs/UiSuite/config.json`) the first time.
- In the HUD Layout Editor the menu and its button are now **UiMenu / Menu** and **UiMenu / Menu Button**: place them
  again, or let HUD Layout Editor 1.3.2 carry the old positions over.
- For other plugins: `AppDomain` data `UiMenu.MenuOpen` (was `UiSuite.MenuOpen`).

## Before 0.1.0: UI Suite 0.1.0 to 0.3.0

The menu began as UI Suite 0.1.0 to 0.3.0: the M menu with the game's own entries and cursor, its sub-menus, the
Shortcuts button and the on-screen menu button. Everything it did is in UI Menu 0.1.0 and later, described above.
