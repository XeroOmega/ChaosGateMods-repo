namespace WindowControl;

/// <summary>The game windows Window Control knows, in the order and groups the list shows them. The ids are the
/// protocol's (HudEditorLink.cs); a window id it doesn't know yet (a newer mod's) is listed under Other by its id.</summary>
internal static class GameWindows
{
    public static readonly (string Id, string Label, string Group)[] All =
    {
        ("chat", "Chat", "HUD"),
        ("prompt", "Button prompt and shortcuts", "HUD"),
        ("party", "Party status", "HUD"),
        ("target", "Target", "HUD"),
        ("notify", "Notifications", "HUD"),
        ("menu", "Main menu (M)", "Menus"),
        ("screens", "Item, skill, Status and Equipment screens", "Menus"),
        ("helpbox", "Help box and NPC words", "Menus"),
        ("messagebar", "Message bar", "Menus"),
        ("choices", "Choice lists (OK / Cancel)", "Menus"),
        ("shop", "Shops and storage", "Town"),
        ("talk", "Talk prompt and command list", "Town"),
        ("trade", "Trade", "Town"),
        ("treasure", "Treasure maps", "Town"),
        ("grunty", "Hungry Grunty", "Town"),
        ("exchange", "Exchange", "Town"),
        ("town", "Player card and its menu", "Town"),
        ("gate", "Chaos Gate", "Gate"),
        ("gateout", "Gate Out", "Gate"),
        ("serverlist", "Server list", "Title"),
        ("titleart", "Title art (sword, logo, words)", "Title"),
        ("titlevideo", "Title screen videos", "Title"),
        ("login", "Login", "Title"),
        ("loginbox", "Login box", "Title"),
        ("loginplus", "Login box (Windows+)", "Title"),
        ("worldmenu", "World screen menu", "Title"),
        ("worldplus", "World screen menu (Windows+)", "Title"),
        ("keyboard", "On-screen keyboard", "Title"),
        ("charcreate", "Character creation", "Title"),
        ("createbasic", "Character creation (Windows Basic)", "Title"),
        ("createplus", "Character creation (Windows+)", "Title"),
        ("charselect", "Character select", "Title"),
        ("charsplus", "Character select (Windows+)", "Title"),
        ("bbs", "BBS", "Title"),
        ("ranking", "RANKING", "Title"),
        ("rankingplus", "RANKING (Windows+)", "Title"),
        ("guild", "Guild", "Title"),
    };

    public static readonly string[] Groups = { "HUD", "Menus", "Town", "Gate", "Title", "Other" };

    public static (string Label, string Group) Describe(string id)
    {
        foreach (var w in All)
            if (w.Id == id)
                return (w.Label, w.Group);
        return (id, "Other");
    }

    public static int Order(string id)
    {
        for (var i = 0; i < All.Length; i++)
            if (All[i].Id == id)
                return i;
        return All.Length;
    }

    /// <summary>Game parts mods announce for the HUD Layout Editor (HudEditor.Vanilla:&lt;plugin&gt;/&lt;id&gt;) that are game
    /// windows: a mod that hides one draws it its own way, so it is listed as drawing that window even before it
    /// speaks Window Control.</summary>
    public static readonly Dictionary<string, string> FromHiddenPart = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chat"] = "chat", ["prompt"] = "prompt", ["menu"] = "menu", ["screens"] = "screens",
    };
}

/// <summary>One mod (or the game) that draws or can draw a window.</summary>
/// <param name="Plugin">The plugin's internal name.</param>
/// <param name="Part">Its part ("Shop", "Chat"...): the owner key is "Plugin/Part".</param>
/// <param name="Label">What the list shows.</param>
/// <param name="State">"drawing", "waiting", "offered" (no state given), "not found: ...", or a note for a mod that
/// doesn't speak Window Control.</param>
/// <param name="Speaks">It follows Window Control's choice (offered through HudEditorLink); false: listed from what
/// it announces or from the table (Custom HUD), advice only.</param>
/// <param name="Drawing">It draws the window now (counts for conflicts).</param>
/// <param name="Switch">For a mod that doesn't speak it: the setting of its own that turns this off.</param>
internal sealed record Drawer(string Plugin, string Part, string Label, string State, bool Speaks, bool Drawing, string? Switch = null)
{
    public string Key => Plugin + "/" + Part;
}

internal sealed class WindowRow
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public required string Group { get; init; }
    public List<Drawer> Drawers { get; } = new();
    /// <summary>The choice made in Window Control ("plugin/part", "game"), or null.</summary>
    public string? Owner { get; set; }

    /// <summary>The parts that can be picked: they follow Window Control and are found and free to draw (not
    /// waiting for another mod).</summary>
    public IEnumerable<Drawer> Choosable => Drawers.Where(d => d.Speaks
        && !d.State.StartsWith("not found", StringComparison.Ordinal) && !d.State.StartsWith("waiting", StringComparison.Ordinal));

    /// <summary>Two or more mods draw it now (two parts of one mod, e.g. Windows Basic and Windows+, are one).</summary>
    public bool Conflict => Drawers.Where(d => d.Drawing).Select(d => d.Plugin).Distinct(StringComparer.OrdinalIgnoreCase).Count() >= 2;
}

/// <summary>Builds the list from what the mods publish (AppDomain data, read through <c>get</c>) and Custom HUD's
/// table. Pure: the plugin passes the real AppDomain, the tests a dictionary.</summary>
internal static class WindowScan
{
    public static List<WindowRow> Build(IEnumerable<string> enabledPlugins, Func<string, object?> get, CustomHud? customHud)
    {
        var rows = new Dictionary<string, WindowRow>(StringComparer.Ordinal);
        WindowRow Row(string id)
        {
            if (!rows.TryGetValue(id, out var r))
            {
                var (label, group) = GameWindows.Describe(id);
                rows[id] = r = new WindowRow { Id = id, Label = label, Group = group };
            }
            return r;
        }

        foreach (var plugin in enabledPlugins.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            // What it offers through HudEditorLink.
            var offered = new HashSet<string>(StringComparer.Ordinal);
            if (get(HudEditorLink.OffersPrefix + plugin) is string[] offers)
                foreach (var o in offers)
                {
                    var bits = o.Split('|', 3);
                    if (bits.Length < 3 || bits[0].Length == 0 || bits[1].Length == 0)
                        continue;
                    var state = get(HudEditorLink.StatePrefix + plugin + "/" + bits[1]) as string ?? "offered";
                    Row(bits[0]).Drawers.Add(new Drawer(plugin, bits[1], bits[2], state, true,
                        state.StartsWith("drawing", StringComparison.Ordinal)));
                    offered.Add(bits[0]);
                }
            // Game parts it says it hides for the HUD Layout Editor (it draws its own then), for windows it doesn't offer.
            if (get("HudEditor.Vanilla:" + plugin) is string[] hidden)
                foreach (var key in hidden)
                {
                    var id = key.Contains('/') ? key[(key.IndexOf('/') + 1)..] : key;
                    if (!GameWindows.FromHiddenPart.TryGetValue(id, out var window) || offered.Contains(window))
                        continue;
                    if (get("HudEditor.Vanilla:" + key) is not string { Length: > 0 } label)
                        continue;
                    Row(window).Drawers.Add(new Drawer(plugin, id, label, "drawing (hides the game's)", false, true));
                }
        }

        if (customHud != null && enabledPlugins.Contains(CustomHud.InternalName, StringComparer.OrdinalIgnoreCase))
            foreach (var w in customHud.Windows())
                Row(w.Window).Drawers.Add(new Drawer(CustomHud.InternalName, w.Part, "Custom HUD: " + w.What,
                    w.On ? w.Note ?? "draws it (its own setting)" : "off (its own setting)", false, w.On && w.Conflicts, w.Switch));

        foreach (var r in rows.Values)
            r.Owner = get(HudEditorLink.OwnerPrefix + r.Id) as string is { Length: > 0 } o ? o : null;
        return rows.Values.OrderBy(r => GameWindows.Order(r.Id)).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
    }
}
