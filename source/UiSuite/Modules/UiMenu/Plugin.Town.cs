using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>
/// The town player card (another player targeted in town: their name, HP and SP, ": Interact") and its menu (Receive
/// Card / Party Invite / Inspect / Trade, or what each is now): the game still runs it, keeps its cursor and acts on its
/// keys; while UI Suite draws it, its texts are captured instead of drawn and every sprite it pushes (panels, cursor bar,
/// gauges) is recorded and skipped, and UI Suite draws the card from them in the menu's colours at the game's places
/// (the HUD's units, from its left).
/// </summary>
internal sealed partial class Plugin
{
    private const string TownWindow = "Town player card##UiMenu";
    private readonly List<ScreenHook.Text> _townTexts = new();
    private readonly List<ScreenHook.Sprite> _townSpritesRead = new(), _townSprites = new();
    private ushort _townSeen;
    private double _townAt = -10, _townSince = -10, _townDrawn = -10;
    private int _townModeSet = -1;

    /// <summary>For the settings page: what the town card drew last.</summary>
    internal string TownNow { get; private set; } = "";

    private void SetTownMode(int mode)
    {
        if (mode == _townModeSet)
            return;
        _townModeSet = mode;
        _screens.SetTownSprites(mode);
    }

    private void DrawTown()
    {
        if (!ReplaceTown || !_screens.CanCapture || !_screens.TownHooked)
        {
            if (_screens.TownHooked)
                SetTownMode(0);
            TownNow = "";
            return;
        }
        SetTownMode(3);
        // In the game's frames: 8 rides out a stall of ours, as the shop's (3 let the game's own card flash for a frame
        // now and then: UI Suite draws only 15-25 times a second there, the game more often).
        _screens.CaptureTownFor(8);
        var now = _ctx.Game.Time;
        var n = _screens.TownCaptures;
        // Its own copy of its texts (later captures in the frame reuse the shared text area), read when the game drew
        // the card again; between its draws the last copy is drawn (UI Suite may draw more often than the game draws
        // its card: drawing only on a new capture made the card flicker, Xero 2026-12-28).
        if (n != _townSeen && _screens.ReadTownTexts(_townTexts))
        {
            _townSeen = n;
            if (_screens.ReadSprites(_townSpritesRead))
            {
                _townSprites.Clear();
                _townSprites.AddRange(_townSpritesRead);
            }
            if (now - _townDrawn > 0.25)
                _townSince = now;
            _townDrawn = now;
            _townAt = now;
        }
        if (now - _townAt > 0.25 || _townTexts.Count == 0)
            return;

        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return;
        // Its texts are on the HUD's units from its left (as the Chaos Gate's prompt); its sprites on the game's
        // 512 x 448 over a 4:3 box at the picture's left (measured against the game's card: its gauges, frames and tab).
        Vector2 At(float x, float y) => HudSpace.ToScreen(area, x * ShopUnit, y * ShopUnit, HudSpace.Side.Left);
        var unit = area.Size.Y / (HudSpace.Height / ShopUnit);
        var h = area.Size.Y;
        Vector2 Spr(float x, float y) => new(area.Pos.X + x * (h * 4f / 3f / 512f), area.Pos.Y + y * (h / 448f));
        var scene = ReadScene(_townSprites);
        var card = ReadTownCard(_townSprites);
        TownNow = $"{card.Gauges.Count} gauges, {scene.Panels.Count} panels, {scene.Bars.Count} cursor bars, {_townTexts.Count} texts";

        var texts = _townTexts.Where(t => float.IsFinite(t.X) && float.IsFinite(t.Y) && t.Value.Length > 0).OrderBy(t => t.Y).ToList();
        var name = texts[0];
        // What the key does (": Interact"): under the gauges, with the key's ring before it.
        var keys = texts.Skip(1).Where(t => t.Value.StartsWith(':')).ToList();
        var others = texts.Skip(1).Where(t => !t.Value.StartsWith(':')).ToList();

        Look("menu");
        var pal = Scheme;
        var open = PopOpen(_townSince);
        var a = _config.Opacity * open;
        var s = unit / 2.4f * _config.Scale;
        var fs = Math.Clamp(_config.GateTextSize * unit, 6f, 160f) * _tk;
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs;
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(Ui.DisplaySize, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        try
        {
            if (!Ui.Begin(TownWindow, flags | UiSuite.ModuleContext.Pass(TownWindow)))
                return;
            DrawTownCard(At, name, keys, card, fs, s, pal, a, open);
            if (others.Count > 0 && scene.Panels.Count > 0)
                DrawTownMenu(Spr, h / 448f, others, scene, fs, s, pal, a, now);
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar();
        }
    }

    private double _townMenuSince = -10, _townMenuDrawn = -10;

    /// <summary>The card's menu (Send / Receive Card, Party Invite, Inspect, Trade), over the card where the game's is:
    /// its panel in UI Suite's look, the lit row where the game's cursor bar is, and its entries (a greyed one, such as
    /// Party Invite when it can't be used, stays dim). Each entry's row is the game's: 20 high from its text's top.</summary>
    private void DrawTownMenu(Func<float, float, Vector2> spr, float ky, List<ScreenHook.Text> entries, GateScene scene,
        float fs, float s, MenuColors.Palette pal, float a, double now)
    {
        if (now - _townMenuDrawn > 0.25)
            _townMenuSince = now;
        _townMenuDrawn = now;
        var open = PopOpen(_townMenuSince);
        a *= open;
        // The panel the entries are in (else the largest).
        var panel = scene.Panels.OrderByDescending(r => entries.Count(t => t.Y >= r.Y && t.Y <= r.B) * 100000 + r.W * r.H).First();
        var p0 = spr(panel.X + 3, panel.Y + 3);
        var p1 = spr(panel.R - 3, panel.B - 3);
        var mid = (p0 + p1) / 2;
        p0 = mid + (p0 - mid) * (0.92f + 0.08f * open);
        p1 = mid + (p1 - mid) * (0.92f + 0.08f * open);
        ChaosGate.Draw.RectFilled(p0, p1, pal.Plate with { W = MathF.Max(pal.PlateAlpha, 0.94f) * a }, 6f * s);
        DrawEdge(p0, p1, s, pal, a);
        var rowH = 20f * ky;
        foreach (var t in entries.OrderBy(t => t.Y))
        {
            var top = spr(0, t.Y - 1).Y;
            var lit = scene.Bars.Any(b => t.Y >= b.Y - 4 && t.Y < b.Y + b.H - 4);
            if (lit)
            {
                var b0 = new Vector2(p0.X + 5f * s, top + 1f * s);
                var b1 = new Vector2(p1.X - 5f * s, top + rowH - 1f * s);
                ChaosGate.Draw.RectFilled(b0, b1, pal.Highlight with { W = 0.9f * a }, 4f * s);
                ChaosGate.Draw.Rect(b0, b1, pal.TrimBright with { W = a }, 4f * s, 1.25f * s);
                ChaosGate.Draw.Diamond(new Vector2(b0.X + 9f * s, (b0.Y + b1.Y) / 2), 3f * s, pal.TrimBright with { W = a });
            }
            var greyed = (t.Colour & 0xFFFFFF) is var rgb && (rgb & 0xFF) < 0x60 && ((rgb >> 8) & 0xFF) < 0x60 && ((rgb >> 16) & 0xFF) < 0x60;
            var ts = SuiteText.Measure(t.Value, Font.Body, fs);
            var c = greyed ? pal.Text with { W = 0.38f * a } : (lit ? pal.Heading : pal.Text) with { W = a };
            SuiteText.Text(new Vector2(p0.X + 22f * s, top + (rowH - ts.Y) / 2), c, t.Value, Font.Body, fs);
        }
    }

    /// <summary>A gauge of the card: its fill (0..1), its tint and the game's numbers under it ("137/137").</summary>
    private readonly record struct TownGauge(float Fill, Vector4 Colour, string Numbers);

    private sealed class TownCard
    {
        public readonly List<TownGauge> Gauges = new();
    }

    /// <summary>The card's gauges from the game's sprites: each white frame (the "HP" / "SP" plate, 84 x 16) with the
    /// tinted fill in it (85.., full at the frame's right less 2) and the sprite font's numbers under it.</summary>
    private static TownCard ReadTownCard(List<ScreenHook.Sprite> sprites)
    {
        var card = new TownCard();
        var frames = new List<ScreenHook.Sprite>();
        var fills = new List<ScreenHook.Sprite>();
        var numbers = new List<ScreenHook.Sprite>();
        foreach (var p in sprites)
        {
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.W) || !float.IsFinite(p.H) || p.Alpha == 0)
                continue;
            if (p.Str != null)
            {
                numbers.Add(p);
                continue;
            }
            var (r, g, b) = p.Tint;
            var white = r >= 0x78 && g >= 0x78 && b >= 0x78;
            if (white && p.W is >= 48 and <= 160 && p.H is >= 12 and <= 20)
                frames.Add(p);
            else if (!white && p.W is >= 0 and <= 160 && p.H is > 0 and <= 10)
                fills.Add(p);
        }
        foreach (var f in frames.OrderBy(f => f.Y))
        {
            // A gauge's frame has its fill in it (the menu's white pieces, its lit row and panel, have none).
            var at = fills.FindIndex(x => x.Y >= f.Y && x.Y < f.Y + f.H && x.X >= f.X && x.X < f.X + f.W);
            if (at < 0)
                continue;
            var fill = fills[at];
            var full = f.X + f.W - 2 - fill.X;
            var frac = full <= 0 ? 0f : Math.Clamp(fill.W / full, 0f, 1f);
            var colour = GemColour(fill.Tint);
            // Its numbers: the sprite strings on the row under it, left to right.
            var row = numbers.Where(n => n.Y >= f.Y + f.H - 6 && n.Y < f.Y + f.H + 10).OrderBy(n => n.X).Select(n => n.Str);
            card.Gauges.Add(new TownGauge(frac, colour, string.Concat(row).Trim()));
        }
        return card;
    }

    /// <summary>The card in UI Suite's look where the game's is (as the Chaos Gate's prompt): a name tab with the
    /// player's name, under it on a plate the HP and SP gauges with their numbers, and the key with what it does.</summary>
    private void DrawTownCard(Func<float, float, Vector2> at, ScreenHook.Text name, List<ScreenHook.Text> keys, TownCard card,
        float fs, float s, MenuColors.Palette pal, float a, float open)
    {
        var tp = at(name.X, name.Y) + new Vector2((1 - open) * -24f * s, 0);
        var ts = SuiteText.Measure(name.Value, Font.Body, fs * 1.05f);
        var lfs = fs * 0.78f;
        var labelW = MathF.Max(SuiteText.Measure("HP", Font.Body, lfs).X, SuiteText.Measure("SP", Font.Body, lfs).X);
        var numW = card.Gauges.Select(g => SuiteText.Measure(g.Numbers, Font.Body, lfs).X).DefaultIfEmpty(0).Max();
        var barW = fs * 5f;
        var rowsW = 12f * s + labelW + 8f * s + barW + (numW > 0 ? 8f * s + numW : 0) + 12f * s;
        var keyW = keys.Select(k => SuiteText.Measure(k.Value, Font.Body, fs).X + fs * 1.6f + 18f * s).DefaultIfEmpty(0).Max();
        var w = MathF.Max(ts.X + 46f * s, MathF.Max(rowsW, keyW) + 12f * s);
        var t0 = tp + new Vector2(-24f * s, -6f * s);
        var t1 = new Vector2(t0.X + w, tp.Y + ts.Y + 6f * s);
        ChaosGate.Draw.Gradient(t0, t1, pal.Tab with { W = a }, pal.Tab with { W = 0.5f * a }, pal.Tab with { W = 0.5f * a }, pal.Tab with { W = a });
        ChaosGate.Draw.Rect(t0, t1, pal.Edge with { W = a }, 4f * s, 1.25f * s);
        ChaosGate.Draw.Diamond(new Vector2(t0.X + 12f * s, (t0.Y + t1.Y) / 2), 3.5f * s, pal.TrimBright with { W = a });
        SuiteText.Text(tp, pal.Heading with { W = a }, name.Value, Font.Body, fs * 1.05f);
        if (card.Gauges.Count == 0 && keys.Count == 0)
            return;

        // The plate: the gauges, one row each, then the key's rows.
        var rowH = lfs * 1.45f;
        var keyH = fs * 1.35f;
        var r0 = new Vector2(t0.X + 6f * s, t1.Y + 2f * s);
        var r1 = new Vector2(t1.X - 6f * s, r0.Y + 6f * s + card.Gauges.Count * rowH + keys.Count * keyH + 6f * s);
        ChaosGate.Draw.RectFilled(r0, r1, pal.Plate with { W = pal.PlateAlpha * a }, 4f * s);
        ChaosGate.Draw.Rect(r0, r1, pal.Line with { W = 0.7f * a }, 4f * s, 1f * s);
        var y = r0.Y + 6f * s;
        for (var i = 0; i < card.Gauges.Count; i++)
        {
            var g = card.Gauges[i];
            var label = i == 0 ? "HP" : i == 1 ? "SP" : "";
            var x = r0.X + 12f * s;
            var lh = SuiteText.Measure("HP", Font.Body, lfs).Y;
            SuiteText.Text(new Vector2(x, y + (rowH - lh) / 2), pal.Heading with { W = a }, label, Font.Body, lfs);
            x += labelW + 8f * s;
            var bh = MathF.Max(4f * s, rowH * 0.42f);
            var b0 = new Vector2(x, y + (rowH - bh) / 2);
            var b1 = b0 + new Vector2(barW, bh);
            ChaosGate.Draw.RectFilled(b0, b1, pal.Plate with { W = 0.9f * a }, 2f * s);
            if (g.Fill > 0)
                ChaosGate.Draw.Gradient(b0, new Vector2(b0.X + barW * g.Fill, b1.Y), g.Colour with { W = a }, g.Colour with { W = a },
                    g.Colour with { W = 0.7f * a }, g.Colour with { W = 0.7f * a });
            ChaosGate.Draw.Rect(b0, b1, pal.Line with { W = a }, 2f * s, 1f * s);
            if (g.Numbers.Length > 0)
                SuiteText.Text(new Vector2(b1.X + 8f * s, y + (rowH - lh) / 2), pal.Text with { W = a }, g.Numbers, Font.Body, lfs);
            y += rowH;
        }
        foreach (var k in keys)
        {
            var kp = new Vector2(r0.X + 12f * s + fs * 1.25f, y + (keyH - fs * 1.1f) / 2);
            var c = new Vector2(kp.X - fs * 0.75f, kp.Y + fs * 0.55f);
            var rad = fs * 0.5f;
            Span<Vector2> ring = stackalloc Vector2[16];
            for (var i = 0; i < ring.Length; i++)
                ring[i] = c + new Vector2(MathF.Cos(i * MathF.Tau / ring.Length), MathF.Sin(i * MathF.Tau / ring.Length)) * rad;
            ChaosGate.Draw.Polygon(ring, pal.Highlight with { W = 0.9f * a });
            ChaosGate.Draw.Polyline(ring, pal.TrimBright with { W = a }, 1.25f * s, true);
            var ks = SuiteText.Measure("A", Font.Body, fs * 0.8f);
            SuiteText.Text(c - ks / 2, pal.Text with { W = a }, "A", Font.Body, fs * 0.8f);
            SuiteText.Text(kp, pal.Text with { W = a }, k.Value, Font.Body, fs);
            y += keyH;
        }
    }
}
