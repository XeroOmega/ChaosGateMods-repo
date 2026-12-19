# Building UI Suite

Needs the .NET 8 SDK and `ChaosGate.Framework.dll` from a ChaosGate 0.8.36 install (its `framework` folder). Put the
DLL in `source/ref/`, or pass `-p:ChaosGateFramework=<path>`.

```
dotnet build UiSuite -c Release -p:ChaosGateFramework=<ChaosGate>\framework\ChaosGate.Framework.dll
```

The output is `bin/Release/net8.0-windows/UiSuite.dll` plus `plugin.json`. Add `-p:ChaosGateData=<ChaosGate data
folder>` to copy them into the running game, where hot reload picks them up.

## Layout

- `Suite/` is the plugin ChaosGate loads: it turns the parts on and off, gives each a `ModuleContext` (its own
  settings file, copied once from the separate plugin's, and its own events), runs the shared HUD reader once a frame,
  and tells the HUD Layout Editor which game HUD pieces it replaces (`HudEditor.Replaces:UiSuite`).
- `Modules/StatusLayout`, `Modules/SkillBar`, `Modules/ChatboxReplacer` and `Modules/TitleBars` are the code of the
  separate plugins (Status Effects Layout 1.2.1, Skill Bar 1.3.2, Chatbox Replacer 1.0.5, Title Screen Black Bars
  1.0.2), in their own namespaces. The changes: `IModule` and `ModuleContext` in place of `IChaosPlugin` and
  `PluginContext`, the HUD Layout panel keys and native slot keys under `UiSuite`, and the title bars read the shared
  HUD reader instead of a memory watch slot.

## Skill bar tests

The skill bar's two code caves are built in `Modules/SkillBar/GameHooks.cs` (`BuildStartCave`, `BuildLabelCave`).
`test/SkillBarTest` maps a client exe the way Windows loads it, runs the finder on it and prints the cave bytes;
`test/caves/run_caves.py` runs those bytes under `unicorn` against a stand-in stack frame:

```
dotnet build UiSuite -c Release
dotnet run --project test/SkillBarTest -c Release -- <path>\Epitaph.exe > out.txt
python test/caves/run_caves.py out.txt <start return address> <label return address>
```
