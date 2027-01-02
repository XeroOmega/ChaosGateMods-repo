using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>The Chaos Gate (its menu: Random Word / New Keyword / Word List / Warp History / Switch Server, Warp History,
/// the word screen with Part A / B / C, STATUS and "Warp to this server?"). Two ways:
/// <para>Own windows (GateWindows): while the game draws the gate, its texts are captured and every sprite it pushes is
/// recorded instead of drawn (ScreenHook, the gate's capture with sprite mode 3), and its description box at the bottom
/// is skipped. UI Suite draws the same screen from them in the menu's colours: each nine-piece panel of the game as a
/// panel at its place, its cursor bar as the lit row, its scroll bar, the STATUS plate, and the STATUS gems, every spot
/// of the grid as a jewel that is lit in the colour of the game's gem there (red, green, blue: the colour of its glow)
/// or stays dim where the game draws none. The game keeps every key and action.</para>
/// <para>Otherwise only its texts are captured and drawn sharp over the game's own panels.</para></summary>
internal sealed partial class Plugin
{
    private const string GateWindow = "Chaos Gate##UiMenu";
    private readonly List<ScreenHook.Text> _gateTexts = new();
    private readonly List<ScreenHook.Sprite> _gateSprites = new(), _gateSpritesRead = new();
    private readonly List<string> _gateBoxLines = new(), _gateBoxHeld = new();
    private ushort _gateSeen;
    private double _gateAt = -10, _gateBoxAt = -10;
    private byte _gateBoxSeen;
    private int _gateModeSet = -1;

    /// <summary>For the settings page: what the gate's own windows found this time.</summary>
    internal string GateNow { get; private set; } = "";

    // The game draws the gate in its 512 x 448 menu space, on the 4:3 picture in the middle of the screen.
    private const float GateW = 512f, GateH = 448f;
    // Its description box ("Warp to this server?") as the game places it under the word screen, in that space.
    private static readonly Vector2 GateBoxMin = new(39, 372), GateBoxMax = new(473, 438);

    private ushort _gateCardSeen;
    private double _gateCardAt = -10, _gateCardSince = -10, _gateCardDrawn = -10;
    private readonly List<ScreenHook.Text> _gateCardTexts = new();
    private const string GateCardWindow = "Chaos Gate prompt##UiMenu";

    /// <summary>The gate's prompt before its menu opens, in UI Suite's look where the game's card is: a name tab with
    /// the gate's name and, under it, the key and what it does (": Investigate"), opening as a window does.</summary>
    private void DrawGateCard(double now)
    {
        _screens.ReadCaptured(_gateCardTexts);
        var texts = _gateCardTexts.Where(t => float.IsFinite(t.X) && float.IsFinite(t.Y) && t.Value.Length > 0).OrderBy(t => t.Y).ToList();
        if (texts.Count == 0)
            return;
        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return;
        // It opens when it comes up (after a moment without it), as a window does.
        if (now - _gateCardDrawn > 0.25)
            _gateCardSince = now;
        _gateCardDrawn = now;
        Vector2 At(float x, float y) => HudSpace.ToScreen(area, x * ShopUnit, y * ShopUnit, HudSpace.Side.Left);
        var unit = area.Size.Y / (HudSpace.Height / ShopUnit);
        var fs = Math.Clamp(_config.GateTextSize * unit, 6f, 160f) * _tk;
        var s = unit / 2.4f * _config.Scale;
        Look("menu");
        var pal = Scheme;
        var open = PopOpen(_gateCardSince);
        var a = _config.Opacity * open;
        var title = texts[0];
        var rest = texts.Skip(1).ToList();

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs;
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(Ui.DisplaySize, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        try
        {
            if (!Ui.Begin(GateCardWindow, flags | UiSuite.ModuleContext.Pass(GateCardWindow)))
                return;
            // The name tab, where the game's text is (its left a little before it), sliding in as it opens.
            var tp = At(title.X, title.Y) + new Vector2((1 - open) * -24f * s, 0);
            var ts = SuiteText.Measure(title.Value, Font.Body, fs * 1.05f);
            var restW = rest.Select(r => SuiteText.Measure(r.Value, Font.Body, fs).X + fs * 1.6f).DefaultIfEmpty(0).Max();
            var w = MathF.Max(ts.X + 46f * s, restW + 24f * s);
            var t0 = tp + new Vector2(-24f * s, -6f * s);
            var t1 = new Vector2(t0.X + w, tp.Y + ts.Y + 6f * s);
            ChaosGate.Draw.Gradient(t0, t1, pal.Tab with { W = a }, pal.Tab with { W = 0.5f * a }, pal.Tab with { W = 0.5f * a }, pal.Tab with { W = a });
            ChaosGate.Draw.Rect(t0, t1, pal.Edge with { W = a }, 4f * s, 1.25f * s);
            ChaosGate.Draw.Diamond(new Vector2(t0.X + 12f * s, (t0.Y + t1.Y) / 2), 3.5f * s, pal.TrimBright with { W = a });
            SuiteText.Text(tp, pal.Heading with { W = a }, title.Value, Font.Body, fs * 1.05f);
            // Under it, on a plate: the key (the game shows its pad's A) and what it does.
            if (rest.Count > 0)
            {
                var r0 = new Vector2(t0.X + 6f * s, t1.Y + 2f * s);
                var lastY = At(0, rest[^1].Y).Y;
                var r1 = new Vector2(t1.X - 6f * s, lastY + fs * 1.25f + 4f * s);
                ChaosGate.Draw.RectFilled(r0, r1, pal.Plate with { W = pal.PlateAlpha * a }, 4f * s);
                ChaosGate.Draw.Rect(r0, r1, pal.Line with { W = 0.7f * a }, 4f * s, 1f * s);
                foreach (var r in rest)
                {
                    var p = At(r.X, r.Y);
                    var c = new Vector2(p.X - fs * 0.75f, p.Y + fs * 0.55f);
                    var rad = fs * 0.5f;
                    Span<Vector2> ring = stackalloc Vector2[16];
                    for (var i = 0; i < ring.Length; i++)
                        ring[i] = c + new Vector2(MathF.Cos(i * MathF.Tau / ring.Length), MathF.Sin(i * MathF.Tau / ring.Length)) * rad;
                    ChaosGate.Draw.Polygon(ring, pal.Highlight with { W = 0.9f * a });
                    ChaosGate.Draw.Polyline(ring, pal.TrimBright with { W = a }, 1.25f * s, true);
                    var ks = SuiteText.Measure("A", Font.Body, fs * 0.8f);
                    SuiteText.Text(c - ks / 2, pal.Text with { W = a }, "A", Font.Body, fs * 0.8f);
                    SuiteText.Text(p, pal.Text with { W = a }, r.Value, Font.Body, fs);
                }
            }
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar();
        }
    }

    /// <summary>For Mod Tools' dumps: the gate's scene as read from its sprites (game units).</summary>
    private string[] GateSceneProbe()
    {
        var sc = ReadScene(_gateSprites);
        string R(GateRect r) => $"{r.X:0},{r.Y:0} {r.W:0}x{r.H:0}";
        return sc.Panels.Select(r => "panel " + R(r)).Concat(sc.Bars.Select(r => "bar " + R(r)))
            .Concat(sc.Tracks.Select(r => "track " + R(r))).Concat(sc.Thumbs.Select(r => "thumb " + R(r)))
            .Concat(sc.Columns.Select(r => "column " + R(r))).Concat(sc.Plates.Select(p => $"plate {R(p.Rect)} {p.Text}"))
            .Concat(sc.Strings.Select(t => $"string {t.X:0},{t.Y:0} {t.Text}"))
            .Append($"gems {sc.Gems.Count}, other sprites {sc.Other}, at {_ctx.Game.Time - _gateAt:0.00} s ago").ToArray();
    }

    private void SetGateMode(int mode)
    {
        if (mode == _gateModeSet)
            return;
        _gateModeSet = mode;
        _screens.SetGateSprites(mode);
    }

    private void DrawGate()
    {
        GatePlusStatus(_ctx.Game.Time);
        if (!ReplaceChaosGate || !_screens.CanCapture || !_screens.GateHooked)
        {
            if (_screens.GateHooked)
                SetGateMode(0);
            GateNow = "";
            return;
        }
        // Windows+ drawing the gate: its own-windows captures, read into GameGate.View instead of drawn here.
        var plus = PlusGate;
        if (plus)
            GatePlusBegin(_ctx.Game.Time);
        var own = _config.GateWindows || plus;
        SetGateMode(own ? 3 : 0);
        // The gate's card: its prompt ("Chaos Gate: Investigate") before the menu opens, its name tab over the open
        // menu. Captured (texts kept, sprites skipped) while UI Suite draws the gate's windows.
        if (_screens.GateCardHooked)
        {
            _screens.SetGateCardSprites(own ? 1 : 0);
            if (own)
                _screens.CaptureGateCardFor(8);
        }
        // 8 of the game's frames ride out a stall of ours, as the shop's (3 let the game's own windows flash).
        _screens.CaptureGateFor(8);
        if (own && _screens.GateBoxHooked)
            _screens.HideGateBoxFor(30);
        var now = _ctx.Game.Time;
        var n = _screens.GateCaptures;
        if (n != _gateSeen)
        {
            _gateSeen = n;
            _gateAt = now;
        }
        var cn = _screens.GateCardCaptures;
        if (cn != _gateCardSeen)
        {
            _gateCardSeen = cn;
            _gateCardAt = now;
        }
        // The prompt: the card drawn without the gate's menu after it (whose capture would have taken the texts' place).
        if (own && _screens.GateCardHooked && now - _gateCardAt < 0.2 && now - _gateAt > 0.15)
        {
            // Not over the game's Options window (F1).
            if (OptionsUp)
                return;
            if (plus)
                GatePlusPrompt(now);
            else
                DrawGateCard(now);
            return;
        }
        if (now - _gateAt > 0.2)
            return;
        _screens.ReadCaptured(_gateTexts);
        if (own && _screens.ReadSprites(_gateSpritesRead))
        {
            _gateSprites.Clear();
            _gateSprites.AddRange(_gateSpritesRead);
        }
        if (_gateTexts.Count == 0 && (!own || _gateSprites.Count == 0))
            return;

        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return;
        if (!own)
        {
            Vector2 At(float x, float y) => HudSpace.ToScreen(area, x * ShopUnit, y * ShopUnit, HudSpace.Side.Centre);
            var unit = area.Size.Y / (HudSpace.Height / ShopUnit);
            DrawCapturedTexts(GateWindow, _gateTexts, At, unit, _config.GateTextSize, _config.GateTextNudge);
            return;
        }
        if (plus)
            GatePlusScreen(area, now);
        else
            DrawGateWindows(area, now);
    }

    private readonly record struct GateRect(float X, float Y, float W, float H)
    {
        public float R => X + W;
        public float B => Y + H;
        public bool Holds(float x, float y) => x >= X - 1 && x <= R + 1 && y >= Y - 1 && y <= B + 1;
    }

    private readonly record struct GateGem(float X, float Y, Vector4 Colour);
    private readonly record struct GatePlate(GateRect Rect, string Text);
    private readonly record struct GateString(float X, float Y, string Text, float Start);

    /// <summary>What the game drew for the gate, from its sprites: in the order it drew them.</summary>
    private sealed class GateScene
    {
        public readonly List<GateRect> Panels = new(), Bars = new(), Columns = new(), Tracks = new(), Thumbs = new();
        public readonly List<GatePlate> Plates = new();
        public readonly List<GateGem> Gems = new();
        public readonly List<GateString> Strings = new();
        public readonly List<ScreenHook.Sprite> Rest = new();
        public int Other;
    }

    private static bool SameImage(in ScreenHook.Sprite a, in ScreenHook.Sprite b) =>
        a.Image0 == b.Image0 && a.Image1 == b.Image1 && a.Image2 == b.Image2;

    /// <summary>The place of a piece run: from its first x, as wide as its widest row of pieces laid side by side. (A
    /// skipped push doesn't move the game's pen, so pieces after the first of a row keep the row's x; their widths and
    /// the rows' y are the game's.)</summary>
    private static GateRect Union(List<ScreenHook.Sprite> s, int from, int count)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, y1 = float.MinValue, w = 0;
        var rowY = float.NaN;
        var rowW = 0f;
        for (var i = from; i < from + count; i++)
        {
            x0 = Math.Min(x0, s[i].X);
            y0 = Math.Min(y0, s[i].Y);
            y1 = Math.Max(y1, s[i].Y + s[i].H);
            if (float.IsNaN(rowY) || Math.Abs(s[i].Y - rowY) > 0.5f)
            {
                rowY = s[i].Y;
                rowW = 0;
            }
            rowW += s[i].W;
            w = Math.Max(w, rowW);
        }
        return new GateRect(x0, y0, w, y1 - y0);
    }

    /// <summary>A run of <paramref name="count"/> sprites of one image whose parts (dl) are exactly <paramref name="parts"/>.</summary>
    private static bool Run(List<ScreenHook.Sprite> s, int i, int count, int firstPart, int lastPart)
    {
        if (i + count > s.Count)
            return false;
        var seen = 0;
        for (var k = i; k < i + count; k++)
        {
            if (!SameImage(s[i], s[k]) || s[k].Dl < firstPart || s[k].Dl > lastPart)
                return false;
            seen |= 1 << (s[k].Dl - firstPart);
        }
        return seen == (1 << (lastPart - firstPart + 1)) - 1;
    }

    internal static Vector4 GemColour((byte R, byte G, byte B) t) =>
        new(Math.Min(1f, t.R / 128f), Math.Min(1f, t.G / 128f), Math.Min(1f, t.B / 128f), 1f);

    private static GateScene ReadScene(List<ScreenHook.Sprite> s)
    {
        var scene = new GateScene();
        for (var i = 0; i < s.Count;)
        {
            var p = s[i];
            // A panel: its nine pieces (corners, edges, middle).
            if (p.Dl is >= 1 and <= 9 && Run(s, i, 9, 1, 9))
            {
                scene.Panels.Add(Union(s, i, 9));
                i += 9;
                continue;
            }
            // A STATUS column (the cyan frame of a row of gems): its eight pieces, no middle.
            if (p.Dl <= 7 && p.W >= 12 && Run(s, i, 8, 0, 7))
            {
                scene.Columns.Add(Union(s, i, 8));
                i += 8;
                continue;
            }
            // A title plate ("STATUS"): its caps 0x1A ... 0x1B, its letters A = 0 between them.
            if (p.Dl == 0x1A)
            {
                var j = i + 1;
                var text = new System.Text.StringBuilder();
                while (j < s.Count && j - i < 48 && SameImage(p, s[j]) && s[j].Dl != 0x1B)
                {
                    var d = s[j].Dl;
                    text.Append(d < 26 ? (char)('A' + d) : d is >= 26 and < 36 ? (char)('0' + d - 26) : ' ');
                    j++;
                }
                if (j < s.Count && s[j].Dl == 0x1B)
                {
                    // Its letters overlap by one (each 9 on from the last).
                    var r = Union(s, i, j - i + 1);
                    r = r with { W = Math.Max(p.W, r.W - (j - i)) };
                    scene.Plates.Add(new GatePlate(r, text.ToString().Trim()));
                    i = j + 1;
                    continue;
                }
            }
            // A cursor bar (its two ends and middle, 20 high) or a scroll bar's track (3, 4, 5) and thumb (0, 1, 2).
            if (i + 3 <= s.Count && SameImage(p, s[i + 1]) && SameImage(p, s[i + 2]))
            {
                var d = (p.Dl, s[i + 1].Dl, s[i + 2].Dl);
                if (d == (0, 1, 2) && p.H >= 18 && p.W >= 12)
                {
                    scene.Bars.Add(Union(s, i, 3));
                    i += 3;
                    continue;
                }
                if (p.W <= 10 && (d == (3, 4, 5) || d == (0, 1, 2)))
                {
                    (d == (3, 4, 5) ? scene.Tracks : scene.Thumbs).Add(Union(s, i, 3));
                    i += 3;
                    continue;
                }
            }
            // A STATUS gem: its stone (16 x 12, around its place) and its glow in its colour, just after.
            if (p.Dl == 0 && Math.Abs(p.W - 16) < 0.5f && Math.Abs(p.H - 12) < 0.5f && i + 1 < s.Count && s[i + 1].Dl == 1
                && Math.Abs(s[i + 1].X - p.X) < 0.5f && Math.Abs(s[i + 1].Y - p.Y) < 0.5f)
            {
                scene.Gems.Add(new GateGem(p.X, p.Y, GemColour(s[i + 1].Tint)));
                i += 2;
                continue;
            }
            if (p.Str is { Length: > 0 } str)
            {
                // Strings drawn one after another ("Lv." then "15"): the next starts where the last ended (its
                // characters are each a sprite's width).
                var x = p.X;
                if (scene.Strings.Count > 0 && scene.Strings[^1] is var last && Math.Abs(last.Y - p.Y) < 0.5f && Math.Abs(last.Start - p.X) < 0.5f)
                    x = last.X + last.Text.Length * p.W;
                scene.Strings.Add(new GateString(x, p.Y, str, p.X));
            }
            else if (p.Dl != 0x0A)   // the feather pointer: the lit row shows the cursor
            {
                scene.Other++;
                scene.Rest.Add(p);
            }
            i++;
        }
        return scene;
    }

    // ---- STATUS jewels -------------------------------------------------------------------------------------------

    /// <summary>A cut's outline round its centre (radius 1, y down) and its table's size: five cuts.</summary>
    private static readonly (Vector2[] Outline, float Table)[] Cuts = BuildCuts();

    private static (Vector2[], float)[] BuildCuts()
    {
        Vector2[] Ring(int n, float rot, float sx = 1, float sy = 1) => Enumerable.Range(0, n)
            .Select(i => { var t = rot + i * MathF.Tau / n; return new Vector2(MathF.Cos(t) * sx, MathF.Sin(t) * sy); }).ToArray();
        return new[]
        {
            (Ring(8, MathF.PI / 8), 0.52f),                          // round brilliant
            (Ring(6, -MathF.PI / 2), 0.5f),                          // hexagon
            (new[] { new Vector2(-0.62f, -0.95f), new Vector2(0.62f, -0.95f), new Vector2(0.95f, -0.62f), new Vector2(0.95f, 0.62f),
                     new Vector2(0.62f, 0.95f), new Vector2(-0.62f, 0.95f), new Vector2(-0.95f, 0.62f), new Vector2(-0.95f, -0.62f) }
                .Select(v => v * new Vector2(0.85f, 0.72f)).ToArray(), 0.55f),   // emerald cut
            (Ring(4, -MathF.PI / 2, 0.72f, 1.05f), 0.42f),           // marquise (a long diamond)
            (Ring(3, -MathF.PI / 2, 1.05f, 1.05f), 0.45f),           // trillion
        };
    }

    /// <summary>Which cut a spot's jewel is: a lit gem by its colour (ruby, emerald, sapphire: two cuts each, by its
    /// spot), an empty setting by its spot.</summary>
    private static int CutOf(Vector4 c, int col, int row)
    {
        var alt = (col + row) & 1;
        if (c.W <= 0)
            return (col * 3 + row * 2) % Cuts.Length;
        var family = c.X >= c.Y && c.X >= c.Z ? 0 : c.Y >= c.Z ? 1 : 2;
        return family switch { 0 => alt == 0 ? 1 : 4, 1 => alt == 0 ? 2 : 3, _ => alt == 0 ? 0 : 3 };
    }

    /// <summary>One jewel: faceted (each facet lit from the top left), its table, a rim, a soft glow and a sparkle that
    /// twinkles; an empty setting for a spot without a gem.</summary>
    private static void DrawJewel(Vector2 at, float r, Vector4 c, int col, int row, MenuColors.Palette pal, float a, float s, double now)
    {
        var (shape, table) = Cuts[CutOf(c, col, row)];
        var n = shape.Length;
        Span<Vector2> outer = stackalloc Vector2[n];
        Span<Vector2> inner = stackalloc Vector2[n];
        if (c.W <= 0)
        {
            var rr = r * 0.8f;
            for (var i = 0; i < n; i++)
            {
                outer[i] = at + shape[i] * rr;
                inner[i] = at + shape[i] * rr * table;
            }
            ChaosGate.Draw.Polygon(outer, pal.Plate with { W = 0.95f * a });
            ChaosGate.Draw.Polyline(outer, pal.TextDim with { W = 0.4f * a }, 1f * s, true);
            ChaosGate.Draw.Polyline(inner, pal.TextDim with { W = 0.16f * a }, 1f * s, true);
            return;
        }
        Vector4 Shade(float k) => new(Math.Clamp(c.X * k, 0, 1), Math.Clamp(c.Y * k, 0, 1), Math.Clamp(c.Z * k, 0, 1), a);
        // The glow under it.
        for (var g = 0; g < 2; g++)
        {
            Span<Vector2> halo = stackalloc Vector2[n];
            var k = g == 0 ? 2.0f : 1.5f;
            for (var i = 0; i < n; i++)
                halo[i] = at + shape[i] * r * k;
            ChaosGate.Draw.Polygon(halo, c with { W = (g == 0 ? 0.08f : 0.16f) * a });
        }
        for (var i = 0; i < n; i++)
        {
            outer[i] = at + shape[i] * r;
            inner[i] = at + shape[i] * r * table + new Vector2(-0.08f, -0.1f) * r;
        }
        ChaosGate.Draw.Polygon(outer, Shade(0.38f));
        // Facets: between each outer edge and the table's, lit by how much they face the top left.
        var light = Vector2.Normalize(new Vector2(-0.6f, -0.8f));
        for (var i = 0; i < n; i++)
        {
            var j = (i + 1) % n;
            var mid = (shape[i] + shape[j]) * 0.5f;
            var face = mid.LengthSquared() > 0 ? Vector2.Normalize(mid) : Vector2.Zero;
            var lit = 0.55f + 0.55f * Vector2.Dot(face, light);
            ChaosGate.Draw.Triangle(outer[i], outer[j], inner[j], Shade(lit));
            ChaosGate.Draw.Triangle(outer[i], inner[j], inner[i], Shade(lit * 0.85f));
        }
        var tableC = Vector4.Lerp(Shade(1.05f), new Vector4(1, 1, 1, a), 0.22f);
        ChaosGate.Draw.Polygon(inner, tableC);
        for (var i = 0; i < n; i++)
            ChaosGate.Draw.Line(inner[i], outer[i], Shade(1.25f) with { W = 0.45f * a }, 0.75f * s);
        ChaosGate.Draw.Polyline(outer, Shade(0.25f), 1f * s, true);
        // A bright edge along its top left.
        for (var i = 0; i < n; i++)
        {
            var j = (i + 1) % n;
            var mid = Vector2.Normalize((shape[i] + shape[j]) * 0.5f + new Vector2(1e-4f));
            if (Vector2.Dot(mid, light) > 0.35f)
                ChaosGate.Draw.Line(outer[i], outer[j], new Vector4(1, 1, 1, 0.55f * a), 0.9f * s);
        }
        // The sparkle: a small four-point star on the table, twinkling out of step with its neighbours.
        var tw = 0.5f + 0.5f * MathF.Sin((float)now * 2.3f + col * 1.7f + row * 2.9f);
        var sp = at + new Vector2(-0.28f, -0.32f) * r;
        var sl = r * (0.35f + 0.35f * tw);
        var sw = r * 0.08f;
        var white = new Vector4(1, 1, 1, (0.45f + 0.5f * tw) * a);
        ChaosGate.Draw.Triangle(sp + new Vector2(0, -sl), sp + new Vector2(sw, 0), sp + new Vector2(-sw, 0), white);
        ChaosGate.Draw.Triangle(sp + new Vector2(0, sl), sp + new Vector2(-sw, 0), sp + new Vector2(sw, 0), white);
        ChaosGate.Draw.Triangle(sp + new Vector2(-sl, 0), sp + new Vector2(0, sw), sp + new Vector2(0, -sw), white);
        ChaosGate.Draw.Triangle(sp + new Vector2(sl, 0), sp + new Vector2(0, -sw), sp + new Vector2(0, sw), white);
    }

    /// <summary>The rune line: one closed loop through the STATUS columns. It goes down the first column, up the next,
    /// and so on, passing each spot on alternate sides, then comes back through them all on the other side, so the two
    /// strands weave round every jewel; small runes drift along it. Near a gem it takes on that gem's colour.</summary>
    private static void DrawRuneLoop(List<float> xs, List<float> ys, float amp, float step, List<(Vector2 At, Vector4 Colour)> gems,
        MenuColors.Palette pal, float a, float s, double now)
    {
        if (xs.Count == 0 || ys.Count == 0)
            return;
        var top = ys[0] - step * 0.75f;
        var bottom = ys[^1] + step * 0.75f;
        var ctl = new List<Vector2>();
        void Column(int c, bool down, int phase)
        {
            var x = xs[c];
            var rows = Enumerable.Range(0, ys.Count);
            if (!down)
                rows = rows.Reverse();
            // In and out a little apart for the two strands, so they cross rather than run together.
            var edge = phase == 0 ? 0.0f : step * 0.32f;
            ctl.Add(new Vector2(x, down ? top - edge : bottom + edge));
            foreach (var r in rows)
                ctl.Add(new Vector2(x + amp * (((r + phase) & 1) == 0 ? -1 : 1), ys[r]));
            ctl.Add(new Vector2(x, down ? bottom + edge : top - edge));
        }
        for (var c = 0; c < xs.Count; c++)
            Column(c, (c & 1) == 0, 0);
        for (var c = xs.Count - 1; c >= 0; c--)
            Column(c, (c & 1) != 0, 1);

        // A closed Catmull-Rom curve through them.
        var pts = new List<Vector2>();
        var m = ctl.Count;
        for (var i = 0; i < m; i++)
        {
            Vector2 P(int k) => ctl[((k % m) + m) % m];
            var (p0, p1, p2, p3) = (P(i - 1), P(i), P(i + 1), P(i + 2));
            for (var k = 0; k < 8; k++)
            {
                var t = k / 8f;
                var t2 = t * t;
                var t3 = t2 * t;
                pts.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
            }
        }
        var reach = step * 1.15f;
        Vector4 ColourAt(Vector2 p, float baseA)
        {
            // A pale rune silver of the menu's own colours, so every gem's colour shows on it (a red menu's red line
            // couldn't turn red by a ruby).
            var c = Vector4.Lerp(pal.TextDim, pal.Text, 0.35f) with { W = baseA * 0.8f };
            var best = 0f;
            var bc = c;
            foreach (var g in gems)
            {
                var w = 1f - Vector2.Distance(p, g.At) / reach;
                if (w > best)
                {
                    best = w;
                    bc = g.Colour;
                }
            }
            if (best <= 0)
                return c;
            best = best * best * (3 - 2 * best);
            return Vector4.Lerp(c, bc with { W = Math.Min(1f, baseA + 0.45f) }, best);
        }
        var n = pts.Count;
        for (var i = 0; i < n; i++)
        {
            var p = pts[i];
            var q = pts[(i + 1) % n];
            var c = ColourAt((p + q) * 0.5f, 0.5f * a);
            ChaosGate.Draw.Line(p, q, c with { W = c.W * 0.3f }, 3.5f * s);
            ChaosGate.Draw.Line(p, q, c, 1.2f * s);
        }
        // Runes along it: a tick, a chevron, a small diamond, then a gap, drifting slowly round the loop.
        var spacing = 11f * s;
        var walked = -(float)(now * 9.0 % (spacing * 4));
        var glyph = 0;
        for (var i = 0; i < n; i++)
        {
            var p = pts[i];
            var q = pts[(i + 1) % n];
            var len = Vector2.Distance(p, q);
            if (len <= 0)
                continue;
            var dir = (q - p) / len;
            var nrm = new Vector2(-dir.Y, dir.X);
            while (walked + spacing <= len)
            {
                walked += spacing;
                var at = p + dir * walked;
                var c = ColourAt(at, 0.75f * a);
                var h = 2.6f * s;
                switch (glyph++ & 3)
                {
                    case 0:
                        ChaosGate.Draw.Line(at - nrm * h, at + nrm * h, c, 1f * s);
                        break;
                    case 1:
                        ChaosGate.Draw.Line(at - dir * h + nrm * h, at + dir * h * 0.4f, c, 1f * s);
                        ChaosGate.Draw.Line(at - dir * h - nrm * h, at + dir * h * 0.4f, c, 1f * s);
                        break;
                    case 2:
                        ChaosGate.Draw.Diamond(at, h * 0.75f, c);
                        break;
                }
            }
            walked -= len;
        }
    }

    /// <summary>A Shift-JIS Greek capital (83 9F .. 83 B6, the words' ranks) as its letter.</summary>
    private static string GreekOf(byte b) => ((char)(b <= 0xAF ? 0x391 + (b - 0x9F) : 0x3A3 + (b - 0xB0))).ToString();

    private static Vector4 ElementColour(string name) => name.Trim().ToLowerInvariant() switch
    {
        "fire" => new Vector4(1f, 0.42f, 0.25f, 1f),
        "water" => new Vector4(0.35f, 0.62f, 1f, 1f),
        "wood" => new Vector4(0.4f, 0.9f, 0.4f, 1f),
        "earth" => new Vector4(0.85f, 0.65f, 0.32f, 1f),
        "thunder" or "lightning" => new Vector4(1f, 0.9f, 0.3f, 1f),
        "wind" => new Vector4(0.6f, 1f, 0.82f, 1f),
        "darkness" or "dark" => new Vector4(0.72f, 0.45f, 1f, 1f),
        "light" => new Vector4(1f, 1f, 0.8f, 1f),
        _ => Vector4.Zero,
    };

    /// <summary>The description box, while the game draws it for the gate (its lines kept a moment over a page turn),
    /// into <see cref="_gateBoxLines"/>; false while it isn't up.</summary>
    private bool ReadGateBox(double now)
    {
        if (!_screens.GateBoxHooked)
            return false;
        var bn = _screens.GateBoxDrawnCount;
        if (bn != _gateBoxSeen)
        {
            _gateBoxSeen = bn;
            _gateBoxAt = now;
        }
        if (now - _gateBoxAt < BoxLive && _screens.ReadTextWindow(false, out var title, _gateBoxLines, out _))
        {
            if (title.Length > 0)
                _gateBoxLines.Insert(0, title);
            _gateBoxHeld.Clear();
            _gateBoxHeld.AddRange(_gateBoxLines);
            return _gateBoxLines.Count > 0;
        }
        if (now - _gateBoxAt < BoxLive && _gateBoxHeld.Count > 0)
        {
            _gateBoxLines.Clear();
            _gateBoxLines.AddRange(_gateBoxHeld);
            return true;
        }
        return false;
    }

    private void DrawGateWindows((Vector2 Pos, Vector2 Size, float K) area, double now)
    {
        var scene = ReadScene(_gateSprites);
        // The game's 512 x 448 on the 4:3 picture in the middle (as it draws the gate; its other HUD fills 16:9).
        var h = area.Size.Y;
        var kx = h * 4f / 3f / GateW;
        var ky = h / GateH;
        var cx = area.Pos.X + area.Size.X / 2;
        Vector2 G(float x, float y) => new(cx + (x - GateW / 2) * kx, area.Pos.Y + y * ky);
        var unit = ky;

        var boxLive = ReadGateBox(now);
        GateNow = $"{scene.Panels.Count} panels, {scene.Bars.Count} cursor bars, {scene.Columns.Count} gem columns, "
            + $"{scene.Gems.Count} gems lit, {_gateTexts.Count} texts{(boxLive ? ", the description box" : "")}";

        Look("menu");
        var pal = Scheme;
        var a = _config.Opacity;
        var s = unit / 2.4f * _config.Scale;
        var fs = Math.Clamp(_config.GateTextSize * unit, 6f, 160f) * _tk;
        var nudge = new Vector2(0, _config.GateTextNudge * unit);

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs;
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(Ui.DisplaySize, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        try
        {
            if (!Ui.Begin(GateWindow, flags | UiSuite.ModuleContext.Pass(GateWindow)))
                return;

            void Panel(GateRect r, float inset)
            {
                var p0 = G(r.X + inset, r.Y + inset);
                var p1 = G(r.R - inset, r.B - inset);
                BasicStyle.Plate(p0, p1, s, pal, a);
                DrawEdge(p0, p1, s, pal, a);
            }

            // Panels as the game places them (a little inside its art's outer glow).
            foreach (var r in scene.Panels)
                Panel(r, 3f);
            if (boxLive)
                Panel(new GateRect(GateBoxMin.X, GateBoxMin.Y, GateBoxMax.X - GateBoxMin.X, GateBoxMax.Y - GateBoxMin.Y), 3f);

            // The gate's name tab ("Chaos Gate", the game's card), over the top left panel's top edge at its left.
            if (_screens.GateCardHooked && scene.Panels.Count > 0)
            {
                var top = scene.Panels.OrderBy(r => r.Y).ThenBy(r => r.X).First();
                var tfs = fs * 1.05f;
                const string name = "Chaos Gate";
                var ts = SuiteText.Measure(name, Font.Body, tfs);
                var t0 = G(top.X + 3, top.Y + 3) + new Vector2(10f * s, -ts.Y - 12f * s);
                var t1 = t0 + new Vector2(ts.X + 34f * s, ts.Y + 10f * s);
                ChaosGate.Draw.Gradient(t0, t1, pal.Tab with { W = a }, pal.Tab with { W = 0.55f * a }, pal.Tab with { W = 0.55f * a }, pal.Tab with { W = a });
                ChaosGate.Draw.Rect(t0, t1, pal.Edge with { W = a }, 4f * s, 1.25f * s);
                ChaosGate.Draw.Diamond(new Vector2(t0.X + 10f * s, (t0.Y + t1.Y) / 2), 3.5f * s, pal.TrimBright with { W = a });
                SuiteText.Text(new Vector2(t0.X + 20f * s, (t0.Y + t1.Y - ts.Y) / 2), pal.Heading with { W = a }, name, Font.Body, tfs);
            }

            // Scroll bars (Warp History).
            foreach (var r in scene.Tracks)
                ChaosGate.Draw.RectFilled(G(r.X + 2, r.Y), G(r.R - 2, r.B), pal.Track with { W = 0.9f * a }, 3f * s);
            foreach (var r in scene.Thumbs)
                ChaosGate.Draw.RectFilled(G(r.X + 2, r.Y + 1), G(r.R - 2, r.B - 1), pal.TrimBright with { W = 0.85f * a }, 3f * s);

            // The lit row.
            foreach (var r in scene.Bars)
            {
                var b0 = G(r.X, r.Y + 1);
                var b1 = G(r.R, r.B - 1);
                ChaosGate.Draw.RectFilled(b0, b1, pal.Highlight with { W = 0.9f * a }, 4f * s);
                ChaosGate.Draw.Rect(b0, b1, pal.TrimBright with { W = a }, 4f * s, 1.5f * s);
            }

            // Title plates (STATUS), on the panel's top edge as the game's.
            foreach (var pl in scene.Plates)
            {
                var p0 = G(pl.Rect.X, pl.Rect.Y);
                var p1 = G(pl.Rect.R, pl.Rect.B);
                ChaosGate.Draw.RectFilled(p0, p1, pal.Tab with { W = a }, 4f * s);
                ChaosGate.Draw.Rect(p0, p1, pal.Edge with { W = a }, 4f * s, 1f * s);
                var pfs = (p1.Y - p0.Y) * 0.72f;
                var spaced = string.Join(" ", pl.Text.ToCharArray());
                var ts = SuiteText.Measure(spaced, Font.Body, pfs);
                SuiteText.Text(new Vector2((p0.X + p1.X - ts.X) / 2, (p0.Y + p1.Y - ts.Y) / 2), pal.Heading with { W = a }, spaced, Font.Body, pfs);
            }

            // STATUS: every spot of the grid (a column per frame, a row per label beside it) as a jewel, lit in the
            // colour of the game's gem at that spot, an empty setting where it draws none; a rune line snakes between
            // them in one closed loop, taking on the colour of the gem it passes.
            if (scene.Columns.Count > 0)
            {
                var first = scene.Columns.MinBy(c => c.X);
                var host = scene.Panels.FirstOrDefault(p => p.Holds(first.X, first.Y + first.H / 2));
                var rows = _gateTexts.Where(t => host.W > 0 ? host.Holds(t.X, t.Y) && t.X < first.X : t.X < first.X && t.Y >= first.Y && t.Y <= first.B)
                    .Select(t => t.Y + 8f).Distinct().OrderBy(y => y).ToList();
                if (rows.Count == 0)
                    rows = scene.Gems.Select(g => g.Y).Distinct().OrderBy(y => y).ToList();
                var cols = scene.Columns.OrderBy(c => c.X).ToList();
                foreach (var col in cols)
                {
                    var c0 = G(col.X + 2, col.Y + 2);
                    var c1 = G(col.R - 2, col.B - 2);
                    ChaosGate.Draw.RectFilled(c0, c1, pal.Edge with { W = 0.55f * a }, 5f * s);
                    ChaosGate.Draw.Rect(c0, c1, pal.Line with { W = a }, 5f * s, 1.25f * s);
                }
                // Each spot: its place on screen and the gem there (none: W 0).
                var spots = new List<(Vector2 At, Vector4 Colour, int Col, int Row)>();
                for (var ci = 0; ci < cols.Count; ci++)
                {
                    var x = cols[ci].X + cols[ci].W / 2;
                    for (var ri = 0; ri < rows.Count; ri++)
                    {
                        var gem = scene.Gems.FirstOrDefault(g => Math.Abs(g.X - x) < 10 && Math.Abs(g.Y - rows[ri]) < 9);
                        spots.Add((G(x, rows[ri]), gem.Colour, ci, ri));
                    }
                }
                if (rows.Count > 0)
                {
                    var colW = (G(cols[0].R, 0).X - G(cols[0].X, 0).X);
                    var step = rows.Count > 1 ? G(0, rows[1]).Y - G(0, rows[0]).Y : 20 * unit;
                    DrawRuneLoop(cols.Select(c => G(c.X + c.W / 2, 0).X).ToList(), rows.Select(y => G(0, y).Y).ToList(),
                        colW * 0.27f, step, spots.Where(p => p.Colour.W > 0).Select(p => (p.At, p.Colour)).ToList(), pal, a, s, now);
                }
                var r0 = 4.2f * unit;
                foreach (var sp in spots)
                    DrawJewel(sp.At, r0, sp.Colour, sp.Col, sp.Row, pal, a, s, now);
            }

            // The texts, at the game's places: its white in the menu's ink, its grey dimmed, its colours (Part A / B /
            // C) kept; a mark the font has no letter for (a word's rank) as a small triangle.
            foreach (var t in _gateTexts)
            {
                var gc = GateColour(t.Colour);
                if (gc.W <= 0.01f)
                    continue;
                var r = (t.Colour) & 0xFF;
                var g = (t.Colour >> 8) & 0xFF;
                var b = (t.Colour >> 16) & 0xFF;
                var grey = r == g && g == b;
                var lit = scene.Bars.Any(bar => t.Y >= bar.Y - 2 && t.Y <= bar.Y + 4 && t.X >= bar.X - 2 && t.X <= bar.R);
                // The game greys what can't be picked yet (a server above your level: its colour at half alpha,
                // 40808080) the same on the lit row: drawn in the menu's dim ink and faint, as in the game.
                var alpha = t.Colour >> 24;
                var unavailable = alpha is > 0 and < 0x70;
                var colour = unavailable ? pal.TextDim : !grey ? gc : r >= 0x70 || lit ? pal.Text : pal.TextDim;
                colour.W = unavailable ? Math.Min(colour.W, 0.5f) * a : Math.Min(colour.W, gc.W) * a;
                var tfs = fs * (float.IsFinite(t.Scale) && t.Scale > 0 ? t.Scale : 1f);
                var pos = G(t.X, t.Y) + nudge;
                var greek = t.Raw is { Length: 2 } gr && gr[0] == 0x83 && gr[1] is >= 0x9F and <= 0xB6 && gr[1] != 0xA2 ? GreekOf(gr[1]) : null;
                if (greek != null)
                {
                    SuiteText.Text(pos, colour, greek, Font.Body, tfs);
                    continue;
                }
                if (t.Raw != null && t.Value.All(ch => ch == '\uFFFD' || char.IsWhiteSpace(ch)))
                {
                    // Δ (Shift-JIS 83 A2), the rank most words have, and any mark the font has no letter for.
                    var m = tfs * 0.3f;
                    var mc = pos + new Vector2(m * 1.2f, tfs * 0.55f);
                    Span<Vector2> tri = stackalloc Vector2[] { mc + new Vector2(0, -m), mc + new Vector2(m, m * 0.8f), mc + new Vector2(-m, m * 0.8f) };
                    ChaosGate.Draw.Polyline(tri, colour, 1.5f * s, true);
                    continue;
                }
                SuiteText.Text(pos, colour, t.Value, Font.Body, tfs);
                // The element's mark after its name.
                if (ElementColour(t.Value) is { W: > 0 } ec && _gateTexts.Any(o => o.Value.StartsWith("Element", StringComparison.Ordinal)))
                {
                    var w = SuiteText.Measure(t.Value, Font.Body, tfs).X;
                    var ec0 = pos + new Vector2(w + tfs * 0.55f, tfs * 0.55f);
                    ChaosGate.Draw.Diamond(ec0, tfs * 0.42f, ec with { W = 0.25f * a });
                    ChaosGate.Draw.Diamond(ec0, tfs * 0.26f, ec with { W = a });
                }
            }
            // The game's sprite-font strings ("Lv. 15").
            foreach (var st in scene.Strings)
                SuiteText.Text(G(st.X, st.Y) + nudge, pal.Text with { W = a }, st.Text, Font.Body, fs);

            // The description box's lines, centred: the words (the first of two) in the game's blue, the question under.
            if (boxLive)
            {
                var lineH = fs * 1.3f;
                var top = (G(0, GateBoxMin.Y).Y + G(0, GateBoxMax.Y).Y) / 2 - lineH * _gateBoxLines.Count / 2;
                var mid = (G(GateBoxMin.X, 0).X + G(GateBoxMax.X, 0).X) / 2;
                for (var i = 0; i < _gateBoxLines.Count; i++)
                {
                    var line = _gateBoxLines[i];
                    // The word's rank mark in front (Δ: the font has no letter for the game's), as on the word screen.
                    var mark = line.StartsWith("??", StringComparison.Ordinal) || line.StartsWith('\uFFFD') || line.StartsWith('\u25B3') || line.StartsWith('\u0394');
                    if (mark)
                        line = line.TrimStart('?', '\uFFFD', '\u25B3', '\u0394').TrimStart();
                    var markW = mark ? fs * 1.1f : 0f;
                    var w = SuiteText.Measure(line, Font.Body, fs).X + markW;
                    var c = _gateBoxLines.Count > 1 && i == 0 ? GateColour(0x80805030) with { W = a } : pal.Text with { W = a };
                    var x = MathF.Round(mid - w / 2);
                    var y = top + i * lineH;
                    if (mark)
                    {
                        var m = fs * 0.3f;
                        var mc = new Vector2(x + m * 1.2f, y + fs * 0.55f);
                        Span<Vector2> tri = stackalloc Vector2[] { mc + new Vector2(0, -m), mc + new Vector2(m, m * 0.8f), mc + new Vector2(-m, m * 0.8f) };
                        ChaosGate.Draw.Polyline(tri, c, 1.5f * s, true);
                    }
                    SuiteText.Text(new Vector2(x + markW, y), c, line, Font.Body, fs);
                }
            }
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar();
        }
    }

    /// <summary>Captured game texts drawn sharp at the game's places and colours, in one see-through window over the
    /// whole screen (nothing to click: the game's own cursor and keys stay; text of any size or nudge isn't cut off).
    /// The size is the window's own setting in the game's units, times each text's own scale. <paramref name="gameWidth"/>:
    /// each line centred on the game's (its width in pixels as the game draws it).</summary>
    private static void DrawCapturedTexts(string window, List<ScreenHook.Text> texts, Func<float, float, Vector2> at, float unit, float size, float nudge,
        Func<ScreenHook.Text, float>? gameWidth = null)
    {
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs;
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(Ui.DisplaySize, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        try
        {
            if (Ui.Begin(window, flags | UiSuite.ModuleContext.Pass(window)))
            {
                foreach (var t in texts)
                {
                    var c = GateColour(t.Colour);
                    if (c.W <= 0.01f)
                        continue;
                    var fs = Math.Clamp(size * (float.IsFinite(t.Scale) && t.Scale > 0 ? t.Scale : 1f) * unit, 6f, 160f);
                    var p = at(t.X, t.Y) + new Vector2(0, nudge * unit);
                    if (gameWidth != null)
                        p.X += (gameWidth(t) - SuiteText.Measure(t.Value, Font.Body, fs).X) * 0.5f;
                    SuiteText.Text(p, c, t.Value, Font.Body, fs);
                }
            }
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar();
        }
    }

    /// <summary>The game's own colour (the PS2's: 0x80 is full), its alpha byte the fade-in.</summary>
    private static Vector4 GateColour(uint rgba)
    {
        float C(int shift) => Math.Min(1f, ((rgba >> shift) & 0xFF) / 128f);
        var a = (rgba >> 24) == 0 ? 1f : C(24);
        return new Vector4(C(0), C(8), C(16), a);
    }
}
