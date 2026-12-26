// ModToolsLink: drop this one file into your ChaosGate plugin to give it advanced diagnostics in Mod Tools (1.5.1 or
// later). MIT licence. It needs nothing but .NET: everything goes through AppDomain data under the same "ModTools.*" keys
// Xero's own mods use, so your plugin loads and works unchanged when Mod Tools isn't installed, and costs nothing while
// Mod Tools is locked (it only runs for a developer with data\pluginConfigs\ModTools\developer.key).
//
// What your plugin gets, on Mod Tools' "Linked mods" page, under your plugin's name:
//   - Probes: live readouts. Mod Tools calls your function only while its window shows the page, never otherwise.
//   - Switches: on/off toggles for your debug code (extra logging, overlays, slow checks). Off unless the developer
//     turns them on; all go off again when Mod Tools is locked or unloaded.
//   - Buttons: one-shot actions (dump a table, reset a cache, save a snapshot), run on the render thread.
//   - Trace: timestamped lines from any thread into Mod Tools' trace view (and its log or trace.txt if chosen). A dormant
//     tap: Trace() returns at once unless Mod Tools is active, and a lazy overload doesn't even build the text then.
//
// Use:
//   _diag = new ModToolsLink(context.Manifest.InternalName, "My Mod");                   // once, in Initialize
//   _diag.Probe("state", "State", () => new[] { $"Hooked: {_hooked}", $"Cursor: {_cursor}" });
//   _diag.Probe("raw", "Raw values", () => new Dictionary<string, object> { ["address"] = $"0x{_addr:X}", ["count"] = _n });
//   _diag.Switch("verbose", "Verbose logging", "Writes every hook call to the log.");
//   _diag.Button("dump", "Dump table", () => File.WriteAllText(path, Dump()));
//   if (_diag.IsOn("verbose")) context.Log.Info(...);                                     // anywhere
//   _diag.Trace(() => $"hook hit at {x}, {y}");                                           // any thread; free when off
//   if (ModToolsLink.Active) { /* collect something costly only a developer will look at */ }
//   _diag.Dispose();                                                                      // in Dispose
//
// The keys, if you'd rather write them yourself (<key> is "<InternalName>/<name>"; keys are only ever added, never
// changed):
//   ModTools.Probe:<key>    your plugin  Func<Dictionary<string, object>>; "lines" (string[]) shown as lines, any other
//                                        entry as "name: value" (arrays joined)
//   ModTools.Flag:<key>     Mod Tools    true while the developer has the switch on
//   ModTools.Action:<key>   your plugin  Action, run when the developer presses its button
//   ModTools.Registry.v1    shared       ConcurrentDictionary<string, string[]>: "<kind>:<key>" -> { owner, label, help },
//                                        kind = mod (key = owner; label = its title), probe, flag or action
//   ModTools.Trace.v1       Mod Tools    ConcurrentQueue<string> it empties every frame (made by Mod Tools)
//   ModTools.Active         Mod Tools    true while it runs unlocked
using System.Collections.Concurrent;

internal sealed class ModToolsLink : IDisposable
{
    public const string ProbePrefix = "ModTools.Probe:", FlagPrefix = "ModTools.Flag:", ActionPrefix = "ModTools.Action:";
    public const string RegistryKey = "ModTools.Registry.v1", TraceKey = "ModTools.Trace.v1", ActiveKey = "ModTools.Active";
    /// <summary>Lines waiting in the trace queue beyond which new ones are dropped (Mod Tools empties it every frame).</summary>
    public const int TraceMax = 4000;

    private readonly string _owner;
    private readonly List<string> _ids = new(), _keys = new();

    /// <param name="pluginInternalName">Your plugin's InternalName (context.Manifest.InternalName).</param>
    /// <param name="title">The name Mod Tools shows for your plugin (default: the internal name).</param>
    public ModToolsLink(string pluginInternalName, string? title = null)
    {
        _owner = pluginInternalName;
        Register("mod:" + _owner, title ?? _owner, null);
    }

    /// <summary>True while Mod Tools runs unlocked (a developer is looking): only then is diagnostic work worth doing.</summary>
    public static bool Active => AppDomain.CurrentDomain.GetData(ActiveKey) is true;

    /// <summary>A live readout: <paramref name="read"/> returns name/value pairs ("lines": string[] for plain lines).
    /// Called on the render thread, only while Mod Tools shows it; keep it quick and don't change anything in it.</summary>
    public void Probe(string name, string label, Func<Dictionary<string, object>> read, string? help = null)
    {
        var key = Key(name);
        Set(ProbePrefix + key, read);
        Register("probe:" + key, label, help);
    }

    /// <summary>A live readout of plain lines.</summary>
    public void Probe(string name, string label, Func<IEnumerable<string>> lines, string? help = null) =>
        Probe(name, label, () => new Dictionary<string, object> { ["lines"] = lines().ToArray() }, help);

    /// <summary>A debug switch the developer can turn on in Mod Tools; read it with <see cref="IsOn"/>.</summary>
    public void Switch(string name, string label, string? help = null) => Register("flag:" + Key(name), label, help);

    /// <summary>Whether the developer has switch <paramref name="name"/> on (false without Mod Tools).</summary>
    public bool IsOn(string name) => AppDomain.CurrentDomain.GetData(FlagPrefix + Key(name)) is true;

    /// <summary>A one-shot action, run on the render thread when the developer presses its button.</summary>
    public void Button(string name, string label, Action run, string? help = null)
    {
        var key = Key(name);
        Set(ActionPrefix + key, run);
        Register("action:" + key, label, help);
    }

    /// <summary>A line for Mod Tools' trace view, from any thread. Returns at once while Mod Tools isn't active.</summary>
    public void Trace(string text)
    {
        if (AppDomain.CurrentDomain.GetData(TraceKey) is ConcurrentQueue<string> q && Active && q.Count < TraceMax)
            q.Enqueue($"{DateTime.Now:HH:mm:ss.fff} [{_owner}] {text}");
    }

    /// <summary>As <see cref="Trace(string)"/>, but the text is only built while Mod Tools is active.</summary>
    public void Trace(Func<string> text)
    {
        if (Active)
            Trace(text());
    }

    /// <summary>Takes every probe, switch and button of this plugin out of Mod Tools.</summary>
    public void Dispose()
    {
        if (AppDomain.CurrentDomain.GetData(RegistryKey) is ConcurrentDictionary<string, string[]> reg)
            foreach (var id in _ids)
                reg.TryRemove(id, out _);
        foreach (var key in _keys)
            AppDomain.CurrentDomain.SetData(key, null);
        _ids.Clear();
        _keys.Clear();
    }

    private string Key(string name) => _owner + "/" + name;

    private void Set(string key, object value)
    {
        AppDomain.CurrentDomain.SetData(key, value);
        if (!_keys.Contains(key))
            _keys.Add(key);
    }

    private void Register(string id, string label, string? help)
    {
        Registry().AddOrUpdate(id, _ => new[] { _owner, label, help ?? "" }, (_, _) => new[] { _owner, label, help ?? "" });
        if (!_ids.Contains(id))
            _ids.Add(id);
    }

    /// <summary>The shared registry, made by whichever plugin (or Mod Tools) gets here first.</summary>
    internal static ConcurrentDictionary<string, string[]> Registry()
    {
        var d = AppDomain.CurrentDomain;
        if (d.GetData(RegistryKey) is ConcurrentDictionary<string, string[]> reg)
            return reg;
        lock (d)
        {
            if (d.GetData(RegistryKey) is ConcurrentDictionary<string, string[]> again)
                return again;
            var made = new ConcurrentDictionary<string, string[]>();
            d.SetData(RegistryKey, made);
            return made;
        }
    }
}
