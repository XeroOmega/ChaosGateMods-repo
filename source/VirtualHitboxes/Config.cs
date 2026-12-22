using ChaosGate;

namespace VirtualHitboxes;

// Saved to data\pluginConfigs\VirtualHitboxes\config.json.
public sealed class Config
{
    public int Version { get; set; } = 1;

    /// <summary>Whether the editor overlay is currently active.</summary>
    public bool EditorActive { get; set; }

    /// <summary>Enable Ctrl+F6 hotkey to toggle editor.</summary>
    public bool Hotkey { get; set; } = true;

    /// <summary>Per-screen hitbox overrides. Key is the screen identifier.</summary>
    public Dictionary<string, List<HitboxEntry>> Hitboxes { get; set; } = new();

    /// <summary>Whether to auto-detect hitboxes on known screens.</summary>
    public bool AutoDetect { get; set; } = true;

    /// <summary>Hover highlight alpha (0-1).</summary>
    public float HoverAlpha { get; set; } = 0.35f;

    /// <summary>Border thickness for hitbox outlines in editor mode.</summary>
    public float EditorBorderThickness { get; set; } = 2f;
}

/// <summary>A single saved hitbox entry.</summary>
public sealed class HitboxEntry
{
    /// <summary>Human-readable label.</summary>
    public string Label { get; set; } = "";

    /// <summary>Parent window or screen identifier.</summary>
    public string ParentWindow { get; set; } = "";

    /// <summary>Rectangle in game HUD coordinates: x, y, width, height.</summary>
    public float[] Rect { get; set; } = Array.Empty<float>();

    /// <summary>Virtual key code to send on trigger (0 = use action callback).</summary>
    public int VkCode { get; set; }

    /// <summary>Trigger mode: "SingleClick" or "DoubleClick".</summary>
    public string TriggerMode { get; set; } = "SingleClick";

    /// <summary>When true, the hitbox cannot be moved or resized in the editor.</summary>
    public bool Locked { get; set; }

    /// <summary>Optional custom action callback key (for companion mods).</summary>
    public string ActionCallback { get; set; } = "";
}
