# Building Mod Tools

**Mod Tools' source and its tests are sealed.** This repository holds them only as `ModTools.vault` and
`tests.vault` (AES-256-GCM), with a key that only Xero holds, so a copy of the repository can't build them. The
built plugin is published in `diagnostics/`, and it does nothing without Xero's signed developer key either. The
player mods (`source/UiSuite`, `source/HudEditor`, ...) are not sealed and build from this repository as before.

With the key (`~/.config/xeromods/source.key`, or `$XEROMODS_SOURCE_KEY_FILE`):

    python3 tools/source-vault.py open      # .vault files -> source/ModTools-diagnostics/ModTools/ and tests/
    python3 tools/source-vault.py seal      # after changing them; only the .vault files are ever committed
    python3 tools/source-vault.py check     # 0: sealed and up to date

The plaintext folders are in `.gitignore`. `tools/hooks/pre-commit` (install: `ln -sf ../../tools/hooks/pre-commit
.git/hooks/pre-commit`) refuses a commit with them in plaintext or with a vault older than them.

Once opened, it builds as below.

Needs the .NET 8 SDK and `ChaosGate.Framework.dll` with the HUD layout API (from the HUD Layout core files, or built
from the core patch). Put it in `source/ModTools-diagnostics/ref-core/`, or pass `-p:ChaosGateFramework=<path>`. The
plugin still runs on a plain ChaosGate 0.8.36; only its HUD report needs the core files.

    cd source/ModTools-diagnostics/ModTools
    dotnet build -c Release

The output is `bin/Release/net8.0-windows/ModTools.dll` plus `plugin.json`. Add `-p:ChaosGateData=<ChaosGate data
folder>` to copy them into the running game, where hot reload picks them up.

## Tests (source/ModTools-diagnostics/tests)

They build where they are, against the mods' own source in this repository (`source/UiSuite`, `source/Shared`), and
check them against a client exe on disk, so a new client build can be checked before the game is started.

UI Menu: the menu, list-screen and text hooks, the list rules, and the item and skill names, including the items the
client defines in its code (Torch, Present, Santa Hat):

    dotnet run --project source/ModTools-diagnostics/tests/UiMenu/UiMenuTest -c Release -- <path to Epitaph.exe> caves.txt names

It ends with `ALL OK`. The code caves it writes to `caves.txt` run in an emulator (needs `pip install unicorn`; in this
workspace it is in `.venv`, so use `.venv/bin/python`):

    python3 source/ModTools-diagnostics/tests/UiMenu/caves/run_caves.py caves.txt
    python3 source/ModTools-diagnostics/tests/UiMenu/caves/run_screen_caves.py caves.txt

UI Suite: the skill bar's hooks, names and table writes (build `source/UiSuite` first; the test uses its dll):

    dotnet run --project source/ModTools-diagnostics/tests/UiSuite/SkillBarTest -c Release -- <path to Epitaph.exe> > out.txt
    python3 source/ModTools-diagnostics/tests/UiSuite/caves/run_caves.py out.txt

