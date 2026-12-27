using System.Collections;
using System.Reflection;
using ChaosGate;

namespace UiSuite;

/// <summary>
/// Character select's 3D view opened to the game's whole picture: the game draws the character with its own clip rect
/// (HUD units 1088, 824 to 1928, 2968 of the 4096 x 3584 HUD target that spans the window: the box), and draws the
/// parchment behind it with the picture's (512, 0 to 3584, 3584, the centred 4:3). While it shows, that clip is set
/// to the picture's instead through ChaosGate's HUD clip overrides (HudLayout.SetClipOverrides, in builds with Xero's
/// changes; found by reflection, so on other builds <see cref="Available"/> is false and the character stays in its
/// box). The character's size and place don't change, only where it is cut off: a raised weapon or a wide axe shows
/// whole. HUD units don't depend on the window's size, so it holds at any resolution.
/// </summary>
internal sealed class CharsViewOpen : IDisposable
{
    // The box's clip, with some room for the rounding at other window sizes, and the picture's.
    private const int BoxL = 1088, BoxT = 824, BoxR = 1928, BoxB = 2968, Slack = 24;
    private const int PicL = 512, PicT = 0, PicR = 3584, PicB = 3584;

    private static readonly MethodInfo? Set;
    private static readonly PropertyInfo? Hits;
    private static readonly Type? ItemType, RuleType, RectType;

    static CharsViewOpen()
    {
        try
        {
            var hud = typeof(TextureSwap).Assembly.GetType("ChaosGate.HudLayout");
            Set = hud?.GetMethod("SetClipOverrides", BindingFlags.Public | BindingFlags.Static);
            Hits = hud?.GetProperty("ClipOverrideHits", BindingFlags.Public | BindingFlags.Static);
            var list = Set?.GetParameters() is [{ ParameterType: { IsGenericType: true } p }] ? p : null;
            ItemType = list?.GetGenericArguments()[0];
            RuleType = typeof(TextureSwap).Assembly.GetType("ChaosGate.HudClipRule");
            RectType = typeof(TextureSwap).Assembly.GetType("ChaosGate.HudRect");
            if (ItemType == null || RuleType == null || RectType == null)
                Set = null;
        }
        catch (Exception)
        {
            Set = null;
        }
    }

    private bool _on;
    private string _status = "";

    /// <summary>ChaosGate has HUD clip overrides (a build with Xero's changes).</summary>
    public static bool Available => Set != null;

    public string Status
    {
        get
        {
            if (!_on)
                return _status;
            var hits = Hits?.GetValue(null) is uint h ? h : 0u;
            return hits > 0 ? "the 3D view is open to the whole picture (the character isn't cut off at its box)"
                : "the 3D view's clip is asked for, but the game hasn't drawn the character with it yet (HUD layout off in overlay.ini, or the DX12 renderer)";
        }
    }

    /// <summary>Called every frame: open the view (true) or leave it to the game (false).</summary>
    public void Tick(bool open)
    {
        if (open == _on)
            return;
        if (!Available)
        {
            _status = "this ChaosGate can't change one of the game's clip rects (HudLayout.SetClipOverrides), so the character stays in its box";
            return;
        }
        _on = open && Apply(true);
        if (!open)
            Apply(false);
    }

    private bool Apply(bool open)
    {
        try
        {
            var items = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(ItemType!))!;
            if (open)
            {
                var rule = Activator.CreateInstance(RuleType!, BoxL - Slack, BoxL + Slack, BoxT - Slack, BoxT + Slack,
                    BoxR - Slack, BoxR + Slack, BoxB - Slack, BoxB + Slack);
                var rect = Activator.CreateInstance(RectType!, PicL, PicT, PicR, PicB);
                items.Add(Activator.CreateInstance(ItemType!, rule, rect));
            }
            var ok = Set!.Invoke(null, new object[] { items }) is true;
            _status = ok ? open ? "" : "the 3D view is the game's own (its box)"
                : "ChaosGate refused the 3D view's clip (another plugin holds the clip overrides, or HUD layout is off in overlay.ini)";
            return ok;
        }
        catch (Exception e) when (e is TargetInvocationException or MissingMethodException or ArgumentException or MemberAccessException)
        {
            _status = "the 3D view's clip couldn't be set: " + (e.InnerException?.Message ?? e.Message);
            return false;
        }
    }

    public void Dispose()
    {
        if (_on)
            Apply(false);
        _on = false;
    }
}
