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
    /// <summary>Corner rounding in pixels (clamped to half the shorter side: a pill or a circle).</summary>
    public float Rounding = 3f;

    public float Round => Math.Clamp(Rounding, 0f, Math.Min(Max.X - Min.X, Max.Y - Min.Y) / 2f);

    /// <summary>Inside the box, its rounded corners left out.</summary>
    public bool Contains(Vector2 p)
    {
        if (p.X < Min.X || p.X >= Max.X || p.Y < Min.Y || p.Y >= Max.Y)
            return false;
        var r = Round;
        if (r <= 0.5f)
            return true;
        // The nearest point of the box shrunk by r: inside when within r of it.
        var c = Vector2.Clamp(p, Min + new Vector2(r), Max - new Vector2(r));
        return Vector2.DistanceSquared(p, c) <= r * r;
    }
    public bool HasAction => !SelfClick && (Click != null || VkCode > 0);
}
