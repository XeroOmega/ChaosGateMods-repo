# Building UI Suite

Needs the .NET 8 SDK and `ChaosGate.Framework.dll` from a ChaosGate 0.8.36 install. Put the DLL in `source/ref/`, or pass `-p:ChaosGateFramework=<path>`.

    cd source/UiSuite
    dotnet build -c Release

The output is `bin/Release/net8.0-windows/UiSuite.dll` plus `plugin.json`. Add `-p:ChaosGateData=<ChaosGate data folder>` to copy them into `data\plugins\UiSuite`.

## Tests

    cd source/test/UiSuiteTest
    dotnet run -c Release -- <path to Re-Fragment.exe> caves.txt
    python3 ../caves/run_caves.py caves.txt      # needs: pip install unicorn

The first command finds the menu in a client exe on disk and checks the list rules, the equipment catalog and the optimizer. The second runs the generated code caves under an emulator: the hide path, the call path with the original return address, and popups and special pages.
