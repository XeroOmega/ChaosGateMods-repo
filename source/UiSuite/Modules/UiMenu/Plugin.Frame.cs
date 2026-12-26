using System.Numerics;
using ChaosGate;
using UiSuite;

namespace UiMenu;

internal sealed partial class Plugin
{
    // The window being drawn (UI Suite's window looks: its own frame and text size) and its text size.
    private string _lookKey = "menu";
    private float _tk = 1f;
    private readonly HashSet<string> _framed = new();
    private readonly Stack<(Vector2 Min, Vector2 Max, float Alpha, string Key)> _frameAt = new();

    /// <summary>A window's size: UI Suite's window look for it times Windows Basic's template.</summary>
    internal static float LookScale(string key) => WindowLooks.ScaleOf(key) * BasicStyle.T.Scale;

    /// <summary>Starts drawing one of the menu's windows: its frame and text size follow that window's look.</summary>
    private void Look(string key)
    {
        _lookKey = key;
        _tk = WindowLooks.Text(key) * BasicStyle.T.TextScale;
    }

    /// <summary>The window's edge and trim, like the game's menu art; with a UI Suite window frame chosen, the frame is
    /// drawn instead, last (over the window's content at the edge).</summary>
    private void DrawEdge(Vector2 pos, Vector2 max, float s, MenuColors.Palette pal, float a)
    {
        _frameAt.Push((pos, max, a, _lookKey));
        if (_framed.Contains(_lookKey))
            return;
        var r = BasicStyle.T.Rounding;
        ChaosGate.Draw.Rect(pos, max, pal.Edge with { W = a }, r * s, 2f * s);
        ChaosGate.Draw.Rect(pos + new Vector2(3, 3) * s, max - new Vector2(3, 3) * s, pal.Trim with { W = 0.55f * a }, MathF.Max(0, r - 2) * s, 1f * s);
    }

    /// <summary>A window's title in its header bar (from the left, centred in the bar), and after it the header glyphs.
    /// <paramref name="rightPad"/>: room kept at the bar's right (a count, the Look button).</summary>
    private void HeaderTitle(Vector2 pos, Vector2 max, float s, MenuColors.Palette pal, float a, string title, float rightPad, int seed,
        float size = 18f, float headH = -1f)
    {
        if (headH < 0)
            headH = HeaderH;
        var ts = size * s * _tk;
        var h = headH * s;
        var w = SuiteText.TextSpaced(new Vector2(pos.X + 14 * s, pos.Y + MathF.Max(2 * s, (h - ts) * 0.5f)), pal.TrimBright, title, 2f * s, Font.Display, ts);
        HeaderGlyphs(pos.X + 14 * s + w + 16 * s, max.X - rightPad, pos.Y + 3 * s, h - 3 * s, s, pal, a, seed);
    }

    /// <summary>The header glyphs (UI Suite's Text and headers setting): a line of runes with a moving light from x to
    /// right, in the bar from top, h high; off for the flat look.</summary>
    private static void HeaderGlyphs(float x, float right, float top, float h, float s, MenuColors.Palette pal, float a, int seed)
    {
        if (SuiteStyle.Glyphs == 0 || right - x < 40 * s || h <= 4)
            return;
        Vector4 dim, bright;
        switch (SuiteStyle.Glyphs)
        {
            case 2:
                dim = XeroMods.Kit.WithAlpha(XeroMods.Kit.Mix(XeroMods.Kit.Accent2, XeroMods.Kit.Bg, 0.38f), 0.85f * a);
                bright = XeroMods.Kit.WithAlpha(XeroMods.Kit.Mix(XeroMods.Kit.Accent2, XeroMods.Kit.Text, 0.6f), 0.95f * a);
                break;
            case 3:
                var c = SuiteStyle.GlyphColour;
                dim = new Vector4(c.X, c.Y, c.Z, 0.4f * c.W * a);
                bright = new Vector4(Vector3.Lerp(new Vector3(c.X, c.Y, c.Z), Vector3.One, 0.45f), c.W * a);
                break;
            default:
                dim = pal.Trim with { W = 0.45f * a };
                bright = pal.TrimBright with { W = 0.95f * a };
                break;
        }
        XeroMods.Glyphs.Strip(new Vector2(x, top), right, h, s, seed, dim, bright);
    }

    /// <summary>A scroll arrow: an ImGui item only (not a Virtual Hitbox: it moves the window's view, never the game).
    /// True when clicked.</summary>
    private static bool ViewArrow(string id, Vector2 min, Vector2 max)
    {
        Ui.CursorScreenPos = min;
        Ui.PushId(id);
        Ui.Dummy(max - min);
        var clicked = Ui.IsItemClicked();
        Ui.PopId();
        return clicked;
    }

    /// <summary>The template's key hint for the footer ("Esc: Back"), or "" when it has none.</summary>
    private string KeyHint(string action) => BasicStyle.T.FooterHints ? $"{KeyName(_config.BackKey)}: {action}" : "";

    /// <summary>A footer's own words after the key hint, when there is one.</summary>
    private string WithHint(string action, string text) =>
        KeyHint(action) is { Length: > 0 } h ? (text.Length > 0 ? h + "  \u00B7  " + text : h) : text;

    /// <summary>A footer line at the left of a footer whose buttons take <paramref name="buttons"/> at its right, cut to
    /// fit before them.</summary>
    private void FooterText(Vector2 pos, Vector2 max, float fy, float s, MenuColors.Palette pal, string text, float buttons)
    {
        var fs = 13f * s * _tk;
        SuiteText.PushFont(Font.Body, fs);
        text = Fit(text, max.X - pos.X - 28 * s - buttons);
        SuiteText.PopFont();
        SuiteText.Text(new Vector2(pos.X + 14 * s, fy + 12 * s), pal.TextDim, text, Font.Body, fs);
    }

    /// <summary>A footer holding one button: the key hint at its left and the button at its right (the button the whole
    /// width without hints, as before). Returns the button's left and width.</summary>
    private (float X, float W) FooterButton(Vector2 pos, Vector2 max, float fy, float s, MenuColors.Palette pal, float a, string action)
    {
        var full = max.X - pos.X - 16 * s;
        var hint = KeyHint(action);
        if (hint.Length == 0)
            return (pos.X + 8 * s, full);
        var fs = 13f * s * _tk;
        SuiteText.Text(new Vector2(pos.X + 14 * s, fy + (FooterH * s - fs) * 0.5f), pal.TextDim with { W = a }, hint, Font.Body, fs);
        var w = MathF.Max(80 * s, full * 0.45f);
        return (max.X - 8 * s - w, w);
    }

    /// <summary>Call before Ui.End: the chosen frame round the window whose edge was drawn, and the window's Look button
    /// while the Insert menu is open.</summary>
    private void DrawWindowFrame()
    {
        if (!_frameAt.TryPop(out var f))
            return;
        bool drawn;
        try { drawn = WindowFrames.Draw(f.Key, f.Min, f.Max, f.Alpha); }
        catch (Exception) { drawn = false; }
        if (drawn)
            _framed.Add(f.Key);
        else
            _framed.Remove(f.Key);
        WindowLooks.LookButton(f.Key);
    }
}
