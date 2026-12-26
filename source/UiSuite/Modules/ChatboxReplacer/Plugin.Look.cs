using System.Numerics;
using ChaosGate;

namespace ChatboxReplacer;

// The chat window's look: its shape, background gradient, border, title strip, colours and text style. Every shape is
// a convex outline, so one routine fills any of them with any gradient.
internal sealed partial class Plugin
{
    internal static readonly string[] Shapes =
        { "Square (like the game)", "Rounded", "Bubbly", "Cut corners", "Angled (two cut corners)", "Trapezoid (top smaller)", "Slanted" };
    internal static readonly string[] Gradients =
        { "None (flat)", "Bottom up", "Top down", "Left to right", "Right to left", "Corners in", "Centre out", "Diagonal" };
    internal static readonly string[] TextStyles = { "Plain", "Shadow", "Outline", "Glow", "Bold" };
    internal static readonly string[] FontNames = { "Body", "Display", "Mono" };
    private static readonly Font[] FontFaces = { Font.Body, Font.Display, Font.Mono };

    private const int ShapeSquare = 0, ShapeRounded = 1, ShapeBubbly = 2, ShapeCut = 3, ShapeAngled = 4, ShapeTrapezoid = 5, ShapeSlanted = 6;

    /// <summary>The colours the window is drawn with right now.</summary>
    private readonly record struct Palette(Vector3 Back, Vector3 Title, Vector3 Edge, Vector3 Accent, Vector3 Label);

    private Palette Colours
    {
        get
        {
            if (Skinned && !_skin.Active)
            {
                // Menu Colours off: the game's menu teal and silver, as UI Suite's menu and screens use then.
                var v = UiMenu.MenuColors.Vanilla;
                static Vector3 R(Vector4 c) => new(c.X, c.Y, c.Z);
                return new Palette(R(v.Plate), R(v.Tab), R(v.Edge), R(v.TrimBright), R(v.Text));
            }
            if (Skinned)
            {
                var plate = _skin.Plate;
                return new Palette(plate, Vector3.Min(plate * 2.4f + new Vector3(0.02f), Vector3.One), _skin.Edge, _skin.Accent, new Vector3(0.95f));
            }
            if (_config.ColourSource == 2)
                return new Palette(V3(_config.BackgroundColor), V3(_config.TitleColor), V3(_config.BorderColor), V3(_config.AccentColor), V3(_config.LabelColor));
            // The game's own chat box: see-through teal, a lighter band at the top, pale edges and white text.
            return new Palette(new Vector3(0.16f, 0.45f, 0.55f), new Vector3(0.30f, 0.62f, 0.72f), new Vector3(0.45f, 0.75f, 0.85f),
                new Vector3(0.75f, 0.92f, 1f), new Vector3(0.95f, 0.97f, 1f));
        }
    }

    private static Vector3 V3(float[] c) => new(c[0], c[1], c[2]);

    private bool HasTitleStrip => _config.TitleStrip == 1 || (_config.TitleStrip == 0 && Skinned);
    private bool HasBorder => _config.Border == 1 || (_config.Border == 0 && (Skinned || _config.Shape != ShapeSquare));
    private float BackOpacity => Skinned ? _config.SkinOpacity : _config.Opacity;
    private Font TextFace => FontFaces[_config.TextFont];

    // ---- Shapes ---------------------------------------------------------------------------------------------------

    /// <summary>How far the shape's left and right edges lean in at the top (trapezoid, slant), so text stays inside.</summary>
    private float SideInset(Vector2 size, float scale) => _config.Shape switch
    {
        ShapeTrapezoid or ShapeSlanted => MathF.Min(Math.Max(_config.Corner, 4f) * 1.5f * scale, size.X * 0.2f),
        ShapeCut or ShapeAngled => MathF.Min(_config.Corner * scale * 0.5f, size.X * 0.1f),
        _ => 0f,
    };

    private List<Vector2> Outline(Vector2 min, Vector2 max, float scale)
    {
        var size = max - min;
        var c = MathF.Max(0f, _config.Corner * scale);
        var pts = new List<Vector2>(48);
        switch (_config.Shape)
        {
            case ShapeRounded:
            case ShapeBubbly:
            {
                var r = _config.Shape == ShapeBubbly ? MathF.Max(c * 2.2f, MathF.Min(size.X, size.Y) * 0.22f) : c;
                r = MathF.Min(r, MathF.Min(size.X, size.Y) * 0.5f);
                Arc(pts, new Vector2(max.X - r, min.Y + r), r, -MathF.PI / 2, 0);
                Arc(pts, new Vector2(max.X - r, max.Y - r), r, 0, MathF.PI / 2);
                Arc(pts, new Vector2(min.X + r, max.Y - r), r, MathF.PI / 2, MathF.PI);
                Arc(pts, new Vector2(min.X + r, min.Y + r), r, MathF.PI, MathF.PI * 1.5f);
                break;
            }
            case ShapeCut:
            case ShapeAngled:
            {
                c = MathF.Min(c, MathF.Min(size.X, size.Y) * 0.45f);
                var all = _config.Shape == ShapeCut;
                // Clockwise from the top-left.
                pts.Add(new(min.X + c, min.Y));
                pts.Add(new(max.X - (all ? c : 0), min.Y));
                if (all) pts.Add(new(max.X, min.Y + c));
                pts.Add(new(max.X, max.Y - c));
                pts.Add(new(max.X - c, max.Y));
                pts.Add(new(min.X + (all ? c : 0), max.Y));
                if (all) pts.Add(new(min.X, max.Y - c));
                pts.Add(new(min.X, min.Y + c));
                break;
            }
            case ShapeTrapezoid:
            {
                var k = SideInset(size, scale);
                pts.Add(new(min.X + k, min.Y));
                pts.Add(new(max.X - k, min.Y));
                pts.Add(max);
                pts.Add(new(min.X, max.Y));
                break;
            }
            case ShapeSlanted:
            {
                var k = SideInset(size, scale);
                pts.Add(new(min.X + k, min.Y));
                pts.Add(new(max.X, min.Y));
                pts.Add(new(max.X - k, max.Y));
                pts.Add(new(min.X, max.Y));
                break;
            }
            default:
                pts.Add(min);
                pts.Add(new(max.X, min.Y));
                pts.Add(max);
                pts.Add(new(min.X, max.Y));
                break;
        }
        return pts;
    }

    private static void Arc(List<Vector2> pts, Vector2 centre, float r, float a0, float a1)
    {
        if (r < 0.5f)
        {
            pts.Add(centre);
            return;
        }
        var steps = Math.Clamp((int)(r / 2.5f), 3, 10);
        for (var i = 0; i <= steps; i++)
        {
            var a = a0 + (a1 - a0) * i / steps;
            pts.Add(centre + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r);
        }
    }

    // ---- Filling with a gradient ------------------------------------------------------------------------------------

    /// <summary>The background's opacity factor at (u, v), 0..1 across the window's rectangle.</summary>
    private float Fade(int gradient, float strength, float u, float v)
    {
        var lo = 1f - strength;
        float t = gradient switch
        {
            1 => v,
            2 => 1 - v,
            3 => 1 - u,
            4 => u,
            5 => MathF.Min(1f, Vector2.Distance(new Vector2(u, v), new Vector2(0.5f)) / 0.7072f),
            6 => 1 - MathF.Min(1f, Vector2.Distance(new Vector2(u, v), new Vector2(0.5f)) / 0.7072f),
            7 => (v + (1 - u)) * 0.5f,
            _ => 1f,
        };
        return lo + (1 - lo) * t;
    }

    /// <summary>Fills a convex outline with a colour whose opacity follows the gradient over min..max.</summary>
    private void FillShape(List<Vector2> outline, Vector2 min, Vector2 max, Vector3 rgb, float alpha, int gradient, float strength)
    {
        if (outline.Count < 3 || alpha <= 0.001f)
            return;
        if (gradient == 0 || strength <= 0.001f)
        {
            ChaosGate.Draw.Polygon(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(outline), new Vector4(rgb, alpha));
            return;
        }
        // Linear gradients need cells in one direction only; the round ones in both.
        var (cols, rows) = gradient switch { 1 or 2 => (1, 16), 3 or 4 => (16, 1), _ => (12, 10) };
        var size = max - min;
        if (size.X < 1 || size.Y < 1)
            return;
        var clipped = new List<Vector2>(16);
        var scratch = new List<Vector2>(16);
        Vector4 At(Vector2 p) => new(rgb, alpha * Fade(gradient, strength, (p.X - min.X) / size.X, (p.Y - min.Y) / size.Y));
        // Cell edges on whole pixels: where two translucent cells meet off a pixel edge, the anti-aliased and filtered
        // edges of both leave a faint line (the seams across the chat box). On a pixel edge they meet exactly.
        float Gx(int i) => i <= 0 ? min.X : i >= cols ? max.X : MathF.Round(min.X + size.X * i / cols);
        float Gy(int i) => i <= 0 ? min.Y : i >= rows ? max.Y : MathF.Round(min.Y + size.Y * i / rows);
        for (var y = 0; y < rows; y++)
        for (var x = 0; x < cols; x++)
        {
            var cMin = new Vector2(Gx(x), Gy(y));
            var cMax = new Vector2(Gx(x + 1), Gy(y + 1));
            if (cMax.X <= cMin.X || cMax.Y <= cMin.Y)
                continue;
            if (Contains(outline, cMin) && Contains(outline, cMax) && Contains(outline, new Vector2(cMin.X, cMax.Y)) && Contains(outline, new Vector2(cMax.X, cMin.Y)))
            {
                ChaosGate.Draw.Gradient(cMin, cMax, At(cMin), At(new Vector2(cMax.X, cMin.Y)), At(cMax), At(new Vector2(cMin.X, cMax.Y)));
                continue;
            }
            ClipToRect(outline, cMin, cMax, clipped, scratch);
            if (clipped.Count >= 3)
                ChaosGate.Draw.Polygon(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(clipped), At((cMin + cMax) * 0.5f));
        }
    }

    /// <summary>The outline cut to the rectangle min..max (Sutherland-Hodgman; convex stays convex).</summary>
    private static void ClipToRect(List<Vector2> poly, Vector2 min, Vector2 max, List<Vector2> result, List<Vector2> scratch)
    {
        result.Clear();
        result.AddRange(poly);
        for (var edge = 0; edge < 4 && result.Count > 0; edge++)
        {
            scratch.Clear();
            scratch.AddRange(result);
            result.Clear();
            for (var i = 0; i < scratch.Count; i++)
            {
                var a = scratch[i];
                var b = scratch[(i + 1) % scratch.Count];
                bool InA = In(a, edge, min, max), InB = In(b, edge, min, max);
                if (InA)
                    result.Add(a);
                if (InA != InB)
                    result.Add(Cross(a, b, edge, min, max));
            }
        }
    }

    private static bool In(Vector2 p, int edge, Vector2 min, Vector2 max) => edge switch
    {
        0 => p.X >= min.X,
        1 => p.X <= max.X,
        2 => p.Y >= min.Y,
        _ => p.Y <= max.Y,
    };

    private static Vector2 Cross(Vector2 a, Vector2 b, int edge, Vector2 min, Vector2 max)
    {
        float t = edge switch
        {
            0 => (min.X - a.X) / (b.X - a.X),
            1 => (max.X - a.X) / (b.X - a.X),
            2 => (min.Y - a.Y) / (b.Y - a.Y),
            _ => (max.Y - a.Y) / (b.Y - a.Y),
        };
        return a + (b - a) * t;
    }

    /// <summary>Inside a convex outline, either winding (edges count as inside).</summary>
    private static bool Contains(List<Vector2> poly, Vector2 p)
    {
        int sign = 0;
        for (var i = 0; i < poly.Count; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];
            var cross = (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
            if (MathF.Abs(cross) < 0.01f)
                continue;
            var s = cross > 0 ? 1 : -1;
            if (sign == 0)
                sign = s;
            else if (s != sign)
                return false;
        }
        return true;
    }

    // ---- The window frame -----------------------------------------------------------------------------------------

    /// <summary>Draws the window's background, title strip and border in the chosen shape.</summary>
    private void DrawFrame(Vector2 pos, Vector2 size, float scale, float headerH)
    {
        var max = pos + size;
        var pal = Colours;
        var a = BackOpacity;
        var outline = Outline(pos, max, scale);
        if (_config.Shape == ShapeBubbly)
        {
            // A soft shadow under the bubble.
            var shadow = Outline(pos + new Vector2(0, 3 * scale), max + new Vector2(0, 3 * scale), scale);
            ChaosGate.Draw.Polygon(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(shadow), new Vector4(0, 0, 0, 0.25f * MathF.Max(a, 0.3f)));
        }
        var back = pal.Back;
        if (Skinned)
        {
            // Menu Colours' windows are a little lighter at the top; keep that under the gradient.
            back = Vector3.Min(back * 1.15f + new Vector3(0.005f), Vector3.One);
        }
        FillShape(outline, pos, max, back, a, _config.Gradient, _config.GradientStrength);
        if (HasTitleStrip && headerH > 0)
        {
            var hMax = new Vector2(max.X, MathF.Min(pos.Y + headerH, max.Y));
            var strip = new List<Vector2>();
            ClipToRect(outline, pos, hMax, strip, new List<Vector2>());
            var ha = MathF.Max(a, 0.75f);
            if (strip.Count >= 3)
                ChaosGate.Draw.Polygon(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(strip), new Vector4(pal.Title, ha));
            if (hMax.Y < max.Y - 1)
            {
                var k = SideInset(size, scale);
                ChaosGate.Draw.Line(new Vector2(pos.X + k + 1, hMax.Y), new Vector2(max.X - k - 1, hMax.Y), new Vector4(pal.Accent, 0.8f), 1f);
            }
        }
        if (_config.Shape == ShapeBubbly)
        {
            // A gloss along the top of the bubble.
            var gMax = new Vector2(max.X, pos.Y + MathF.Min(size.Y * 0.35f, headerH * 1.2f));
            var gloss = new List<Vector2>();
            ClipToRect(Outline(pos + new Vector2(2 * scale), max - new Vector2(2 * scale), scale), pos, gMax, gloss, new List<Vector2>());
            if (gloss.Count >= 3)
                ChaosGate.Draw.Polygon(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(gloss), new Vector4(1, 1, 1, 0.06f));
        }
        if (HasBorder && !WindowFrames.OnFor(_lookKey))
        {
            var inset = Outline(pos + new Vector2(0.75f), max - new Vector2(0.75f), scale);
            ChaosGate.Draw.Polyline(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(inset), new Vector4(pal.Edge, _config.BorderOpacity),
                _config.Shape == ShapeBubbly ? 2f : 1.5f, closed: true);
        }
    }

    // ---- Text -----------------------------------------------------------------------------------------------------

    private void DrawText(Vector2 at, Vector4 color, string text)
    {
        color.W *= _config.TextOpacity;
        var face = TextFace;
        var dark = new Vector4(0, 0, 0, color.W);
        switch (_config.TextStyle)
        {
            case 1:
                SuiteText.Plain(at + new Vector2(1, 1), dark with { W = 0.75f * color.W }, text, face);
                break;
            case 2:
                foreach (var o in Around1)
                    SuiteText.Plain(at + o, dark with { W = 0.85f * color.W }, text, face);
                break;
            case 3:
                foreach (var o in Around1)
                    SuiteText.Plain(at + o * 1.5f, dark with { W = 0.22f * color.W }, text, face);
                SuiteText.Plain(at + new Vector2(1, 1), dark with { W = 0.4f * color.W }, text, face);
                break;
            case 4:
                SuiteText.Plain(at + new Vector2(1, 1), dark with { W = 0.6f * color.W }, text, face);
                SuiteText.Plain(at + new Vector2(1, 0), color, text, face);
                break;
        }
        SuiteText.Plain(at, color, text, face);
    }

    private static readonly Vector2[] Around1 =
    {
        new(-1, -1), new(0, -1), new(1, -1), new(-1, 0), new(1, 0), new(-1, 1), new(0, 1), new(1, 1),
    };
}
