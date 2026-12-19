# Building Mod Tools

Needs the .NET 8 SDK and `ChaosGate.Framework.dll` with the HUD layout API (from the HUD Layout core files, or built
from the core patch). Put it in `source/ref-core/`, or pass `-p:ChaosGateFramework=<path>`. The plugin still runs on a
plain ChaosGate 0.8.36; only its HUD report needs the core files.

    cd source/ModTools
    dotnet build -c Release

## Tests (source/tests)

They build against the mods' own source. Put them back next to it: `tests/UiMenu` as `test/` beside the UI Menu
source folder (`UiMenu/` and `test/` side by side), `tests/UiSuite` likewise beside `UiSuite/`.

UI Menu (needs `pip install unicorn`):

    cd test/UiMenuTest
    dotnet run -c Release -- <path to Epitaph.exe or Re-Fragment.exe> caves.txt names
    python3 ../caves/run_caves.py caves.txt
    python3 ../caves/run_screen_caves.py caves.txt

UI Suite (the skill bar's two code caves, built in `Modules/SkillBar/GameHooks.cs`):

    dotnet run --project test/SkillBarTest -c Release -- <path>\Epitaph.exe > out.txt
    python3 test/caves/run_caves.py out.txt <start return address> <label return address>
