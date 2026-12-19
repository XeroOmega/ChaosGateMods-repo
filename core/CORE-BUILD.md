# HUD Layout / Smooth Fields core patch: build and check notes (hud-layout 1.3.2)

## Files
- Patch: `hud-layout-source.patch` (`git diff 3efd848 HEAD`; `git apply --check` on a clean upstream 3efd848 passes).
  Same file as `smooth-fields/smooth-fields-source.patch`.
- Core files (identical in HudLayout-1.3.5.zip, HudLayout-1.3.4.zip, HudLayout-1.3.3.zip and SmoothFields-1.2.1.zip; HudLayout 1.3.3, 1.3.4 and 1.3.5 only update the editor plugin, to 1.3.1, 1.3.2 and 1.4.0):

| File | Vanilla 0.8.36 SHA-256 | Patched SHA-256 |
|---|---|---|
| overlay/chaosgate_overlay.dll | 3222ce96faf187c3fb57de1034d27394ee8d1495a90acfa2b3c8a42829c63bc9 | d444a82f1d3f75aa4114ae5a19f4e79a39e2288dcdc120b20457d439be68ba80 |
| framework/ChaosGate.Framework.dll | 5fabebfcdf3381e156a1275d19b3008955915d8298807854c94fe1752860f036 | a91c4ee0076dca3d700f9257c53f62659b379ce9ac3c8335b6e3e54f6b66da9d |

- API levels added: 23 (HudLayout), 24 (RequestSmoothFields). File list and levels are final.
- 1.3.2 takes `draw_distance` back out of `Game.SetDisplay` (1.3.1 had added it): the accepted display commands are
  ChaosGate's own list again. Plugins must not draw characters past the game's Options limit (server rule).

## Build
- Submodules: `third_party/imgui` at tag v1.93.1-docking and `third_party/Vulkan-Headers` at v1.4.370 (the versions
  in ChaosGate 0.8.36's THIRD-PARTY-NOTICES). With these, a rebuild of 1.3.1 matched the shipped overlay except 2
  timestamp bytes.
- Overlay: llvm-mingw 20261215 (ucrt, x86_64). `LLVM_MINGW=<dir> CHAOSGATE_PUBLIC=1 bash overlay/build.sh` -> `overlay/build-public/chaosgate_overlay.dll`.
- Framework: .NET SDK 8 with the WindowsDesktop SDK. `CHAOSGATE_PUBLIC=1 dotnet publish framework/ChaosGate.Framework -c Release -p:EnableWindowsTargeting=true -o out`. Only ChaosGate.Framework.dll ships.
- `overlay/src/smoothfields_spirv.inc` is committed pre-generated: no naga/cargo at build. Only `overlay/shaders/smoothfields/make_inc.py` (needs cargo) regenerates it when `gs_smooth.wgsl` changes.
- Plugins: `dotnet build -c Release -p:EnableWindowsTargeting=true` in `examples/HudEditor` and `examples/SmoothFields`.

## Version markers
- Overlay log at start: `core patch: hud-layout 1.3.2`. Framework: AssemblyMetadata `ChaosGateCorePatch` = `hud-layout 1.3.2`.
- No Win32 version resources: use hashes for swap checks. Framework assembly version = ChaosGate version (0.8.36).
- Native kApiVersion 32 in the public build (upstream 0.8.36: 31). The framework refuses an overlay with a different
  version or table size, so a mismatched pair fails closed.

## Safety
- Rules/panels validated: scale 0.25..4, finite offsets, <= 24 groups x 16 rules, <= 256 panels, non-empty rects; a bad set is refused whole.
- `[hudlayout] enabled=0`: no hudlayout hooks. `[smoothfields] enabled=0`: no shader patch. Both = stock behaviour.
- HUD layout does not identify the client: it matches the scissor rects the game sets, so on an unknown client nothing
  matches and nothing moves (stock). Smooth Fields and the Ultrawide shader patches apply only on an exact size + FNV-1a
  hash match of the game's shader (stock hashes in `overlay/src/smoothfields.cpp`).

## Future game-client updates
- A client that changes the GS shader turns Smooth Fields off by itself. Rebuilding needs the new client's WGSL
  (extracted from Epitaph.exe), an edit of `gs_smooth.wgsl`, `make_inc.py`, and the new stock hashes, which
  `naga-spv` prints for the stock WGSL. This is a manual step, not part of the automatic ChaosGate rebuild.
