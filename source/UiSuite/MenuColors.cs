using System.Diagnostics;
using System.Numerics;
using System.Text.Json;

namespace UiSuite;

/// <summary>
/// The colours of the game's menus, so the menu and its windows match them. When the Menu Colours plugin (MenuSkin) is
/// recolouring the menus, it writes the colour it shows to data\pluginConfigs\MenuSkin\shown.json (its process id, the
/// colour's name or "#plate#accent" when it follows the ChaosGate theme, and the plate colour). This reads that file
/// and rebuilds the same palette MenuSkin uses. When MenuSkin is off, missing, or from another game session, it uses
/// the vanilla menus' own teal and silver.
/// </summary>
internal sealed class MenuColors
{
    public sealed record Palette(
        string Name, Vector4 Plate, Vector4 Edge, Vector4 Tab, Vector4 Highlight, Vector4 Track, Vector4 Line,
        Vector4 Trim, Vector4 TrimBright, Vector4 Text, Vector4 TextDim, float PlateAlpha)
    {
        /// <summary>Group headings and the selected slot: the trim colour, brightened.</summary>
        public Vector4 Heading => TrimBright;
    }

    private static Vector4 C(int hex, float a = 1f) => new(((hex >> 16) & 0xFF) / 255f, ((hex >> 8) & 0xFF) / 255f, (hex & 0xFF) / 255f, a);
    private static Vector4 C(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f, 1f);

    private static readonly Vector4 Ink = C(242, 238, 230);
    private static readonly (Vector4 Trim, Vector4 Bright) Gold = (C(168, 120, 28), C(226, 188, 90));
    private static readonly (Vector4 Trim, Vector4 Bright) Silver = (C(154, 164, 176), C(220, 228, 238));

    /// <summary>The vanilla menus: the teal the game's own menu art is drawn in, with silver trim.</summary>
    public static readonly Palette Vanilla = new("vanilla",
        Plate: C(21, 54, 40), Edge: C(27, 69, 50), Tab: C(47, 90, 71), Highlight: C(92, 154, 130), Track: C(27, 69, 50),
        Line: C(46, 126, 100), Trim: Silver.Trim, TrimBright: C(143, 203, 180), Text: Ink, TextDim: C(160, 186, 176), PlateAlpha: 0.88f);

    // MenuSkin's named colours: plate, edge, tab, tab highlight, track, ink, line, gold trim, plate opacity.
    private static readonly Dictionary<string, (int Plate, int Edge, int Tab, int TabHi, int Track, int Line, bool Gold, float A)> Named = new()
    {
        ["crimson"] = (1967875, 590593, 1443587, 3149318, 984066, 8681050, true, 0.88f),
        ["plum"] = (2231074, 524809, 1378070, 3150386, 918543, 8812646, true, 0.9f),
        ["rose"] = (2754582, 786950, 1967632, 4329510, 1311754, 9599106, true, 0.88f),
        ["amber"] = (2232836, 656641, 1576195, 3678216, 1050626, 9074776, true, 0.88f),
        ["forest"] = (531472, 133124, 398347, 1191964, 199943, 8028258, true, 0.88f),
        ["teal"] = (335392, 67593, 267543, 930356, 134414, 6981766, false, 0.88f),
        ["navy"] = (528422, 132106, 396316, 1188420, 264212, 7240850, false, 0.88f),
        ["violet"] = (1313322, 328204, 984863, 2495560, 590870, 8419478, false, 0.88f),
        ["slate"] = (1316378, 328966, 987155, 2500911, 658189, 8422540, false, 0.88f),
        ["midnight"] = (657672, 131586, 526086, 1972756, 328964, 8681050, true, 0.9f),
    };

    private readonly string _path;
    private DateTime _stamp;
    private double _next;
    private string _colour = "";

    public Palette Current { get; private set; } = Vanilla;

    /// <summary>"MenuSkin: navy", "vanilla (Menu Colours is off)" and so on, for the settings.</summary>
    public string Status { get; private set; } = "vanilla";

    public MenuColors(string ownConfigDirectory)
    {
        _path = Path.GetFullPath(Path.Combine(ownConfigDirectory, "..", "MenuSkin", "shown.json"));
    }

    public void Poll(double now)
    {
        if (now < _next)
            return;
        _next = now + 1.0;
        try
        {
            var info = new FileInfo(_path);
            if (!info.Exists)
            {
                Use("", "vanilla (Menu Colours is not running)");
                return;
            }
            if (info.LastWriteTimeUtc == _stamp && _colour.Length > 0)
                return;
            _stamp = info.LastWriteTimeUtc;
            using var doc = JsonDocument.Parse(File.ReadAllText(_path));
            var root = doc.RootElement;
            var pid = root.TryGetProperty("Process", out var p) && p.TryGetInt32(out var v) ? v : 0;
            var colour = root.TryGetProperty("Colour", out var c) ? c.GetString() ?? "off" : "off";
            if (pid != Environment.ProcessId)
                Use("", "vanilla (Menu Colours is not running in this game)");
            else if (colour == "off")
                Use("", "vanilla (Menu Colours is off)");
            else
                Use(colour, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            _next = now + 2.0;
        }
    }

    private void Use(string colour, string? status)
    {
        if (colour == _colour && status == null)
            return;
        _colour = colour;
        var pal = colour.Length == 0 ? null : FromColour(colour);
        Current = pal ?? Vanilla;
        Status = status ?? (pal != null ? "Menu Colours: " + (colour.StartsWith('#') ? "linked to the ChaosGate theme" : colour) : "vanilla (unknown colour " + colour + ")");
    }

    internal static Palette? FromColour(string colour)
    {
        if (Named.TryGetValue(colour, out var n))
        {
            var trim = n.Gold ? Gold : Silver;
            var line = C(n.Line);
            return new Palette(colour, C(n.Plate), C(n.Edge), C(n.Tab), C(n.TabHi), C(n.Track), line,
                trim.Trim, trim.Bright, Ink, Vector4.Lerp(Ink, line, 0.45f), n.A);
        }
        // Linked to the ChaosGate theme: "#bbbbbb#aaaaaa", plate and accent, shaded the way MenuSkin does.
        if (colour.Length == 14 && colour[0] == '#' && colour[7] == '#'
            && int.TryParse(colour.AsSpan(1, 6), System.Globalization.NumberStyles.HexNumber, null, out var bg)
            && int.TryParse(colour.AsSpan(8, 6), System.Globalization.NumberStyles.HexNumber, null, out var accent))
        {
            var plate = C(bg);
            var acc = C(accent);
            Vector4 Shade(float f) => new(plate.X * f, plate.Y * f, plate.Z * f, 1f);
            var hi = Vector4.Lerp(plate, acc, 0.6f);
            return new Palette("theme", plate, Shade(0.3f), Shade(0.7f), hi, Shade(0.47f), acc,
                acc, Vector4.Lerp(acc, Vector4.One, 0.45f), Ink, Vector4.Lerp(Ink, acc, 0.45f), 0.88f);
        }
        return null;
    }
}
