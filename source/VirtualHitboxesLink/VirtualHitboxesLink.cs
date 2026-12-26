// VirtualHitboxesLink.cs, MIT. Copy this one file into your ChaosGate plugin to give your buttons and rows a hitbox in
// Virtual Hitboxes 1.1 or later. It talks to Virtual Hitboxes only through AppDomain data, so your plugin loads and
// works the same when Virtual Hitboxes isn't installed (every call is then a cheap no-op).
using System.Collections.Concurrent;
using System.Numerics;

namespace VirtualHitboxes;

public static class VirtualHitboxesLink
{
    /// <summary>Boxes, by "&lt;owner&gt;:&lt;screen&gt;/&lt;id&gt;". Layout of a value (version 2): 0 owner, 1 screen, 2 id,
    /// 3 label, 4 x, 5 y, 6 width, 7 height (screen pixels, where it is drawn this frame), 8 window
    /// ("&lt;plugin&gt;/&lt;Ui.Begin name&gt;" it sits in, or ""), 9 virtual key (0 none), 10 Action? click, 11 flags,
    /// 12 Environment.TickCount64 when published. A box not published again for 250 ms is gone.</summary>
    public const string BoxesKey = "VirtualHitboxes.Boxes.v2";
    public const string ProbeKey = "VirtualHitboxes.Probe";
    /// <summary>true while Virtual Hitboxes runs the click of every box published with an action.</summary>
    public const string ClickPathKey = "VirtualHitboxes.ClickPath";
    public const string EditorKey = "VirtualHitboxes.EditorActive";
    /// <summary>The last box Virtual Hitboxes ran: object[] { key, owner, Environment.TickCount64 }.</summary>
    public const string FiredKey = "VirtualHitboxes.Fired";
    /// <summary>The screen a plugin shows now, by "VirtualHitboxes.Screen:&lt;owner&gt;" (string, or null).</summary>
    public const string ScreenPrefix = "VirtualHitboxes.Screen:";

    /// <summary>The owner draws its own mouse-over light; Virtual Hitboxes lights the box only in its editor.</summary>
    public const int FlagSelfHover = 1;
    /// <summary>The owner runs the click itself (drag, reorder...); Virtual Hitboxes shows the box but never acts on it.</summary>
    public const int FlagSelfClick = 2;

    private static ConcurrentDictionary<string, object?[]> Boxes
    {
        get
        {
            if (AppDomain.CurrentDomain.GetData(BoxesKey) is ConcurrentDictionary<string, object?[]> d)
                return d;
            d = new ConcurrentDictionary<string, object?[]>();
            AppDomain.CurrentDomain.SetData(BoxesKey, d);
            return d;
        }
    }

    /// <summary>Virtual Hitboxes is installed and on.</summary>
    public static bool Available => AppDomain.CurrentDomain.GetData(ProbeKey) != null;

    /// <summary>Virtual Hitboxes runs the clicks of boxes published with an action: don't run those clicks yourself too.
    /// False when it is off, so your own click handling stays the fallback.</summary>
    public static bool ClickPath => Available && AppDomain.CurrentDomain.GetData(ClickPathKey) is true;

    /// <summary>Its editor (Ctrl+F6) is open: clicks are for editing boxes, so act on none.</summary>
    public static bool IsEditorActive => AppDomain.CurrentDomain.GetData(EditorKey) is true;

    /// <summary>When Virtual Hitboxes last ran one of <paramref name="owner"/>'s boxes (Environment.TickCount64), or
    /// long.MinValue. A plugin that defers its own click to Virtual Hitboxes can run it itself when this didn't move.</summary>
    public static long LastFired(string owner) =>
        AppDomain.CurrentDomain.GetData(FiredKey) is object?[] { Length: 3 } f && f[1] as string == owner && f[2] is long t
            ? t : long.MinValue;

    /// <summary>Publish (or refresh) a box every frame it is on screen, in screen pixels where you draw it.</summary>
    /// <param name="owner">Your plugin's InternalName.</param>
    /// <param name="screen">Which of your screens it belongs to (saved edits are kept per screen).</param>
    /// <param name="id">Stable id within the screen ("Row3", "Back").</param>
    /// <param name="window">The window it sits in, "&lt;InternalName&gt;/&lt;exact Ui.Begin name&gt;", so a click on it isn't
    /// taken as a click on something else's window.</param>
    /// <param name="click">What a click does (run on the render thread, from Virtual Hitboxes' Update).</param>
    /// <param name="vk">A key to post instead when there is no action; 0 for none.</param>
    public static void Publish(string owner, string screen, string id, string label, Vector2 min, Vector2 max,
        string window = "", Action? click = null, int vk = 0, int flags = 0)
    {
        if (!Available || max.X <= min.X || max.Y <= min.Y)
            return;
        Boxes[$"{owner}:{screen}/{id}"] = new object?[]
        {
            owner, screen, id, label, min.X, min.Y, max.X - min.X, max.Y - min.Y, window, vk, click, flags,
            Environment.TickCount64,
        };
    }

    /// <summary>Tell Virtual Hitboxes which screen you show (its saved boxes for that screen show), or null.</summary>
    public static void SetScreen(string owner, string? screen)
    {
        if (AppDomain.CurrentDomain.GetData(ScreenPrefix + owner) as string != screen)
            AppDomain.CurrentDomain.SetData(ScreenPrefix + owner, screen);
    }

    public static void Remove(string owner, string screen, string id) => Boxes.TryRemove($"{owner}:{screen}/{id}", out _);

    /// <summary>Your boxes of one screen go (only yours).</summary>
    public static void ClearScreen(string owner, string screen)
    {
        var prefix = $"{owner}:{screen}/";
        foreach (var k in Boxes.Keys)
            if (k.StartsWith(prefix, StringComparison.Ordinal))
                Boxes.TryRemove(k, out _);
    }

    /// <summary>All your boxes go, and your screen; call it in Dispose.</summary>
    public static void ClearOwner(string owner)
    {
        var prefix = owner + ":";
        if (AppDomain.CurrentDomain.GetData(BoxesKey) is ConcurrentDictionary<string, object?[]> d)
            foreach (var k in d.Keys)
                if (k.StartsWith(prefix, StringComparison.Ordinal))
                    d.TryRemove(k, out _);
        AppDomain.CurrentDomain.SetData(ScreenPrefix + owner, null);
    }

    /// <summary>MenuSkin's highlight colour, when MenuSkin publishes it.</summary>
    public static Vector4? MenuSkinHighlight =>
        AppDomain.CurrentDomain.GetData("MenuSkin.Highlight") is float[] { Length: 4 } c ? new Vector4(c[0], c[1], c[2], c[3]) : null;
}
