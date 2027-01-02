# Simple-ModLink: design and status

One shared link that every Xero mod compiles in, so our mods, and other people's, play nice together and keep working
across client versions.

**Status:** step 1 (Hooks and Sites) is built, 2027-01-01: `source/Shared/ModLink/Hooks.cs` and `Sites.cs`, used by UI
Suite 2.6.3, HUD Layout Editor 1.8.3 and Mouse Look 2.0.2; Mod Tools 1.5.4 shows the hook list. Steps 2 to 4 are still
design.

## Why

Today the mods talk through about 40 separate AppDomain keys, three link classes (HUD Editor, Virtual Hitboxes, Mod
Tools) and several private handshakes (UI Suite's menu hook owner, Mouse Look's grab). Each hook into the game's code is
made its own way. On 2027-01-01 that cost us:

- Three UI Suite hooks sat on the first bytes of game functions that Gear Specific Shortcuts, Word List Notes, Trade
  Tabs and Chaos KBM look for, so their features stayed off without a word.
- Mouse Look and Chaos KBM both held the mouse, and the game stuttered.
- The client update (0.1.825a_1) broke signatures one mod at a time (menus, skill bar), each found and fixed by hand.

## What it is

`source/Shared/ModLink/`, compiled into every mod (as `SettingsKit.cs` is). Five parts:

### 1. Hooks: the one way to change the game's code

- **Hook the calls, not the function.** `ModLink.Hooks.AtCalls(name, fn, calls, cave)` re-aims the game's `call`s to a
  cave, which ends with a jump to the function's own start. The first bytes stay as the game has them, so other mods
  can find them and patch them, and their patch runs after ours. This is the code now in
  `UiSuite/Modules/UiMenu/ScreenHook.cs` (`HookCalls`) and `MouseLook/CameraFeed.cs`, moved here.
  - Only the rel32 bytes that change are written. ChaosGate writes only inside one aligned 8-byte block; a call whose
    changed bytes cross a block goes through a 5-byte stub in the game's int3 padding, checked still int3 first.
  - Unhooking goes in reverse order (the call first, then its stub), so no call lands on an int3.
  - Used only where the game calls the function directly. The finder counts calls, jumps and pointers, and falls back
    to an entry hook otherwise.
- **Mid-function hooks** (`ModLink.Hooks.At(site, displaced, cave)`) for the rest. They replay the displaced bytes,
  refuse RIP-relative ones, and check the 8-byte block rule up front.
- **Entry hooks are the last resort**, and chain when another mod is already there: if the start holds a `jmp` into
  someone's cave, we take that over and go on through it, not give up.
- **The hook list:** every hook is published under `ModLink.Hooks.v1` (owner, kind, function, site, cave). Mod Tools
  shows it. Two mods of ours wanting the same spot are told, with both names, instead of failing silently.

### 2. Sites: signatures that survive client updates

- `ModLink.Sites.Find(name, fallbacks[])` tries each client's signature in order (newest first, as now with "new
  signatures are fallbacks after the old ones"). Then it checks the result, for example "one match, aligned, the
  expected bytes around it".
- The places found are cached per exe build (stamp, size and the finder's version), as `screen-sites.txt` does. One
  file, `pluginConfigs/xero-sites.txt`, is shared by every mod, so a second start doesn't scan at all.
- Every finder gets an offline test that runs it on both clients' exes (like the skill bar's `SkillBarTest`), so a new
  client shows what broke before anyone starts the game.

### 3. State: shared values with one naming rule

- `ModLink.State.Publish<T>(name, value)` and `Read<T>(name)`, with keys `ModLink.<Name>.v<N>`. Keys are only ever
  added, never changed (the `SettingsHub.HubVersion` rule). A new shape gets a new `vN`, and the old one stays
  published for a while.
- The first ones are the values that exist today: `GameMenu` (a menu is up, with the game's own switch at HUD +0x51BC),
  `PieceMoves`, `Palette`, `HookOwner`, and the mouse grab.
- The old keys keep being written for a release or two, so older copies of the mods keep working.

### 4. Peers: other people's mods

- `ModLink.Peers` says which other mods are switched on (ChaosGate's plugin list) and reads their shared keys:
  `ChaosGate.HudTheme`, `ChaosGate.AddOnsMenu.Entries`, `ChaosGate.<Mod>.Notes`.
- **One owner per resource:** the mouse, the camera, the menu skin and the chat box. Each has an owner choice like
  Mouse Look's Mouse grab (Auto: a mod the player already had on keeps it; or this mod; or never). It's the same
  pattern for every resource, with the same settings card.
- Our mods add themselves to the AddOns Menu list when it's there, so they show up where the other mods' players look.

### 5. The old links

`HudEditorLink`, `VirtualHitboxesLink` and `ModToolsLink` stay as they are on the outside (their keys are a published
protocol), but become thin layers over Simple-ModLink, so there's one place to fix.

## Testing it

`source/ModLinkTest` is a developer plugin (never in the plugin lists). Ten seconds after it loads it checks, in the
running game:

- that the hook list reads;
- that a function another mod hooks is refused, naming that mod;
- a pass-through hook at the 52 calls of the game's shared list routine (+0x7AB9E0), put in and taken out again, with
  every call checked both ways;
- the sites cache (finder, cache, new finder version);
- that a stale owner is ignored.

It writes PASS / FAIL to the log and to `pluginConfigs/ModLinkTest/results.txt`. First run, 2027-01-01: 15 passed, 0
failed.

## For other modders: reading the hook list

Plain data in the AppDomain, readable from any plugin without our code:

- `ModLink.Hooks.v1.Owners`: `string[]`, the mods that publish hooks.
- `ModLink.Hooks.v1.<Owner>`: `string[]`, one line per hook: `name|kind|function|site,site,...|cave` (addresses in
  hex; kind `calls`, `entry` or `mid`).
- `ModLink.Hooks.v1.<Owner>.tick`: `long[1]`, `Environment.TickCount64` of that mod's last frame. Older than 2 s: the
  mod has stopped; ignore its lines.

Publishing your own: write your own `<Owner>` key and tick the same way (add your name to `Owners`, under a lock on
`string.Intern("ModLink.Hooks.v1")`). Never write another owner's keys.

## The shared sites cache

`data\pluginConfigs\xero-sites.txt`, one place per line: `build|owner.name|version|rva` (hex). `build` is the exe's PE
timestamp and image size; a line of another build is dropped the next time the file is written. `Sites.Find` tries its
finders in order, checks each result, and caches the first good one. (UI Suite keeps its own `screen-sites.txt` for
now; moving it over is part of step 3.)

## How it rolls out

1. **Simple-ModLink 1:** Hooks and Sites. Move `HookCalls` and `CameraFeed` in; UI Suite, HUD Editor and Mouse Look use it.
   Mod Tools shows the hook list.
2. **State and Peers:** the shared values and the owner choices. The mouse grab becomes the first user.
3. **The old links** become layers over it. The rest of the mods move over as each is next touched.
4. **Tests:** every finder runs on both clients' exes. An image snapshot diff (Mod Tools `snap-request` `image`)
   checks that no two hooks overlap and that every third-party mod still finds its code.

Each step ships on its own and the mods keep working throughout.

## Rules this adds

- No new hook on a function's first bytes when its calls can be hooked.
- Every hook is published in the hook list.
- Every signature has an offline test on every supported client.
- Shared keys are only added, never changed.

## Decided (Xero, 2027-01-01)

1. Name: **Simple-ModLink** (keys `ModLink.<Name>.v<N>`, folder `source/Shared/ModLink/`).
2. The hook list and the shared values are documented for other modders, as safely as possible:
   - Reading is open to anyone; a mod of someone else's can publish its own hooks and values, never change ours.
   - Values are plain data (numbers, strings, arrays of them): no delegates or objects of ours cross, so a mod can't
     call into ours or break it by holding a reference.
   - Every value carries its owner and a tick; a stale one (its mod unloaded) is ignored after 2 s.
   - Nothing in the link can write game memory for someone else: each mod makes its own hooks, the list only says
     where they are.
3. The camera, chat box and menu skin get the same owner choice as Mouse grab: Auto (a mod the player already had on
   keeps it), this mod, or never.
