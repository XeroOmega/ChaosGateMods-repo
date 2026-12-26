using System.Text.Json;

namespace UiMenu;

/// <summary>
/// ChaosGate's Custom HUD (PartyHud, closed source) from 0.18.0 draws the game's menus, shops, choice lists and talk
/// boxes in its own look while its "Draw the game menus" switch is on, in either theme, and patches
/// the game's shop routine for it. UI Suite's shop window, command lists and talk box then get no texts from the game.
/// Custom HUD doesn't follow Window Control, so UI Suite says so on its settings page and in what it tells Window
/// Control. Its files are only read, every few seconds, never written.
/// </summary>
internal sealed partial class Plugin
{
    private double _hudCheckAt = -10;
    private string _hudClash = "";

    /// <summary>Empty, or why Custom HUD draws over UI Suite's shop, command lists and talk box now.</summary>
    private string CustomHudClash
    {
        get
        {
            var now = _ctx.Game.Time;
            if (now - _hudCheckAt < 3)
                return _hudClash;
            _hudCheckAt = now;
            _hudClash = "";
            try
            {
                var data = Path.GetFullPath(Path.Combine(_ctx.ConfigDirectory, "..", ".."));
                using (var e = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "plugins.json"))))
                    if (!e.RootElement.TryGetProperty("Enabled", out var list) || list.ValueKind != JsonValueKind.Array
                        || !list.EnumerateArray().Any(x => string.Equals(x.GetString(), "PartyHud", StringComparison.OrdinalIgnoreCase)))
                        return _hudClash;
                var version = "";
                using (var p = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "plugins", "PartyHud", "plugin.json"))))
                    if (p.RootElement.TryGetProperty("Version", out var v) && v.ValueKind == JsonValueKind.String)
                        version = v.GetString() ?? "";
                if (!System.Version.TryParse(version, out var ver) || ver < new System.Version(0, 18))
                    return _hudClash;
                var menus = true;
                var cfg = Path.Combine(data, "pluginConfigs", "PartyHud", "config.json");
                if (File.Exists(cfg))
                    using (var c = JsonDocument.Parse(File.ReadAllText(cfg)))
                        if (c.RootElement.TryGetProperty("PersonalMenu", out var m) && m.ValueKind is JsonValueKind.True or JsonValueKind.False)
                            menus = m.GetBoolean();
                if (menus)
                    _hudClash = $"Custom HUD {version} draws the shops, command lists, talk boxes, Hungry Grunty, Trade and Gate Out itself (its \"Draw the game menus\" switch is on), so UI Suite's get nothing from the game. Turn that switch off in Custom HUD's settings to have UI Suite's; Custom HUD doesn't follow Window Control.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // A file being written just now, or none: asked again in a few seconds.
            }
            return _hudClash;
        }
    }
}
