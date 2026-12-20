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
- `Modules/StatusLayout`, `Modules/SkillBar`, `Modules/ChatboxReplacer`, `Modules/TitleBars` and `Modules/UiMenu` are
  the code of the separate plugins (Status Effects Layout 1.2.1, Skill Bar 1.3.2, Chatbox Replacer 1.0.5, Title Screen
  Black Bars 1.0.2, UI Menu 0.8.3), in their own namespaces. The changes: `IModule` and `ModuleContext` in place of `IChaosPlugin` and
  `PluginContext`, the HUD Layout panel keys and native slot keys under `UiSuite`, and the title bars read the shared
  HUD reader instead of a memory watch slot.

## Tests

The offline tests (skill bar hooks and code caves) are in the separate Mod Tools package, under `source/tests/UiSuite`; the main
menu's (`UiMenuTest` and its cave scripts) under `source/tests/UiMenu`. Point UiMenuTest's source paths at
`UiSuite/Modules/UiMenu/`.
