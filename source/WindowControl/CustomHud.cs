using System.Text.Json;

namespace WindowControl;

/// <summary>
/// ChaosGate's Custom HUD (InternalName PartyHud, closed source) doesn't speak Window Control, so what it draws comes
/// from this table and its own files, read only: its plugin.json (version) and config.json (Theme and switches). Window
/// Control never writes them. Theme 0 is Plate, 1 Classic. Before 0.18.0 Plate is the HUD only and Classic also draws the
/// game's menus (0.16.0 and later), stepping aside on its own while another mod hooks the game menu. From 0.18.0 its
/// "Draw the game menus" switch draws the menus, shops, choice lists, talk boxes and character select
/// in either theme (a Plate look of its own), and it doesn't step aside for the shops.
/// </summary>
internal sealed class CustomHud
{
    public const string InternalName = "PartyHud";
    public const int ThemePlate = 0, ThemeClassic = 1;

    public string Version { get; }
    public int Theme { get; }
    public IReadOnlyDictionary<string, bool> Switches { get; }

    private CustomHud(string version, int theme, Dictionary<string, bool> switches) =>
        (Version, Theme, Switches) = (version, theme, switches);

    /// <summary>From the texts of its plugin.json and config.json (either may be missing: its defaults then).</summary>
    public static CustomHud? Parse(string? pluginJson, string? configJson)
    {
        if (pluginJson == null && configJson == null)
            return null;
        var version = "";
        var theme = ThemePlate;
        var switches = new Dictionary<string, bool>(StringComparer.Ordinal);
        try
        {
            if (pluginJson != null)
            {
                using var p = JsonDocument.Parse(pluginJson);
                if (p.RootElement.TryGetProperty("Version", out var v) && v.ValueKind == JsonValueKind.String)
                    version = v.GetString() ?? "";
            }
            if (configJson != null)
            {
                using var c = JsonDocument.Parse(configJson);
                foreach (var prop in c.RootElement.EnumerateObject())
                    if (prop.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                        switches[prop.Name] = prop.Value.GetBoolean();
                    else if (prop.Name == "Theme" && prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetInt32(out var t))
                        theme = t;
            }
        }
        catch (JsonException)
        {
            // A file it is writing just now: read again next time.
            return null;
        }
        return new CustomHud(version, theme, switches);
    }

    private bool On(string name, bool def = true) => Switches.TryGetValue(name, out var v) ? v : def;

    public bool Classic => Theme == ThemeClassic && !OlderThan(0, 16);

    /// <summary>0.18.0 and later: its menus, shops and talk boxes come with its "Draw the game menus" switch, in either theme.</summary>
    public bool MenusWithSwitch => !OlderThan(0, 18);

    /// <summary>The name of that switch in its settings.</summary>
    public const string MenuSwitch = "Draw the game menus";

    private bool OlderThan(int major, int minor)
    {
        var bits = Version.Split('.');
        return bits.Length >= 2 && int.TryParse(bits[0], out var a) && int.TryParse(bits[1], out var b)
            && (a < major || (a == major && b < minor));
    }

    /// <summary>The windows it draws: id, its part, what, the switch that turns it off (null: Theme), on now, whether
    /// it counts as drawing over another mod (not when it steps aside by itself), and a note.</summary>
    public IEnumerable<(string Window, string Part, string What, string? Switch, bool On, bool Conflicts, string? Note)> Windows()
    {
        var plates = On("Enabled");
        yield return ("party", "Party", "party plates", "Enabled", plates, true, null);
        yield return ("target", "Target", "target plate", "TargetEnabled", On("TargetEnabled"), true,
            On("TargetHideGame") ? null : "draws it beside the game's own (Hide the game's target is off)");
        yield return ("prompt", "Shortcuts", "shortcuts", "ShortcutsEnabled", On("ShortcutsEnabled"), true, null);
        yield return ("notify", "Notify", "notifications", "NotifyEnabled", On("NotifyEnabled"), true, null);
        if (MenusWithSwitch)
        {
            var menus = On("PersonalMenu");
            var look = Theme == ThemeClassic ? "Classic" : "Plate";
            yield return ("menu", "PersonalMenu", "Personal menu", MenuSwitch, menus, false,
                "draws it (its own setting); steps aside while another mod hooks the game menu");
            yield return ("screens", "PersonalMenu", look + " Status, Equipment and item lists", MenuSwitch, menus, false,
                "steps aside while another mod hooks the game menu");
            // The windows its switch takes, as its author lists them (Hungry Grunty, Trade, Gate Out and the server list too).
            foreach (var (id, what) in new[] { ("charselect", "character select"), ("gate", "Chaos Gate menu"), ("shop", "NPC shops"),
                         ("choices", "command lists, Yes / No and OK / Cancel"), ("helpbox", "dialogue and talk box"), ("treasure", "treasure maps"),
                         ("exchange", "exchange"), ("grunty", "Hungry Grunty"), ("trade", "trade"), ("gateout", "Gate Out"),
                         ("serverlist", "server list") })
                yield return (id, "PersonalMenu", $"{look} {what}", MenuSwitch, menus, true, $"{look} look (Custom HUD 0.18.0 and later)");
            yield break;
        }
        yield return ("menu", "PersonalMenu", "Personal menu", "PersonalMenu", On("PersonalMenu"), false,
            "draws it (its own setting); steps aside while another mod hooks the game menu");
        if (!Classic)
            yield break;
        const string note = "Classic theme; steps aside while another mod hooks the game menu";
        yield return ("screens", "Classic", "Classic Status, Equipment and item lists", null, true, false, note);
        yield return ("charselect", "Classic", "Classic character select", null, true, true, "Classic theme");
        yield return ("gate", "Classic", "Classic Chaos Gate menu", null, true, true, "Classic theme");
        yield return ("shop", "Classic", "Classic NPC shops", null, true, true, "Classic theme");
        yield return ("choices", "Classic", "Classic Yes / No and OK / Cancel", null, true, true, "Classic theme");
        yield return ("helpbox", "Classic", "Classic dialogue", null, true, true, "Classic theme");
        yield return ("treasure", "Classic", "Classic treasure maps", null, true, true, "Classic theme");
        yield return ("exchange", "Classic", "Classic exchange", null, true, true, "Classic theme");
    }
}
