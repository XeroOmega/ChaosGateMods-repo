using System.Numerics;

namespace VirtualHitboxes;

internal enum BoxKind { Published, Hud, Custom }

/// <summary>One box this frame, where it is on screen after the player's changes.</summary>
internal sealed class HitboxData
{
    /// <summary>"&lt;owner&gt;:&lt;screen&gt;/&lt;id&gt;" for published boxes, "VirtualHitboxes:hud/&lt;piece&gt;" for the game's
    /// HUD, "VirtualHitboxes:custom/&lt;id&gt;" for the player's own.</summary>
    public string Key = "";
    public string Owner = "";
    public string Screen = "";
    public string Label = "";
    public BoxKind Kind;
    /// <summary>Where the owner (or the HUD, or the saved custom box) puts it, before the player's change.</summary>
    public Vector2 BaseMin, BaseMax;
    public Vector2 Min, Max;
    public string Window = "";
    public int VkCode;
    public Action? Click;
    public int Flags;
    public string TriggerMode = "SingleClick";
    public bool Locked;
    public CustomBox? Custom;

    public bool SelfClick => (Flags & VirtualHitboxesLink.FlagSelfClick) != 0;
    public bool SelfHover => (Flags & VirtualHitboxesLink.FlagSelfHover) != 0;
    public bool Contains(Vector2 p) => p.X >= Min.X && p.X < Max.X && p.Y >= Min.Y && p.Y < Max.Y;
    public bool HasAction => !SelfClick && (Click != null || VkCode > 0);
}
