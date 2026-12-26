using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>The game's message bar across the middle of the screen ("Can't use this skill in town.", "This item can't be
/// used in town.", "Return to Town."): the game still opens, times and closes it, but doesn't draw it; UI Suite shows
/// the same message as a small popup in the menu's colours, fading with the game's.</summary>
internal sealed partial class Plugin
{
    private const string MessageWindow = "Message##UiMenu";
    private readonly List<string> _barLines = new();
    private readonly List<string> _barHeld = new();
    private byte _barSeen;
    private double _barAt = -10, _barShownAt = -10;
    private float _barFade;

    // Where the game's bar is, in its menu units (its HUD at an eighth): across the middle.
    private const float BarCentreX = 256f, BarTop = 184f, BarBottom = 232f;

    private void DrawMessageBar()
    {
        if (!ReplaceMessageBar || !_screens.BarHooked)
            return;
        _screens.HideBarFor(30);
        var now = _ctx.Game.Time;
        var n = _screens.BarDrawnCount;
        if (n != _barSeen)
            _barAt = now;
        _barSeen = n;
        var live = now - _barAt < BoxLive;
        float fade;
        if (live && _screens.ReadMessageBar(out var title, _barLines, out fade))
        {
            if (title.Length > 0)
                _barLines.Insert(0, title);
            _barHeld.Clear();
            _barHeld.AddRange(_barLines);
            _barFade = fade;
            _barShownAt = now;
        }
        else if (live && now - _barShownAt < BoxHold && _barHeld.Count > 0)
        {
            _barLines.Clear();
            _barLines.AddRange(_barHeld);
            fade = _barFade;
        }
        else
            return;
        if (_barLines.Count == 0)
            return;
        // Gate Out's question ("Return to Town.") goes in its window's right column instead (Plugin.GateOut).
        if (GateOutChoices)
        {
            _gateQuestion.Clear();
            _gateQuestion.AddRange(_barLines);
            return;
        }

        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return;
        Vector2 At(float x, float y) => HudSpace.ToScreen(area, x * ShopUnit, y * ShopUnit, HudSpace.Side.Centre);
        var unit = (At(1, 0) - At(0, 0)).X;
        Look("helpbox");
        var pal = Scheme;
        var a = _config.Opacity * fade;
        var s = _config.Scale;
        var fs = 15f * unit * _tk;
        var pad = new Vector2(16f, 9f) * unit;
        var lineH = fs * 1.25f;
        var textW = _barLines.Max(l => SuiteText.Measure(l, Font.Body, fs).X);
        var strip = 5f * unit;
        var size = new Vector2(MathF.Max(textW + pad.X * 2, 150f * unit), _barLines.Count * lineH + pad.Y * 2 + strip);
        var centre = At(BarCentreX, (BarTop + BarBottom) / 2);
        var p0 = centre - size / 2;
        var p1 = p0 + size;

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs;
        Ui.SetNextWindowPos(p0, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        try
        {
            if (Ui.Begin(MessageWindow, flags | UiSuite.ModuleContext.Pass(MessageWindow)))
            {
                RegisterWindow("UiSuite/" + MessageWindow);
                BasicStyle.Plate(p0, p1, s, pal, a);
                DrawEdge(p0, p1, s, pal, a);
                // A thin glyph strip along the top, as UI Suite's window headers.
                HeaderGlyphs(p0.X + 10 * s, p1.X - 10 * s, p0.Y + 2 * s, strip, s, pal, a, 0x6B1 + _barLines[0].Length);
                var y = p0.Y + strip + pad.Y;
                foreach (var line in _barLines)
                {
                    var w = SuiteText.Measure(line, Font.Body, fs).X;
                    SuiteText.Text(new Vector2(MathF.Round((p0.X + p1.X - w) / 2), y), pal.Text with { W = fade }, line, Font.Body, fs);
                    y += lineH;
                }
                DrawWindowFrame();
            }
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar();
        }
    }
}
