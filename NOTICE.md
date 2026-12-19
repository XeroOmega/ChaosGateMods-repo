# Licences

Everything here is free for anyone to use, change and share, including in other projects and commercially.

| What | Licence | Why |
|---|---|---|
| The plugins (`plugins/`, `plugins-core/`, `source/`, `docs/`), the tools and the installer scripts | MIT (`LICENSE`) | Plugins are separate programs that use ChaosGate's public plugin API. MIT is the simplest licence that lets anyone, ChaosGate included, reuse them. |
| The core patch (`core/patch/`) and the Core Pack DLLs it builds (`core/`) | MPL-2.0 (`LICENSES/MPL-2.0.txt`) | They are modified ChaosGate files, and ChaosGate is MPL-2.0. MPL-2.0 is also free for anyone; it only asks that changes to these files stay open under MPL-2.0. |

## Source for the Core Pack

The Core Pack DLLs are built from upstream [ChaosGate](https://github.com/dotChaosGate/ChaosGate) at the commit in
`core/upstream.json` with `core/patch/hud-layout-source.patch` applied. `core/CORE-BUILD.md` has the build steps. The
Core Pack zip carries the patch, the MPL-2.0 text and ChaosGate's THIRD-PARTY-NOTICES.txt, as MPL-2.0 section 3.2
asks.

## Merging into ChaosGate

MIT code can be added to an MPL-2.0 project as it is, so ChaosGate's maintainers can take any plugin or the patch
without asking. The patch adds no per-file headers, follows upstream's layout (`overlay/src`, `framework/`,
`examples/`) and documents API levels 23 and 24 in `docs/PLUGINS.md`.

## Not affiliated

These mods are not made or endorsed by the ChaosGate developers or the makers of the game. They don't change the
game's files or its gameplay; they change only what is drawn, through ChaosGate's plugin API.
