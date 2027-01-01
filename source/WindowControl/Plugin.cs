using System.Numerics;
using System.Text.Json;
using ChaosGate;

namespace WindowControl;

/// <summary>
/// Window Control: one list of the game's windows that mods draw their own way, who draws each now, and where two do.
/// Mods tell it what they draw through HudEditorLink (WindowControl.* keys) and follow the player's choice per window
/// (WindowControl.Owner:&lt;window&gt;); with no choice made for a window, each mod follows its own settings. Custom HUD,
/// which doesn't speak it, comes from its own files, read only, and gets advice instead.
/// </summary>
public sealed class Plugin : IChaosPlugin
{
    private PluginContext _ctx = null!;
    private string _dataDir = "", _stateFile = "";
    private HashSet<string> _enabled = new(StringComparer.OrdinalIgnoreCase);
    private string _enabledStatus = "not read yet";
    private CustomHud? _hud;
    private string _hudStatus = "not installed";
    private List<WindowRow> _rows = new();
    private double _nextScan;
    private ModToolsLink? _diag;
    private Config _config = new();
    private double _saveDue = -1;
    /// <summary>The owner keys this plugin set, so they are all taken back when it stops.</summary>
    private readonly HashSet<string> _set = new();

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _dataDir = Path.GetFullPath(Path.Combine(context.ConfigDirectory, "..", ".."));
        _stateFile = Path.Combine(_dataDir, "plugins.json");
        AppDomain.CurrentDomain.SetData(HudEditorLink.VersionKey, 1);
        _config = context.LoadConfig<Config>();
        ApplyOwners();
        _diag = new ModToolsLink(context.Manifest.InternalName, "Window Control");
        _diag.Probe("rows", "Windows and who draws them", () => _rows.Select(r =>
            $"{r.Id}: owner {r.Owner ?? "none"}; " + string.Join("; ", r.Drawers.Select(d => $"{d.Key} [{d.State}{(d.Speaks ? "" : ", advice only")}]"))));
        Scan();
    }

    public void Dispose()
    {
        _window?.Dispose();
        _diag?.Dispose();
        if (_saveDue >= 0)
            Save();
        // Without Window Control every mod goes back to its own settings.
        foreach (var key in _set)
            AppDomain.CurrentDomain.SetData(key, null);
        _set.Clear();
        AppDomain.CurrentDomain.SetData(HudEditorLink.VersionKey, null);
    }

    // ---- Reading what the mods draw -----------------------------------------------------------------------------------

    public void Draw()
    {
        var menu = _ctx.Game.OverlayMenuOpen;
        Window.Draw(menu, DrawPage);
        // Often while the settings can be seen, else now and then (for Mod Tools' readout).
        if (_saveDue >= 0 && _ctx.Game.Time >= _saveDue)
            Save();
        if (_ctx.Game.Time >= _nextScan)
        {
            _nextScan = _ctx.Game.Time + (menu ? 0.5 : 5.0);
            Scan();
        }
    }

    // ---- The choices -----------------------------------------------------------------------------------------------

    /// <summary>Publishes every choice (WindowControl.Owner:&lt;window&gt;) and takes back the ones no longer made.</summary>
    private void ApplyOwners()
    {
        var want = _config.Owners.Where(o => o.Key.Length > 0 && o.Value.Length > 0)
            .ToDictionary(o => HudEditorLink.OwnerPrefix + o.Key, o => o.Value);
        foreach (var key in _set.Where(k => !want.ContainsKey(k)).ToList())
        {
            AppDomain.CurrentDomain.SetData(key, null);
            _set.Remove(key);
        }
        foreach (var (key, owner) in want)
        {
            AppDomain.CurrentDomain.SetData(key, owner);
            _set.Add(key);
        }
    }

    /// <summary>Sets the choice for <paramref name="window"/> (null: none), at once for the mods, saved soon after.</summary>
    private void Choose(string window, string? owner)
    {
        if (owner == null)
            _config.Owners.Remove(window);
        else
            _config.Owners[window] = owner;
        ApplyOwners();
        _saveDue = _ctx.Game.Time + 0.5;
        _nextScan = 0;
    }

    private void Save()
    {
        _saveDue = -1;
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) { _ctx.Log.Error(ex, "the choices could not be saved"); }
    }

    private void Scan()
    {
        ReadEnabled();
        ReadCustomHud();
        _rows = WindowScan.Build(_enabled, k => AppDomain.CurrentDomain.GetData(k), _hud);
    }

    // ChaosGate's data\plugins.json lists the enabled plugins (as the HUD Layout Editor reads it).
    private void ReadEnabled()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(_stateFile));
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (doc.RootElement.TryGetProperty("Enabled", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var e in list.EnumerateArray())
                    if (e.GetString() is { Length: > 0 } name)
                        set.Add(name);
            _enabled = set;
            _enabledStatus = $"{set.Count} plugins on";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Keep the last list read.
            _enabledStatus = "ChaosGate's plugin list couldn't be read just now: " + ex.GetType().Name;
        }
    }

    private void ReadCustomHud()
    {
        string? Read(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path) : null; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
        var plugin = Read(Path.Combine(_dataDir, "plugins", CustomHud.InternalName, "plugin.json"));
        if (plugin == null)
        {
            _hud = null;
            _hudStatus = "not installed";
            return;
        }
        var parsed = CustomHud.Parse(plugin, Read(Path.Combine(_dataDir, "pluginConfigs", CustomHud.InternalName, "config.json")));
        if (parsed == null)
            return; // being written: keep the last read
        _hud = parsed;
        var on = _enabled.Contains(CustomHud.InternalName) ? "on" : "installed, turned off";
        _hudStatus = $"{on}, version {parsed.Version}, theme {(parsed.Classic ? "Classic (also draws menus)" : "Plate (HUD only)")}";
    }

    // ---- Settings -----------------------------------------------------------------------------------------------------

    private XeroMods.SettingsWindow? _window;

    private XeroMods.SettingsWindow Window => _window ??= new XeroMods.SettingsWindow("Window Control", "v" + _ctx.Manifest.Version, "WindowControl",
        ("Windows", "Every game window a mod draws its own way: who draws it now, and who should."),
        ("Found", "What Window Control found: the mods and Custom HUD's settings.")) { About = new[]
        {
            ("What it is", "One list of the game's windows that mods replace (chat, menus, shops, character select...), with who draws each one now, and where you pick who draws it."),
            ("Choosing", "Pick the game's own or a mod for a window, and the mods follow at once: the one picked draws it, the others let go. Each mod's own settings decide for windows you leave on \"Each mod's own settings\"."),
            ("Two mods", "Where two mods draw the same window it says so. Custom HUD doesn't follow these choices, so for it this names the Custom HUD setting to turn off."),
            ("Safe", "Turning Window Control off puts every mod back on its own settings. It reads Custom HUD's settings file to see what Custom HUD draws, and never writes it."),
        },
        ConfigDirectory = _ctx.ConfigDirectory };

    public void DrawSettings() => Window.DrawLauncher(() =>
    {
        var conflicts = _rows.Count(r => r.Conflict);
        XeroMods.Kit.Status(conflicts == 0 ? $"{_rows.Count} windows drawn by mods, none by two" : $"{conflicts} windows drawn by two mods",
            conflicts == 0 ? Colors.Good : XeroMods.Kit.Warn);
    });

    private void DrawPage(int page)
    {
        if (page == 1)
        {
            DrawFound();
            return;
        }
        XeroMods.Kit.Card("Now", "Windows two mods draw at once.");
        var conflicts = _rows.Where(r => r.Conflict).ToList();
        if (conflicts.Count == 0)
            XeroMods.Kit.Status(_rows.Count == 0 ? "No mod draws a game window its own way now." : "No window is drawn by two mods.", Colors.Good);
        foreach (var r in conflicts)
        {
            var who = r.Drawers.Where(d => d.Drawing).ToList();
            XeroMods.Kit.Status($"{r.Label}: {string.Join(" and ", who.Select(Name).Distinct())} both draw it.", XeroMods.Kit.Warn);
            foreach (var d in who.Where(d => !d.Speaks && d.Plugin == CustomHud.InternalName))
                XeroMods.Kit.Note(d.Switch != null
                    ? $"To keep the other one: turn off \"{d.Switch}\" in Custom HUD's settings."
                    : "To keep the other one: set Custom HUD's theme to Plate in its settings.");
        }
        XeroMods.Kit.EndCard();

        var chosen = _config.Owners.Count;
        if (chosen > 0 && XeroMods.Kit.Action($"{chosen} window{(chosen == 1 ? "" : "s")} chosen here", "Reset all",
                "Back to each mod's own settings for every window."))
        {
            _config.Owners.Clear();
            ApplyOwners();
            _saveDue = _ctx.Game.Time + 0.5;
            _nextScan = 0;
        }

        foreach (var group in GameWindows.Groups)
        {
            var rows = _rows.Where(r => r.Group == group).ToList();
            if (rows.Count == 0)
                continue;
            XeroMods.Kit.Card(group);
            foreach (var r in rows)
                DrawRow(r);
            XeroMods.Kit.EndCard();
        }
    }

    private const string NoChoice = "Each mod's own settings", GameOwn = "The game's own";

    /// <summary>A window: who may draw it (a choice, when a mod follows them), and who draws it now.</summary>
    private void DrawRow(WindowRow r)
    {
        var help = string.Join("\n", r.Drawers.Select(d => $"{d.Label}: {d.State}{(d.Speaks ? "" : " (advice only: it doesn't follow Window Control)")}"));
        var drawing = r.Drawers.Where(d => d.Drawing).ToList();
        var now = drawing.Count == 0 ? "the game's own" : string.Join(", ", drawing.Select(Name).Distinct());
        var choosable = r.Choosable.ToList();
        _config.Owners.TryGetValue(r.Id, out var owner);
        if (choosable.Count == 0 && owner == null)
        {
            if (!XeroMods.Kit.Row(r.Label, help))
                return;
            Ui.TextColored(r.Conflict ? XeroMods.Kit.Warn : drawing.Count == 0 ? XeroMods.Kit.Dim : XeroMods.Kit.Text, now);
            return;
        }
        var keys = new List<string?> { null, "game" };
        var items = new List<string> { NoChoice, GameOwn };
        foreach (var d in choosable)
        {
            keys.Add(d.Key);
            items.Add(d.Label);
        }
        // A choice whose mod isn't running now (turned off, or its part not found) stays listed until changed.
        if (owner != null && !keys.Any(k => string.Equals(k, owner, StringComparison.OrdinalIgnoreCase)))
        {
            keys.Add(owner);
            items.Add(owner + " (not running now)");
        }
        var at = Math.Max(0, keys.FindIndex(k => string.Equals(k, owner, StringComparison.OrdinalIgnoreCase)));
        var pick = at;
        if (XeroMods.Kit.Choice(r.Label, ref pick, items, 0, help + "\n\nNow: " + now) && pick != at)
            Choose(r.Id, keys[pick]);
        if (r.Conflict)
            XeroMods.Kit.Status("Drawn by " + now + " at once.", XeroMods.Kit.Warn);
        else if (owner != null && owner != "game" && !drawing.Any(d => string.Equals(d.Key, owner, StringComparison.OrdinalIgnoreCase)))
            XeroMods.Kit.Status("The mod picked isn't drawing it now: " + (r.Drawers.FirstOrDefault(d => string.Equals(d.Key, owner, StringComparison.OrdinalIgnoreCase))?.State ?? "it isn't running"), XeroMods.Kit.Dim);
    }

    private static string Name(Drawer d) => d.Plugin switch
    {
        "UiSuite" => "UI Suite",
        "HudEditor" => "HUD Layout Editor",
        CustomHud.InternalName => "Custom HUD",
        _ => d.Plugin,
    };

    private void DrawFound()
    {
        XeroMods.Kit.Card("Found", "For a bug report: a screenshot of this page.");
        XeroMods.Kit.Status("ChaosGate's plugin list: " + _enabledStatus, _enabledStatus.Contains("couldn't") ? XeroMods.Kit.Warn : Colors.Good);
        XeroMods.Kit.Status("Custom HUD: " + _hudStatus, Colors.Dim);
        var speaking = _rows.SelectMany(r => r.Drawers).Where(d => d.Speaks).Select(d => d.Plugin).Distinct().ToList();
        XeroMods.Kit.Status(speaking.Count == 0 ? "No mod tells Window Control what it draws yet (they will in their next versions)."
            : "Mods that tell Window Control what they draw: " + string.Join(", ", speaking), speaking.Count == 0 ? Colors.Dim : Colors.Good);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Every window", "Each window with every mod that can draw it and what it says it is doing.");
        foreach (var r in _rows)
        {
            if (!XeroMods.Kit.Row(r.Label))
                continue;
            Ui.TextColored(XeroMods.Kit.Dim, r.Id + (r.Owner != null ? ", chosen: " + r.Owner : ", no choice"));
            foreach (var d in r.Drawers)
                XeroMods.Kit.Status($"{d.Label}: {d.State}{(d.Speaks ? "" : " (advice only)")}", d.Drawing ? Colors.Good : Colors.Dim);
        }
        XeroMods.Kit.EndCard();
    }
}
