# HUD Layout / Smooth Fields core patch: build and check notes (hud-layout 1.3.1)

## Files
- Patch: `hud-layout-source.patch` (`git diff 3efd848 HEAD`; `git apply --check` on a clean upstream 3efd848 passes).
  Same file as `smooth-fields/smooth-fields-source.patch`.
- Core files (identical in HudLayout-1.3.1.zip and SmoothFields-1.2.0.zip):

| File | Vanilla 0.8.36 SHA-256 | Patched SHA-256 |
|---|---|---|
| overlay/chaosgate_overlay.dll | 3222ce96faf187c3fb57de1034d27394ee8d1495a90acfa2b3c8a42829c63bc9 | ea5f883263d21e81af49cc0c6d5ca66fc576fb48e4fbaf46f44c370741dd897f |
| framework/ChaosGate.Framework.dll | 5fabebfcdf3381e156a1275d19b3008955915d8298807854c94fe1752860f036 | e3f9ce5a55e6528b75e3f210456442396fbf37339e9ddfe2eec500c75e45a08a |

- API levels added: 23 (HudLayout), 24 (RequestSmoothFields). File list and levels are final.
- 1.3.1 also lets `Game.SetDisplay` (level 5) send `draw_distance 250-24000`; no new level.

## Build
- Overlay: llvm-mingw 20261215 (ucrt, x86_64). `LLVM_MINGW=<dir> CHAOSGATE_PUBLIC=1 bash overlay/build.sh` -> `overlay/build-public/chaosgate_overlay.dll`.
- Framework: .NET SDK 8 with the WindowsDesktop SDK. `CHAOSGATE_PUBLIC=1 dotnet publish framework/ChaosGate.Framework -c Release -p:EnableWindowsTargeting=true -o out`. Only ChaosGate.Framework.dll ships.
- `overlay/src/smoothfields_spirv.inc` is committed pre-generated: no naga/cargo at build. Only `overlay/shaders/smoothfields/make_inc.py` (needs cargo) regenerates it when `gs_smooth.wgsl` changes.
- Plugins: `dotnet build -c Release -p:EnableWindowsTargeting=true` in `examples/HudEditor` and `examples/SmoothFields`.

## Version markers
- Overlay log at start: `core patch: hud-layout 1.3.1`. Framework: AssemblyMetadata `ChaosGateCorePatch` = `hud-layout 1.3.1`.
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
