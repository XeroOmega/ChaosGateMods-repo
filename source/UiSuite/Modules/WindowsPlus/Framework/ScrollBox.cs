using System.Numerics;
using ChaosGate;

namespace WindowsPlus;

/// <summary>
/// The shell's scroll box, shared by every module that scrolls (lists, texts): which rows are in view, the wheel, and
/// the bar or arrows in a gutter at the box's right, all as the window's template says. It moves the view only, never
/// the game's cursor: the wheel, the arrows and dragging the bar are the window's own (no game step). When the game's
/// cursor moves (keys, a controller, a click's walk), the view follows it. The arithmetic is apart from the drawing
/// (tested offline).
/// </summary>
internal sealed class ScrollBox
{
    /// <summary>The first row in view.</summary>
    public int Top;
    /// <summary>Rows in all, and how many are in view (set each frame by the module).</summary>
    public int Count, Fit = 1;
    private int _followed = -1;
    private bool _dragging;
    private float _grabOffset;

    public bool Scrolls => Count > Fit;
    public int Last => Math.Min(Count, Top + Fit);

    /// <summary>Rows (lines) a list may show in <paramref name="height"/> pixels, with the template's most rows.</summary>
    public static int FitIn(float height, float rowH, WindowTemplate t)
    {
        // A hair over: the layout's sums can leave 7.9999 rows where 8 were asked for.
        var n = Math.Max(1, (int)((height + 0.5f) / Math.Max(1f, rowH)));
        return t.MaxRows > 0 ? Math.Min(n, t.MaxRows) : n;
    }

    /// <summary>Wheel notches (positive: up; 120 each, as the game's message gives them).</summary>
    public void Wheel(int notches, WindowTemplate t)
    {
        var n = Math.Max(1, Math.Abs(notches) / 120);
        Top += (notches > 0 ? -1 : 1) * n * t.WheelRows;
        Clamp();
    }

    public void By(int rows)
    {
        Top += rows;
        Clamp();
    }

    /// <summary>Keeps <paramref name="lit"/> in view when it changes (the game's cursor moved).</summary>
    public void Follow(int lit)
    {
        if (lit == _followed || lit < 0)
            return;
        if (lit < Top)
            Top = lit;
        else if (lit >= Top + Fit)
            Top = lit - Fit + 1;
        _followed = lit;
        Clamp();
    }

    /// <summary>Shows the end (a talk that grew by a page).</summary>
    public void ToEnd() => Top = Math.Max(0, Count - Fit);

    public void Clamp() => Top = Math.Clamp(Top, 0, Math.Max(0, Count - Fit));

    /// <summary>The gutter's width the rows give up, in pixels (0 when it doesn't scroll or shows nothing).</summary>
    public float Gutter(WindowContext c)
    {
        if (!Scrolls)
            return 0;
        return c.T.Scroll switch
        {
            ScrollStyle.None => 0,
            ScrollStyle.Bar => MathF.Max(8f, c.T.BarWidth + 5f) * c.S,
            _ => MathF.Max(14f, c.T.BarWidth + 10f) * c.S,
        };
    }

    /// <summary>The thumb's top and bottom within a track from <paramref name="top"/>, <paramref name="h"/> high.</summary>
    public (float T0, float T1) Thumb(float top, float h)
    {
        if (Count <= 0)
            return (top, top + h);
        var len = MathF.Max(h * Fit / Count, MathF.Min(h, 12f));
        var span = h - len;
        var max = Math.Max(1, Count - Fit);
        var t0 = top + span * Top / max;
        return (t0, t0 + len);
    }

    /// <summary>The row at a thumb top <paramref name="y"/> (dragging).</summary>
    public int TopAt(float y, float top, float h)
    {
        var len = MathF.Max(h * Fit / Math.Max(1, Count), MathF.Min(h, 12f));
        var span = MathF.Max(1f, h - len);
        return (int)MathF.Round(Math.Clamp((y - top) / span, 0f, 1f) * Math.Max(0, Count - Fit));
    }

    /// <summary>Draws the bar and / or the arrows in the gutter at <paramref name="area"/>'s right. The arrows are slots
    /// ("ScrollUp" / "ScrollDown") with local actions; the bar is dragged or clicked to move the view.</summary>
    public void Render(WindowContext c, RectF area, ModuleOutput o, string? hot, string id)
    {
        o.TakesWheel = Scrolls;
        if (!Scrolls)
        {
            _dragging = false;
            return;
        }
        var t = c.T;
        var s = c.S;
        var g = Gutter(c);
        if (g <= 0)
            return;
        var x0 = area.R - g;
        var top = area.Y;
        var h = area.H;
        if (t.Scroll is ScrollStyle.Arrows or ScrollStyle.Both)
        {
            var ah = MathF.Min(g + 2 * s, h / 3);
            var up = new RectF(x0, area.Y, g, ah - 1 * s);
            var down = new RectF(x0, area.B - ah + 1 * s, g, ah - 1 * s);
            Arrow(c, up, true, hot == "ScrollUp", Top > 0);
            Arrow(c, down, false, hot == "ScrollDown", Last < Count);
            o.Slot("ScrollUp", up, new LocalAction("Scroll up", () => By(-Math.Max(1, t.WheelRows)), () => Top > 0), "Scroll up");
            o.Slot("ScrollDown", down, new LocalAction("Scroll down", () => By(Math.Max(1, t.WheelRows)), () => Last < Count), "Scroll down");
            top += ah;
            h -= 2 * ah;
        }
        if (t.Scroll is ScrollStyle.Bar or ScrollStyle.Both && h > 6 * s)
        {
            var bw = t.BarWidth * s;
            var x = x0 + g / 2;
            Draw.Line(new Vector2(x, top), new Vector2(x, top + h), c.A(c.Pal.Track), bw);
            var (t0, t1) = Thumb(top, h);
            var over = new RectF(x0, t0, g, t1 - t0).Contains(Ui.MousePos);
            Draw.Line(new Vector2(x, t0), new Vector2(x, t1), c.A(c.Pal.TrimBright, over || _dragging ? 1f : 0.8f), bw);
            if (t.DragBar && !c.Closing && !c.Dimmed)
                Drag(c, new RectF(x0, top, g, h), t0, id);
        }
    }

    private void Drag(WindowContext c, RectF track, float t0, string id)
    {
        Ui.CursorScreenPos = track.Min;
        Ui.PushId(id + "/ScrollBar");
        Ui.Dummy(track.Size);
        var clicked = Ui.IsItemClicked();
        Ui.PopId();
        var my = Ui.MousePos.Y;
        if (clicked)
        {
            var (a, b) = Thumb(track.Y, track.H);
            // On the thumb: drag it from where it was taken; on the track: the thumb's middle jumps there.
            _grabOffset = my >= a && my <= b ? my - a : (b - a) / 2;
            _dragging = true;
        }
        if (_dragging && !MouseGate.LeftDown())
            _dragging = false;
        if (_dragging)
            Top = TopAt(my - _grabOffset, track.Y, track.H);
        Clamp();
    }

    private static void Arrow(WindowContext c, RectF r, bool up, bool hovered, bool enabled)
    {
        var s = c.S;
        if (hovered && enabled)
            Draw.RectFilled(r.Min, r.Max, c.A(c.Pal.Highlight, 0.5f), 3f * s);
        var cx = r.X + r.W / 2;
        var cy = r.Y + r.H / 2;
        var w = MathF.Min(r.W, r.H) * 0.32f;
        var col = c.A(enabled ? (hovered ? c.Pal.TrimBright : c.Pal.Text) : c.Pal.TextDim with { W = 0.4f });
        var d = up ? -1f : 1f;
        Draw.Line(new Vector2(cx - w, cy - d * w * 0.5f), new Vector2(cx, cy + d * w * 0.5f), col, 1.6f * s);
        Draw.Line(new Vector2(cx, cy + d * w * 0.5f), new Vector2(cx + w, cy - d * w * 0.5f), col, 1.6f * s);
    }
}
