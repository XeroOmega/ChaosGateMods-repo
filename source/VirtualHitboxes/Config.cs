namespace VirtualHitboxes;

// Saved to data\pluginConfigs\VirtualHitboxes\config.json.
public sealed class Config
{
    public int Version { get; set; } = 2;

    /// <summary>Ctrl+F6 opens and closes the editor.</summary>
    public bool Hotkey { get; set; } = true;

    /// <summary>Run the clicks of boxes other plugins publish with an action (UI Suite's menu, screens and pages). Off:
    /// those plugins handle their own clicks, as without Virtual Hitboxes.</summary>
    public bool ClickPath { get; set; } = true;

    /// <summary>Boxes over the game's own HUD (chat, party status, prompts, minimap) and its main menu when no plugin
    /// replaces them.</summary>
    public bool AutoDetect { get; set; } = true;

    /// <summary>Show the mouse-over light on boxes outside the editor.</summary>
    public bool HoverHighlight { get; set; } = true;

    /// <summary>While the HUD Layout Editor's edit mode is on, outline every box so both layouts can be checked.</summary>
    public bool ShowInHudEditor { get; set; } = true;

    public float HoverAlpha { get; set; } = 0.30f;
    public float EditorBorderThickness { get; set; } = 2f;

    /// <summary>Boxes the player added.</summary>
    public List<CustomBox> Custom { get; set; } = new();

    /// <summary>The player's changes to boxes plugins publish and to the game's HUD boxes, by box key.</summary>
    public Dictionary<string, BoxOverride> Overrides { get; set; } = new();

    /// <summary>1.0.0's per-screen boxes; moved into <see cref="Custom"/> on load.</summary>
    public Dictionary<string, List<LegacyEntry>>? Hitboxes { get; set; }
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

    internal bool IsEmpty => Dx == 0 && Dy == 0 && Dw == 0 && Dh == 0 && VkCode < 0 && TriggerMode.Length == 0
        && Label.Length == 0 && !Locked && !Disabled;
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
