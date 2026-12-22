# HUD Layout / Smooth Fields core patch: build and check notes (hud-layout 1.4.0)

Core Pack 1.4.0 is built for ChaosGate **0.8.37.1** (upstream tag `v0.8.37.1`, commit `59946f2`). Core Pack 1.3.2 for
0.8.36 stays available in `core/0.8.36/` for anyone still on 0.8.36.

## What the patch changes
Upstream ChaosGate 0.8.37 already has the HUD layout and Smooth Fields code (API levels 23 and 24) but ships both
switched off (`kAvailable = false` in `overlay/src/hudlayout.cpp` and `overlay/src/smoothfields.cpp`,
`HudLayoutAvailable` / `SmoothFieldsAvailable = false` in the framework). The patch:

- switches both on;
- replaces Smooth Fields' shader patch with a **twin pipeline**: the game's own GS pipeline is kept, a smoothed twin is
  bound in its place at draw time and rebuilt when a setting changes. The SPIR-V of every stage is kept and the twin
  owns its own shader modules, so a rebuild never uses a module the game destroyed; destroyed modules are forgotten so
  a reused handle never matches;
- puts the pipeline hooks in only when `[smoothfields] enabled=1` at game start (otherwise stock behaviour);
- adds `NativeApi.smoothFieldsSet` (overlay `kApiVersion` 33 public / 34 extended, upstream 32 / 33): the framework
  pushes on/off and the `overlay.ini [smoothfields]` taps and softness live, so no restart is asked for while the hooks
  are in. Turning Smooth Fields on for the first time still needs one restart (to put the hooks in);
- adds the version markers below.

## Files
- Patch: `hud-layout-source.patch` (`git diff v0.8.37.1 corepack-0.8.37.1`; `git apply --check` on a clean upstream
  `v0.8.37.1` passes).
- Core files:

| File | Vanilla 0.8.37.1 SHA-256 | Patched SHA-256 |
|---|---|---|
| overlay/chaosgate_overlay.dll | 496acbf02c20a9a73056f2d87ad7b8cd72406c4839289fdf5b606ae404420347 | see `core/0.8.37.1/*.json` |
| framework/ChaosGate.Framework.dll | 4b961670188433eaea2a2406bc71a516905ecd7dc06632ce3b5d26b7ea24f3ae | see `core/0.8.37.1/*.json` |

- `Game.SetDisplay` accepts ChaosGate's own list of display commands only (no `draw_distance`): plugins must not draw
  characters past the game's Options limit (server rule). Unchanged from upstream.

## Build
- Submodules: `third_party/imgui` at tag v1.93.1-docking and `third_party/Vulkan-Headers` at v1.4.370 (the versions in
  ChaosGate 0.8.37.1's THIRD-PARTY-NOTICES).
- Overlay: llvm-mingw 20261215 (ucrt, x86_64). `LLVM_MINGW=<dir> CHAOSGATE_PUBLIC=1 bash overlay/build.sh` ->
  `overlay/build-public/chaosgate_overlay.dll`. A stock rebuild of v0.8.37.1 with this toolchain has the official size
  but is not byte-identical (compiler build differences), so swaps are checked by the hashes above, not by rebuilding.
- Framework: .NET SDK 8 with the WindowsDesktop SDK.
  `CHAOSGATE_PUBLIC=1 dotnet publish framework/ChaosGate.Framework -c Release -p:EnableWindowsTargeting=true -o out`.
  Only ChaosGate.Framework.dll ships.
- `overlay/src/smoothfields_spirv.inc` is committed pre-generated: no naga/cargo at build.
- Pack: `tools/make_core_pack.py --pack 1.4.0 --chaosgate 0.8.37.1 --patched <overlay/ framework/> --vanilla <official
  0.8.37.1> --templates core/installer --out core/0.8.37.1 --plugins <HudEditor, SmoothFields> --extra ...`.

## Version markers
- Overlay log at start: `core patch: hud-layout 1.4.0`. Framework: AssemblyMetadata `ChaosGateCorePatch` =
  `hud-layout 1.4.0` (Smooth Fields 1.3.0 reads it to apply settings live).
- No Win32 version resources: use hashes for swap checks. Framework assembly version = ChaosGate version (0.8.37.1).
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
