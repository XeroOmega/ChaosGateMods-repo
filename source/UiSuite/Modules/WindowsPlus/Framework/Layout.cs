using System.Numerics;

namespace WindowsPlus;

/// <summary>Where a module sits in the window. Left and Right are columns beside the body (a command column, an
/// inspector); Bottom spans the window under them (a quantity, a status line); Overlay sits over the body's bottom right
/// corner and, when it dims, the rest takes no clicks (a confirm).</summary>
internal enum Dock { Left, Body, Right, Bottom, Overlay }

/// <summary>A rectangle in pixels.</summary>
internal readonly record struct RectF(float X, float Y, float W, float H)
{
    public Vector2 Min => new(X, Y);
    public Vector2 Max => new(X + W, Y + H);
    public Vector2 Size => new(W, H);
    public float R => X + W;
    public float B => Y + H;
    public bool Contains(Vector2 p) => p.X >= X && p.X < X + W && p.Y >= Y && p.Y < Y + H;
    public RectF Offset(Vector2 by) => this with { X = X + by.X, Y = Y + by.Y };
    public RectF Inset(float d) => new(X + d, Y + d, MathF.Max(0, W - 2 * d), MathF.Max(0, H - 2 * d));
}

/// <summary>What a module asks for at the width it is offered: its smallest and preferred width, its height, and
/// whether it scrolls (then it can be given less height, down to <see cref="MinHeight"/>).</summary>
internal readonly record struct LayoutRequest(float MinWidth, float Width, float Height, bool Scrolls = false, float MinHeight = 0)
{
    public static readonly LayoutRequest None = new(0, 0, 0);
}

/// <summary>The window's frame sizes, in pixels at the window's scale.</summary>
internal readonly record struct ShellMetrics(float Header, float Footer, float Pad, float Gap, float MinWidth)
{
    public static ShellMetrics At(float s, bool footer) => new(34f * s, footer ? 30f * s : 0f, 8f * s, 6f * s, 220f * s);
}

/// <summary>Where each module goes and how big the window is.</summary>
internal sealed class LayoutResult
{
    public Vector2 Size;
    public readonly Dictionary<string, RectF> Regions = new();
    /// <summary>A region was given less height than it asked for (it scrolls).</summary>
    public readonly HashSet<string> Squeezed = new();
    /// <summary>Even squeezed, the window is taller than allowed (its bottom is cut).</summary>
    public bool Clipped;
    public RectF Body;
}

/// <summary>
/// The window's layout: pure arithmetic, no drawing, so it is tested offline (tests/WindowsPlus). Columns: Left, Body,
/// Right side by side, each its modules stacked; Bottom under them full width; Overlay in the body's bottom right
/// corner. The window is as wide as its columns (at least the shell's minimum), and as tall as its tallest column plus
/// the bottom, clamped to <c>max</c>: past it, scrolling modules give up height (the body's first), down to their
/// minimum. Within a column every module is as wide as the column, and the column's last module takes any height left.
/// </summary>
internal static class WindowLayout
{
    public static LayoutResult Compute(IReadOnlyList<(string Id, Dock Dock, LayoutRequest Req)> parts, ShellMetrics m, Vector2 max)
    {
        var r = new LayoutResult();
        var cols = new[] { Dock.Left, Dock.Body, Dock.Right };
        var colW = new float[3];
        var colMinW = new float[3];
        foreach (var (_, dock, req) in parts)
        {
            var c = Array.IndexOf(cols, dock);
            if (c < 0)
                continue;
            colW[c] = MathF.Max(colW[c], MathF.Max(req.Width, req.MinWidth));
            colMinW[c] = MathF.Max(colMinW[c], req.MinWidth);
        }
        var bottomW = parts.Where(p => p.Dock == Dock.Bottom).Select(p => MathF.Max(p.Req.Width, p.Req.MinWidth)).DefaultIfEmpty(0).Max();
        var used = colW.Count(w => w > 0);
        var inner = colW.Sum() + m.Gap * Math.Max(0, used - 1);
        var width = MathF.Max(m.MinWidth, MathF.Max(inner, bottomW) + 2 * m.Pad);
        // Too wide: the body gives up width first, then the right column, then the left, each down to its minimum.
        var excess = width - max.X;
        foreach (var c in new[] { 1, 2, 0 })
        {
            if (excess <= 0)
                break;
            var give = MathF.Min(excess, MathF.Max(0, colW[c] - colMinW[c]));
            colW[c] -= give;
            excess -= give;
        }
        width = MathF.Min(width, MathF.Max(max.X, m.MinWidth));
        // A lone body (or the columns narrower than the window) widens to fill it.
        var spare = width - 2 * m.Pad - (colW.Sum() + m.Gap * Math.Max(0, used - 1));
        if (spare > 0)
        {
            var c = colW[1] > 0 ? 1 : colW[2] > 0 ? 2 : 0;
            colW[c] += spare;
            if (used == 0)
                used = 1;
        }

        // Heights: each column's modules stacked, with gaps.
        var heights = parts.ToDictionary(p => p.Id, p => p.Req.Height);
        // An overlay taller than the columns makes the body as tall as it.
        var overlayH = parts.Where(p => p.Dock == Dock.Overlay).Select(p => p.Req.Height).DefaultIfEmpty(0).Max();
        float ColH(Dock d) => parts.Where(p => p.Dock == d).Select(p => heights[p.Id]).DefaultIfEmpty(0).Sum()
            + m.Gap * Math.Max(0, parts.Count(p => p.Dock == d) - 1);
        float BottomH() => parts.Any(p => p.Dock == Dock.Bottom)
            ? ColH(Dock.Bottom) + (parts.Any(p => p.Dock is Dock.Left or Dock.Body or Dock.Right) ? m.Gap : 0) : 0;
        float Cols() => MathF.Max(overlayH, MathF.Max(ColH(Dock.Left), MathF.Max(ColH(Dock.Body), ColH(Dock.Right))));
        float Total() => m.Header + 2 * m.Pad + Cols() + BottomH() + m.Footer;
        var tooTall = Total() - max.Y;
        if (tooTall > 0)
        {
            // Body scrollers first, then the side columns', then the bottom's. A column that isn't the tallest gives
            // nothing (it isn't what makes the window tall).
            foreach (var d in new[] { Dock.Body, Dock.Left, Dock.Right, Dock.Bottom })
            {
                foreach (var (id, dock, req) in parts.Where(p => p.Dock == d && p.Req.Scrolls))
                {
                    tooTall = Total() - max.Y;
                    if (tooTall <= 0)
                        break;
                    var tallest = MathF.Max(ColH(Dock.Left), MathF.Max(ColH(Dock.Body), ColH(Dock.Right)));
                    if (d != Dock.Bottom && ColH(d) < tallest - 0.5f)
                        continue;
                    var others = new[] { Dock.Left, Dock.Body, Dock.Right }.Where(o => o != d).Select(ColH).DefaultIfEmpty(0).Max();
                    // Never below the next tallest column (that column would then make the window tall).
                    var floor = d == Dock.Bottom ? req.MinHeight : MathF.Max(req.MinHeight, heights[id] - (ColH(d) - others));
                    var give = MathF.Min(tooTall, MathF.Max(0, heights[id] - floor));
                    if (give <= 0)
                        continue;
                    heights[id] -= give;
                    r.Squeezed.Add(id);
                }
            }
            tooTall = Total() - max.Y;
            if (tooTall > 0)
            {
                // Still too tall: every scroller of the tallest columns down to its minimum, evenly.
                foreach (var (id, _, req) in parts.Where(p => p.Req.Scrolls))
                {
                    if (Total() - max.Y <= 0)
                        break;
                    var give = MathF.Min(Total() - max.Y, MathF.Max(0, heights[id] - req.MinHeight));
                    if (give > 0)
                    {
                        heights[id] -= give;
                        r.Squeezed.Add(id);
                    }
                }
            }
        }
        var colsH = Cols();
        var height = Total();
        r.Clipped = height > max.Y + 0.5f;
        height = MathF.Min(height, MathF.Max(max.Y, m.Header + m.Footer));
        r.Size = new Vector2(width, height);

        // Places.
        var x = m.Pad;
        var top = m.Header + m.Pad;
        for (var c = 0; c < 3; c++)
        {
            if (colW[c] <= 0)
                continue;
            var y = top;
            var mods = parts.Where(p => p.Dock == cols[c]).ToList();
            for (var i = 0; i < mods.Count; i++)
            {
                var h = heights[mods[i].Id];
                if (i == mods.Count - 1)
                    h = MathF.Max(h, top + colsH - y);
                r.Regions[mods[i].Id] = new RectF(x, y, colW[c], h);
                y += h + m.Gap;
            }
            if (cols[c] == Dock.Body)
                r.Body = new RectF(x, top, colW[c], colsH);
            x += colW[c] + m.Gap;
        }
        if (r.Body.W <= 0)
            r.Body = new RectF(m.Pad, top, width - 2 * m.Pad, colsH);
        var by = top + colsH + (colsH > 0 ? m.Gap : 0);
        foreach (var (id, _, _) in parts.Where(p => p.Dock == Dock.Bottom))
        {
            r.Regions[id] = new RectF(m.Pad, by, width - 2 * m.Pad, heights[id]);
            by += heights[id] + m.Gap;
        }
        // Overlays: in the body's bottom right corner, no larger than the body.
        foreach (var (id, _, req) in parts.Where(p => p.Dock == Dock.Overlay))
        {
            var w = MathF.Min(MathF.Max(req.Width, req.MinWidth), r.Body.W);
            var h = req.Height;
            r.Regions[id] = new RectF(r.Body.R - w, MathF.Max(top, r.Body.B - h), w, h);
        }
        return r;
    }
}
