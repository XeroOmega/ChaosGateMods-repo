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
