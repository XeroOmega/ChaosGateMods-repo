# Building UI Menu

Needs the .NET 8 SDK and `ChaosGate.Framework.dll` from a ChaosGate 0.8.36 install. Put the DLL in `source/ref/`, or pass `-p:ChaosGateFramework=<path>`.

    cd source/UiMenu
    dotnet build -c Release

The output is `bin/Release/net8.0-windows/UiMenu.dll` plus `plugin.json`. Add `-p:ChaosGateData=<ChaosGate data folder>` to copy them into `data\plugins\UiMenu`.

## Tests

The offline tests (menu and screen finders, code caves under an emulator) are in the separate Mod Tools package, under `source/tests/UiMenu`.
