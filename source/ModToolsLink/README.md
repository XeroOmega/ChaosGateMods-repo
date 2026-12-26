# ModToolsLink (for plugin authors)

One file, `ModToolsLink.cs`, MIT. Copy it into your ChaosGate plugin to show advanced diagnostics in Mod Tools 1.5.1 or
later, on its **Linked mods** page. It uses the same `ModTools.*` AppDomain keys as Xero's own mods, and nothing but
.NET, so:

- your plugin loads and works the same when Mod Tools isn't installed;
- while Mod Tools is locked (most players never unlock it), nothing is called and `Trace()` returns at once;
- your plugin's players never see any of it. Only a developer with `data\pluginConfigs\ModTools\developer.key` does.

## What you get

| Feature | Call | Shown in Mod Tools as |
| --- | --- | --- |
| Live readout | `Probe(name, label, () => lines)` or a `Dictionary<string, object>` | Lines, or `name: value` rows, refreshed every frame while the page is open |
| Debug switch | `Switch(name, label, help)`, then `IsOn(name)` | A toggle; off until the developer turns it on, off again when Mod Tools locks |
| Button | `Button(name, label, () => ...)` | A **Run** button (runs on the render thread) |
| Trace | `Trace("text")` or `Trace(() => $"...")` from any thread | Timestamped lines tagged with your plugin, which can be saved to `trace.txt` or written to the log |
| Cost check | `ModToolsLink.Active` | True only while Mod Tools runs unlocked: gate any costly collecting on it |

## Example

```csharp
public void Initialize(PluginContext context)
{
    _diag = new ModToolsLink(context.Manifest.InternalName, "My Mod");
    _diag.Probe("hooks", "Hooks", () => new[] { $"Draw hook: {_drawHook?.ToString() ?? "not found"}", $"Frames: {_frames}" });
    _diag.Probe("state", "State", () => new Dictionary<string, object> { ["cursor"] = _cursor, ["open"] = _open });
    _diag.Switch("verbose", "Verbose logging", "Writes every hook call to the log.");
    _diag.Button("dump", "Dump the table", () => File.WriteAllText(Path.Combine(context.ConfigDirectory, "table.txt"), Dump()));
}

void OnHook(int x, int y)
{
    _diag.Trace(() => $"hook at {x}, {y}");      // free unless Mod Tools is active
    if (_diag.IsOn("verbose"))
        _ctx.Log.Info($"hook at {x}, {y}");
}

public void Dispose() => _diag.Dispose();       // takes your probes, switches and buttons out again
```

Keep probes quick and read-only: they run on the render thread while the page is open. Names are yours; Mod Tools keys
them as `<InternalName>/<name>`.

## The keys, if you'd rather write them yourself

`<key>` is `<InternalName>/<name>`. Keys are only ever added, never changed.

| Key | Who writes it | Value |
| --- | --- | --- |
| `ModTools.Probe:<key>` | your plugin | `Func<Dictionary<string, object>>`: `"lines"` (`string[]`) shown as lines; any other entry as `name: value` (arrays joined) |
| `ModTools.Flag:<key>` | Mod Tools | `true` while the developer has the switch on |
| `ModTools.Action:<key>` | your plugin | `Action`, run when its button is pressed |
| `ModTools.Registry.v1` | shared | `ConcurrentDictionary<string, string[]>`: `"<kind>:<key>"` → `{ owner, label, help }`. The kinds are `mod` (key = owner, label = its title), `probe`, `flag` and `action` |
| `ModTools.Trace.v1` | Mod Tools | `ConcurrentQueue<string>` it empties every frame; add at most `TraceMax` (4000) waiting lines |
| `ModTools.Active` | Mod Tools | `true` while it runs unlocked |

Only probes registered in `ModTools.Registry.v1` are listed on the Linked mods page. Xero's mods publish older probes
(`UiMenu`, `UiSuite/...`) that Mod Tools knows by name; they show on its Status page as before.

Server rules still apply: diagnostics read and report, and a switch must not give your plugin anything a player
couldn't do with one input → one game key.
