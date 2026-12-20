# Tools

The scripts and workflows that build this repository. Players don't need any of them; they are for whoever keeps the
repository and for plugin authors.

| What | Where | What it does |
|---|---|---|
| `make_repo_json.py` | `tools/` | Writes `repo.json` and `repo-core.json`, the two ChaosGate plugin lists, from the plugin zips in `plugins/` and `plugins-core/` |
| `make_core_pack.py` | `tools/` | Builds an opt-in Core Pack zip: the patched overlay and framework for one ChaosGate version, with the SHA-256 of each file |
| **lists** workflow | `.github/workflows/lists.yml` | Runs `make_repo_json.py` on every push that touches a plugin zip, and commits the lists |
| **core-watch** workflow | `.github/workflows/core-watch.yml` | Daily: applies the core patch to a new ChaosGate release, builds it, and opens a pull request with a new Core Pack (or an issue when it fails) |
| `SHA256SUMS.txt` | repository root | The SHA-256 of every file in the repository, except itself |

## Requirements

- Python 3.8 or later, standard library only. No packages to install.
- For the core build: llvm-mingw (the tag in `core/CORE-BUILD.md`), the .NET 8 SDK, and the ChaosGate source with
  its submodules. See `core/CORE-BUILD.md`.
- The workflows need the repository's Actions enabled and write access to the repository; `core-watch` also needs
  `contents`, `pull-requests` and `issues` permissions.

## The plugin lists

`repo.json` lists the plugin-only mods (for everyone) and `repo-core.json` the mods that need the Core Pack. Both
are in ChaosGate's "Hosting your own plugin repository" format (ChaosGate's `docs/PLUGINS.md`): the newest zip of each
plugin, with its size and SHA-256, and the rest from the zip's `plugin.json`.

    python3 tools/make_repo_json.py --repo owner/name --branch main

- `--repo owner/name` and `--branch` set the download addresses. Left out, they come from the environment
  (`GITHUB_REPOSITORY`, `GITHUB_REF_NAME`), which the **lists** workflow fills in.
- `--check` fails instead of writing, when a list is out of date. That is what you want in a test.
- `TreeSha256` is left out on purpose: it is optional and `Sha256` already pins every byte of the zip.
- The script also fills `OWNER/REPO` in `README.md` when it finds it there.

Add a new version of a plugin by dropping `<InternalName>-<Version>.zip` into `plugins/<Name>/` (or
`plugins-core/<Name>/`) and pushing. The **lists** workflow rewrites the lists and commits them.

## The Core Pack build

`make_core_pack.py` puts the patched overlay and framework into a zip with the installer scripts, the manifest
(`core-pack.json`), the hash table (`core-files.tsv`) and the plugins as `plugins-available/`.

    python3 tools/make_core_pack.py --pack 1.3.2 --chaosgate 0.8.36 \
        --patched <dir with overlay/ framework/> --vanilla <dir with the official overlay/ framework/> \
        --templates core/installer --out core/0.8.36 --plugins cp-plugins \
        --extra LICENSES/MPL-2.0.txt core/patch/hud-layout-source.patch core/CORE-BUILD.md upstream/THIRD-PARTY-NOTICES.txt

- `--pack` is the Core Pack version, `--chaosgate` the ChaosGate version it is built for.
- `--patched` holds the two files built from the patched source, `--vanilla` the same two files from the official
  release. The script refuses a patched file that is identical to the vanilla one.
- `--templates` is the folder of installer scripts that go to the top of the zip (`core/installer`).
- `--plugins` is a folder of plugin folders that ship as `plugins-available/` in the zip.
- `--extra` files are copied to the top level of the zip (the patch, the licence text, the build notes, upstream's
  notices).
- The script also writes the manifest beside the zip, for `core/index.json`.

The **core-watch** workflow does all of this for a new ChaosGate release: it clones upstream, applies
`core/patch/hud-layout-source.patch`, builds the overlay and framework, checks that they are public builds with the
core patch marker in them, downloads the official files of that version, makes the Core Pack, updates
`core/index.json` and opens a pull request. When the patch no longer applies or the build fails, it opens an issue
instead, and the other mods keep working.

## The checksums

`SHA256SUMS.txt` holds the SHA-256 of every file in the repository, except itself, in the usual
`sha256sum` format. Regenerate it after changing any file:

    find . -type f -not -name SHA256SUMS.txt -print0 | LC_ALL=C sort -z | xargs -0 sha256sum | sed 's#  \\./#  #' > SHA256SUMS.txt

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
