using System.Numerics;
using System.Text.Json;
using ChaosGate;

namespace UiSuite;

/// <summary>
/// UI Suite: Status Effects Layout, Skill Bar, Chatbox Replacer, Title Screen Black Bars, Windows Basic (formerly UI Menu) and Windows+ in one plugin. Each part is
/// the code of the plugin it came from, with its own settings, and can be turned on and off on its own.
/// </summary>
public sealed class Plugin : IChaosPlugin
{
    /// <param name="Beta">Still being tested: marked Beta and grouped together in the settings.</param>
    /// <param name="NeedsCore">Runs only on ChaosGate with Xero's changes (<see cref="CoreHost"/>); on vanilla
    /// ChaosGate it can't be turned on.</param>
    private sealed record Part(string Id, string Name, string Legacy, string LegacyName, string File, string? Piece, string About,
        Func<IModule> Create, bool Beta = false, bool NeedsCore = false);

    private static readonly Part[] Parts =
    {
        new("status", "Status effects", "StatusLayout", "Status Effects Layout", "status-effects.json", "status",
            "Your status effects with the game's icons, anywhere, any size, with timers.", () => new StatusLayout.Plugin(), true),
        new("skillbar", "Skill bar", "SkillBar", "Skill Bar", "skill-bar.json", "prompts",
            "A skill bar instead of the A/B/X/Y prompt, and the Shortcut Picker.", () => new SkillBar.Plugin()),
        new("chat", "Chat box", "ChatboxReplacer", "Chatbox Replacer", "chat-box.json", "chat",
            "A cleaner, clickable, collapsible chat box with channel tabs.", () => new ChatboxReplacer.Plugin(), true),
        new("titlebars", "Title screen black bars", "TitleBars", "Title Screen Black Bars", "title-bars.json", null,
            "Black bars at the sides of the title screen on wide screens.", () => new TitleBars.Plugin(), true),
        new("menu", "Windows Basic", "UiMenu", "UI Menu", "ui-menu.json", null,
            "The game's windows in UI Suite's look, where the game puts them: the main menu (M) with its screens and the Social and Card pages, shops and storage, NPC talk, Hungry Grunty, the Chaos Gate, character select and more.",
            () => new UiMenu.Plugin()),
        new("windowsplus", "Windows+", "WindowsPlus", "Windows+", "windows-plus.json", null,
            "UI Suite's new windows for the game's shops, NPCs, Chaos Gate and Personal menu: one window that fits each step, every button clickable (shops and storage first, in testing).",
            () => new WindowsPlus.Plugin(), true, NeedsCore: true),
    };

    /// <summary>The part can run here: Windows+ needs Xero's changes to ChaosGate's core files and, until it is
    /// approved for everyone, its unlock file (<see cref="UnlockFile"/>).</summary>
    // Approved for every player (Xero, 2027-01-01): the developer key no longer gates it; only the Core Pack does.
    private static bool Allowed(Part p) => !p.NeedsCore || CoreHost.Has;

    private const string NeedsCoreText = "needs ChaosGate with Xero's changes (the Core Pack)";
    private const string LockedText = "not available yet: it is waiting for approval";

    /// <summary>Why a part that isn't <see cref="Allowed"/> can't run.</summary>
    private static string WhyNot => NeedsCoreText;

    /// <summary>Windows+ runs only with a developer key signed by Xero (<see cref="DeveloperKey"/>, the one that
    /// unlocks Mod Tools), until the way it reads the game is approved for every player: <c>developer.key</c> in UI
    /// Suite's settings folder, or Mod Tools' own (<c>pluginConfigs/ModTools/developer.key</c>; only the file is read,
    /// Mod Tools needn't be installed). Looked at every 2 s and checked again only when a file changed, so adding or
    /// removing one takes effect without a restart.</summary>
    private const string UnlockFile = "developer.key";
    private static string[] _unlockPaths = Array.Empty<string>();
    private static long _unlockCheckedAt = -100_000;
    private static string _unlockSeen = "";
    private static bool _unlocked;
    private static string _unlockWhy = "no developer key";

    private static bool Unlocked
    {
        get
        {
            var now = Environment.TickCount64;
            if (now - _unlockCheckedAt < 2000)
                return _unlocked;
            _unlockCheckedAt = now;
            try
            {
                var found = _unlockPaths.Where(File.Exists).ToArray();
                var seen = string.Join("|", found.Select(f => f + "@" + File.GetLastWriteTimeUtc(f).Ticks + ":" + new FileInfo(f).Length));
                if (seen == _unlockSeen)
                    return _unlocked;
                _unlockSeen = seen;
                (_unlocked, _unlockWhy) = (false, "no developer key");
                foreach (var f in found)
                {
                    var r = DeveloperKey.Check(File.ReadAllText(f), DeveloperKeyTrust.PublicKey, DeveloperKeyTrust.OwnerFingerprint,
                        DeveloperKeyTrust.Revoked, DateTime.UtcNow);
                    (_unlocked, _unlockWhy) = (r.Valid, r.Valid ? $"unlocked by {r.Holder}'s key" : r.Why);
                    if (r.Valid)
                        break;
                }
            }
            catch (Exception e)
            {
                (_unlocked, _unlockWhy) = (false, "the developer key can't be read: " + e.Message);
            }
            return _unlocked;
        }
    }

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
        /// <summary>The part's separate plugin was on at some point this session (only then does the part wait for its
        /// hooks to go; at a plain start it starts at once).</summary>
        public bool SawStandalone;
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
        /// <summary>Text in the HD font (BIZ UD Gothic, as HD Text), sharp at any size; off: the overlay's text.</summary>
        public bool HdFont { get; set; } = true;
        /// <summary>A slight shadow under the windows' text.</summary>
        public bool TextShadow { get; set; } = true;
        /// <summary>Runes with a moving light in the window headers: 0 off (flat), 1 the menu's colours, 2 the settings
        /// window's, 3 your own colour.</summary>
        public int HeaderGlyphs { get; set; } = 1;
        public float[] GlyphColour { get; set; } = { 0.55f, 0.85f, 1f, 1f };
    }

    private void ApplyStyle()
    {
        SuiteText.HdFont = _config.HdFont;
        SuiteText.Shadow = _config.TextShadow;
        SuiteStyle.Glyphs = Math.Clamp(_config.HeaderGlyphs, 0, 3);
        var c = _config.GlyphColour is { Length: 4 } g && g.All(float.IsFinite) ? g : new[] { 0.55f, 0.85f, 1f, 1f };
        SuiteStyle.GlyphColour = new Vector4(c[0], c[1], c[2], c[3]);
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    private PluginContext _ctx = null!;
    private SuiteConfig _config = new();
    private readonly Dictionary<string, Running> _state = new();
    private volatile Running[] _live = Array.Empty<Running>();
    private SharedHud _hud = null!;
    private HashSet<string> _enabled = new(StringComparer.OrdinalIgnoreCase);
    // plugins.json has been read at least once (until then a part waits its settle, as a separate plugin may be on).
    private bool _enabledRead;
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
        ModuleContext.WindowLink = new HudEditorLink(context.Manifest.InternalName);
        ModuleContext.PartOn = id => _config.On.TryGetValue(id, out var on) && on;
        ModuleContext.TurnPartOn = id =>
        {
            if (!_config.On.ContainsKey(id) || _config.On[id])
                return;
            _config.On[id] = true;
            if (_state.TryGetValue(id, out var r))
                r.Error = null;
            SaveSoon();
        };
        // Mod Tools' session recorder: dormant until an unlocked Mod Tools turns the switch on.
        ModuleContext.SessionLink = new ModToolsLink(context.Manifest.InternalName, "UI Suite");
        ModuleContext.SessionLink.Switch("Session", "Session recorder tap", "On while Mod Tools records a session: UI Suite notes the windows it draws and each part's time.");
        ModuleContext.SessionLink.Probe("Session", "Windows drawn and part times (last frame)", ModuleContext.SessionProbe);
        _unlockPaths = new[]
        {
            Path.Combine(context.ConfigDirectory, UnlockFile),
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(context.ConfigDirectory.TrimEnd('/', '\\'))) ?? "", "ModTools", UnlockFile),
        };
        // Asked before the paths were known (by LoadSuite): look again now.
        (_unlockCheckedAt, _unlockSeen) = (-100_000, "\0");
        LoadSuite();
        _ctx.Log.Info($"UI Suite: ChaosGate core: {CoreHost.Found}"
            + (!CoreHost.Has ? "; Windows+ is unavailable (it needs the Core Pack)"
                : ""));
        WindowFrames.Chosen = _config.WindowFrame;
        WindowFrames.Thickness = Math.Clamp(_config.FrameSize, 6f, 30f);
        SuiteTextures.Open();
        WindowFrames.Start(m => _ctx.Log.Info(m));
        WindowLooks.Map = _config.Windows ?? new();
        WindowLooks.Normalize();
        WindowLooks.Changed = () => _saveDue = _ctx.Game.Time + 0.5;
        ApplyStyle();
        foreach (var p in Parts)
            _state[p.Id] = new Running { Context = new ModuleContext(context, p.Name, p.File, p.Legacy, _hud) };
        _stateFile = Path.GetFullPath(Path.Combine(context.ConfigDirectory, "..", "..", "plugins.json"));
        ReadEnabled();
        context.WindowMessage += OnWindowMessage;
        context.Update += OnUpdate;
    }

    public void Dispose()
    {
        ModuleContext.PartOn = _ => false;
        ModuleContext.TurnPartOn = _ => { };
        _window?.Dispose();
        VirtualHitboxes.VirtualHitboxesLink.ClearOwner("UiSuite");
        XeroMods.ModLink.HookList.Clear("UiSuite");
        XeroMods.XeroInput.RemoveWindows("UiSuite/");
        _ctx.WindowMessage -= OnWindowMessage;
        _ctx.Update -= OnUpdate;
        foreach (var p in Parts)
            Stop(p);
        ModuleContext.WindowLink?.Dispose();
        ModuleContext.WindowLink = null;
        ModuleContext.SessionLink?.Dispose();
        ModuleContext.SessionLink = null;
        AppDomain.CurrentDomain.SetData(ReplacesKey, null);
        WindowFrames.Stop();
        SuiteText.Release();
        WindowLooks.Changed = null;
        WindowLooks.Editing = false;
        if (_saveDue >= 0)
            SaveSuite();
        // Last: any texture still alive (one a worker made just as its owner closed) is freed here, not left to ChaosGate.
        if (SuiteTextures.ReleaseAll() is var left and > 0)
            _ctx.Log.Info($"freed {left} texture(s) left at unload (a part didn't dispose them, or a worker made them just then)");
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
            _enabledRead = true;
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
        SuiteText.NewFrame();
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
            {
                r.StandaloneOffSince = -1;
                r.SawStandalone = true;
            }
            else if (r.StandaloneOffSince < 0)
                r.StandaloneOffSince = r.SawStandalone || !_enabledRead ? now : now - StandaloneSettle;
            r.Waiting = _config.On[p.Id] && standalone;
            if (r.Waiting)
                waiting.Add(p.LegacyName);
            var want = _config.On[p.Id] && Allowed(p) && !standalone && now - r.StandaloneOffSince >= StandaloneSettle && r.Error == null;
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
        XeroMods.ModLink.HookList.Beat("UiSuite");
        Window.Draw(_ctx.Game.OverlayMenuOpen, DrawPage);
        ModuleContext.TapFrame();
        var tap = ModuleContext.Tapping;
        foreach (var p in Parts)
        {
            var r = _state[p.Id];
            if (r.Module is not { } m)
                continue;
            var t0 = tap ? ModuleContext.TapNow : 0;
            try { m.Draw(); }
            catch (Exception ex) { Fail(p, ex); }
            if (tap)
                ModuleContext.TapTime(p.Name, ModuleContext.TapNow - t0);
        }
    }

    // ---- Settings window ----------------------------------------------------------------------------------------------

    private XeroMods.SettingsWindow? _window;

    private XeroMods.SettingsWindow Window => _window ??= new XeroMods.SettingsWindow("UI Suite", "v" + _ctx.Manifest.Version, "UiSuite",
        new[]
        {
            ("Overview", "What UI Suite is, and each of its parts on or off."),
            ("Windows", "The frame round UI Suite's windows, and each window's own look."),
        }.Concat(PageParts.Select(p => (PageName(p), p.About))).ToArray()) { About = new[]
        {
            ("What it is", "UI Suite gives the game's screens a cleaner, modern look. It is made of parts you can turn on or off one by one on the Overview page. Each part has its own page with its settings."),
            ("Skill bar", "Replaces the small A/B/X/Y prompt with a proper skill bar that shows your shortcuts with their icons. Click a slot to use it, or open the Shortcut Picker to choose what goes where. It can also split into four separate buttons you place anywhere."),
            ("Chat box (beta)", "A cleaner chat box with tabs for each channel. You can click it, scroll it, shrink it out of the way, and change its colours and size."),
            ("Status effects (beta)", "Shows your buffs and debuffs with the game's own icons and a timer on each, anywhere on screen and at any size."),
            ("Windows Basic", "The game's windows in UI Suite's look, at the game's own places (formerly \"Main menu\"): the M menu and its screens (Skills, Items, Status, Equipment, Social, Card, shops and more) in UI Suite's own windows. Everything can be clicked, and the game's keys and controller still work as always. Questions like OK / Cancel open out of a small tab under the window that asks."),
            ("Windows+ (beta)", "UI Suite's new windows: each one fits what the step shows, with every button clickable as one step in the game. It can draw shops and storage, Hungry Grunty, Mistral, the Chaos Gate, the login box, the World screen menu, character select and character creation, each off until you turn it on on the Windows+ page. It needs Windows Basic on, and ChaosGate with Xero's changes (the Core Pack)."),
            ("Title bars (beta)", "Fills the sides of the title screens on wide monitors with a rune frame (or plain black bars), so the picture isn't stretched, and can hide the game's backgrounds there."),
            ("Before login", "New looks for the screens before you enter the game: title art and videos, the login box, the World screen menu, character select and character creation. The art, videos, login box and World screen menu are on from the start; character select's card and character creation's panels start off. They are on the Windows Basic page (and the Windows+ page for its windows)."),
            ("Moving things", "Every UI Suite window can be moved and resized with the HUD Layout Editor (Ctrl+F7). The Windows page sets the frames, text size and header style for all of them."),
        },
        ConfigDirectory = _ctx.ConfigDirectory };

    /// <summary>The parts' pages in the settings window: the finished ones, then the beta ones together (the parts
    /// themselves keep their order, which is their drawing order).</summary>
    private static readonly Part[] PageParts = Parts.Where(p => !p.Beta).Concat(Parts.Where(p => p.Beta)).ToArray();

    /// <summary>A part's page in the settings window's list (short enough for it).</summary>
    private static string PageName(Part p) => (p.Id == "titlebars" ? "Title bars" : p.Name) + (p.Beta ? " (beta)" : "");

    private const int FirstPartPage = 2;

    private void SaveSoon() => _saveDue = _ctx.Game.Time + 0.5;

    /// <summary>A part's state in words, with its colour.</summary>
    private (string Text, System.Numerics.Vector4 Color) StateOf(Part p)
    {
        var r = _state[p.Id];
        if (!Allowed(p))
            return ($"unavailable: {WhyNot}", Colors.Warn);
        if (r.Error != null)
            return ("stopped after an error", Colors.Warn);
        if (r.Waiting)
            return ($"waiting: turn off the separate {p.LegacyName} plugin", Colors.Warn);
        if (r.Module != null)
            return ("on", Colors.Good);
        return (_config.On[p.Id] ? "starting" : "off", Colors.Dim);
    }

    /// <summary>ChaosGate's own settings window for the plugin: opens the wide one, with each part's state.</summary>
    public void DrawSettings() => Window.DrawLauncher(() =>
    {
        foreach (var p in Parts)
        {
            var (text, color) = StateOf(p);
            XeroMods.Kit.Status($"{p.Name}: {text}", color);
        }
    });

    private void DrawPage(int page)
    {
        if (page == 0)
            PageOverview();
        else if (page == 1)
            PageWindows();
        else if (page - FirstPartPage is var i && i >= 0 && i < PageParts.Length)
            PagePart(PageParts[i]);
    }

    /// <summary>A part's on/off row, its state, and Try again after an error.</summary>
    private void PartRows(Part p)
    {
        var r = _state[p.Id];
        Ui.PushId(p.Id);
        if (!Allowed(p))
        {
            // No switch: it can't be turned on here (a saved "on" stays saved and does nothing).
            XeroMods.Kit.Status($"{p.Name}: {WhyNot}", Colors.Warn);
            XeroMods.Kit.Note(!CoreHost.Has
                ? $"Found {CoreHost.Found}. {p.Name} runs only with the Core Pack from Xero's plugin list "
                    + "(repo-core.json), or a ChaosGate build with Xero's HUD layout change."
                : $"{p.Name} is still being checked and isn't open to everyone yet. Every other part of UI Suite, "
                    + $"Windows Basic included, works as usual. (Testers: {_unlockWhy}.)");
            Ui.PopId();
            return;
        }
        var on = _config.On[p.Id];
        if (XeroMods.Kit.Toggle(p.Name, ref on, true, p.About))
        {
            _config.On[p.Id] = on;
            r.Error = null;
            SaveSoon();
        }
        var (text, color) = StateOf(p);
        XeroMods.Kit.Status(char.ToUpperInvariant(text[0]) + text[1..], color);
        if (p.Id == "menu" && _config.On.TryGetValue("windowsplus", out var plus) && plus && CoreHost.Has)
            XeroMods.Kit.Note(on
                ? "Windows+ is on and needs this: Windows Basic reads the game's shops and Chaos Gate for it."
                : "Windows+ is on but can't show any window while this is off: Windows Basic reads the game for it.",
                on ? null : Colors.Warn);
        if (r.Error != null)
        {
            XeroMods.Kit.Note(r.Error);
            if (XeroMods.Kit.Action(p.Name + " stopped after an error", "Try again"))
                r.Error = null;
        }
        Ui.PopId();
    }

    private void PageOverview()
    {
        XeroMods.Kit.Card("UI Suite");
        XeroMods.Kit.Note("Status Effects Layout, Skill Bar, Chatbox Replacer, Title Screen Black Bars, Windows Basic (formerly UI Menu) and Windows+ in one plugin. Turn each part on or off here; its settings are on its own page.");
        XeroMods.Kit.EndCard();
        XeroMods.Kit.Card("Parts", "Each part is on or off on its own; the others keep running if one stops.");
        foreach (var p in Parts.Where(p => !p.Beta))
        {
            PartRows(p);
            XeroMods.Kit.Note(p.About);
        }
        XeroMods.Kit.EndCard();
        XeroMods.Kit.Card("Beta", "These parts work but are still being tested: tell Xero what looks or acts wrong (a screenshot and the newest log in data\\logs).");
        foreach (var p in Parts.Where(p => p.Beta))
        {
            PartRows(p);
            XeroMods.Kit.Note(p.About);
        }
        XeroMods.Kit.EndCard();
    }

    private void PageWindows()
    {
        XeroMods.Kit.Card("Window frame", "A frame round the chat box, the Shortcut Picker, the status effects box and the Windows Basic windows.");
        if (WindowFrames.DrawSetting())
        {
            _config.WindowFrame = WindowFrames.Chosen;
            _config.FrameSize = WindowFrames.Thickness;
            SaveSoon();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("While the Insert menu is open", "Each window can have its own frame, frame size, frame position and text size. Set them below, or with the Look button each window shows at its top right while this Insert menu is open.");
        var all = _config.PreviewAll;
        if (XeroMods.Kit.Toggle("Show every window while this Insert menu is open", ref all, false,
                "Off: only the windows that were up when you pressed Insert show. On: all of them, with sample content, so their looks and places can be set together."))
        {
            _config.PreviewAll = all;
            SaveSoon();
        }
        var wheelScale = _config.WheelScale;
        if (XeroMods.Kit.Toggle("Right Ctrl + mouse wheel over a window resizes it", ref wheelScale, true))
        {
            _config.WheelScale = wheelScale;
            SaveSoon();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Text and headers", "How the text and the header bars of UI Suite's windows look.");
        var hd = _config.HdFont;
        if (XeroMods.Kit.Toggle("Sharp text (the HD Text font)", ref hd, true,
                "BIZ UD Gothic, the font HD Text draws the game's text with, drawn at each window's own size so it stays sharp when you make a window bigger. Off, or for letters the font lacks: the overlay's own text, as before."))
        {
            _config.HdFont = hd;
            ApplyStyle();
            SaveSoon();
        }
        var shadow = _config.TextShadow;
        if (XeroMods.Kit.Toggle("Text shadow", ref shadow, true, "A slight shadow under the text of the main menu, its screens, the shop and the help box."))
        {
            _config.TextShadow = shadow;
            ApplyStyle();
            SaveSoon();
        }
        var glyphs = Math.Clamp(_config.HeaderGlyphs, 0, 3);
        if (XeroMods.Kit.Choice("Header glyphs", ref glyphs, new[] { "Off (flat)", "Menu colours", "Settings window colours", "My colour" }, 1,
                "A line of runes with a moving light after each window's title, as in the settings window."))
        {
            _config.HeaderGlyphs = glyphs;
            ApplyStyle();
            SaveSoon();
        }
        if (glyphs == 3)
        {
            var c = SuiteStyle.GlyphColour;
            if (Ui.ColorEdit("Glyph colour##suiteglyph", ref c))
            {
                _config.GlyphColour = new[] { c.X, c.Y, c.Z, c.W };
                ApplyStyle();
                SaveSoon();
            }
        }
        XeroMods.Kit.Note("Text: " + SuiteText.Status + ".");
        XeroMods.Kit.EndCard();

        WindowLooks.DrawSettings();
    }

    private void PagePart(Part p)
    {
        var r = _state[p.Id];
        if (p.Beta)
            XeroMods.Kit.Status(p.Name + " is in beta: it works but is still being tested.", Colors.Warn);
        if (!Allowed(p))
        {
            XeroMods.Kit.Card(p.Name + " is unavailable", p.About);
            PartRows(p);
            XeroMods.Kit.EndCard();
            return;
        }
        if (r.Module is not { } m)
        {
            XeroMods.Kit.Card(p.Name + " is off", p.About + " Turn it on to see its settings here.");
            PartRows(p);
            XeroMods.Kit.EndCard();
            return;
        }
        XeroMods.Kit.Card("On or off");
        PartRows(p);
        XeroMods.Kit.EndCard();
        Ui.PushId("settings-" + p.Id);
        try { m.DrawSettings(); }
        catch (Exception ex) { Fail(p, ex); }
        Ui.PopId();
    }
}
