# Building Skill Bar

Needs the .NET 8 SDK and `ChaosGate.Framework.dll` from a ChaosGate 0.8.36 install (its `framework` folder).

```
dotnet build SkillBar -c Release -p:ChaosGateFramework=<ChaosGate>\framework\ChaosGate.Framework.dll
```

Add `-p:ChaosGateData=<ChaosGate>\data` to copy the build into the running game, where hot reload picks it up.

The two code caves are built in `GameHooks.cs` (`BuildStartCave`, `BuildLabelCave`). `test/SkillBarTest` maps a client
exe the way Windows loads it, runs the finder on it and prints the cave bytes; `test/caves/run_caves.py` runs those bytes
under `unicorn` against a stand-in stack frame:

```
dotnet run --project test/SkillBarTest -c Release -p:ChaosGateFramework=<ChaosGate>\framework\ChaosGate.Framework.dll -- <path>\Epitaph.exe > out.txt
python test/caves/run_caves.py out.txt <start return address> <label return address>
```

The test also runs the Shortcut Picker's finder on the exe and its table writes against a stand-in heap (`EditTest` in
`Program.cs`), including a write the game changes underneath it.
