# Modular Window (Windows+): design and status

One window template for UI Suite's replacements of the game's interactive windows (shops, NPC talk, Hungry Grunty,
the Chaos Gate, the town player menu, the Personal menu's screens): a shell that hosts modules, sizes itself to them,
and runs each button as one game action without Virtual Hitboxes.

Status (2027-01-01, UI Suite 2.6.3): built and released as **Windows+**, a part of UI Suite of its own (section 7),
in `source/UiSuite/Modules/WindowsPlus/`. It needs the Core Pack and Windows Basic on. It is open to every player since
UI Suite 2.6.2 (before, only with a developer key), and each of its windows is off until the player turns it on.

Windows+ draws these windows today (section 7a):

- shops and storage;
- Hungry Grunty and Mistral;
- the Chaos Gate;
- the title screens: the login box, the World screen menu, RANKING and character select;
- character creation.

Still to come:

- the Personal menu's screens, with docking;
- the town player menu;
- BBS and GUILD;
- icons in the item list;
- tier B handlers.

Sections 1 to 6 are the design as proposed (Phase 1, 2026-12-25). What was built is in 7a.

## 1. What exists today (built on, not replaced)

UI Suite's UiMenu module (`source/UiSuite/Modules/UiMenu/`) already has most of this, spread over separate windows:

| Piece | Where | Becomes |
|---|---|---|
| Data-driven NPC page (`NpcPage`, `NpcRow`, `NpcActions`, `DrawNpcPage`) | `Plugin.NpcWindow.cs` | The model for modules: a window is data, drawn by one function |
| Frame spring between steps, open / close motion (`ExpandFrame`, `Damp`, `PopOpen`) | `Plugin.Expand.cs`, `Plugin.NpcWindow.cs` | The shell's resize and lifecycle motion |
| Header with runes, edges, plates (`HeaderTitle`, `DrawEdge`, `DrawWindowFrame`, palettes `Scheme`, `Look`) | `Plugin.Draw.cs`, `Plugin.Frame.cs` | The shell's header, body and footer look |
| Command window (Talk / Buy / Sell / Feed) | `DrawCommandWindow` (`Plugin.ShopCommands.cs`) | ActionList module |
| Shop list, quantity, OK / Cancel, help box text | `Plugin.Shop.cs`, `Plugin.ShopConfirm.cs`, `Plugin.HelpBox.cs` | Commerce + Inspector modules |
| Talk box words, pages | `Plugin.TextSlot.cs`, Grunty's talk | TextReader module |
| Chaos Gate windows (panels, lit row, jewels), gate prompt, town card and menu | `Plugin.Gate.cs`, `Plugin.Town.cs` | Gate module; town menu is an ActionList |
| Skills / Items / Key Items / Discard / Status / Equipment screens | `Plugin.Screens.cs`, `Plugin.Pages.cs` | Inventory and Equipment modules |
| The game-side half: captures (texts kept, sprites recorded / skipped), state readers, cursor reads | `ScreenHook.cs`, `MenuHook.cs` | Flow adapters (section 5) |
| Who draws a window | Window Control keys via HudEditorLink (`MayDraw`, `Offers`) | Unchanged: each ported flow keeps its window id |

The framework is mostly an extraction: one shell and a module interface that these windows move onto, one at a time.

## 2. Server rules and the action model

Rules (ChaosGate `docs/PLUGINS.md`, Re-Epitaph): no automation (nothing that plays for the player), no hidden game
information, nothing that replaces a mechanic or an earned / bought item, never the login or server address, no game
file changes. The accepted reading so far (server-rules-check-MODS.md, the Companion's check): **one player input
makes one game input**; no macros, sequences, auto-repeat or timers that act; the game stays in charge of every step.

What a click can do, from safest to riskiest:

| Tier | What a click does | Today | Rules |
|---|---|---|---|
| A. Cursor + one confirm | Writes the game's own cursor for that list (the value its arrow keys set), then posts the confirm key once. Falls back to walking the cursor with arrow keys when the write isn't kept. | Every UI Suite click (menu, screens, shop, Grunty) | Passed (one click = one game step). The arrow-key walk is several presses for one click: acceptable so far, but it is the "sequence" this design should remove. |
| B. The game's own handler, once | Calls the window's own "entry chosen" routine with the entry index, as its confirm key would, so the game's checks run (money, bag space, the confirm it asks). | Not used; the handlers are not found yet (game-windows.md lists draw functions only) | Probably fine (one click = one game step, game code validates), but new: **needs staff sign-off** before shipping. |
| C. Writing outcomes or sending packets | Sets money / items / warp state, or calls the network send | Never | **Out.** Bypasses the game's checks, can desync with the server, and is packet injection. |

Proposal:

- **The framework binds every button to an `IGameAction`**, never to a key sequence and never to Virtual Hitboxes.
  Both tiers are built (decided 2026-12-25). Tier A (`CursorConfirm`): cursor write plus exactly one confirm, no
  arrow-key walk when the write is kept (the walk stays only as the fallback). Tier B (`NativeCall`): per window, once
  its handler is found (Mod Tools research, documented in game-windows.md) and checked offline; it calls the handler
  once, on the render thread, only while the game's window is in the step the handler belongs to, and falls back to
  tier A when that can't be checked. A window switches from A to B without its modules changing. Each tier-B action
  has its own setting (off by default until it has been tested in game) and is listed in
  server-rules-check-MODS.md before a release, for sign-off by dothackEpitaphDev (the server's developer; tier B
  affects that project), before any release that calls one.
- **One click is one game step.** A click never chains steps (no "Buy 3 of X" that opens Buy, picks X, sets 3 and
  confirms by itself). The multi-step flows stop being multi-step *for the player* because every step's choices are
  already on the window (the command column, the list, the quantity, OK) and each is one click, not because the
  framework runs the steps for them. The quantity selector writes the game's own quantity value (decided), as the
  cursor is written; OK is still the player's click.
- **Live game state only.** Modules show only what the game shows for that step (rule 2): the shop's list and the
  help text it draws, the inventory and equipment the Personal menu shows. No values the game never displays.

## 3. Lifecycle

```
            (flow adapter sees the game's window)
   Closed --Open(ctx)--> Opening --(pop / unroll done)--> Open
     ^                                                     |  each frame: Update(ctx) -> Layout -> Render
     |                                                     |  a step change: modules swap, frame springs to the new size
     +------(roll-up done)------ Closing <---Close()-------+  (the game's window went, nothing replaced it)
```

- `Open(WindowContext)`: called on the first frame the adapter sees the game's window. Starts the pop / unroll
  (`PopOpen`, `ExpandFadeTime`), snaps the frame to the anchor (the game's window place, moved by the HUD Layout
  Editor).
- `Update(WindowContext)`: once a frame before drawing. The adapter refreshes the window's state from the game
  (captured texts, cursor, list, step) and each module reads its part. Returning false hands the frame back to the
  game ("never in the way": a step nobody knows stays the game's).
- `Layout`: each module returns a `LayoutRequest` for the width it is offered; the shell sums them into regions and
  springs its frame to the result (`ExpandFrame`, `Damp`, `ExpandTime`), clamped to the screen with scrolling past a
  maximum height.
- `Render`: header, then each region's module, then footer. Clicks are hit-tested by the shell on the regions the
  modules reported (`ActionSlot`s) and run through their `IGameAction`.
- `Close()`: the last frame is replayed rolling up into the header (`NpcCloseTime`), no clicks.

## 4. Types

```csharp
/// The window: a shell, the modules it hosts now, and the adapter that feeds them from the game.
sealed class ModularWindow
{
    string Id;                      // stable, also its ImGui name ("Shop##UiMenu") and Window Control id ("shop")
    WindowState State;              // Closed, Opening, Open, Closing
    ShellOptions Shell;             // title, context line (NPC name, money), back key cap, footer text
    List<IWindowModule> Modules;    // in order; the adapter sets them per step
    void Open(WindowContext c); bool Update(WindowContext c); void Render(WindowContext c); void Close();
}

/// A module: draws one part of the window and reports where its clickable parts are.
interface IWindowModule
{
    string Id { get; }                              // "commands", "list", "inspector", "text", "confirm", ...
    Dock Dock { get; }                              // Left, Body, Right, Bottom, Overlay (a confirm over the body)
    LayoutRequest Measure(WindowContext c, float offeredWidth);   // min / preferred width, height, scrollable?
    void Render(WindowContext c, Rect region, ModuleOutput o);    // draw; o.Slot(rect, action) for each clickable part
    bool Dims { get; }                              // true: the modules under it dim and take no clicks (a confirm)
}

record LayoutRequest(float MinWidth, float Width, float Height, bool Scrolls, float MaxHeight = 0);

/// What a click does, bound by the adapter (section 2).
interface IGameAction
{
    bool Available { get; }    // greyed when false (the game's greyed entry, a confirm up elsewhere)
    void Run();                // exactly one game step
}

/// Per frame: the game, the palette and fonts (UI Suite's Look / SuiteText), the HUD Layout Editor anchor and scale,
/// the time, Window Control's MayDraw for this window, and the shared events modules use to talk.
sealed class WindowContext { ... }
```

Modules talk only through the context's small event bus (`Selected(index)`, `Hovered(index)`), so the Inspector
follows the list's lit row without either knowing the other.

## 5. Flow adapters (the game-side half)

An adapter owns a game window's hooks and turns its state into modules and actions each frame. The capture and state
code stays in `ScreenHook` / `MenuHook`; an adapter is the part of today's `DrawShop` / `DrawGrunty` / `DrawGate` /
`DrawTown` that reads state and decides the step.

| Flow | Window id | Modules per step | Actions (tier A now) |
|---|---|---|---|
| Shop / storage | `shop`, `talk` | Talk prompt: ActionList (Talk). Commands: ActionList (Buy / Sell / ...) + TextReader (talk words). Buy / Sell: ActionList (commands, lit) + ItemList (price, count, owned) + Inspector (help text, the game's comparison) + Quantity + Confirm | Cursor + confirm on the command or row; quantity per section 2; OK / Cancel |
| NPC talk, Hungry Grunty | `talk`, `grunty` | TextReader (pages, next page) + ActionList (commands) + ItemList (Feed) + Confirm (Yes / No) | As today's `GruntyPick`, without the walk where the write holds |
| Chaos Gate | `gate` | ActionList (Random Word / New Keyword / Word List / Warp History / Switch Server) + GateWords (Part A / B / C) + GateStatus (jewels) + Confirm ("Warp to this server?") | Cursor + confirm; the warp happens only on the game's own OK |
| Town player menu | `town` (new id) | PlayerCard + ActionList (Send / Receive Card, Party Invite, Inspect, Trade) | Cursor + confirm |
| Personal menu screens | `menu`, `screens` | ItemList (Items / Key Items / Discard tabs) + Inspector; Equipment; Status | As today's screens (already cursor writes) |

Docking (Phase 3.4): an Inventory or Equipment module can be added beside a Shop or NPC window only while the game
shows that data in that step (for example the shop's Sell list, or the comparison it draws). A module never opens a
game screen by itself to fetch data.

## 6. Without Virtual Hitboxes

- The shell hit-tests its own `ActionSlot`s in the window's ImGui rect, after the HUD Layout Editor's move and scale,
  with the same guards Virtual Hitboxes has today (not through another plugin's window, the Insert menu, or the game
  in the background; nothing while a text box is open).
- Keyboard and controller keep working because the game still has the cursor: the lit row is always the game's.
- The slots are still published to the HUD Layout Editor's box list (Virtual Hitboxes, merged into it) as
  display-only boxes (`FlagSelfClick`, decided), so players can bind a key to a button and see it in the editor; the
  click itself always runs in the framework, never through the box.

## 7. Where it lives and the test harness

- **Windows+** is a part of UI Suite of its own (decided), beside Status effects, Skill bar, Chat box, Title bars and
  Main menu: `source/UiSuite/Modules/WindowsPlus/`, its own `IModule` with its own settings file
  (`windows-plus.json`), its own Overview switch and settings page in the shared window, and its own Window Control
  offers (`shop`, `talk`, `grunty`, `gate`, `town`, `screens`, as each port lands).
- It uses UI Suite's fonts (`Suite/Fonts`, `SuiteText`), palettes and window Look, so it lives in UI Suite, not in
  `source/Shared`.
- **One owner of the game's hooks.** The captures, cursor reads and state readers stay in the Main menu part
  (`ScreenHook`, `MenuHook`; a game function can be patched only once). The Main menu part exposes them to Windows+
  through an internal interface (`IGameWindows`: state, texts, sprites, cursor writes, the capture budgets). For a
  window Windows+ draws, the Main menu part keeps capturing but stops drawing it (`MayDraw` false for its own part, as
  with Window Control's choice). With Windows+ off, everything is as today.
- Test harness: per CLAUDE.md, tooling goes into Mod Tools. Mod Tools gets a "Modular window test" card (Developer
  page) that writes a sample window description (title, module list, row count, text length, which actions log) to an
  AppDomain key; UI Suite keeps only a dormant tap that draws that sample through the framework while the key is set,
  and reports each action's `Run()` back through the same key instead of touching the game. Off by default, and
  inert without an unlocked Mod Tools.
- Offline tests: layout (sizes, docking, scrolling, clamping) and action routing are pure C# and get unit tests beside
  `tests/UiMenu`.

## 7a. As built (Phase 2)

| File | What |
|---|---|
| `Framework/Layout.cs` | `Dock`, `RectF`, `LayoutRequest`, `ShellMetrics`, `WindowLayout.Compute` (columns Left / Body / Right, Bottom, Overlay; width shrink order body, right, left; height squeeze of scrolling modules, body first, never below their minimum; `Clipped` when even that isn't enough). Pure. |
| `Framework/Motion.cs` | `Motion.Damp` (the Main menu part's spring), `EaseOut`, `Lifecycle` (Closed / Opening / Open / Closing; reopening mid roll-up unrolls from where it is). Pure. |
| `Framework/Actions.cs` | `IGameAction`, `LocalAction`, `CursorConfirm` (tier A: write, settle 0.25 s, hold 0.05 s, one confirm; optional walk fallback, 3 s timeout; gives up when the window changes), `NativeCall` (tier B with its own on switch and step check, tier A fallback; an exception counts as a failed call), `ActionRunner` (one at a time, a click while one runs is ignored). Pure. |
| `Framework/WindowContext.cs` | Per-frame context, painter in UI Suite's palette and fonts, `WindowEvents` (selected / hovered per module), `ModuleOutput` (slots), `IWindowModule`. |
| `Framework/ModularWindow.cs` | The shell: header (title, glyphs, context), footer, plate / edge or UI Suite's window frame and Look button, unroll and fade, size spring, HUD Layout Editor move and scale (`HudEditor.SelfPlaced:` / `HudEditor.Move:` + its panel), hit test per slot (ImGui items, so other windows in front take the click), dimming under a `Dims` module, wheel routing, display-only Virtual Hitboxes boxes under its own owner `UiSuite.WindowsPlus` (so it never takes the Main menu part's screen). |
| `Modules/Modules.cs` | `ActionList`, `ItemList` (two right columns, scroll bar, view follows the game's lit row, wheel moves the view only), `TextReader` (wrap, scroll, Next / Close page button), `Inspector` (follows another module's hovered or lit row), `Quantity` (- / + write the value through the flow's action), `Confirm` (overlay, dims the rest). |
| `Plugin.cs`, `Config.cs` | The Windows+ part (`windows-plus.json`: `KeyBoxes`, `MaxHeight`), its settings page, its window look `windowsplus`. |
| `Plugin.Sample.cs` | The dormant harness tap (keys `UiSuite.WindowsPlus.Sample.v1`, `.SampleLog.v1`, `.SampleState.v1`); only while Mod Tools is active. |
| Mod Tools `WindowsPlusHarness.cs` | Developer page card "Windows+ test": presets, modules on / off, rows, commands, text length, pretend cursor, tier A write kept / walk, tier B; shows the sample's state and regions, and every finished action. |
| `tests/WindowsPlus/WindowsPlusTest` | 42 offline checks of layout, motion, lifecycle and the action tiers (`dotnet run -c Release`). |

### Phase 3.1: shops (as built)

| File | What |
|---|---|
| `Modules/UiMenu/GameShop.cs` | The bridge: `ShopStep` (Prompt, Commands, Talk, List, Confirm), `ShopView` (title, anchor, text size, commands + lit, rows + lit with each row's game index, other panels, help / NPC text with page starts, choices + lit, and the game's side as delegates: shop cursor read / write, choice cursor, key press now / queued, item description), `GameShop.Want` / `Wanted` / `Fresh` / `Status`. |
| `Modules/UiMenu/Plugin.Plus.cs` | The Main menu part's half: fills the view from `DrawShop` (prompt, list, frozen list under an OK / Cancel), `DrawChoices` (live command list, the shop's OK / Cancel), `DrawMenuTalk` (Talk picked), takes the help box through an inline text slot (`Windows+`, never drawn by the slot pass), turns the coin / bag marks back into words. While Windows+ wants the shops the part keeps every capture on (`ReplaceShops` / `ReplaceShopChoices` / `ReplaceHelpBox` or'ed with it) and draws none of them. |
| `ScreenHook.SetShopCursor` | The shop list's cursor, compare-exchanged from the value read (as `SetTopCursor` does). |
| `Modules/WindowsPlus/Flows/ShopFlow.cs` | The modules per step: commands (Prompt: Talk = `KeyPress` of the Talk key; Commands: `CursorConfirm` with no write, walked), text reader (greeting / NPC words, Next = confirm key once in Talk), item list (rows `CursorConfirm` with the shop cursor write, walk fallback), details, inspector, help line, Confirm (choices walked). |
| `Framework/Actions.cs` | Added `KeyPress` (one key, tier A without a cursor), `KeyWalk` (one arrow press, the next once it landed or after 0.25 s: the game drops some) and `MouseGate` (no key to the game until the mouse buttons have been up 0.06 s: seen in game, Talk pressed while the button was still down did nothing). |

In game (2026-12-25, Item Shop, Elf's Haven): every step drew and every click did its one step; Cancel bought
nothing; Talk's pages and Next; storage's command lists. Storage's lists have five pages turned with Left / Right (the
first, Items, was empty the first time, which looked like missing rows): ShopFlow adds a Pages column (one key press
each) while Store / Withdraw / Deposit is lit, and "Nothing on this page" when the page has only its name
(`ShopRowView.Tab`). Rows are matched to the game's list by the catalog name of the lit item, or, when every entry is
shown, by their place (items the catalog doesn't know). The shop's and help box's texts decode the game's Shift-JIS
marks (`ShiftJisMarks`: Δ as the font's △, the other Greek letters, full-width ASCII, the common symbols). The quantity is the int32 at State + 0x514 (`ScreenHook.ShopQuantity`; found with Mod Tools'
`StateDump`); its limit (99 less what you carry) isn't stored there, so the Quantity module's - / + press the game's
Up / Down once instead of writing it (the decision to write stays open for a value whose limit can be read).

Not built yet, as of Phase 3.1:

- icons in the item list;
- a player card module (and its port);
- Inventory / Equipment docking;
- tier B handlers (none found yet).

The Chaos Gate came with Phase 3.3 (its STATUS gems are `GateStatus`).

### Phase 3.2: NPCs (as built)

- Hungry Grunty: the Main menu part's Grunty reader (`DrawGrunty`) fills `GameShop.View` while Windows+ wants it
  (`PlusGrunty`), so `ShopFlow` draws it with no flow of its own: step 0 is Commands (live), its words Talk, step 2
  List, step 3 Confirm. The view's cursor delegates read Grunty's state while `_plusGrunty` is set (its list is walked
  with its keys, its cursor isn't written); the inspector takes the catalog's description by the row's name.
- Mistral (Talk / Shop / Identify, the scroll NPC by the canal) is the "Treasure Dungeon exchange" window's function:
  an 11-step state (byte +0x227), static (text, length) tables for its command list and Yes / No. Built (UI Suite
  2.5.0): its Talk / Shop / Identify and its talk, with Next for the next page, in Windows+' window (*Mistral in
  Windows+*); its Shop and Identify lists stay the game's own for now. With Windows+ off, Windows Basic draws Mistral
  as a shop (2.6.0).

### Phase 3.3: the Chaos Gate (as built)

- `UiMenu/GameGate.cs`: `GateView` (step Prompt / Screen; panels of rows, `ListPanel` and `Lit`, `Scrolls`,
  `Status` rows of gem colours, `Box` lines) and `GameGate` (Want / Wanted / Fresh, Status), as `GameShop`.
- `UiMenu/Plugin.GatePlus.cs`: while Windows+ wants the gate, `DrawGate` runs its own-windows captures (sprite mode
  3, the description box hidden) and fills the view instead of `DrawGateCard` / `DrawGateWindows`. A panel's rows are
  its texts and sprite strings grouped by height; the panel holding a cursor bar is the list, its lit row the bar's;
  a list row in dark grey or a colour (the menu's pink Word List) is dimmed; STATUS's host panel becomes label rows
  with a gem per column. `ReplaceChaosGate` includes `PlusGate` (as `ReplaceShops` includes `PlusShop`).
- `WindowsPlus/Flows/GateFlow.cs`: Prompt is an ActionList with Investigate (KeyPress Talk key). Screen: a list of up
  to 6 rows without a scroll bar is an ActionList (Back appended), a longer or scrolling one an ItemList (< > are one
  Up / Down press each) with Back beside it; the other panels are TextReaders on the right ("label:" and its value on
  one line), STATUS is `GateStatus`, the box a TextReader at the bottom. Picks are CursorConfirm with a KeyWalk whose
  retry is 0.9 s, valid only while the same list (place and length) is up.

### Character creation (as built, 2026-12-27)

- `UiMenu/GameCreate.cs`: `CreatePlusView` (step, the lit class and its description line, the look's choices and row,
  points left, the points row, points put in and the shown value per stat, the name, its hint, a question and its
  choices; the game's panel for the step and the 4:3 picture's corner) and `GameCreate` (Want / Wanted / Fresh,
  Status), as `GameGate`. `CreateNames` holds the names the game draws as sprites (classes, Height T / A / S = Tall /
  Average / Short, Width B / N / S = Big / Normal / Small, the stats).
- `UiMenu/ScreenHook.Create.cs`: finds the creation manager's step switch (its step byte and 12-case jump table); the
  CLASS, point allocation and name steps by their sharp windows' functions (the sharp hook records rdx too, so the
  manager is the last rdx seen), the look step by its row code. Reads the class cursor, the look's Type / Color /
  Height / Width and row, points left, the row and each stat's points put in.
- `UiMenu/Plugin.Create.cs`: fills the view every frame creation shows. Windows Basic (`ReplaceCreate`, off, Window
  Control `createbasic`) hosts `CreateFlow(placed: true)` over the game's own panel for the step; Windows+ (`Create`,
  off, `createplus`) hosts `CreateFlow(placed: false)`. Either host skips the sharp texts under its panel; both
  leave the name's questions to the game (their cursor isn't read yet). Keys go to the game as `WM_KEYDOWN` /
  `WM_KEYUP` posted with the scan code (and the extended bit for the arrows), held 0.12 s: CLASS took neither
  SendInput's nor ChaosGate's posted keys.
- `WindowsPlus/Flows/CreateFlow.cs`: one module per step (Class, Character Edit 1, Character Edit 2, Name). The window
  is opaque and at least the game's panel (`ModularWindow.MinSize`: the look panel is the game's own drawing, with no
  sharp window to hide), scaled to the game's text and fitted per step: Windows Basic's into the panel, Windows+'
  above the bottom of the 4:3 picture.
- `WindowsPlus/Modules/CreateModules.cs`: `CreateWalk` walks the game's cursor: Up / Down to the row, then Left /
  Right to the choice, one press at a time (again after 0.25 s if the game dropped it; given up after 4 s or when the
  step changes), then the confirm when asked. `PassOk` ends a value walk once it reached or passed the target (a
  stat's +/- aims at its own points-put-in count, since the shown value only rises when a stat's bar fills). The
  modules: Class (Windows Basic: < >, the lit class's line, Choose; Windows+: the six classes), Character Edit 1
  (Type A-H, six colour swatches, Height, Width, Done), Character Edit 2 (points left, each stat's value with "+n",
  - / +, Done, Cancel), Name (the typed name with UI Suite's own blinking caret, the hint; Windows+ adds OK).

### The title screens (as built, UI Suite 2.5.0 to 2.6.2)

- `WindowsPlus/Flows/LoginFlow.cs` and `TitleFlows.cs`, fed by the Main menu part's views in `UiMenu/GameTitleScreens.cs`
  (`GameLogin`, `GameWorld`, `GameChars`, `GameRanking`: Want / Wanted / Fresh / Status, as `GameShop`).
- **Login box** (`loginplus`): the fields and the status line. Players Online and the password are shown as runes,
  one per `*`.
- **World screen menu** (`worldplus`): LOBBY / GUILD / BBS / RANKING / QUIT, with the game's cursor and the lit entry's
  help line.
- **Character select** (`charsplus`): the card, Start / Delete or Select, Back, and its questions as a Confirm.
- **RANKING** (`rankingplus`, 2.6.2): the categories (a click walks the cursor there and opens one), then the Top 100
  with place, name and score in an ItemList. The cursor, count and first row in view are read from the game's list
  (`ScreenHook.ReadRanking`). The window takes Windows Basic's box (`MinSize`) and has a Back button. A known flaw: on
  the categories page the lit bar is only as wide as the longest entry, because modules aren't stretched to the
  window's width.

## 8. Phases

Status: 1 and 2 are done. 3 is done for shops, NPCs (Grunty, Mistral) and the Chaos Gate, with the title screens and
character creation added beyond the plan; the Personal menu screens and docking are still to do. 4 has found no tier
B handler yet.


1. This design (now). Decisions below.
2. Framework + modules (Shell, TextReader, ActionList, ItemList, Inspector, Quantity, Confirm) + harness + tests,
   with no game window moved onto it yet. Build per `source/UiSuite/BUILDING.md` and `.work/package.sh`.
3. Ports, one at a time, each tested in game before the next: shops, NPCs and Grunty, Chaos Gate, the Personal menu
   screens (docking last). A port keeps its window id and Window Control offer, so "game" still hands the window back.
4. Tier B research (Mod Tools only, in parallel): find each window's own "entry chosen" handler, document it in
   game-windows.md, and ask staff before any adapter calls one.

## 9. Decisions (Xero, 2026-12-25)

1. **Action tiers:** both A and B (section 2), B per window behind its own setting and listed for staff sign-off.
2. **Quantity:** written directly as the game's own value.
3. **Key binds:** display-only boxes stay in the HUD Layout Editor; clicks run in the framework.
4. **Order:** shops first, then NPCs and Grunty, the Chaos Gate, the Personal menu screens.
5. **Packaging:** a separate part, Windows+, inside UI Suite.


## Window template and scroll boxes (as built, 2026-12-25)

- `WindowTemplate` (Framework/Template.cs): one object every window follows, set on `ModularWindow.Template` each
  frame from Windows+' active preset (the editor's sample gets the preset being edited). It holds: module places per
  kind (`ModuleRole`: Commands, List, Text, Inspector, Status, Quantity, Confirm; column, order, shown; overlays and
  dimming modules are never moved or hidden), shell sizes in units (header, footer, padding, gap, smallest width, row
  spacing, text size, window size, rounding), scroll settings, colour overrides on top of Menu Colours
  (`Apply(palette)`), and motion times (`Lifecycle.OpenTime` / `CloseTime`, resize spring). `Clamp()` keeps a
  hand-edited file safe. Default's values are the look before the template, so Default changes nothing.
- `ScrollBox` (Framework/ScrollBox.cs): the view of a scrolling module (top row, rows in view), its wheel, the follow
  of the game's cursor, and its gutter (bar, arrows, both, none). Arrows are slots with `LocalAction`s (view only, no
  game step); the bar is dragged through the system's left button state. ItemList and TextReader use it.
- Presets live in Windows+' config: `Templates` (name + template) and `ActiveTemplate` ("Default" built in); keys are
  only added. The editor (Plugin.Template.cs) is a normal ImGui window in the settings kit's look, opened from the
  settings page, with a sample ModularWindow beside it that never touches the game.

## Windows Basic: the template on the game-placed windows (as built, 2026-12-25)

- The Main menu part (UiMenu) is "Windows Basic" to players; ids, files and settings keys are unchanged (`menu`,
  `UiMenu`, `ui-menu.json`, look keys). Windows Basic is what reads the game (draw hooks capturing what the game draws
  this frame, the game's own list builder, the HUD state a window is drawn from); Windows+ gets its shops and gate
  from the same captures (`GameShop.View`, `GameGate.View`), so Windows+ shows nothing while Windows Basic is off.
- `Modules/UiMenu/BasicStyle.cs`: the paint layer every Basic window calls (LitRow, HoverRow, HeaderBand, Plate,
  Footer, ScrollBar, motion times) from `BasicStyle.T`, the active Basic template, set once a frame. HeaderH, RowH,
  FooterH and Pad follow the template (built-in values give the old 34 / 30 / 40 / 8); `LookScale` and `_tk` multiply
  UI Suite's window looks by the template's Window size and Text size. Shops, NPC talk, the gate and character select
  keep their own sizes (they follow the game's panels) and take the look only.
- `WindowTemplate` gains `LitStyle` ("Bar" / "Gradient") and `FooterHints` (keys only added). Windows+'s
  `WindowContext.LitRow` honours `LitStyle` too.
- `Framework/TemplateEditor.cs`: the editor shared by both parts (presets through delegates, the settings card, the
  editor window and its sample). Windows+ passes `layout: true` (the module layout card); Windows Basic passes false
  and hides Gap and Smallest width. Basic presets: `Templates` / `ActiveTemplate` in UiMenu's config.
- `ModuleContext.PartOn` / `TurnPartOn`: a part asks whether another is on, and can switch one on (never off); used
  by Windows+ for its "Windows Basic is off" card, button and notice.
