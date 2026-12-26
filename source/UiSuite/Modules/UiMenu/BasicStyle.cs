using System.Numerics;
using ChaosGate;
using UiSuite;
using WindowsPlus;

namespace UiMenu;

/// <summary>
/// Windows Basic's look, shared by all of its windows (the M menu, its screens and pages, shops, NPC talk, Grunty, the
/// gate, character select, the town card...): the lit row, the hover fill, the header band, the footer hint and the
/// scroll bar, as its active template says (Windows Basic's presets, the same template model as Windows+'s). It only
/// paints: how a window reaches the game (Virtual Hitboxes, its keys and cursor writes) is unchanged.
/// </summary>
internal static class BasicStyle
{
    /// <summary>The active template (set once a frame by the part from its settings; the editor's sample has its own).</summary>
    public static WindowTemplate T = WindowTemplate.Default;

    private static float Round(float units, float s) => MathF.Min(units, T.Rounding) * s;

    /// <summary>The lit row (the game's cursor): Windows+'s bar with a bright rim and the diamond, or the classic
    /// gradient. <paramref name="diamond"/>: the diamond at its left; <paramref name="rim"/>: the bright rim (false for a
    /// button, which draws its own).</summary>
    public static void LitRow(Vector2 min, Vector2 max, float s, MenuColors.Palette pal, float a, bool foreground = false,
        bool diamond = true, bool rim = true, float rounding = 4f)
    {
        if (T.LitStyle == "Gradient")
        {
            Draw.Gradient(min, max, pal.Highlight with { W = 0.85f * a }, pal.Highlight with { W = 0.15f * a },
                pal.Highlight with { W = 0.15f * a }, pal.Highlight with { W = 0.85f * a }, foreground);
            if (diamond && T.Diamond)
                Draw.Diamond(new Vector2(min.X + 9 * s, (min.Y + max.Y) / 2), 4.5f * s, pal.TrimBright with { W = a }, foreground);
            return;
        }
        Draw.RectFilled(min, max, pal.Highlight with { W = 0.9f * a }, Round(rounding, s), foreground);
        if (rim)
            Draw.Rect(min, max, pal.TrimBright with { W = a }, Round(rounding, s), 1.25f * s, foreground);
        if (T.Diamond)
            Draw.Diamond(new Vector2(min.X + 9 * s, (min.Y + max.Y) / 2), 3.5f * s, pal.TrimBright with { W = a }, foreground);
    }

    /// <summary>A row under the mouse that the game hasn't lit: a faint fill (none when the template turns it off).</summary>
    public static void HoverRow(Vector2 min, Vector2 max, float s, MenuColors.Palette pal, float a, bool foreground = false, float rounding = 3f)
    {
        if (T.HoverFill)
            Draw.RectFilled(min, max, pal.Highlight with { W = 0.28f * a }, Round(rounding, s), foreground);
    }

    /// <summary>The header's gradient band (off: the plate shows through).</summary>
    public static void HeaderBand(Vector2 min, Vector2 max, MenuColors.Palette pal, float a)
    {
        if (T.HeaderBand)
            Draw.Gradient(min, max, pal.Tab with { W = a }, pal.Edge with { W = a }, pal.Edge with { W = a }, pal.Tab with { W = a });
    }

    /// <summary>The window's plate.</summary>
    public static void Plate(Vector2 min, Vector2 max, float s, MenuColors.Palette pal, float a) =>
        Draw.RectFilled(min, max, pal.Plate with { W = pal.PlateAlpha * a }, T.Rounding * s);

    /// <summary>A footer line with a key hint at the bottom of a window, over a thin divider; nothing when the template
    /// has no footer hints. Returns whether it drew.</summary>
    public static bool Footer(Vector2 min, Vector2 max, float height, string hint, float s, MenuColors.Palette pal, float a, float fs)
    {
        if (!T.FooterHints || hint.Length == 0 || height <= 0)
            return false;
        var fy = max.Y - height;
        Draw.Line(new Vector2(min.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = 0.6f * a }, 1f * s);
        SuiteText.Text(new Vector2(min.X + 14 * s, fy + (height - fs) * 0.5f), pal.TextDim with { W = a }, hint, Font.Body, fs);
        return true;
    }

    /// <summary>The footer's height for a window at scale <paramref name="s"/> (0 without footer hints).</summary>
    public static float FooterH(float s) => T.FooterHints ? MathF.Round(26f * s) : 0f;

    /// <summary>A scroll bar in the template's style for a list showing <paramref name="fit"/> of <paramref name="count"/>
    /// rows from <paramref name="top"/>, in the gutter at <paramref name="x"/> (its centre) from y0 to y1. Arrows
    /// (Arrows / Both) are drawn at the gutter's ends; their rectangles are returned so the window can make them
    /// clickable (they move its view only). Nothing when it doesn't scroll or the style is None.</summary>
    public static (Vector2 Up0, Vector2 Up1, Vector2 Down0, Vector2 Down1)? ScrollBar(float x, float y0, float y1, int top, int fit, int count,
        float s, MenuColors.Palette pal, float a, bool arrows = true)
    {
        if (count <= fit || T.Scroll == ScrollStyle.None)
            return null;
        // A list whose view follows the game's cursor only (no arrows to click): the bar whatever the style.
        var style = arrows ? T.Scroll : ScrollStyle.Bar;
        var bw = T.BarWidth * s;
        var g = MathF.Max(10f, T.BarWidth + 8f) * s;
        (Vector2, Vector2, Vector2, Vector2)? boxes = null;
        if (style is ScrollStyle.Arrows or ScrollStyle.Both)
        {
            var ah = MathF.Min(g + 4 * s, (y1 - y0) / 3);
            var u0 = new Vector2(x - g / 2, y0);
            var u1 = new Vector2(x + g / 2, y0 + ah);
            var d0 = new Vector2(x - g / 2, y1 - ah);
            var d1 = new Vector2(x + g / 2, y1);
            Chevron(u0, u1, true, top > 0, s, pal, a);
            Chevron(d0, d1, false, top + fit < count, s, pal, a);
            boxes = (u0, u1, d0, d1);
            y0 += ah;
            y1 -= ah;
        }
        if (style is ScrollStyle.Bar or ScrollStyle.Both && y1 - y0 > 6 * s)
        {
            Draw.Line(new Vector2(x, y0), new Vector2(x, y1), pal.Track with { W = a }, bw);
            var h = y1 - y0;
            var len = MathF.Max(h * fit / count, MathF.Min(h, 12 * s));
            var t0 = y0 + (h - len) * top / Math.Max(1, count - fit);
            Draw.Line(new Vector2(x, t0), new Vector2(x, t0 + len), pal.TrimBright with { W = 0.85f * a }, bw);
        }
        return boxes;
    }

    private static void Chevron(Vector2 min, Vector2 max, bool up, bool enabled, float s, MenuColors.Palette pal, float a)
    {
        var cx = (min.X + max.X) / 2;
        var cy = (min.Y + max.Y) / 2;
        var w = MathF.Min(max.X - min.X, max.Y - min.Y) * 0.32f;
        var col = (enabled ? pal.Text : pal.TextDim with { W = 0.4f }) with { W = (enabled ? 1f : 0.4f) * a };
        var d = up ? -1f : 1f;
        Draw.Line(new Vector2(cx - w, cy - d * w * 0.5f), new Vector2(cx, cy + d * w * 0.5f), col, 1.6f * s);
        Draw.Line(new Vector2(cx, cy + d * w * 0.5f), new Vector2(cx + w, cy - d * w * 0.5f), col, 1.6f * s);
    }

    // ---- Motion: the template's times ----

    public static float OpenTime => T.OpenTime;
    public static float CloseTime => T.CloseTime;
    public static float ResizeTime => T.ResizeTime;
    /// <summary>The fade of a window that comes fresh (a little quicker than its opening, as before).</summary>
    public static float FadeTime => T.Fade ? T.OpenTime * 0.75f : 0f;

    /// <summary>How far a window is unrolled out of its header, 0..1, <paramref name="since"/> it came (1 when the
    /// template doesn't unroll).</summary>
    public static float Unroll(double now, double since) =>
        !T.Unroll || T.OpenTime <= 0 ? 1f : Motion.EaseOut(now, since, T.OpenTime);
}
