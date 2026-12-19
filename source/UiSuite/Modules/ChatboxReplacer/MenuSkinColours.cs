using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ChatboxReplacer;

/// <summary>
/// Follows the Menu Colours (MenuSkin) plugin. It writes pluginConfigs/MenuSkin/shown.json with the colours the menus
/// show right now, for example {"Process":1124,"Colour":"#0B090A#D8404A"} (background, then accent). It is used only
/// while MenuSkin is enabled, not set to Off, and the file belongs to this game process; otherwise the chat box keeps
/// the vanilla game's colours, so turning MenuSkin off never leaves it half-styled.
/// </summary>
internal sealed partial class MenuSkinColours
{
    private readonly string _shown, _config, _plugins;
    private DateTime _shownTime, _configTime, _pluginsTime;
    private bool _enabled, _isOff;
    private Vector3? _bg, _accent, _plate, _edge;
    private string _name = "";
    private double _next;

    public MenuSkinColours(string ownConfigDirectory)
    {
        var configs = Path.GetDirectoryName(ownConfigDirectory.TrimEnd('\\', '/')) ?? "";
        var home = Path.GetDirectoryName(configs) ?? "";
        _shown = Path.Combine(configs, "MenuSkin", "shown.json");
        _config = Path.Combine(configs, "MenuSkin", "config.json");
        _plugins = Path.Combine(home, "plugins.json");
    }

    /// <summary>True while MenuSkin's colours are being used.</summary>
    public bool Active => _enabled && !_isOff && _bg.HasValue && _accent.HasValue;
    public Vector3 Background => _bg ?? Vector3.Zero;
    public Vector3 Accent => _accent ?? Vector3.One;
    /// <summary>The menu window colour as the game draws it with this skin (dark, tinted by the accent).</summary>
    public Vector3 Plate => _plate ?? Background;
    /// <summary>The colour of the menu windows' bevelled edges.</summary>
    public Vector3 Edge => _edge ?? Accent * 0.5f;
    public string Name => _name;
    public string Status => !_enabled ? "Menu Colours is not enabled: using the game's colours."
        : _isOff ? "Menu Colours is set to Off: using the game's colours."
        : Active ? $"Following Menu Colours ({(_name.Length > 0 ? _name : "linked")})."
        : "Menu Colours has not shown its colours yet: using the game's colours.";

    /// <summary>Checks the files about once a second; parses only what changed. Returns true when the colours changed.</summary>
    public bool Poll(double now)
    {
        if (now < _next)
            return false;
        _next = now + 1.0;
        var before = (Active, _bg, _accent, _plate);
        try
        {
            if (Changed(_plugins, ref _pluginsTime))
                _enabled = ReadEnabled();
            if (Changed(_config, ref _configTime))
                ReadConfig();
            if (Changed(_shown, ref _shownTime))
                ReadShown();
        }
        catch
        {
            // A file mid-write: try again next second.
            _pluginsTime = _configTime = _shownTime = default;
        }
        return before != (Active, _bg, _accent, _plate);
    }

    private static bool Changed(string path, ref DateTime seen)
    {
        var t = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
        if (t == seen)
            return false;
        seen = t;
        return true;
    }

    private bool ReadEnabled()
    {
        if (!File.Exists(_plugins))
            return false;
        using var doc = JsonDocument.Parse(File.ReadAllText(_plugins));
        if (!doc.RootElement.TryGetProperty("Enabled", out var list) || list.ValueKind != JsonValueKind.Array)
            return false;
        foreach (var e in list.EnumerateArray())
            if (e.ValueKind == JsonValueKind.String && string.Equals(e.GetString(), "MenuSkin", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private void ReadConfig()
    {
        _isOff = false;
        _name = "";
        if (!File.Exists(_config))
            return;
        using var doc = JsonDocument.Parse(File.ReadAllText(_config));
        var root = doc.RootElement;
        if (root.TryGetProperty("IsOff", out var off) && off.ValueKind == JsonValueKind.True)
            _isOff = true;
        if (root.TryGetProperty("Colour", out var c) && c.ValueKind == JsonValueKind.String)
        {
            _name = c.GetString() ?? "";
            if (string.Equals(_name, "off", StringComparison.OrdinalIgnoreCase))
                _isOff = true;
        }
    }

    private void ReadShown()
    {
        _bg = _accent = _plate = _edge = null;
        if (!File.Exists(_shown))
            return;
        using var doc = JsonDocument.Parse(File.ReadAllText(_shown));
        var root = doc.RootElement;
        // Left over from an earlier game session: MenuSkin is not drawing anything now.
        if (!root.TryGetProperty("Process", out var p) || !p.TryGetInt32(out var pid) || pid != Environment.ProcessId)
            return;
        if (!root.TryGetProperty("Colour", out var c) || c.ValueKind != JsonValueKind.String)
            return;
        var m = Pair().Match(c.GetString() ?? "");
        if (!m.Success)
            return;
        _bg = Hex(m.Groups[1].Value);
        _accent = Hex(m.Groups[2].Value);
        // The menus are drawn with MenuSkin's recoloured art, which is a dark tint of the accent, not the near-black
        // background colour. Take the window colour from that art when it can be read, else derive it from the accent.
        if (!SampleArt())
        {
            _plate = Vector3.Lerp(_bg.Value, _accent.Value * 0.2f, 0.85f);
            _edge = _accent.Value * 0.5f;
        }
    }

    private string CacheDir => Path.Combine(Path.GetDirectoryName(_shown) ?? "", "cache");

    /// <summary>Reads MenuSkin's cached menu art (32-byte header, then 256x256 RGBA) for the colour shown now.</summary>
    private bool SampleArt()
    {
        try
        {
            if (!Directory.Exists(CacheDir))
                return false;
            var files = Directory.GetFiles(CacheDir, "*.rgba");
            // Named after the colour; a linked theme colour may be named by its hex pair instead.
            var keys = new[] { _name, (_bg is { } b && _accent is { } a ? HexOf(b) + HexOf(a) : "") }
                .Where(k => k.Length > 0).ToArray();
            var file = files.Where(f => keys.Any(k => Path.GetFileName(f).StartsWith(k + "-", StringComparison.OrdinalIgnoreCase)
                                                   || Path.GetFileName(f).Contains(k, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (file == null)
                return false;
            if (new FileInfo(file).Length != 32 + 256 * 256 * 4)
                return false;
            var d = File.ReadAllBytes(file);
            if (d.Length != 32 + 256 * 256 * 4)
                return false;
            var plate = Dominant(d, 175, 52, 225, 110, dark: true);
            var edge = Dominant(d, 175, 52, 225, 110, dark: false);
            if (plate is not { } p || p.Length() > 0.5f)
                return false;
            _plate = p;
            _edge = edge is { } e && e.Length() > p.Length() ? e : _accent!.Value * 0.5f;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>The most common opaque colour in a region of the art, among the dark or the lighter pixels.</summary>
    internal static Vector3? Dominant(byte[] d, int x0, int y0, int x1, int y1, bool dark)
    {
        var counts = new Dictionary<int, int>();
        for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var i = 32 + (y * 256 + x) * 4;
                if (d[i + 3] < 200)
                    continue;
                var lum = d[i] + d[i + 1] + d[i + 2];
                if (dark ? lum > 150 : lum <= 150 || lum > 400)
                    continue;
                var key = (d[i] << 16) | (d[i + 1] << 8) | d[i + 2];
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
        if (counts.Count == 0)
            return null;
        var best = counts.MaxBy(kv => kv.Value).Key;
        return new Vector3(((best >> 16) & 255) / 255f, ((best >> 8) & 255) / 255f, (best & 255) / 255f);
    }

    private static string HexOf(Vector3 c) =>
        $"{(int)MathF.Round(c.X * 255):X2}{(int)MathF.Round(c.Y * 255):X2}{(int)MathF.Round(c.Z * 255):X2}";

    internal static Vector3 Hex(string h)
    {
        var v = int.Parse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Vector3(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
    }

    [GeneratedRegex("#([0-9A-Fa-f]{6})\\s*#([0-9A-Fa-f]{6})")]
    private static partial Regex Pair();
}
