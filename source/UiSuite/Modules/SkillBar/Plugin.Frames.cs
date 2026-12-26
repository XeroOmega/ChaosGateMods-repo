using System.Numerics;
using ChaosGate;

namespace SkillBar;

internal sealed partial class Plugin
{
    /// <summary>The border drawn to fill a rectangle: its ends keep their shape at the height's scale, the plain middle
    /// stretches or shrinks to the width (when the ends alone are wider than the rectangle, the whole border shrinks).
    /// Returns the scale and a map from a column of the picture to a screen x.</summary>
    internal static (float Scale, Func<float, float> X) FrameMap(SlotFrame f, Vector2 min, Vector2 size)
    {
        var k = size.Y / f.H;
        var left = f.S0;
        var right = f.W - f.S1;
        if ((left + right) * k > size.X)
            k = size.X / (left + right);
        var midW = size.X - (left + right) * k;
        var x0 = min.X;
        var x1 = min.X + size.X;
        float X(float px) => px <= f.S0 ? x0 + px * k
            : px >= f.S1 ? x1 - (f.W - px) * k
            : x0 + left * k + (px - f.S0) / Math.Max(1, f.S1 - f.S0) * midW;
        return (k, X);
    }

    private static void DrawFrame(SlotFrame f, GameTexture tex, Vector2 min, Vector2 size, Vector4 tint)
    {
        var (k, X) = FrameMap(f, min, size);
        var y0 = min.Y + (size.Y - f.H * k) / 2;
        var y1 = y0 + f.H * k;
        void Piece(float a, float b)
        {
            if (b <= a)
                return;
            ChaosGate.Draw.Image(tex, new Vector2(X(a), y0), new Vector2(X(b), y1), new Vector2(a / f.W, 0), new Vector2(b / f.W, 1), tint);
        }
        Piece(0, f.S0);
        Piece(f.S0, f.S1);
        Piece(f.S1, f.W);
    }

    /// <summary>A slot in a chosen border: the SP cost (an item's count) in the diamond, the button and the skill's name
    /// on the wide side.</summary>
    private void DrawFramedSlot(Vector2 min, Vector2 size, float s, int button, SlotView v, float alpha, bool pressed, string? tag,
        SlotFrame f, GameTexture tex)
    {
        var empty = v.Kind == 0;
        var dim = !empty && !v.Usable;
        var sc = Scheme;
        var (k, X) = FrameMap(f, min, size);
        var oy = min.Y + (size.Y - f.H * k) / 2;
        float Y(float py) => oy + py * k;

        // Behind the border: the menu's plate in the diamond and the wide side, so text reads over the game.
        var plate = sc.Plate with { W = sc.PlateAlpha * alpha };
        var iMin = new Vector2(X(f.Ix0), Y(f.Iy0));
        var iMax = new Vector2(X(f.Ix1), Y(f.Iy1));
        ChaosGate.Draw.RectFilled(iMin - new Vector2(4 * k, 0), iMax, plate, 2f * s);
        var dc = new Vector2(X(f.Cx), Y(f.Cy));
        var dr = f.Dr * k * 0.78f;
        Span<Vector2> diamond = stackalloc Vector2[4] { dc + new Vector2(0, -dr), dc + new Vector2(dr, 0), dc + new Vector2(0, dr), dc + new Vector2(-dr, 0) };
        ChaosGate.Draw.Polygon(diamond, plate);
        if (pressed)
            ChaosGate.Draw.RectFilled(iMin, iMax, sc.Highlight with { W = 0.45f * alpha }, 2f * s);

        var tint = new Vector4(1, 1, 1, alpha * (empty ? 0.55f : dim ? 0.7f : 1f));
        if (pressed)
            tint = new Vector4(1.15f, 1.15f, 1.15f, alpha);
        DrawFrame(f, tex, min, size, tint);

        // The diamond: SP (just the number) or an item's count.
        if (!empty && _config.ShowCost)
        {
            var num = v.Cost > 0 ? v.Cost.ToString() : v.Count > 0 ? v.Count.ToString() : null;
            if (num != null)
            {
                SuiteText.PushFont(Font.Body, (Math.Clamp(dr * (num.Length <= 2 ? 0.95f : num.Length == 3 ? 0.75f : 0.6f), 8f, 40f)) * TextK);
                var ts = SuiteText.Calc(num);
                var col = v.Cost > 0
                    ? (dim ? new Vector4(0.95f, 0.5f, 0.5f, alpha) : sc.Text with { W = alpha })
                    : sc.TextDim with { W = alpha };
                Shadowed(dc - ts * 0.5f, col, num, alpha);
                SuiteText.PopFont();
            }
        }

        // The wide side: the button, then the name.
        var ih = iMax.Y - iMin.Y;
        var r = Math.Max(4f, ih * 0.36f);
        var gc = new Vector2(iMin.X + r + 4 * s, (iMin.Y + iMax.Y) / 2);
        DrawGlyph(gc, r, button, alpha * (dim ? 0.55f : 1f));
        if (tag != null)
        {
            SuiteText.PushFont(Font.Body, (10f * s) * TextK);
            var ts = SuiteText.Calc(tag);
            var tMin = new Vector2(iMin.X, iMin.Y - ts.Y * 0.6f);
            ChaosGate.Draw.RectFilled(tMin, tMin + ts + new Vector2(4 * s, 0), new Vector4(0, 0, 0, 0.6f * alpha), 2f * s);
            SuiteText.Plain(tMin + new Vector2(2 * s, 0), new Vector4(0.9f, 0.9f, 0.95f, alpha), tag);
            SuiteText.PopFont();
        }
        var textX = gc.X + r + 6 * s;
        var textW = iMax.X - textX - 4 * s;
        if (textW < 8)
            return;
        var nameColor = empty ? sc.TextDim with { W = 0.45f * alpha }
            : dim ? new Vector4(0.78f, 0.45f, 0.45f, 0.85f * alpha)
            : sc.Text with { W = alpha };
        var (fs, lines) = FitName(empty ? "\u2014" : v.Name, textW, ih);
        SuiteText.PushFont(Font.Body, fs);
        var lineH = fs;
        var y = (iMin.Y + iMax.Y - lines.Count * lineH) / 2;
        foreach (var line in lines)
        {
            Shadowed(new Vector2(textX, y), nameColor, line, alpha);
            y += lineH;
        }
        SuiteText.PopFont();
    }

    /// <summary>A skill's name sized to fill the room beside the button: one line as big as fits (up to most of the
    /// height), or two lines split at a space when that reads bigger; the text size setting (Right Ctrl + wheel) caps
    /// it. Too long even small: cut with "...".</summary>
    private (float Size, List<string> Lines) FitName(string name, float width, float height)
    {
        var cap = height * 0.62f * Math.Min(1f, TextK);
        const float floor = 8f;
        if (width < 8 || height < 6)
            return (floor, new List<string> { name });
        // Width of the text per pixel of size (measured once at a large size).
        float Per(string t) => SuiteText.Measure(t, Font.Body, 100f).X / 100f;
        var one = Per(name) is var p1 and > 0 ? Math.Min(cap, width / p1) : cap;
        var best = (Size: one, Lines: new List<string> { name });
        var spaces = Enumerable.Range(1, Math.Max(0, name.Length - 2)).Where(i => name[i] == ' ').ToList();
        if (spaces.Count > 0)
        {
            // The split with the shorter longest line.
            var cut = spaces.OrderBy(i => Math.Max(Per(name[..i]), Per(name[(i + 1)..]))).First();
            var a = name[..cut];
            var b = name[(cut + 1)..];
            var pw = Math.Max(Per(a), Per(b));
            var two = Math.Min(Math.Min(cap, height * 0.46f), pw > 0 ? width / pw : cap);
            if (two > one * 1.15f)
                best = (two, new List<string> { a, b });
        }
        if (best.Size >= floor)
            return best;
        // Too long even at the smallest: one line, cut.
        SuiteText.PushFont(Font.Body, floor);
        var lines = Wrap(name, width, 1);
        SuiteText.PopFont();
        return (floor, lines);
    }

    /// <summary>The settings' border chooser (rows in a card): Default or one of the borders, with a picture of the chosen one.</summary>
    private void DrawFrameSetting()
    {
        var names = new string[SlotFrame.All.Length + 1];
        names[0] = "Default";
        for (var i = 0; i < SlotFrame.All.Length; i++)
            names[i + 1] = SlotFrame.All[i].Name;
        var pick = _config.Frame + 1;
        if (UiSuite.SettingsRows.Stepper("Slot border", ref pick, names, 0,
                "A border for each slot: the SP cost in its diamond, the button and the name on its wide side. It stretches or shrinks with Slot width and Size. Default is the plain look."))
        {
            _config.Frame = pick - 1;
            Changed();
        }
        if (_config.Frame >= 0 && _config.Frame < SlotFrame.All.Length && XeroMods.Kit.Query.Length == 0)
        {
            var f = SlotFrame.All[_config.Frame];
            var size = new Vector2(260, 260f * f.H / f.W);
            var at = Ui.CursorScreenPos;
            Ui.Dummy(size);
            if (_frames.Get(_config.Frame) is { } tex)
                DrawFrame(f, tex, at, size, Vector4.One);
            else
                Ui.TextDisabled("loading...");
        }
        XeroMods.Kit.Note("Each slot can have its own border and size: choose the slot in the Shortcut Picker, then Border.");
        if (_config.SlotLooks.Count > 0
            && XeroMods.Kit.Action($"{_config.SlotLooks.Count} slot{(_config.SlotLooks.Count == 1 ? " has" : "s have")} their own border", "Same border for all slots"))
        {
            _config.SlotLooks.Clear();
            Changed();
        }
    }
}
