using System.Text.Json;
using ChaosGate;

namespace UiSuite;

/// <summary>
/// UI Suite: Status Effects Layout, Skill Bar, Chatbox Replacer, Title Screen Black Bars and UI Menu in one plugin. Each part is
/// the code of the plugin it came from, with its own settings, and can be turned on and off on its own.
/// </summary>
public sealed class Plugin : IChaosPlugin
{
    private sealed record Part(string Id, string Name, string Legacy, string LegacyName, string File, string? Piece, string About,
        Func<IModule> Create);

    private static readonly Part[] Parts =
    {
        new("status", "Status effects", "StatusLayout", "Status Effects Layout", "status-effects.json", "status",
            "Your status effects with the game's icons, anywhere, any size, with timers.", () => new StatusLayout.Plugin()),
        new("skillbar", "Skill bar", "SkillBar", "Skill Bar", "skill-bar.json", "prompts",
            "A skill bar instead of the A/B/X/Y prompt, and the Shortcut Picker.", () => new SkillBar.Plugin()),
        new("chat", "Chat box", "ChatboxReplacer", "Chatbox Replacer", "chat-box.json", "chat",
            "A cleaner, clickable, collapsible chat box with channel tabs.", () => new ChatboxReplacer.Plugin()),
        new("titlebars", "Title screen black bars", "TitleBars", "Title Screen Black Bars", "title-bars.json", null,
            "Black bars at the sides of the title screen on wide screens.", () => new TitleBars.Plugin()),
        new("menu", "Main menu", "UiMenu", "UI Menu", "ui-menu.json", null,
            "The main menu (M), its screens (Skills, Items, Status, Equipment and more) and the Social and Card pages, drawn its own way (testing).",
            () => new UiMenu.Plugin()),
    };

    /// <summary>The HUD Layout Editor's game HUD pieces this plugin draws its own version of right now (1.3.2 or later).</summary>
    private const string ReplacesKey = "HudEditor.Replaces:UiSuite";
    // A separate plugin must have been off this long before its part starts, so its hooks are gone first.
    private const double StandaloneSettle = 2.0;

    private sealed class Running
    {
        public IModule? Module;
        public ModuleContext Context = null!;
        public string? Error;
        public bool Waiting;
        public double StandaloneOffSince = -1;
    }

    public sealed class SuiteConfig
    {
        public int Version { get; set; } = 1;
        public Dictionary<string, bool> On { get; set; } = new();
        /// <summary>The window frame for every custom window; -1 = Default (each window's own look).</summary>
        public int WindowFrame { get; set; } = -1;
        public float FrameSize { get; set; } = 12f;
        /// <summary>Each window's own frame, frame size and position, and text size (by window key).</summary>
        public Dictionary<string, WindowLook> Windows { get; set; } = new();
        /// <summary>While the Insert menu is open, every window shows (with sample content when the game shows none),
        /// to set their looks and places in one go. Off: only the windows that were already up show.</summary>
        public bool PreviewAll { get; set; }
        /// <summary>Right Ctrl + mouse wheel over a window makes it bigger or smaller.</summary>
        public bool WheelScale { get; set; } = true;
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    private PluginContext _ctx = null!;
    private SuiteConfig _config = new();
    private readonly Dictionary<string, Running> _state = new();
    private volatile Running[] _live = Array.Empty<Running>();
    private SharedHud _hud = null!;
    private HashSet<string> _enabled = new(StringComparer.OrdinalIgnoreCase);
    private string _stateFile = "";
    private double _nextEnabledRead;
    private bool _toldStandalone;
    private double _saveDue = -1;
    private string _published = "";

    public bool HasSettings => true;

    private string SuitePath => Path.Combine(_ctx.ConfigDirectory, "suite.json");

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _hud = new SharedHud(() => new ModuleContext(context, "HUD", "hud.json", null, _hud));
        LoadSuite();
        WindowFrames.Chosen = _config.WindowFrame;
        WindowFrames.Thickness = Math.Clamp(_config.FrameSize, 6f, 30f);
        WindowFrames.Start(m => _ctx.Log.Info(m));
        WindowLooks.Map = _config.Windows ?? new();
        WindowLooks.Normalize();
        WindowLooks.Changed = () => _saveDue = _ctx.Game.Time + 0.5;
        foreach (var p in Parts)
            _state[p.Id] = new Running { Context = new ModuleContext(context, p.Name, p.File, p.Legacy, _hud) };
        _stateFile = Path.GetFullPath(Path.Combine(context.ConfigDirectory, "..", "..", "plugins.json"));
        ReadEnabled();
        context.WindowMessage += OnWindowMessage;
        context.Update += OnUpdate;
    }

    public void Dispose()
    {
        VirtualHitboxes.VirtualHitboxesLink.ClearOwner("UiSuite");
        XeroMods.XeroInput.RemoveWindows("UiSuite/");
        _ctx.WindowMessage -= OnWindowMessage;
        _ctx.Update -= OnUpdate;
        foreach (var p in Parts)
            Stop(p);
        AppDomain.CurrentDomain.SetData(ReplacesKey, null);
        WindowFrames.Stop();
        WindowLooks.Changed = null;
        WindowLooks.Editing = false;
        if (_saveDue >= 0)
            SaveSuite();
    }

    // ---- Settings of the suite itself --------------------------------------------------------------------------------

    private void LoadSuite()
    {
        try
        {
            if (File.Exists(SuitePath))
                _config = JsonSerializer.Deserialize<SuiteConfig>(File.ReadAllText(SuitePath), Json) ?? new();
        }
        catch (Exception ex)
        {
            _ctx.Log.Error(ex, "suite.json could not be read, using defaults");
        }
        _config.On ??= new();
        foreach (var p in Parts)
            _config.On.TryAdd(p.Id, true);
    }

    private void SaveSuite()
    {
        _saveDue = -1;
        try
        {
            Directory.CreateDirectory(_ctx.ConfigDirectory);
            _config.Windows = WindowLooks.Map;
            File.WriteAllText(SuitePath + ".tmp", JsonSerializer.Serialize(_config, Json));
            File.Move(SuitePath + ".tmp", SuitePath, overwrite: true);
        }
        catch (Exception ex)
        {
            _ctx.Log.Error(ex, "suite.json could not be saved");
        }
    }

    // ---- The separate plugins the parts came from ---------------------------------------------------------------------

    // ChaosGate's data\plugins.json lists the enabled plugins (as the HUD Layout Editor reads it).
    private void ReadEnabled()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(_stateFile));
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (doc.RootElement.TryGetProperty("Enabled", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var e in list.EnumerateArray())
                    if (e.ValueKind == JsonValueKind.String && e.GetString() is { Length: > 0 } name)
                        set.Add(name);
            _enabled = set;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Unknown: keep the last set read.
        }
    }

    private bool StandaloneOn(Part p) => _enabled.Contains(p.Legacy);

    // ---- Starting and stopping parts --------------------------------------------------------------------------------

    private void Start(Part p)
    {
        var r = _state[p.Id];
        if (r.Module != null)
            return;
        r.Error = null;
        IModule? m = null;
        try
        {
            m = p.Create();
            m.Initialize(r.Context);
            r.Module = m;
            _ctx.Log.Info($"{p.Name}: on");
        }
        catch (Exception ex)
        {
            r.Error = ex.Message;
            _ctx.Log.Error(ex, $"{p.Name} could not start");
            try { m?.Dispose(); } catch (Exception) { /* half started; nothing more to undo */ }
            r.Context.ClearEvents();
        }
        RefreshLive();
    }

    private void Stop(Part p)
    {
        var r = _state[p.Id];
        if (r.Module is not { } m)
            return;
        r.Module = null;
        RefreshLive();
        try { m.Dispose(); }
        catch (Exception ex) { _ctx.Log.Error(ex, $"{p.Name} did not stop cleanly"); }
        r.Context.ClearEvents();
        _ctx.Log.Info($"{p.Name}: off");
    }

    private void Fail(Part p, Exception ex)
    {
        _ctx.Log.Error(ex, $"{p.Name} stopped after an error");
        Stop(p);
        _state[p.Id].Error = ex.Message;
        _ctx.Notify("UI Suite", $"{p.Name} stopped after an error. The other parts keep running.", NotifyKind.Warning);
    }

    private void RefreshLive() => _live = Parts.Select(p => _state[p.Id]).Where(r => r.Module != null).ToArray();

    // ---- Every frame --------------------------------------------------------------------------------------------------

    private int _scaleWheel;
    private volatile bool _overWindow;

    private void OnWindowMessage(WindowMessage m)
    {
        // Right Ctrl + wheel over one of our windows sizes it (applied on the next frame, where the mouse is known).
        if (m.Msg == 0x020A && _config.WheelScale && XeroMods.XeroInput.RightCtrlHeld && _overWindow)
        {
            Interlocked.Add(ref _scaleWheel, (short)((m.WParam >> 16) & 0xFFFF));
            m.Handled = true;
            return;
        }
        foreach (var r in _live)
        {
            try { r.Context.RaiseWindowMessage(m); }
            catch (Exception ex) { _ctx.Log.Error(ex, "window message"); }
            if (m.Handled)
                return;
        }
    }

    private void OnUpdate()
    {
        var now = _ctx.Game.Time;
        WindowLooks.Editing = _ctx.Game.OverlayMenuOpen;
        WindowLooks.PreviewAll = _config.PreviewAll && _ctx.Game.OverlayMenuOpen;
        var over = XeroMods.XeroInput.WindowAt(Ui.MousePos) is { } panel && panel.StartsWith("UiSuite/", StringComparison.Ordinal)
            ? WindowLooks.KeyOfPanel(panel) : null;
        _overWindow = over != null;
        var wheel = Interlocked.Exchange(ref _scaleWheel, 0);
        var notches = wheel / 120;
        if (notches != 0 && over != null)
            WindowLooks.Nudge(over, notches);
        else if (wheel != 0 && notches == 0)
            Interlocked.Add(ref _scaleWheel, wheel);
        if (now >= _nextEnabledRead)
        {
            _nextEnabledRead = now + 1;
            ReadEnabled();
        }
        var waiting = new List<string>();
        foreach (var p in Parts)
        {
            var r = _state[p.Id];
            var standalone = StandaloneOn(p);
            if (standalone)
                r.StandaloneOffSince = -1;
            else if (r.StandaloneOffSince < 0)
                r.StandaloneOffSince = now;
            r.Waiting = _config.On[p.Id] && standalone;
            if (r.Waiting)
                waiting.Add(p.LegacyName);
            var want = _config.On[p.Id] && !standalone && now - r.StandaloneOffSince >= StandaloneSettle && r.Error == null;
            if (want && r.Module == null)
                Start(p);
            else if (!want && r.Module != null)
                Stop(p);
        }
        if (waiting.Count > 0 && !_toldStandalone)
        {
            _toldStandalone = true;
            _ctx.Notify("UI Suite", $"Turn off {string.Join(", ", waiting)} in the Insert menu. UI Suite has them built in and starts them, with your settings, once they're off.");
        }

        _hud.Poll();
        foreach (var p in Parts)
        {
            var r = _state[p.Id];
            if (r.Module == null)
                continue;
            try { r.Context.RaiseUpdate(); }
            catch (Exception ex) { Fail(p, ex); }
        }

        var replaces = string.Join(",", Parts.Where(p => p.Piece != null && _state[p.Id].Module != null).Select(p => p.Piece));
        if (replaces != _published)
        {
            _published = replaces;
            AppDomain.CurrentDomain.SetData(ReplacesKey, replaces.Length == 0 ? Array.Empty<string>() : replaces.Split(','));
        }
        if (_saveDue >= 0 && now >= _saveDue)
            SaveSuite();
    }

    public void Draw()
    {
        foreach (var p in Parts)
        {
            var r = _state[p.Id];
            if (r.Module is not { } m)
                continue;
            try { m.Draw(); }
            catch (Exception ex) { Fail(p, ex); }
        }
    }

    // ---- Settings window ----------------------------------------------------------------------------------------------

    public void DrawSettings()
    {
        Ui.TextWrapped("Status Effects Layout, Skill Bar, Chatbox Replacer, Title Screen Black Bars and UI Menu in one plugin. Turn each part on or off here; its settings are below.");
        Ui.SeparatorText("Windows");
        if (WindowFrames.DrawSetting())
        {
            _config.WindowFrame = WindowFrames.Chosen;
            _config.FrameSize = WindowFrames.Thickness;
            _saveDue = _ctx.Game.Time + 0.5;
        }
        Ui.TextDisabled("Each window can have its own frame, frame size, frame position and text size. Set them below, or with the");
        Ui.TextDisabled("Look button each window shows at its top right while this Insert menu is open.");
        var all = _config.PreviewAll;
        if (Ui.Checkbox("Show every window while this Insert menu is open", ref all))
        {
            _config.PreviewAll = all;
            _saveDue = _ctx.Game.Time + 0.5;
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("Off: only the windows that were up when you pressed Insert show. On: all of them, with sample content, so their looks and places can be set together.");
        var wheelScale = _config.WheelScale;
        if (Ui.Checkbox("Right Ctrl + mouse wheel over a window resizes it", ref wheelScale))
        {
            _config.WheelScale = wheelScale;
            _saveDue = _ctx.Game.Time + 0.5;
        }
        if (Ui.TreeNode("Each window"))
        {
            WindowLooks.DrawSettings();
            Ui.TreePop();
        }
        Ui.SeparatorText("Parts");
        foreach (var p in Parts)
        {
            var r = _state[p.Id];
            Ui.PushId(p.Id);
            var on = _config.On[p.Id];
            if (Ui.Checkbox(p.Name, ref on))
            {
                _config.On[p.Id] = on;
                r.Error = null;
                _saveDue = _ctx.Game.Time + 0.5;
            }
            Ui.SameLine();
            if (r.Error != null)
            {
                Ui.TextColored(Colors.Warn, "stopped after an error");
                Ui.SameLine();
                if (Ui.SmallButton("Try again"))
                    r.Error = null;
            }
            else if (r.Waiting)
                Ui.TextColored(Colors.Warn, $"waiting: turn off the separate {p.LegacyName} plugin");
            else if (r.Module != null)
                Ui.TextColored(Colors.Good, "on");
            else if (on)
                Ui.TextDisabled("starting");
            else
                Ui.TextDisabled("off");
            Ui.Indent();
            Ui.TextDisabled(p.About);
            if (r.Error != null)
                Ui.TextDisabled(r.Error);
            Ui.Unindent();
            Ui.PopId();
        }
        foreach (var p in Parts)
        {
            var r = _state[p.Id];
            if (r.Module is not { } m)
                continue;
            Ui.PushId("settings-" + p.Id);
            if (Ui.CollapsingHeader(p.Name))
            {
                Ui.Indent();
                try { m.DrawSettings(); }
                catch (Exception ex) { Fail(p, ex); }
                Ui.Unindent();
            }
            Ui.PopId();
        }
    }
}
