using System.Numerics;
using System.Text.Json;

namespace VirtualHitboxes;

/// <summary>
/// Reads the game's menu colour palette via AppDomain IPC (from UiSuite/MenuSkin) or falls back to
/// reading data/pluginConfigs/UiSuite/ui-menu.json, then vanilla defaults.
/// Zero direct reference to UiSuite.dll.
/// </summary>
public sealed class MenuColorsReader
{
    /// <summary>Vanilla teal palette (fallback when nothing else is available).</summary>
    public static readonly Vector4 VanillaPlate = new(0.18f, 0.22f, 0.24f, 1f);
    public static readonly Vector4 VanillaEdge = new(0.35f, 0.40f, 0.45f, 1f);
    public static readonly Vector4 VanillaHighlight = new(0.10f, 0.15f, 0.18f, 1f);
    public static readonly Vector4 VanillaText = new(0.90f, 0.92f, 0.95f, 1f);

    /// <summary>Gold/cyan fallback palette when MenuSkin colours can't be read.</summary>
    public static readonly Vector4 GoldPlate = new(0.45f, 0.35f, 0.10f, 1f);
    public static readonly Vector4 CyanHighlight = new(0.10f, 0.50f, 0.55f, 1f);

    private readonly string _configDir;
    private Vector4? _plate, _edge, _highlight, _text;
    private bool _probed;

    public MenuColorsReader(string configDirectory)
    {
        _configDir = configDirectory;
    }

    /// <summary>Plate (background) colour for hitbox hover fills.</summary>
    public Vector4 Plate => _plate ?? VanillaPlate;

    /// <summary>Edge (border) colour for hitbox outlines.</summary>
    public Vector4 Edge => _edge ?? VanillaEdge;

    /// <summary>Highlight colour for the currently hovered hitbox.</summary>
    public Vector4 Highlight => _highlight ?? VanillaHighlight;

    /// <summary>Text colour for labels.</summary>
    public Vector4 Text => _text ?? VanillaText;

    /// <summary>
    /// Probe for menu colours: first try AppDomain IPC (UiSuite or MenuSkin),
    /// then fall back to JSON file, then vanilla defaults.
    /// </summary>
    public void Probe()
    {
        if (_probed)
            return;
        _probed = true;

        // Try AppDomain IPC: UiSuite publishes its palette under these keys.
        TryIpc();

        // Fall back to JSON file if IPC didn't work.
        if (_plate == null)
            TryJsonFile();
    }

    private void TryIpc()
    {
        try
        {
            // UiSuite publishes the current palette as a Dictionary<string, object> with Vector4 components.
            var data = AppDomain.CurrentDomain.GetData("UiMenu.Palette");
            if (data is Dictionary<string, object> dict)
            {
                _plate = ReadVector4(dict, "Plate");
                _edge = ReadVector4(dict, "Edge");
                _highlight = ReadVector4(dict, "Highlight");
                _text = ReadVector4(dict, "Text");
                if (_plate.HasValue)
                    return; // Got it from IPC.
            }
        }
        catch
        {
            // IPC probe failed; fall through to file.
        }
    }

    private void TryJsonFile()
    {
        // Try data/pluginConfigs/UiSuite/ui-menu.json
        var path = Path.Combine(Path.GetFullPath(Path.Combine(_configDir, "..")), "UiSuite", "ui-menu.json");
        if (!File.Exists(path))
        {
            // Also try data/pluginConfigs/UiMenu/config.json
            path = Path.Combine(Path.GetFullPath(Path.Combine(_configDir, "..")), "UiMenu", "config.json");
        }

        if (File.Exists(path))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                // The JSON may have colour data; try to extract it.
                var root = doc.RootElement;
                if (root.TryGetProperty("Plate", out var plateEl))
                    _plate = ReadJsonVector4(plateEl);
                if (root.TryGetProperty("Edge", out var edgeEl))
                    _edge = ReadJsonVector4(edgeEl);
                if (root.TryGetProperty("Highlight", out var highlightEl))
                    _highlight = ReadJsonVector4(highlightEl);
                if (root.TryGetProperty("Text", out var textEl))
                    _text = ReadJsonVector4(textEl);
            }
            catch
            {
                // JSON parse failed; use vanilla defaults.
            }
        }
    }

    private static Vector4? ReadVector4(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var val) && val is float[] components && components.Length >= 4)
        {
            return new Vector4(components[0], components[1], components[2], components[3]);
        }
        return null;
    }

    private static Vector4 ReadJsonVector4(JsonElement el)
    {
        try
        {
            if (el.ValueKind == JsonValueKind.Array && el.GetArrayLength() >= 4)
            {
                return new Vector4(
                    el[0].GetSingle(),
                    el[1].GetSingle(),
                    el[2].GetSingle(),
                    el[3].GetSingle());
            }
            // Hex string like "#RRGGBB"
            if (el.ValueKind == JsonValueKind.String)
            {
                var s = el.GetString();
                if (s is { Length: 7 } && s[0] == '#')
                {
                    var r = byte.Parse(s.Substring(1, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
                    var g = byte.Parse(s.Substring(3, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
                    var b = byte.Parse(s.Substring(5, 2), System.Globalization.NumberStyles.HexNumber) / 255f;
                    return new Vector4(r, g, b, 1f);
                }
            }
        }
        catch
        {
        }
        return VanillaPlate;
    }
}
