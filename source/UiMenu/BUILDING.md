# Building UI Menu

Needs the .NET 8 SDK and `ChaosGate.Framework.dll` from a ChaosGate 0.8.36 install. Put the DLL in `source/ref/`, or pass `-p:ChaosGateFramework=<path>`.

    cd source/UiMenu
    dotnet build -c Release

The output is `bin/Release/net8.0-windows/UiMenu.dll` plus `plugin.json`. Add `-p:ChaosGateData=<ChaosGate data folder>` to copy them into `data\plugins\UiMenu`.

## Tests

    cd source/test/UiMenuTest
    dotnet run -c Release -- <path to Re-Fragment.exe> caves.txt names
    python3 ../caves/run_caves.py caves.txt          # needs: pip install unicorn
    python3 ../caves/run_screen_caves.py caves.txt

The first command finds the menu and the list screens in a client exe on disk, checks the list rules and (with `names`) reads the game's skill and item names. The others run the generated code caves under an emulator: for the menu, the hide path, the call path with the original return address, and popups and special pages; for the screens, the list copy and free, the hide path, Status and Equipment run invisibly with their texts captured, the text capture itself, and the screens and prompts left to the game.
