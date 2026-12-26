using System.Numerics;
using ChaosGate;
using XeroMods;

namespace HudEditor.Lookalike;

/// <summary>
/// The pieces the game's own windows are made of, drawn in code: the translucent glass plate with rounded corners, the
/// light pipe along its top and the gloss band at its bottom, the pill-shaped title tab, the outlined cursor box, the
/// feather, LB / RB, and the game's letters with their shadow. Colours: the vanilla menus' blue, sampled from the game
/// at 1440 lines, or the colour Menu Colours (MenuSkin) shows the menus in (<see cref="Use"/>).
///
/// Places are "ref" pixels: the game's 16:9 picture at 1440 lines (x from the picture's left, y from its top), turned
/// into the screen with HudSpace (1 ref pixel = 1.6 x 2.489 HUD units), so they follow any resolution and Fragment
/// Ultrawide.
/// </summary>
internal static class Kit
{
    public static Vector4 Rgb(int r, int g, int b, float a = 1f) => new(r / 255f, g / 255f, b / 255f, a);

    /// <summary>One set of window colours.</summary>
    public sealed record Look(string Name, Vector4 Fill, Vector4 Edge, Vector4 Rim, Vector4 Pipe, Vector4 PipeHi,
        Vector4 GlossLo, Vector4 GlossHi, Vector4 SelFill, Vector4 SelEdge, Vector4 TabTop, Vector4 TabMid,
        Vector4 TabBottom, Vector4 TabEdge, Vector4 Title, Vector4 Text, Vector4 TextDim, Vector4 Heading, Vector4 Track);

    /// <summary>The vanilla menus (sampled on the Personal menu and the Equipment screen).</summary>
    public static readonly Look Vanilla = new("vanilla",
        Fill: Rgb(8, 40, 60, 0.80f), Edge: Rgb(4, 22, 34, 0.95f), Rim: Rgb(36, 67, 80, 0.55f),
        Pipe: Rgb(57, 94, 115), PipeHi: Rgb(112, 150, 171), GlossLo: Rgb(7, 48, 75, 0.85f), GlossHi: Rgb(55, 106, 136),
        SelFill: Rgb(13, 76, 91, 0.85f), SelEdge: Rgb(20, 128, 138), TabTop: Rgb(0, 58, 98), TabMid: Rgb(0, 124, 170),
        TabBottom: Rgb(0, 100, 116), TabEdge: Rgb(0, 26, 42), Title: Rgb(205, 205, 210), Text: Rgb(236, 236, 236),
        TextDim: Rgb(170, 186, 196), Heading: Rgb(96, 159, 255), Track: Rgb(4, 22, 34, 0.8f));

    /// <summary>The colours in use now.</summary>
    public static Look L { get; private set; } = Vanilla;

    /// <summary>Use Menu Colours' palette (null: vanilla).</summary>
    public static void Use(UiMenu.MenuColors.Palette? p)
    {
        if (p == null)
        {
            L = Vanilla;
            return;
        }
        if (L.Name == "skin:" + p.Name + p.Plate)
            return;
        static Vector4 A(Vector4 c, float a) => c with { W = a };
        static Vector4 Mix(Vector4 a, Vector4 b, float t) => Vector4.Lerp(a, b, t) with { W = 1f };
        L = new Look("skin:" + p.Name + p.Plate,
            Fill: A(p.Plate, Math.Clamp(p.PlateAlpha - 0.06f, 0.5f, 1f)), Edge: A(p.Edge, 0.95f), Rim: A(Mix(p.Plate, p.Line, 0.35f), 0.55f),
            Pipe: Mix(p.Plate, p.Line, 0.55f), PipeHi: Mix(p.Line, Vector4.One, 0.25f), GlossLo: A(Mix(p.Plate, p.Highlight, 0.4f), 0.85f),
            GlossHi: Mix(p.Highlight, p.Line, 0.45f), SelFill: A(Mix(p.Plate, p.Highlight, 0.65f), 0.85f), SelEdge: Mix(p.Highlight, p.Line, 0.6f),
            TabTop: Mix(p.Edge, p.Tab, 0.5f), TabMid: Mix(p.Tab, p.Highlight, 0.7f), TabBottom: p.Tab with { W = 1f }, TabEdge: A(p.Edge, 1f),
            Title: Mix(p.Text, p.TrimBright, 0.25f), Text: p.Text, TextDim: p.TextDim, Heading: p.Heading, Track: A(p.Edge, 0.8f));
    }

    // The names the windows use.
    public static Vector4 Text => L.Text;
    public static Vector4 TextDim => L.TextDim;
    public static Vector4 Heading => L.Heading;
    public static Vector4 Edge => L.SelEdge;
    public static Vector4 EdgeDim => L.Rim with { W = 0.9f };
    public static Vector4 Thumb => L.PipeHi;
    public static Vector4 ThumbEdge => L.Pipe;
    public static readonly Vector4 Feather = Rgb(226, 222, 240), FeatherEdge = Rgb(120, 116, 150);

    public const float HudX = 1.6f, HudY = 3584f / 1440f;

    /// <summary>A ref rect's stock place on screen: where the game draws it.</summary>
    public static (Vector2 Pos, Vector2 Size, Vector2 K) Stock(GameInfo game, Vector2 refMin, Vector2 refMax, HudSpace.Side side)
    {
        var area = HudSpace.Area(game);
        var a = HudSpace.ToScreen(area, refMin.X * HudX, refMin.Y * HudY, side);
        var b = HudSpace.ToScreen(area, refMax.X * HudX, refMax.Y * HudY, side);
        var size = b - a;
        return (a, size, size / Vector2.Max(refMax - refMin, Vector2.One));
    }

    // ---- Windows --------------------------------------------------------------------------------------------------

    private const WindowFlags Flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
        | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs;

    /// <summary>A window that only draws (Virtual Hitboxes' boxes take the clicks, or the game's keys).</summary>
    public static bool Begin(string name, Vector2 min, Vector2 max, bool inputs = false)
    {
        Ui.SetNextWindowPos(min, Cond.Always);
        Ui.SetNextWindowSize(Vector2.Max(max - min, Vector2.One), Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        return Ui.Begin(name, inputs ? Flags & ~WindowFlags.NoInputs : Flags);
    }

    public static void End()
    {
        Ui.End();
        Ui.PopStyleVar(2);
    }

    // ---- The pieces -----------------------------------------------------------------------------------------------

    private static void V(Vector4 top, Vector4 bottom, Vector2 min, Vector2 max) =>
        ChaosGate.Draw.Gradient(min, max, top, top, bottom, bottom);

    /// <summary>The game's window: a translucent plate with rounded corners, a dark edge with a light rim inside, the
    /// light pipe along the top and the gloss band along the bottom.</summary>
    public static void Panel(Vector2 min, Vector2 max, float s, float a = 1f, float round = 16f)
    {
        var l = L;
        var r = round * s;
        ChaosGate.Draw.RectFilled(min, max, l.Fill with { W = l.Fill.W * a }, r);
        // Gloss band: a low rounded strip near the bottom, brightest just above its lower edge.
        var gh = Math.Min(34f * s, (max.Y - min.Y) * 0.25f);
        var g0 = new Vector2(min.X + 6 * s, max.Y - gh - 5 * s);
        var g1 = new Vector2(max.X - 6 * s, max.Y - 5 * s);
        var gm = g0.Y + (g1.Y - g0.Y) * 0.68f;
        V(l.GlossLo with { W = 0 }, l.GlossLo with { W = l.GlossLo.W * a }, g0, new Vector2(g1.X, g0.Y + (gm - g0.Y) * 0.4f));
        V(l.GlossLo with { W = l.GlossLo.W * a }, l.GlossHi with { W = 0.9f * a }, new Vector2(g0.X, g0.Y + (gm - g0.Y) * 0.4f), new Vector2(g1.X, gm));
        V(l.GlossHi with { W = 0.9f * a }, l.GlossLo with { W = 0.6f * a }, new Vector2(g0.X, gm), g1);
        // Light pipe: a thin bright tube just inside the top edge.
        var p0 = new Vector2(min.X + r * 0.8f, min.Y + 5 * s);
        var p1 = new Vector2(max.X - r * 0.8f, min.Y + 13 * s);
        var pm = (p0.Y + p1.Y) / 2;
        V(l.Pipe with { W = 0.5f * a }, l.PipeHi with { W = a }, p0, new Vector2(p1.X, pm));
        V(l.PipeHi with { W = a }, l.Pipe with { W = 0.5f * a }, new Vector2(p0.X, pm), p1);
        // The edge, and the light rim inside it.
        ChaosGate.Draw.Rect(min, max, l.Edge with { W = l.Edge.W * a }, r, 3f * s);
        var i = new Vector2(3.5f * s);
        ChaosGate.Draw.Rect(min + i, max - i, l.Rim with { W = l.Rim.W * a }, Math.Max(0, r - 3 * s), 2f * s);
    }

    /// <summary>The title tab over a window's top-left: a pill, dark at the top, bright in the middle, a little darker
    /// at the bottom, the title in raised silver capitals.</summary>
    public static void Tab(Vector2 min, float w, float h, string title, float s, float a = 1f)
    {
        var l = L;
        var max = new Vector2(min.X + w, min.Y + h);
        var r = h * 0.5f;
        ChaosGate.Draw.RectFilled(min, max, l.TabMid with { W = a }, r);
        var x0 = min.X + r * 0.55f;
        var x1 = max.X - r * 0.55f;
        V(l.TabTop with { W = a }, l.TabMid with { W = a }, new Vector2(x0, min.Y + 2 * s), new Vector2(x1, min.Y + h * 0.45f));
        V(l.TabMid with { W = a }, l.TabBottom with { W = a }, new Vector2(x0, min.Y + h * 0.62f), new Vector2(x1, max.Y - 2 * s));
        ChaosGate.Draw.Line(new Vector2(x0, min.Y + h * 0.2f), new Vector2(x1, min.Y + h * 0.2f), l.PipeHi with { W = 0.35f * a }, 1.5f * s);
        ChaosGate.Draw.Rect(min, max, l.TabEdge with { W = a }, r, 2.2f * s);
        var fs = 34f * s;
        Ui.PushFont(Font.Display, fs);
        var th = Ui.CalcTextSize("A").Y;
        Ui.PopFont();
        var tp = new Vector2(min.X + h * 1.25f, min.Y + (h - th) / 2);
        var text = title.ToUpperInvariant();
        ChaosGate.Draw.TextSpaced(tp + new Vector2(2.5f, 2.5f) * s, Rgb(0, 0, 0, 0.85f * a), text, 2.5f * s, Font.Display, fs);
        ChaosGate.Draw.TextSpaced(tp, l.Title with { W = a }, text, 2.5f * s, Font.Display, fs);
    }

    /// <summary>The title tab's width (ref pixels) for a title.</summary>
    public static float TabWidth(string title) => 120f + 31f * title.Length;

    /// <summary>The game's cursor: a box lit a little brighter than the plate, outlined in the trim colour.</summary>
    public static void Bar(Vector2 min, Vector2 max, float s, float a = 1f)
    {
        var l = L;
        ChaosGate.Draw.RectFilled(min, max, l.SelFill with { W = l.SelFill.W * a });
        ChaosGate.Draw.Rect(min, max, l.SelEdge with { W = 0.95f * a }, 0f, 2.2f * s);
    }

    /// <summary>The feather that points at the cursor's row, its tip at <paramref name="tip"/>.</summary>
    public static void FeatherAt(Vector2 tip, float s, float a = 1f)
    {
        // A leaf along the axis from the tail (up-left) to the tip, with a quill line down the middle.
        var axis = Vector2.Normalize(new Vector2(1f, 0.62f));
        var normal = new Vector2(-axis.Y, axis.X);
        var len = 78f * s;
        const int n = 14;
        Span<Vector2> p = stackalloc Vector2[n * 2];
        for (var i = 0; i < n; i++)
        {
            var t = i / (float)(n - 1);
            var w = MathF.Sin(MathF.PI * MathF.Pow(t, 0.8f)) * 17f * s;
            var c = tip - axis * (len * (1 - t));
            p[i] = c + normal * w;
            p[n * 2 - 1 - i] = c - normal * w * 0.75f;
        }
        ChaosGate.Draw.Polygon(p, Feather with { W = a });
        ChaosGate.Draw.Polyline(p, FeatherEdge with { W = 0.9f * a }, 1.5f * s, closed: true);
        ChaosGate.Draw.Line(tip - axis * len, tip - axis * 4 * s, FeatherEdge with { W = 0.8f * a }, 1.3f * s);
    }

    /// <summary>LB or RB: a black plate with white letters.</summary>
    public static void Shield(Vector2 min, Vector2 max, string text, float s, float a = 1f)
    {
        var h = max.Y - min.Y;
        Span<Vector2> p = stackalloc Vector2[8];
        var c = h * 0.32f;
        p[0] = new(min.X + c, min.Y); p[1] = new(max.X - c, min.Y); p[2] = new(max.X, min.Y + c); p[3] = new(max.X, max.Y - c * 0.5f);
        p[4] = new(max.X - c * 0.5f, max.Y); p[5] = new(min.X + c * 0.5f, max.Y); p[6] = new(min.X, max.Y - c * 0.5f); p[7] = new(min.X, min.Y + c);
        ChaosGate.Draw.Polygon(p, Rgb(0, 0, 0, a));
        ChaosGate.Draw.Polyline(p, Rgb(70, 74, 80, 0.8f * a), 1.5f * s, closed: true);
        var fs = 34f * s;
        Ui.PushFont(Font.Display, fs);
        var ts = Ui.CalcTextSize(text);
        Ui.PopFont();
        ChaosGate.Draw.Text((min + max - ts) / 2, Rgb(245, 245, 245, a), text, Font.Display, fs);
    }

    /// <summary>The game's letters (its square font), centred in a row of height <paramref name="h"/>, with a shadow.</summary>
    public static void Write(Vector2 pos, float h, string text, Vector4 colour, float size, float s)
    {
        var ts = Measure(text, size);
        var y = pos.Y + (h - ts.Y) / 2;
        ChaosGate.Draw.Text(new Vector2(pos.X + 2f * s, y + 2f * s), Rgb(24, 24, 24, 0.85f * colour.W), text, Font.Mono, size);
        ChaosGate.Draw.Text(new Vector2(pos.X, y), colour, text, Font.Mono, size);
    }

    /// <summary>Text at a top-left point, with the shadow.</summary>
    public static void WriteAt(Vector2 pos, string text, Vector4 colour, float size, float s)
    {
        ChaosGate.Draw.Text(pos + new Vector2(2f, 2f) * s, Rgb(24, 24, 24, 0.85f * colour.W), text, Font.Mono, size);
        ChaosGate.Draw.Text(pos, colour, text, Font.Mono, size);
    }

    public static Vector2 Measure(string text, float size)
    {
        Ui.PushFont(Font.Mono, size);
        var v = Ui.CalcTextSize(text);
        Ui.PopFont();
        return v;
    }

    /// <summary>The text cut with "..." to fit the width, at a size.</summary>
    public static string Fit(string text, float width, float size)
    {
        if (width <= 0)
            return "";
        Ui.PushFont(Font.Mono, size);
        try
        {
            if (Ui.CalcTextSize(text).X <= width)
                return text;
            for (var n = text.Length - 1; n > 1; n--)
            {
                var t = text[..n].TrimEnd() + "...";
                if (Ui.CalcTextSize(t).X <= width)
                    return t;
            }
            return "";
        }
        finally
        {
            Ui.PopFont();
        }
    }
}
