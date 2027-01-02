# HUD Layout / Smooth Fields core patch: build and check notes (hud-layout 1.8.0)

Core Pack 1.8.0 is built for ChaosGate **0.8.46** (upstream tag `v0.8.46`, commit `a9e7201`); it replaces 1.7.1. Core Pack 1.6.0 for
0.8.44 stays in `core/0.8.44/`, 1.5.0 for 0.8.38 in `core/0.8.38/`, 1.4.0 for 0.8.37.1 in `core/0.8.37.1/` and 1.3.2
for 0.8.36 in `core/0.8.36/`.

The source of 1.8.0 is the branch `corepack-0.8.46` of Xero's fork (`github.com/XeroOmega/ChaosGate`). That's
`v0.8.46` plus six commits: HUD layout and Smooth Fields on, the 1.7.1 ultrawide clip fix, `TextureSwap.Update` and
the clip overrides, and the version marker. Applying `core/patch/hud-layout-source.patch` to `v0.8.46` gives the same
tree (checked 2027-01-01).

1.8.0 (2027-01-01) is 1.7.1 plus two framework features from Xero's local 0.8.44 build (`xero-0.8.44`, commit
`c3dcf99`), for UI Suite's character select: `TextureSwap.Update` (a registered swap gets new pixels while the game
runs; the art cache key carries a pixel generation, so art scaled before an update is never shown after it) and
`HudLayout.SetClipOverrides` (a plugin may widen a scissor rect the game sets, e.g. the 3D view's, so a raised weapon
isn't cut off). Three native API slots are appended after `smoothFieldsSet` (`texSwapUpdate`, `hudClipsSet`,
`hudClipsHits`); the API version stays 35 / 34 and the framework's table-size check keeps a mismatched pair from
loading. Built from the official 0.8.46 release's hashes (below).

1.7.1 (2027-01-01) is 1.6.0 rebased on v0.8.46, with the HUD layout working with the Re-Fragmented client
0.1.825a_1's HUD at ultrawide: that client draws its HUD at scale 4 (2048 x 1792) where the older one used scale 8, so
the layout's clips are converted to the 4096 x 3584 space and back (1.7.0 was the version marker alone).

1.6.0 is 1.5.0 rebased on v0.8.44 (2026-12-27). Two merges: 0.8.44 appends its own API slot (`rootArmAny`), so
`smoothFieldsSet` comes after it and the API version is 35 / 34 (upstream 34 / 33); the chat condition is `%154`
(`0x9a`) in ultrawide's chat predicate. Built on the release tag, not on `main` (which has later, unreleased ultrawide
changes), so the pack changes nothing else of the release. Nothing else from Xero's local ChaosGate work is in it.

## What the patch changes
Upstream ChaosGate 0.8.37 already has the HUD layout and Smooth Fields code (API levels 23 and 24) but ships both
switched off (`kAvailable = false` in `overlay/src/hudlayout.cpp` and `overlay/src/smoothfields.cpp`,
`HudLayoutAvailable` / `SmoothFieldsAvailable = false` in the framework). The patch:

- switches both on;
- replaces Smooth Fields' shader patch with a **twin pipeline**: the game's own GS pipeline is kept, a smoothed twin is
  bound in its place at draw time and rebuilt when a setting changes. The SPIR-V of every stage is kept and the twin
  owns its own shader modules, so a rebuild never uses a module the game destroyed; destroyed modules are forgotten so
  a reused handle never matches;
- puts the pipeline hooks in at every start (since 1.4.1); while Smooth Fields is off they only watch, so turning it
  on or off needs no restart;
- adds `NativeApi.smoothFieldsSet` (overlay `kApiVersion` 34 public / 35 extended, upstream 33 / 34 (on 0.8.44)): the framework
  pushes on/off and the `overlay.ini [smoothfields]` taps and softness live, so no restart is asked for;
- (1.4.1) the ultrawide chat shader leaves the client's gradient chat window alone (`ultrawide_chat_spirv.inc`);
- adds the version markers below.

## Files
- Patch: `hud-layout-source.patch` (`git apply` on a clean upstream `v0.8.46` passes). Older ones ship in their own
  pack zips.
- Next ChaosGate: `hud-layout-source-upstream-main.patch` is the same change on upstream `main` at `116c8fd`
  (0.8.44 and HaseoSora's ultrawide chat fixes, PRs #6 and #7), as one commit for a pull request: without the Core
  Pack marker (no `ChaosGateCorePatch` metadata, no "core patch" log line). Main's ultrawide also hooks
  `vkCmdBindPipeline`, so its hook resolves Smooth Fields' twin first (one hook for both, queued binds replay the
  twin); main's interaction-panel guard is ANDed onto the chat condition `%154` instead of `%129`. Builds on `116c8fd`
  and runs in game (Xero's local build, 2026-12-27).
- Core files:

| File | Vanilla 0.8.46 SHA-256 | Patched SHA-256 |
|---|---|---|
| overlay/chaosgate_overlay.dll | 423ef3b397d5c4515f6f07789aa722bcbe7959e7c571de3d89585a5be3aceb95 | 03e3ce70ecf207426aedc8ddfbe5fac7f3917f5f94ca2fab877fab2b1c8df3bc |
| framework/ChaosGate.Framework.dll | 6fdfb8de93da9cb8348cc626eca206d07973205ef16b48dd8f7061c0c83ce841 | 2ce9c8a9b871c670ea559e098820a3add953a8d625c4fd53980061d65c68075e |

- `Game.SetDisplay` accepts ChaosGate's own list of display commands only (no `draw_distance`): plugins must not draw
  characters past the game's Options limit (server rule). Unchanged from upstream.

## Build
- Submodules: `third_party/imgui` at tag v1.93.1-docking and `third_party/Vulkan-Headers` at v1.4.370 (the versions in
  ChaosGate 0.8.37.1's to 0.8.44's THIRD-PARTY-NOTICES).
- Overlay: llvm-mingw 20261215 (ucrt, x86_64). `LLVM_MINGW=<dir> CHAOSGATE_PUBLIC=1 bash overlay/build.sh` ->
  `overlay/build-public/chaosgate_overlay.dll`. A stock rebuild has the official size but is not byte-identical
  (compiler build differences), so swaps are checked by the hashes above, not by rebuilding.
- Framework: .NET SDK 8 with the WindowsDesktop SDK.
  `CHAOSGATE_PUBLIC=1 dotnet publish framework/ChaosGate.Framework -c Release -p:EnableWindowsTargeting=true -o out`.
  Only ChaosGate.Framework.dll ships.
- `overlay/src/smoothfields_spirv.inc` is committed pre-generated: no naga/cargo at build.
- Pack: `tools/make_core_pack.py --pack 1.6.0 --chaosgate 0.8.44 --patched <overlay/ framework/> --vanilla <official
  0.8.44> --templates core/installer --out core/0.8.44 --plugins <HudEditor, SmoothFields> --extra ...`.

## Version markers
- Overlay log at start: `core patch: hud-layout 1.6.0`. Framework: AssemblyMetadata `ChaosGateCorePatch` =
  `hud-layout 1.6.0` (Smooth Fields reads it: 1.4.0 or later applies settings live, 1.4.1 or later on and off too).
- No Win32 version resources: use hashes for swap checks. Framework assembly version = ChaosGate version (0.8.44).
- The framework refuses an overlay with a different API version or table size, so a mismatched pair fails closed.
- The ChaosGate launcher checks its file tree hash only while updating, so an installed Core Pack is not undone at
  start; a ChaosGate update replaces the two files (the mods then wait for the matching Core Pack).

## Safety
- Rules/panels validated: scale 0.25..4, finite offsets, <= 24 groups x 16 rules, <= 256 panels, non-empty rects; a bad
  set is refused whole.
- `[hudlayout] enabled=0`: no hudlayout hooks. `[smoothfields] enabled=0`: no pipeline hooks. Both = stock behaviour.
- HUD layout does not identify the client: it matches the scissor rects the game sets (at any HUD render scale that is a
  whole multiple of 512 x 448), so on an unknown client nothing matches and nothing moves. Smooth Fields applies only on
  an exact size + FNV-1a hash match of the game's GS shader.

## Future game-client updates
- A client that changes the GS shader turns Smooth Fields off by itself. Rebuilding needs the new client's WGSL
  (extracted from Epitaph.exe), an edit of `gs_smooth.wgsl`, `make_inc.py`, and the new stock hashes. This is a manual
  step, not part of the automatic ChaosGate rebuild.
- A new ChaosGate release needs a new pack: rebase the patch on the new tag, rebuild both files, run
  `make_core_pack.py`, and add the pack to `core/index.json`.
