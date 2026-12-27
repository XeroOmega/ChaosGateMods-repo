# Tools

The scripts that build this repository (run by hand; there are no CI workflows). Players don't need any of them; they are for whoever keeps the
repository and for plugin authors.

| What | Where | What it does |
|---|---|---|
| `make_repo_json.py` | `tools/` | Writes `repo.json` and `repo-core.json`, the two ChaosGate plugin lists, from the plugin zips in `plugins/` and `plugins-core/` |
| `make_core_pack.py` | `tools/` | Builds an opt-in Core Pack zip: the patched overlay and framework for one ChaosGate version, with the SHA-256 of each file |
| `TitleVideo/` | `tools/` | Builds UI Suite's title screen videos (`world-video.bin`, `chars-video.bin`, `create-video.bin`) from a video file: no sound, played forward then backward with an eased turn (`--loop pingpong`, the default) or the end crossfaded into the start (`--loop crossfade`), frames as BC1 blocks (as Texture Packs stores art). A .NET 8 console tool; needs `ffmpeg` and `ffprobe` |
| `SHA256SUMS.txt` | repository root | The SHA-256 of every tracked file in the repository, except itself |

## Requirements

- Python 3.8 or later, standard library only. No packages to install.
- For the core build: llvm-mingw (the tag in `core/CORE-BUILD.md`), the .NET 8 SDK, and the ChaosGate source with
  its submodules. See `core/CORE-BUILD.md`.

## The title screen videos

    dotnet build tools/TitleVideo/TitleVideo.csproj -c Release --artifacts-path /tmp/titlevideo
    dotnet /tmp/titlevideo/bin/TitleVideo/release/TitleVideo.dll <video> world-video.bin [--loop pingpong|crossfade] [--crossfade 1.5] [--width W --height H]

Put `world-video.bin` (the World screen), `chars-video.bin` (character select) or `create-video.bin` (character
creation) in `pluginConfigs/UiSuite/TitleArt/` next to the title art. The released ones are packs of their own
(`packs/UiSuite`, a zip each holding `TitleArt/<name>.bin`, stored uncompressed: `zip -0 -r <pack>.zip TitleArt`). A 1280 x 720, 10 s, 24 fps video gives 240 frames in 110.6 MB; UI Suite plays them forward, then
backward, easing to a stop over 0.6 s at each end, so every picture shown is one of the video's. With `--loop
crossfade` the last 1.5 s are crossfaded into the start instead (204 frames, 94 MB), which shows two pictures at once
while the camera moves. The file is a 64-byte header ("XWVD", version 1, width, height, fps numerator and denominator,
frames, format 1 = BC1, loop mode 0 round and round / 1 ping-pong) and the frames one after another.

## The plugin lists

`repo.json` lists the plugin-only mods (for everyone) and `repo-core.json` the mods that need the Core Pack. Both
are in ChaosGate's "Hosting your own plugin repository" format (ChaosGate's `docs/PLUGINS.md`): the newest zip of each
plugin, with its size and SHA-256, and the rest from the zip's `plugin.json`.

    python3 tools/make_repo_json.py --repo owner/name --branch main

- `--repo owner/name` and `--branch` set the download addresses. Left out, they come from the environment
  (`GITHUB_REPOSITORY`, `GITHUB_REF_NAME`).
- `--check` fails instead of writing, when a list is out of date. That is what you want in a test.
- `TreeSha256` is left out on purpose: it is optional and `Sha256` already pins every byte of the zip.
- The script also fills `OWNER/REPO` in `README.md` when it finds it there.

Add a new version of a plugin by dropping `<InternalName>-<Version>.zip` into `plugins/<Name>/` (or
`plugins-core/<Name>/`), removing the old zip, running the script above and regenerating `SHA256SUMS.txt` (below),
then pushing.

## The Core Pack build

`make_core_pack.py` puts the patched overlay and framework into a zip with the installer scripts, the manifest
(`core-pack.json`), the hash table (`core-files.tsv`) and the plugins as `plugins-available/`.

    python3 tools/make_core_pack.py --pack 1.4.0 --chaosgate 0.8.37.1 \
        --patched <dir with overlay/ framework/> --vanilla <dir with the official overlay/ framework/> \
        --templates core/installer --out core/0.8.37.1 --plugins cp-plugins \
        --extra LICENSES/MPL-2.0.txt core/patch/hud-layout-source.patch core/CORE-BUILD.md upstream/THIRD-PARTY-NOTICES.txt

- `--pack` is the Core Pack version, `--chaosgate` the ChaosGate version it is built for.
- `--patched` holds the two files built from the patched source, `--vanilla` the same two files from the official
  release. The script refuses a patched file that is identical to the vanilla one.
- `--templates` is the folder of installer scripts that go to the top of the zip (`core/installer`).
- `--plugins` is a folder of plugin folders that ship as `plugins-available/` in the zip.
- `--extra` files are copied to the top level of the zip (the patch, the licence text, the build notes, upstream's
  notices).
- The script also writes the manifest beside the zip, for `core/index.json`.

For a new ChaosGate release, by hand: rebase `core/patch/hud-layout-source.patch` on the new tag, build the overlay
and framework (`core/CORE-BUILD.md`), check that they are public builds with the core patch marker in them, take the
official files of that version, run `make_core_pack.py`, and add the pack to `core/index.json`.

## The checksums

`SHA256SUMS.txt` holds the SHA-256 of every file in the repository (the files git tracks; build output in `bin/` and
`obj/` is ignored), except itself, in the usual
`sha256sum` format. Regenerate it after changing any file:

    git add -A && git ls-files -z | grep -zv '^SHA256SUMS.txt$' | LC_ALL=C sort -z | xargs -0 sha256sum > SHA256SUMS.txt

The names in the list are the paths from the repository root, so the file can be checked with `sha256sum -c` from
there.

## Building a plugin from source

Each plugin's source is in `source/`, with its own build notes:

| Plugin | Notes |
|---|---|
| UI Suite | `source/UiSuite/BUILDING.md` |
| HUD Layout Editor | `source/HudEditor/` (the .NET 8 SDK and ChaosGate's framework DLL) |
| Smooth Fields | `source/SmoothFields/` (the .NET 8 SDK and ChaosGate's framework DLL) |
| Display Toggles, Far View | `source/<Name>/` (the .NET 8 SDK and ChaosGate's framework DLL) |
| Mod Tools (diagnostics) | `source/ModTools-diagnostics/BUILDING.md` |

The core patch and the Core Pack DLLs: `core/CORE-BUILD.md`.

## source-vault.py: sealed source

Mod Tools (`source/ModTools-diagnostics/ModTools`) and its tests (`source/ModTools-diagnostics/tests`, and the older `source/HudEditor-tests` and
`source/UiSuite-tests`) are committed
only as `.vault` files, encrypted with Xero's source key; their plaintext folders are ignored by git. `keygen` makes
the key once (`~/.config/xeromods/source.key`, mode 600; keep a copy safe, a lost key can't be recovered), `open`
writes the folders from the vaults, `seal` writes the vaults from the folders (only those whose content changed),
`check` says whether they match. See `source/ModTools-diagnostics/BUILDING.md`.
