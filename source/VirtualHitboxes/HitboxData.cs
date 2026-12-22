namespace VirtualHitboxes;

/// <summary>
/// Runtime hitbox data: detected or manually placed clickable regions.
/// Coordinates are in game HUD space (0..HudLayout.Width, 0..HudLayout.Height).
/// </summary>
public sealed class HitboxData
{
    /// <summary>Unique identifier within the current screen.</summary>
    public string Id { get; set; } = "";

    /// <summary>Human-readable label (button text, menu item name, etc.).</summary>
    public string Label { get; set; } = "";

    /// <summary>Parent window or screen identifier (e.g. "MainMenu", "Skills", "Items").</summary>
    public string ParentWindow { get; set; } = "";

    /// <summary>Rectangle in game HUD coordinates: x, y, width, height.</summary>
    public float[] Rect { get; set; } = Array.Empty<float>();

    /// <summary>Left edge of the hitbox.</summary>
    public float Left => Rect.Length >= 1 ? Rect[0] : 0f;

    /// <summary>Top edge of the hitbox.</summary>
    public float Top => Rect.Length >= 2 ? Rect[1] : 0f;

    /// <summary>Width of the hitbox.</summary>
    public float Width => Rect.Length >= 3 ? Rect[2] : 0f;

    /// <summary>Height of the hitbox.</summary>
    public float Height => Rect.Length >= 4 ? Rect[3] : 0f;

    /// <summary>Right edge of the hitbox.</summary>
    public float Right => Left + Width;

    /// <summary>Bottom edge of the hitbox.</summary>
    public float Bottom => Top + Height;

    /// <summary>Virtual key code to send on trigger (0 = use action callback).</summary>
    public int VkCode { get; set; }

    /// <summary>Trigger mode: "SingleClick" or "DoubleClick".</summary>
    public string TriggerMode { get; set; } = "SingleClick";

    /// <summary>When true, the hitbox cannot be moved or resized in the editor.</summary>
    public bool Locked { get; set; }

    /// <summary>Optional custom action callback key (for companion mods via VirtualHitboxesLink).</summary>
    public string ActionCallback { get; set; } = "";

    /// <summary>Whether this hitbox was auto-detected (true) or manually placed (false).</summary>
    public bool AutoDetected { get; set; } = true;

    /// <summary>Check if a point (in game HUD coordinates) is inside this hitbox.</summary>
    public bool Contains(float px, float py)
    {
        return px >= Left && px < Right && py >= Top && py < Bottom;
    }

    /// <summary>Create a HitboxData from a HitboxEntry config.</summary>
    public static HitboxData FromEntry(HitboxEntry entry, string id)
    {
        return new HitboxData
        {
            Id = id,
            Label = entry.Label,
            ParentWindow = entry.ParentWindow,
            Rect = entry.Rect,
            VkCode = entry.VkCode,
            TriggerMode = entry.TriggerMode,
            Locked = entry.Locked,
            ActionCallback = entry.ActionCallback,
            AutoDetected = false,
        };
    }
}
