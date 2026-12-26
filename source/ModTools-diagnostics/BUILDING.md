# Building Mod Tools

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

