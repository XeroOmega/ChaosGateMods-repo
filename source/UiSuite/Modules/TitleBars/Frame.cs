using System.Numerics;
using ChaosGate;

namespace TitleBars;

/// <summary>Where the game's picture is on the title, login and character screens, in window pixels: as high as Title
/// Bars' setting says (79% of the window by default), as wide as the HUD's 16:9 strip squeezed once more by Fragment
/// Ultrawide (the window's width without it). Shared with UI Menu, which draws character select over it (the game's
/// 512 x 448 menu units across it).</summary>
internal static class TitlePicture
{
    public const float DefaultHeight = 0.7924f, DefaultWidth = 1.005f;
    public static float Height = DefaultHeight, Width = DefaultWidth;
    /// <summary>A stretch of the bottom edge (window x from, to) the border and runes leave out this frame, where a
    /// game panel reaches past the picture (UI Menu sets it each frame: character creation's point allocation).</summary>
    public static (float From, float To)? BottomGap;
    /// <summary>The picture's width over its height.</summary>
    public const float PictureShape = 1.6775f;

    public static (Vector2 Min, Vector2 Max) Rect(GameInfo game, Vector2 display)
    {
        var (pos, size, k) = XeroMods.HudSpace.Area(game);
        if (size.X <= 0 || size.Y <= 0)
        {
            pos = Vector2.Zero;
            size = display;
        }
        // The game's picture is as tall as Height of the window and 1.6775 times as wide as it is tall, with or without
        // Fragment Ultrawide: measured 1914 x 1141 from (764, 150) at 3440 x 1440 with it, and 1434 x 854 from (243, 113)
        // at 1920 x 1080 without (character select's grey parchment). Width is a correction round that shape.
        var h = MathF.Min(size.Y, size.Y * Height);
        var w = MathF.Min(size.X, h * PictureShape * (Width / DefaultWidth));
        var c = pos + size / 2;
        return (c - new Vector2(w, h) / 2, c + new Vector2(w, h) / 2);
    }
}

/// <summary>
/// The rune frame: the title, login and character screens are a picture in the middle of the window with black round it
/// (with Fragment Ultrawide at 3440 x 1440: 1914 x 1141 from (764, 150)). The frame fills the sides (covering what the
/// game draws past the picture there, as the black bars do) with a dark glow of its colour and columns of drifting runes,
/// and puts a border and corner marks round the picture. Above and below the picture only the border and a line of runes
/// are drawn, so what the game draws over its edge there (the title's sword) still shows.
/// </summary>
internal sealed partial class Plugin
{
    private (Vector2 Min, Vector2 Max) Picture(Vector2 display)
    {
        TitlePicture.Height = _config.PictureHeight;
        TitlePicture.Width = _config.PictureWidth;
        return TitlePicture.Rect(_ctx.Game, display);
    }

    private Vector4 TintColour => _config.Tint switch
    {
        1 => new Vector4(0.35f, 0.85f, 0.95f, 1f),
        2 => new Vector4(0.82f, 0.86f, 0.92f, 1f),
        _ => new Vector4(0.95f, 0.72f, 0.28f, 1f),
    };

    private void DrawFrame()
    {
        var display = Ui.DisplaySize;
        if (display.X <= 0 || display.Y <= 0)
            return;
        var (p0, p1) = Picture(display);
        var a = _alpha;
        var t = TintColour;
        var s = display.Y / 1440f;
        var time = (float)_ctx.Game.Time;
        Vector4 C(float alpha) => t with { W = alpha * a };
        var black = new Vector4(0, 0, 0, a * _config.Opacity);
        var deep = new Vector4(t.X * 0.10f, t.Y * 0.10f, t.Z * 0.12f, a * _config.Opacity);

        Ui.SetNextWindowPos(new Vector2(-2, -2), Cond.Always);
        Ui.SetNextWindowSize(display + new Vector2(4, 4), Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        if (Ui.Begin("##TitleBars", WindowFlags.NoDecoration | WindowFlags.NoBackground | WindowFlags.NoInputs | WindowFlags.NoMove
                     | WindowFlags.NoSavedSettings | WindowFlags.NoFocusOnAppearing | WindowFlags.NoBringToFrontOnFocus))
        {
            // The sides: black at the window's edge, a faint glow of the colour towards the picture.
            if (p0.X > 1)
                SideStrips(-2, p0.X, display, black, deep);
            if (p1.X < display.X - 1)
                SideStrips(p1.X, display.X + 2, display, deep, black);

            // Into the world the edges fade from the centre out (Mask): the border round the picture first.
            Func<Vector2, float> mask = p => Mask(p, display);
            if (_config.Runes)
                RuneColumns(display, p0, p1, s, time, C, mask);

            // A border round the picture: a soft glow and a thin bright line, and corner marks.
            var mb = mask(new Vector2(p0.X, (p0.Y + p1.Y) / 2));
            var gap = TitlePicture.BottomGap;
            Border(p0 - new Vector2(6 * s), p1 + new Vector2(6 * s), C(0.10f * mb), 8f * s, gap);
            Border(p0 - new Vector2(3 * s), p1 + new Vector2(3 * s), C(0.55f * mb), MathF.Max(1f, 1.5f * s), gap);
            var m = 46f * s;
            var o = 12f * s;
            var th = MathF.Max(1.5f, 3f * s);
            foreach (var (cx, cy, dx, dy) in new[] { (p0.X - o, p0.Y - o, 1f, 1f), (p1.X + o, p0.Y - o, -1f, 1f),
                         (p0.X - o, p1.Y + o, 1f, -1f), (p1.X + o, p1.Y + o, -1f, -1f) })
            {
                var mc = mask(new Vector2(cx, cy));
                if (mc <= 0)
                    continue;
                ChaosGate.Draw.Line(new Vector2(cx, cy), new Vector2(cx + dx * m, cy), C(0.9f * mc), th);
                ChaosGate.Draw.Line(new Vector2(cx, cy), new Vector2(cx, cy + dy * m), C(0.9f * mc), th);
                ChaosGate.Draw.Diamond(new Vector2(cx, cy), 4f * s, C(mc));
            }

            // Above and below the picture: a line of runes along its edge, where there is room.
            var ms = mask(new Vector2(display.X / 2, p0.Y - 20 * s));
            if (_config.Runes && p0.Y > 40 * s && ms > 0)
            {
                var l = p0.X + m + 20 * s;
                var r = p1.X - m - 20 * s;
                XeroMods.Glyphs.Strip(new Vector2(l, p0.Y - 30 * s), r, 20f * s, s, 11, C(0.22f * ms), C(0.8f * ms));
                if (gap is { } g)
                {
                    if (g.From - 20 * s > l)
                        XeroMods.Glyphs.Strip(new Vector2(l, p1.Y + 10 * s), g.From - 20 * s, 20f * s, s, 23, C(0.22f * ms), C(0.8f * ms));
                    if (g.To + 20 * s < r)
                        XeroMods.Glyphs.Strip(new Vector2(g.To + 20 * s, p1.Y + 10 * s), r, 20f * s, s, 29, C(0.22f * ms), C(0.8f * ms));
                }
                else
                    XeroMods.Glyphs.Strip(new Vector2(l, p1.Y + 10 * s), r, 20f * s, s, 23, C(0.22f * ms), C(0.8f * ms));
            }
            // UI Suite's title art (UI Menu) over the frame, under every menu window.
            UiMenu.TitleArtHost.DrawHere(_ctx.Game.Time);
        }
        Ui.End();
        Ui.PopStyleVar();
    }

    /// <summary>A rectangle's outline; with <paramref name="gap"/> its bottom edge left out from gap.From to gap.To.</summary>
    private static void Border(Vector2 a, Vector2 b, Vector4 c, float thick, (float From, float To)? gap)
    {
        if (gap is not { } g || g.To <= a.X || g.From >= b.X)
        {
            ChaosGate.Draw.Rect(a, b, c, 0f, thick);
            return;
        }
        ChaosGate.Draw.Line(a, new Vector2(b.X, a.Y), c, thick);
        ChaosGate.Draw.Line(a, new Vector2(a.X, b.Y), c, thick);
        ChaosGate.Draw.Line(new Vector2(b.X, a.Y), b, c, thick);
        if (g.From > a.X)
            ChaosGate.Draw.Line(new Vector2(a.X, b.Y), new Vector2(g.From, b.Y), c, thick);
        if (g.To < b.X)
            ChaosGate.Draw.Line(new Vector2(g.To, b.Y), b, c, thick);
    }

    /// <summary>Columns of runes in the sides, drifting slowly up, with a light passing down each now and then.</summary>
    private static void RuneColumns(Vector2 display, Vector2 p0, Vector2 p1, float s, float time, Func<float, Vector4> c, Func<Vector2, float> mask)
    {
        var cell = 30f * s;
        var step = cell + 14f * s;
        var travelled = time * 10f * s;
        var drift = travelled % step;
        var first = (int)MathF.Floor(travelled / step);
        var thick = MathF.Max(1f, 1.6f * s);
        void Column(float x, int col)
        {
            var scan = (time * 0.12f + col * 0.17f) % 1.6f - 0.3f;
            for (var row = -1; row * step < display.Y + step; row++)
            {
                var y = row * step - drift;
                var seed = (uint)((first + row) * 7349 + col * 92821) & 0x7FFFFFFFu;
                if (seed % 7 == 0)
                    continue;   // a break now and then, as the World's script has
                var near = 1f - MathF.Min(1f, MathF.Abs(y / display.Y - scan) * 6f);
                var m = mask(new Vector2(x, y));
                if (m > 0)
                    XeroMods.Glyphs.Rune(new Vector2(x, y), cell * 0.62f, cell, seed, c((0.10f + 0.45f * near) * m), thick);
            }
        }
        var n = 0;
        for (var x = p0.X - 60f * s; x > 0; x -= 64f * s)
            Column(x - cell * 0.62f, n++);
        for (var x = p1.X + 60f * s; x + cell * 0.62f < display.X; x += 64f * s)
            Column(x, n++);
    }
}
