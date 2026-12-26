# NPC windows: the template

UI Suite draws an NPC's own menu (Hungry Grunty first) as the shop window is drawn. Every step is described as plain
data, an `NpcPage`, and drawn by one function, `DrawNpcPage`
(`source/UiSuite/Modules/UiMenu/Plugin.NpcWindow.cs`). A new NPC needs no drawing code. It needs these four things:

1. Find the NPC's menu in the game: its draw function, its state (step, cursor, list top, count) and its texts. See
   `ScreenHook.FindGrunty` / `ReadGrunty` and the sharp text capture.
2. Each frame, build an `NpcPage` from that state.
3. Call `DrawNpcPage(page, game, anchor, actions)`.
4. Hide the game's own panels and text box while UI Suite draws (`SharpHidePanels`, `HideGruntyTextFor`).

Hungry Grunty (`Plugin.Grunty.cs`) is the reference: `GruntyPage` builds the page, and `DrawGrunty` routes the steps.
While Windows+ draws the shops, `DrawGrunty` hands every step to it instead (`Plugin.Plus.cs`, `PlusGrunty`).

Mistral (the scroll NPC: Talk / Shop / Identify) is drawn by the same function as the Treasure Dungeon exchange (one
of the sharp text windows): its step is a byte of its state (+0x227 in 0.1.825a, 11 steps), its command list and
Yes / No are static (text, length) tables. The game's Hungry Grunty function draws only Grunty (its Talk / Feed).

## The steps

| Step | Window | Drawn by |
|---|---|---|
| Talk prompt at the NPC | Command window with only Talk and the talk key | `DrawTalkPrompt` (the shop's) |
| Command list (Talk / Feed) | Command window, the cursor lit | `DrawCommandWindow` (the shop's) |
| Talk | The same window, the picked command lit, the words in its text column, page under page with a divider line between pages; a click on the words is the next page | `DrawCommandWindow` and the `Shop commands` text slot |
| A list (Feed) | The page: command column, list and right column | `DrawNpcPage` |
| A confirm (Yes / No) | The same page, with `Options` and `Question` filled | `DrawNpcPage` |

All these steps share one frame (`ExpandFrame`), so each step grows out of the one before and shrinks back into it.

## The page

```
+---------------------------------------------------------+
| HUNGRY GRUNTY  runes....................     [Esc Back] |  header (Back key cap)
+---------+------------------------------+----------------+
| Talk    | Golden Egg              x13  | Please select  |
|[Feed]   |[Grunt Mints              x4] | a quantity ... |  right column: Side
|         | Snakey Cactus           x10  |                |  (or Question while
|         | ...                          |      [  Yes  ] |   a confirm is up)
|         |                              |      [  No   ] |  confirm buttons
+---------+------------------------------+----------------+
 commands   rows (in view), cursor bar
```

| Field | What it holds |
|---|---|
| `Title` | The NPC's name, in the header. |
| `Screen` | Its Virtual Hitboxes screen (see below). |
| `Commands`, `Command` | The command column and the one picked to get here. Leave it empty for no column. |
| `Rows`, `Cursor` | The rows in view: `NpcRow(Name, Count, Colour, Index, Enabled)`. `Index` is the row's place in the game's list, and `Cursor` indexes `Rows` (-1 when the cursor is off screen). `Colour` is the game's (it dims rows that can't be taken). |
| `Side` | The game's words about the list (the right column, wrapped to its width). |
| `Options`, `Option`, `Question` | A confirm over the page, with its options in the game's order and its question. While it is up, the command column and the list dim and take no clicks. |

`NpcActions` says what clicks do:

| Action | Gets |
|---|---|
| `Row` | The row's game index |
| `Command` | The command's place in the column |
| `Option` | The option's place |
| `Back` | Nothing |

A click never sets the game's state directly. It walks the game's cursor there with its own keys and then confirms
(`StartWalk`, as `GruntyPick` does), so the game stays in charge.

`anchor` is where the command window was. A page with a command column opens there, growing to the right. Otherwise it
opens where the game draws its list (`game`, the first row's place on screen), moved by the HUD Layout Editor as the
shop is.

A window that another window opens can place itself and grow out of that window: `place` gets the window's size and
returns its top-left, and `growFrom` is the rectangle it grows out of when it opens and shrinks back into when it
closes. `window` gives it an ImGui window of its own, so a move made to the shop window in the HUD Layout Editor
doesn't carry over to it.

## Motion

Every motion is a critically damped spring (`Damp`). It doesn't depend on the frame rate, it keeps its speed when the
target changes mid-move (a step that comes while the last one is still moving bends into it), and it never overshoots.

| What | How | Constant |
|---|---|---|
| The frame between steps | Springs to the new size and place (shared with the shop's windows) | `ExpandTime` 0.075 s |
| A fresh open | Unrolls from its header and fades in | `ExpandFadeTime` 0.12 s |
| Cursor bar | Slides between rows; a row's text lights as the bar passes over it | `NpcBarTime` 0.06 s |
| Confirm | Rises into the right column's corner; the dim over the list fades with it, both ways | `NpcConfirmTime` 0.07 s |
| Right column | New words fade in | `NpcTextFade` 0.14 s |
| Close | When the NPC's window goes and nothing takes its place, the last page is replayed rolling up into its header and fading out (no clicks) | `NpcCloseTime` 0.2 s |

A page change snaps the bar instead of sliding it, so it doesn't fly across the window. That covers a different page
title or screen, a page not drawn for 0.3 s, and no cursor in view.

## Virtual Hitboxes

Every clickable part is a box on the page's `Screen`, so a key can be bound to any of them in the editor (Ctrl+F6),
and the box follows the window when the HUD Layout Editor moves or scales it. The ids are stable per screen:

| Id | Part |
|---|---|
| `Choice0`, `Choice1`, ... | The command window's commands (Talk / Feed step) |
| `Command0`, `Command1`, ... | The command column on a page (a click goes back and picks that command) |
| `Row0`, `Row1`, ... | The list's rows in view, top to bottom |
| `Confirm0`, `Confirm1`, ... | The confirm's options, in the game's order |
| `Back` | The header's Back key cap (presses the Back key) |
| `Text` | The NPC's words in the command window's text column while it talks (a click is the next page, with the Confirm key) |

Hungry Grunty's screen is `Hungry Grunty`.

| Step | Boxes |
|---|---|
| Talk / Feed | `Choice0` Talk, `Choice1` Feed |
| Talk | `Text` (next page) |
| Feed list | `Command0` Talk, `Command1` Feed (lit, no box), `Row0`..`Row7`, `Back` |
| Yes / No | `Confirm0` Yes, `Confirm1` No, `Back` |

## Rules

- **Never in the way:** a step UI Suite doesn't know stays the game's own. When the state can't be read, `DrawGrunty`
  returns false and the game draws.
- **Live texts only:** the NPC's words count only while the game draws them, and texts read with broken characters
  are dropped. The game leaves old, freed texts in its windows.
- **Colour marks:** the game's colour marks (`#Y`...`#W`) are removed when its text windows are read
  (`ScreenHook.StripColourCodes`).
- **Ending a visit:** a visit ends when the game's talk prompt is up again (`GruntyEndVisit`). The command window's
  words are cleared then, so the next talk prompt starts empty.
- **Mod Tools:** diagnostics go to Mod Tools through the probe (`gruntyWhy`), never into the window.
