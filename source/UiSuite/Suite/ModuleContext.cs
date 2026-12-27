using System.Text.Json;
using ChaosGate;
using StatusLayout;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("SkillBarTest")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("SuiteTest")]

namespace UiSuite;

/// <summary>One part of UI Suite. Each part is the code of the plugin it came from, run by the suite.</summary>
internal interface IModule : IDisposable
{
    void Initialize(ModuleContext context);
    void Draw();
    void DrawSettings();
}

/// <summary>A part's log lines, marked with the part's name.</summary>
internal sealed class ModuleLog
{
    private readonly PluginLog _log;
    private readonly string _tag;

    public ModuleLog(PluginLog log, string tag) => (_log, _tag) = (log, tag);

    public void Info(string message) => _log.Info($"[{_tag}] {message}");
    public void Error(string message) => _log.Error($"[{_tag}] {message}");
    public void Error(Exception ex, string message) => _log.Error(ex, $"[{_tag}] {message}");
}

/// <summary>
/// What a part gets from the suite: the same things a plugin gets from ChaosGate, with its own settings file and its own
/// events, which the suite raises only while the part is on.
/// </summary>
internal sealed class ModuleContext
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly PluginContext _ctx;
    private readonly string _file;
    private readonly string? _legacy;

    public ModuleContext(PluginContext ctx, string tag, string file, string? legacyPlugin, SharedHud hud)
    {
        _ctx = ctx;
        _file = file;
        _legacy = legacyPlugin;
        Log = new ModuleLog(ctx.Log, tag);
        Hud = hud;
    }

    public ModuleLog Log { get; }
    /// <summary>ChaosGate's own context, for helpers that log and patch on their own (UI Menu's hooks).</summary>
    public PluginContext Host => _ctx;
    public GameInfo Game => _ctx.Game;
    public GameMemory Memory => _ctx.Memory;
    /// <summary>UI Suite's own settings folder (data\pluginConfigs\UiSuite).</summary>
    public string ConfigDirectory => _ctx.ConfigDirectory;
    /// <summary>The folder UI Suite is installed in (its zip's files: plugin.json, the dll, TitleArt).</summary>
    public string PluginDirectory => _ctx.Manifest.Directory.Length > 0 ? _ctx.Manifest.Directory
        : Path.GetDirectoryName(typeof(ModuleContext).Assembly.Location) ?? "";
    /// <summary>The game's HUD, read once for every part that needs it.</summary>
    public SharedHud Hud { get; }
    /// <summary>The settings file was copied from the separate plugin this part came from.</summary>
    public bool Migrated { get; private set; }

    public event Action<WindowMessage>? WindowMessage;
    public event Action? Update;

    internal void RaiseWindowMessage(WindowMessage m) => WindowMessage?.Invoke(m);
    internal void RaiseUpdate() => Update?.Invoke();
    internal void ClearEvents()
    {
        WindowMessage = null;
        Update = null;
        ClearWindows();
    }

    // ---- Window Control (a separate mod): which game windows this part can draw, and what it does with each ---------

    /// <summary>UI Suite's link for Window Control's keys (WindowControl.Offers:UiSuite...), set by the suite.</summary>
    internal static HudEditorLink? WindowLink;
    private readonly Dictionary<string, string> _windowParts = new();

    /// <summary>Says that this part can draw game window <paramref name="window"/> (Window Control's ids: chat, menu,
    /// shop...) as <paramref name="part"/>, with what it does now: "drawing", "off (its own setting)", or
    /// "not found: why". Cheap to call every frame (only changes are written). The suite takes it back when the part
    /// turns off.</summary>
    public void OffersWindow(string window, string part, string label, string state)
    {
        if (WindowLink is not { } link)
            return;
        _windowParts[window] = part;
        link.Offers(window, part, label);
        link.State(part, state);
    }

    /// <summary>Whether this part may draw <paramref name="window"/> (and hide the game's) now: its own setting while
    /// Window Control has no choice for the window, else whether the player picked this part there.</summary>
    public bool MayDraw(string window, string part, bool ownSetting) =>
        !VanillaView && (WindowLink?.MayDraw(window, part, ownSetting) ?? ownSetting);

    /// <summary>Dormant tap for Mod Tools' "vanilla view" (developer): while an unlocked Mod Tools sets
    /// <see cref="VanillaViewKey"/>, no part draws a game window, so the game shows its own (to compare what they say).
    /// Key (only added, never changed): UiSuite.VanillaView.v1 (Mod Tools, bool).</summary>
    public const string VanillaViewKey = "UiSuite.VanillaView.v1";
    /// <summary>Whether a part of the suite is switched on (by its id: "menu" is Windows Basic). Set by the suite.</summary>
    public static Func<string, bool> PartOn = _ => false;
    /// <summary>Switches a part on, as its switch on the Overview page does (a part can only switch another on, never
    /// off). Set by the suite.</summary>
    public static Action<string> TurnPartOn = _ => { };

    public static bool VanillaView => AppDomain.CurrentDomain.GetData(VanillaViewKey) is true && ModToolsLink.Active;

    /// <summary>The player picked this part for <paramref name="window"/> in Window Control (then it draws, and hides the
    /// game's, whatever its own settings say).</summary>
    public static bool Picked(string window, string part) =>
        string.Equals(HudEditorLink.Owner(window), "UiSuite/" + part, StringComparison.OrdinalIgnoreCase);

    /// <summary>The state to report for a part that is found: drawing, or why not (its own setting, or Window Control's
    /// choice of another).</summary>
    public static string DrawState(string window, bool may, bool ownSetting, string drawing = "drawing") =>
        may ? drawing
        : HudEditorLink.Owner(window) is { } o ? "off (Window Control: " + (o == "game" ? "the game's own" : o) + ")"
        : ownSetting ? "off" : "off (its own setting)";

    /// <summary>For a part's settings page: a line per window that Window Control decides now (its own setting for that
    /// window doesn't count then), so a switch that seems to do nothing is explained without Mod Tools.</summary>
    public static void WindowControlStatus(params (string Window, string Part, string Name)[] windows)
    {
        foreach (var (window, part, name) in windows)
            if (HudEditorLink.Owner(window) is { } o)
                XeroMods.Kit.Status(Picked(window, part)
                        ? $"{name}: picked for UI Suite in Window Control (drawn whatever the setting here says)."
                        : $"{name}: Window Control gives it to {(o == "game" ? "the game's own" : o)}, so UI Suite lets go of it.",
                    ChaosGate.Colors.Dim);
    }

    // ---- Mod Tools' session recorder: a dormant tap (only while an unlocked Mod Tools records) -------------------------

    /// <summary>The suite's link for the tap: the "Session" switch Mod Tools turns on while it records, and the
    /// "UiSuite/Session" probe it reads each frame (the windows drawn and each part's time last frame).</summary>
    internal static ModToolsLink? SessionLink;
    private static bool _tap;
    private static long _tapFrames;
    private static List<string> _drewNow = new(), _drewLast = new();
    private static Dictionary<string, double> _timeNow = new(), _timeLast = new();
    private static readonly System.Diagnostics.Stopwatch TapClock = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>The tap is on this frame (Mod Tools records): parts may measure and note what they draw.</summary>
    public static bool Tapping => _tap;

    /// <summary>At the start of each frame, from the suite: the last frame's notes go out, the switch is read again.</summary>
    internal static void TapFrame()
    {
        _tap = SessionLink?.IsOn("Session") == true;
        if (_drewNow.Count == 0 && _timeNow.Count == 0 && _drewLast.Count == 0 && _timeLast.Count == 0)
            return;
        (_drewLast, _drewNow) = (_drewNow, _drewLast);
        (_timeLast, _timeNow) = (_timeNow, _timeLast);
        _drewNow.Clear();
        _timeNow.Clear();
        _tapFrames++;
    }

    /// <summary>Milliseconds since the tap's clock started, for measuring a part (only call while Tapping).</summary>
    public static double TapNow => TapClock.Elapsed.TotalMilliseconds;

    /// <summary>A part's (or a part's piece's) drawing time this frame, added up (only while Tapping).</summary>
    public static void TapTime(string part, double ms)
    {
        if (_tap)
            _timeNow[part] = _timeNow.TryGetValue(part, out var t) ? t + ms : ms;
    }

    internal static Dictionary<string, object> SessionProbe() => new()
    {
        ["frames"] = _tapFrames,
        ["drew"] = _drewLast.ToArray(),
        ["times"] = _timeLast.ToDictionary(k => k.Key, k => (object)Math.Round(k.Value, 3)),
    };

    /// <summary>For each of UI Suite's windows, OR'd into its flags at Ui.Begin: notes it as drawn this frame while the
    /// tap is on, and lets the mouse through while the HUD Layout Editor edits (EditorPass).</summary>
    public static ChaosGate.WindowFlags Pass(string window)
    {
        if (_tap)
            _drewNow.Add(window);
        return EditorPass;
    }

    /// <summary>NoInputs while the HUD Layout Editor edits the layout (Ctrl+F7): the mouse goes to its boxes, not to
    /// UI Suite's windows (no menu entry or button is clicked by a drag), else nothing. OR it into a window's flags.</summary>
    public static ChaosGate.WindowFlags EditorPass =>
        XeroMods.XeroInput.ActiveEditor == "HudEditor" ? ChaosGate.WindowFlags.NoInputs : ChaosGate.WindowFlags.None;

    internal void ClearWindows()
    {
        if (WindowLink is { } link)
            foreach (var (window, part) in _windowParts)
            {
                link.Offers(window, part, null);
                link.State(part, null);
            }
        _windowParts.Clear();
    }

    public void Notify(string title, string text = "", NotifyKind kind = NotifyKind.Info) => _ctx.Notify(title, text, kind);

    /// <summary>Game parts the suite's parts hide right now ("id" to label), for the HUD Layout Editor's list.</summary>
    internal static readonly Dictionary<string, string> GameParts = new();

    /// <summary>Tells the HUD Layout Editor (1.4.0 or later) that this part hides a part of the game, so the player can
    /// bring it back from there; null when it no longer does.</summary>
    public void HidesGamePart(string id, string? label)
    {
        if (label == null ? !GameParts.Remove(id) : GameParts.TryGetValue(id, out var old) && old == label)
            return;
        if (label != null)
            GameParts[id] = label;
        AppDomain.CurrentDomain.SetData("HudEditor.Vanilla:UiSuite/" + id, label);
        AppDomain.CurrentDomain.SetData("HudEditor.Vanilla:UiSuite", GameParts.Keys.Select(k => "UiSuite/" + k).ToArray());
    }

    /// <summary>The player asked, in the HUD Layout Editor, for the game's own part to show.</summary>
    public bool ShowGamePart(string id) => AppDomain.CurrentDomain.GetData("HudEditor.ShowVanilla:UiSuite/" + id) is true;

    /// <summary>The player locked this window (key "UiSuite/&lt;window&gt;") in the HUD Layout Editor.</summary>
    public static bool LockedInEditor(string key) => AppDomain.CurrentDomain.GetData("HudEditor.Locked:" + key) is true;

    private string OwnPath => Path.Combine(ConfigDirectory, _file);

    /// <summary>The separate plugin's settings, which a part starts from the first time.</summary>
    private string? LegacyPath => _legacy == null ? null
        : Path.GetFullPath(Path.Combine(ConfigDirectory, "..", _legacy, "config.json"));

    /// <summary>The part's settings. The first time, the settings of the separate plugin it came from are read (and
    /// left where they are), so nothing has to be set again.</summary>
    public T LoadConfig<T>() where T : new()
    {
        foreach (var (path, legacy) in new[] { (OwnPath, false), (LegacyPath, true) })
        {
            if (path == null)
                continue;
            try
            {
                if (!File.Exists(path))
                    continue;
                var config = JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json);
                if (config == null)
                    continue;
                if (legacy)
                {
                    Migrated = true;
                    Log.Info("settings copied from " + path);
                    SaveConfig(config);
                }
                return config;
            }
            catch (Exception ex)
            {
                Log.Error(ex, $"settings in {path} could not be read");
            }
        }
        return new T();
    }

    public void SaveConfig<T>(T config)
    {
        Directory.CreateDirectory(ConfigDirectory);
        var path = OwnPath;
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(config, Json));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}

/// <summary>
/// The game's HUD reader (Status Effects' hook before the game's HUD draw calls), shared by every part that needs to
/// know whether the HUD is up. It takes no memory watch slot. Render thread only.
/// </summary>
internal sealed class SharedHud
{
    private readonly Func<ModuleContext> _context;
    private GameData? _data;
    private int _users;

    public SharedHud(Func<ModuleContext> context) => _context = context;

    public GameData Acquire()
    {
        _users++;
        return _data ??= new GameData(_context());
    }

    public void Release()
    {
        if (_users > 0 && --_users == 0)
        {
            _data?.Dispose();
            _data = null;
        }
    }

    /// <summary>Once a frame, before the parts' updates.</summary>
    public void Poll() => _data?.Poll();
}
