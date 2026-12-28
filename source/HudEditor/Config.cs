using ChaosGate;

namespace HudEditor;

// Saved to data\pluginConfigs\HudEditor\config.json.
public sealed class Config
{
    /// <summary>5 (1.7.3): window moves fit every screen size (<see cref="PanelPlace"/>).</summary>
    public int Version { get; set; } = 1;
    public bool Snap { get; set; } = true;
    public bool Hotkey { get; set; } = true;
    /// <summary>Virtual Hitboxes (merged in 1.7.3) runs as a part of the editor.</summary>
    public bool Hitboxes { get; set; } = true;
    /// <summary>Also edit what plugins draw outside their windows.</summary>
    public bool ShowLoose { get; set; }
    public List<PieceSetting> Pieces { get; set; } = new();
    public List<PanelSetting> Panels { get; set; } = new();
    public List<Preset> Presets { get; set; } = new();
    /// <summary>Game HUD parts and menus that plugins hide (they say so under HudEditor.Vanilla:&lt;id&gt;) which the
    /// player wants the game to show anyway (1.4.0).</summary>
    public List<string> ShowVanilla { get; set; } = new();

    /// <summary>Game-look copies of the game's menu, its pages and popups, and the Skills, Items, Key Items, Discard,
    /// Status and Equipment screens: the game's windows are hidden and the copies drawn in their place (1.7.0).</summary>
    public bool LookWindows { get; set; }
    /// <summary>The copies' colours: "vanilla" (the game's own blue) or "menuskin" (the colour Menu Colours shows the
    /// menus in; vanilla while it is off).</summary>
    public string LookColours { get; set; } = "vanilla";
    /// <summary>A game-look copy of the game's chat in place of the game's own (1.7.0).</summary>
    public bool LookChat { get; set; }
    /// <summary>Write the tab names (All, World, Area, Party) on the game's own chat tabs, which its gradient chat
    /// window (settings.xml chat_log_gradient_window) leaves blank (1.7.0).</summary>
    public bool LabelChatTabs { get; set; } = true;
    /// <summary>The chat copy's open tab (0 All, 1 World, 2 Area, 3 Party, 4 Tell).</summary>
    public int ChatTab { get; set; }
    /// <summary>Where the game's chat function was found last time, for this client build.</summary>
    public int ChatRva { get; set; }
    public string? ChatKey { get; set; }
}

/// <summary>A saved layout. Loading it replaces the pieces and windows of the current layout.</summary>
public sealed class Preset
{
    public string Name { get; set; } = "";
    public List<PieceSetting> Pieces { get; set; } = new();
    public List<PanelSetting> Panels { get; set; } = new();
    /// <summary>Plugins that were enabled when it was saved, for the list.</summary>
    public List<string> Plugins { get; set; } = new();
}

/// <summary>One part of the game's HUD. Built-in pieces keep only their id and placement here; their clip rules come
/// from <see cref="BuiltIn"/>, so a plugin update can fix them. Custom pieces carry their own rect.</summary>
public sealed class PieceSetting
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Move in HUD units (4096 x 3584 over the picture).</summary>
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public float Scale { get; set; } = 1f;
    public bool Hidden { get; set; }
    public bool Clickable { get; set; }
    /// <summary>Kept where it is: the editor doesn't move, size or reset it (1.4.0).</summary>
    public bool Locked { get; set; }
    /// <summary>Its box stays in the editor while the game doesn't draw the piece (a faded stand-in), so it can be
    /// placed before it shows (1.8.0).</summary>
    public bool StandIn { get; set; }
    /// <summary>Plugins enabled when the piece was hidden. While every plugin known to replace it that was among them
    /// is off, the piece shows again, so turning off a chat or HUD mod never leaves the game without that part.</summary>
    public List<string>? HiddenWith { get; set; }
    /// <summary>Custom pieces: left, top, right, bottom of the clip rect, matched exactly.</summary>
    public int[]? Rect { get; set; }
}

/// <summary>A window or overlay of another plugin, keyed "&lt;plugin&gt;/&lt;window&gt;".</summary>
public sealed class PanelSetting
{
    public string Key { get; set; } = "";
    /// <summary>Move in window pixels at the screen size it was worked out for: with <see cref="Place"/>, worked out
    /// again for each screen size (what was saved last is only a cache); without one (an older config), as it is.</summary>
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public float Scale { get; set; } = 1f;
    public bool Hidden { get; set; }
    /// <summary>Kept where it is: the editor doesn't move, size or reset it, and a plugin that places its own window
    /// is told (HudEditor.Locked:&lt;key&gt;) so its own dragging stops too (1.4.0).</summary>
    public bool Locked { get; set; }
    /// <summary>Its box stays in the editor while the window isn't up (a faded stand-in, from <see cref="LastRect"/>),
    /// so a window that only pops up now and then can be placed and sized at any time (1.8.0).</summary>
    public bool StandIn { get; set; }
    /// <summary>Where the window was last drawn, unmoved, while <see cref="StandIn"/> was on: x, y, width, height, the
    /// point it scales round (x, y), and the screen's width and height then (pixels).</summary>
    public float[]? LastRect { get; set; }
    /// <summary>The move for any screen size (config version 5); null for a window that isn't moved.</summary>
    public PanelPlace? Place { get; set; }
}

/// <summary>The game's HUD parts that draw with their own clip rects, from the client's HUD layout (the same rects
/// Fragment Ultrawide moves).</summary>
public static class BuiltIn
{
    public sealed record Piece(string Id, string Name, HudRect Bounds, HudClipRule[] Rules, bool Clickable);

    /// <summary>Plugins that draw their own version of a built-in piece, so hiding the game's one is safe only while
    /// one of them is on.</summary>
    public static readonly Dictionary<string, string[]> Replacers = new()
    {
        ["chat"] = new[] { "ChatboxReplacer", "UiSuite" },
        ["status"] = new[] { "PartyHud", "StatusLayout", "UiSuite" },
        ["minimap"] = new[] { "AreaMap" },
        ["prompts"] = new[] { "PartyHud", "SkillBar", "UiSuite" },
    };

    /// <summary>A plugin made of parts that can be turned off (UI Suite) puts the ids of the pieces it replaces right now
    /// under this prefix + its internal name, as a string[]. Without it, an enabled replacer replaces all its pieces.</summary>
    public const string ReplacesPrefix = "HudEditor.Replaces:";

    /// <summary>Panel keys of plugins that were merged or renamed (UI Suite 1.0 took in Skill Bar, Chatbox Replacer,
    /// Status Effects Layout and Title Screen Black Bars; the menu that was UI Suite 0.3 is now UI Menu). Checked in this
    /// order: the first prefix that matches is moved.</summary>
    public static readonly (string From, string To)[] RenamedPanels =
    {
        // UI Suite 2.3: the full ImGui names (UI Suite 2.2 doubled the menu's id; the Shortcut Button had none).
        ("UiSuite/Main Menu##UiMenu##UiMenu", "UiSuite/Main Menu##UiMenu"),
        ("UiSuite/Shortcut Button", "UiSuite/Shortcut Button##SkillBar"),
        ("UiSuite/Menu Button", "UiMenu/Menu Button"),
        ("UiSuite/Menu", "UiMenu/Menu"),
        ("UiSuite/Sub-menu", "UiMenu/Sub-menu"),
        ("SkillBar/", "UiSuite/"),
        ("ChatboxReplacer/", "UiSuite/"),
        ("StatusLayout/", "UiSuite/"),
        ("TitleBars/", "UiSuite/"),
    };

    /// <summary>Renames whose old key is the one the last UI Suite really drew: it replaces an entry already under the new
    /// key (a stale one left by an older UI Suite), where other renames keep that entry.</summary>
    public static readonly string[] ReplacingRenames =
    {
        "UiSuite/Main Menu##UiMenu##UiMenu",
        "UiSuite/Shortcut Button",
    };

    private static HudClipRule Exact(int l, int t, int r, int b) => HudClipRule.Exact(new HudRect(l, t, r, b));

    // Chat: tab rows, the channel button, the choice buttons and the two message area layouts.
    private static readonly HudClipRule[] ChatRules =
    {
        new(8, 1031, 2200, 2200, 9, 1032, 2280, 2280),
        new(8, 1031, 2280, 2280, 9, 1032, 2368, 2368),
        new(8, 151, 2824, 2824, 9, 1032, 2904, 2904),
        Exact(0, 2560, 152, 2656),
        Exact(0, 2640, 152, 2744),
        Exact(0, 2728, 152, 2832),
        Exact(8, 2280, 1032, 2816),
        Exact(8, 2376, 1032, 2904),
    };

    public static readonly Piece[] All =
    {
        new("status", "Party status", new HudRect(0, 1608, 1696, 3584), new[] { Exact(0, 1608, 1696, 3584), new HudClipRule(0, 32, 400, 2900, 600, 2500, 3520, 3584) }, false),
        new("prompts", "Prompts", new HudRect(2248, 1432, 4096, 3584), new[] { Exact(2248, 1432, 4096, 3584), new HudClipRule(1400, 3400, 800, 2800, 4000, 4096, 3500, 3584) }, false),
        new("minimap", "Minimap", new HudRect(3472, 152, 4056, 1104),
            new[] { Exact(3472, 152, 4056, 1056), Exact(3472, 200, 4056, 1104), Exact(2248, 0, 4096, 2152), new HudClipRule(2000, 3850, 0, 320, 3900, 4096, 500, 2300) }, false),
        // Last, so it wins mouse input where it overlaps party status.
        new("chat", "Chat", new HudRect(0, 2192, 1040, 2912), ChatRules, true),
    };
}
