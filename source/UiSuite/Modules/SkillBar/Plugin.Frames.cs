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
                Ui.PushFont(Font.Body, (Math.Clamp(dr * (num.Length <= 2 ? 0.95f : num.Length == 3 ? 0.75f : 0.6f), 8f, 40f)) * TextK);
                var ts = Ui.CalcTextSize(num);
                var col = v.Cost > 0
                    ? (dim ? new Vector4(0.95f, 0.5f, 0.5f, alpha) : sc.Text with { W = alpha })
                    : sc.TextDim with { W = alpha };
                Shadowed(dc - ts * 0.5f, col, num, alpha);
                Ui.PopFont();
            }
        }

        // The wide side: the button, then the name.
        var ih = iMax.Y - iMin.Y;
        var r = Math.Max(4f, ih * 0.36f);
        var gc = new Vector2(iMin.X + r + 4 * s, (iMin.Y + iMax.Y) / 2);
        DrawGlyph(gc, r, button, alpha * (dim ? 0.55f : 1f));
        if (tag != null)
        {
            Ui.PushFont(Font.Body, (10f * s) * TextK);
            var ts = Ui.CalcTextSize(tag);
            var tMin = new Vector2(iMin.X, iMin.Y - ts.Y * 0.6f);
            ChaosGate.Draw.RectFilled(tMin, tMin + ts + new Vector2(4 * s, 0), new Vector4(0, 0, 0, 0.6f * alpha), 2f * s);
            ChaosGate.Draw.Text(tMin + new Vector2(2 * s, 0), new Vector4(0.9f, 0.9f, 0.95f, alpha), tag);
            Ui.PopFont();
        }
        var textX = gc.X + r + 6 * s;
        var textW = iMax.X - textX - 4 * s;
        if (textW < 8)
            return;
        var nameColor = empty ? sc.TextDim with { W = 0.45f * alpha }
            : dim ? new Vector4(0.78f, 0.45f, 0.45f, 0.85f * alpha)
            : sc.Text with { W = alpha };
        Ui.PushFont(Font.Body, (Math.Clamp(ih * 0.42f, 9f, 18f * s)) * TextK);
        var lineH = Ui.CalcTextSize("Ag").Y;
        var lines = Wrap(empty ? "\u2014" : v.Name, textW, ih >= lineH * 2 ? 2 : 1);
        var y = (iMin.Y + iMax.Y - lines.Count * lineH) / 2;
        foreach (var line in lines)
        {
            Shadowed(new Vector2(textX, y), nameColor, line, alpha);
            y += lineH;
        }
        Ui.PopFont();
    }

    /// <summary>The settings' border chooser: Default or one of the borders, with a picture of the chosen one.</summary>
    private void DrawFrameSetting()
    {
        var names = new string[SlotFrame.All.Length + 1];
        names[0] = "Default";
        for (var i = 0; i < SlotFrame.All.Length; i++)
            names[i + 1] = SlotFrame.All[i].Name;
        var pick = _config.Frame + 1;
        Ui.SetNextItemWidth(220);
        if (Ui.Combo("Slot border", ref pick, names))
        {
            _config.Frame = pick - 1;
            Changed();
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("A border for each slot: the SP cost in its diamond, the button and the name on its wide side. It stretches or shrinks with Slot width and Size. Default is the plain look.");
        Ui.SameLine();
        if (Ui.SmallButton("<##frame"))
        {
            _config.Frame = _config.Frame <= -1 ? SlotFrame.All.Length - 1 : _config.Frame - 1;
            Changed();
        }
        Ui.SameLine();
        if (Ui.SmallButton(">##frame"))
        {
            _config.Frame = _config.Frame >= SlotFrame.All.Length - 1 ? -1 : _config.Frame + 1;
            Changed();
        }
        if (_config.Frame >= 0 && _config.Frame < SlotFrame.All.Length)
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
        Ui.TextDisabled("Each slot can have its own border and size: choose the slot in the Shortcut Picker, then Border.");
        if (_config.SlotLooks.Count > 0)
        {
            Ui.TextDisabled($"{_config.SlotLooks.Count} slot{(_config.SlotLooks.Count == 1 ? " has" : "s have")} their own border.");
            Ui.SameLine();
            if (Ui.SmallButton("Same border for all slots"))
            {
                _config.SlotLooks.Clear();
                Changed();
            }
        }
    }
}
