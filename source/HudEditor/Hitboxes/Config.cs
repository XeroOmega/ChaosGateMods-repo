namespace VirtualHitboxes;

// Saved to data\pluginConfigs\VirtualHitboxes\config.json.
public sealed class Config
{
    public int Version { get; set; } = 3;

    /// <summary>Ctrl+F6 opens and closes the editor.</summary>
    public bool Hotkey { get; set; } = true;

    /// <summary>Run the clicks of boxes other plugins publish with an action (UI Suite's menu, screens and pages). Off:
    /// those plugins handle their own clicks, as without Virtual Hitboxes.</summary>
    public bool ClickPath { get; set; } = true;

    /// <summary>Boxes over the game's own HUD (chat, party status, prompts, minimap) and its main menu when no plugin
    /// replaces them.</summary>
    public bool AutoDetect { get; set; } = true;

    /// <summary>Boxes over the game's own menu and its Skills, Items, Key Items and Discard screens, read here when UI
    /// Suite's main menu part isn't running (it gives them boxes itself when it is).</summary>
    public bool GameMenu { get; set; } = true;

    /// <summary>Where the game draws its menu and list screens, in the game's own HUD units (4096 x 3584; with Fragment
    /// Ultrawide the HUD is squeezed and put to an edge, see Shared/HudSpace.cs): the first entry's top-left, the row
    /// height, the width, and the edge the piece keeps. Measured on the game's Personal menu (1.2.0).</summary>
    public GameMenuPlace GamePlace { get; set; } = new();

    /// <summary>Which boxes run (1.2.0): "both" (default), "vanilla" (the game's own HUD, menu and screens, and your
    /// boxes), "mods" (the boxes other plugins publish, and yours) or "none". Switched live: Ctrl+Shift+F6 cycles it,
    /// and other plugins can set it (VirtualHitboxes.SetProfile).</summary>
    public string Profile { get; set; } = "both";

    /// <summary>Show the mouse-over light on boxes outside the editor.</summary>
    public bool HoverHighlight { get; set; } = true;

    /// <summary>While the HUD Layout Editor's edit mode is on, outline every box so both layouts can be checked. Off by
    /// default (1.2.0: turned off once in older settings).</summary>
    public bool ShowInHudEditor { get; set; }

    public float HoverAlpha { get; set; } = 0.30f;
    public float EditorBorderThickness { get; set; } = 2f;

    /// <summary>Boxes the player added.</summary>
    public List<CustomBox> Custom { get; set; } = new();

    /// <summary>The player's changes to boxes plugins publish and to the game's HUD boxes, by box key.</summary>
    public Dictionary<string, BoxOverride> Overrides { get; set; } = new();

    /// <summary>1.0.0's per-screen boxes; moved into <see cref="Custom"/> on load.</summary>
    public Dictionary<string, List<LegacyEntry>>? Hitboxes { get; set; }
}

public sealed class GameMenuPlace
{
    /// <summary>2: measured on the game's windows (1.2.0); older places (and the player's moves of those boxes) reset.</summary>
    public int Version { get; set; }
    public float MenuX { get; set; } = 774f;
    public float MenuY { get; set; } = 891f;
    /// <summary>From one row's top to the next.</summary>
    public float MenuRow { get; set; } = 160f;
    /// <summary>A row's box height.</summary>
    public float MenuH { get; set; } = 140f;
    public float MenuW { get; set; } = 853f;
    /// <summary>With Fragment Ultrawide: -1 the menu keeps the left edge, 0 the centre, 1 the right edge.</summary>
    public int MenuSide { get; set; }
    public const float ListX0 = 776f, ListY0 = 898f;
    public float ListX { get; set; } = ListX0;
    public float ListY { get; set; } = ListY0;
    public float ListRow { get; set; } = 160.5f;
    public float ListH { get; set; } = 134f;
    public float ListW { get; set; } = 1384f;
    /// <summary>The top of the tab header (the open tab's name); LB and RB sit above it.</summary>
    public float TabY { get; set; } = 625f;
    public int ListSide { get; set; }
}

/// <summary>A box the player added. With a <see cref="Window"/>, its rect is at the window's top-left, in pixels at the
/// window's size 1, so it moves and scales with the window; otherwise it is in screen pixels.</summary>
public sealed class CustomBox
{
    public string Id { get; set; } = "";
    /// <summary>The screen it shows on ("*" for every screen).</summary>
    public string Screen { get; set; } = "*";
    public string Label { get; set; } = "Custom button";
    public string Window { get; set; } = "";
    public float[] Rect { get; set; } = { 0, 0, 160, 40 };
    public int VkCode { get; set; }
    public string TriggerMode { get; set; } = "SingleClick";
    public bool Locked { get; set; }
    public bool Disabled { get; set; }
    /// <summary>Corner rounding in pixels (half the height or more: a pill).</summary>
    public float Rounding { get; set; } = 3f;
}

/// <summary>The player's change to a published or HUD box: moved and resized by a delta (so it still follows its window),
/// and optionally another key, trigger or label, or turned off.</summary>
public sealed class BoxOverride
{
    public float Dx { get; set; }
    public float Dy { get; set; }
    public float Dw { get; set; }
    public float Dh { get; set; }
    /// <summary>-1 keeps the box's own key or action.</summary>
    public int VkCode { get; set; } = -1;
    /// <summary>"" keeps the box's own trigger.</summary>
    public string TriggerMode { get; set; } = "";
    public string Label { get; set; } = "";
    public bool Locked { get; set; }
    public bool Disabled { get; set; }
    /// <summary>Corner rounding in pixels; -1 keeps the box's own.</summary>
    public float Rounding { get; set; } = -1f;

    internal bool IsEmpty => Dx == 0 && Dy == 0 && Dw == 0 && Dh == 0 && VkCode < 0 && TriggerMode.Length == 0
        && Label.Length == 0 && !Locked && !Disabled && Rounding < 0;
}

/// <summary>A 1.0.0 entry.</summary>
public sealed class LegacyEntry
{
    public string Label { get; set; } = "";
    public string ParentWindow { get; set; } = "";
    public float[] Rect { get; set; } = Array.Empty<float>();
    public int VkCode { get; set; }
    public string TriggerMode { get; set; } = "SingleClick";
    public bool Locked { get; set; }
}
