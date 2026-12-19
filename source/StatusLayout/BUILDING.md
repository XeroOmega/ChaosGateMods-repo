# Building Status Effects Layout

Needs the .NET 8 SDK and `ChaosGate.Framework.dll` from a ChaosGate 0.8.36 install (its `framework` folder).

```
dotnet build StatusLayout -c Release -p:ChaosGateFramework=<ChaosGate>\framework\ChaosGate.Framework.dll
```

Add `-p:ChaosGateData=<ChaosGate>\data` to copy the build into the running game, where hot reload picks it up.
