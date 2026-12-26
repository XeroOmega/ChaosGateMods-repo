using System.Numerics;

namespace UiMenu;

/// <summary>
/// One frame for the shop's windows (the talk prompt, the command window, the shop window, the NPC window template):
/// what is on screen eases toward the size and place of the window up now, so each step grows out of the one before (and
/// shrinks back) instead of jumping. Opened fresh, it unrolls from its header bar and fades in. The contents are laid
/// out at the window's full size and the frame clips them, so they're uncovered as it grows.
/// <para>The ease is a critically damped spring (Plugin.NpcWindow's Damp): it keeps its speed from frame to frame, so a
/// step that comes while the last one is still moving bends smoothly into the new one, and it never overshoots.</para>
/// </summary>
internal sealed partial class Plugin
{
    /// <summary>About the time the frame takes to get most of the way, and the fade-in of a fresh window.</summary>
    // Windows Basic's template (0: at once; never 0 here, they divide).
    private static float ExpandTime => MathF.Max(1e-3f, BasicStyle.ResizeTime);
    private static float ExpandFadeTime => MathF.Max(1e-3f, BasicStyle.FadeTime);

    private Vector2 _expandMin, _expandMax, _expandVMin, _expandVMax;
    private double _expandAt = -10, _expandOpenedAt = -10;

    /// <summary>The rectangle to draw this frame for a window whose full rectangle is <paramref name="min"/>..
    /// <paramref name="max"/> (header <paramref name="headH"/> high). Opened fresh it unrolls from its header, or grows
    /// out of <paramref name="from"/> when given (the row of another window that opened it).</summary>
    private (Vector2 Min, Vector2 Max) ExpandFrame(Vector2 min, Vector2 max, float headH, (Vector2 Min, Vector2 Max)? from = null)
    {
        var now = _ctx.Game.Time;
        if (now - _expandAt > 0.4)
        {
            _expandMin = from?.Min ?? min;
            _expandMax = from?.Max ?? new Vector2(max.X, min.Y + Math.Min(headH, max.Y - min.Y));
            _expandVMin = _expandVMax = Vector2.Zero;
            _expandOpenedAt = now;
        }
        var dt = (float)Math.Clamp(now - _expandAt, 0, 0.05);
        _expandAt = now;
        _expandMin = Damp(_expandMin, min, ref _expandVMin, ExpandTime, dt);
        _expandMax = Damp(_expandMax, max, ref _expandVMax, ExpandTime, dt);
        if (Vector2.Distance(_expandMin, min) < 0.5f && Vector2.Distance(_expandMax, max) < 0.5f
            && _expandVMin.LengthSquared() + _expandVMax.LengthSquared() < 25f)
        {
            (_expandMin, _expandMax) = (min, max);
            _expandVMin = _expandVMax = Vector2.Zero;
        }
        return (_expandMin, _expandMax);
    }

    /// <summary>The fade-in of a window opened fresh (1 once it is in).</summary>
    private float ExpandAlpha()
    {
        var t = Math.Clamp((float)((_ctx.Game.Time - _expandOpenedAt) / ExpandFadeTime), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
