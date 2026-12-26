using System.Numerics;
using System.Text;
using ChaosGate;

namespace UiSuite;

/// <summary>
/// UI Suite's text: drawn in BIZ UD Gothic (the font HD Text draws the game's text with) at the exact pixel size each
/// window asks for, so it stays sharp at any size, with a slight shadow. The font is embedded; its glyphs are drawn into
/// one texture per size on a worker (a few sizes at a time). Until a size is ready, for characters the font lacks, or
/// with the setting off, the overlay's own (ImGui) text is drawn instead, as before.
/// </summary>
internal static class SuiteText
{
    /// <summary>Draw in the HD font (else the overlay's text).</summary>
    public static bool HdFont { get; set; } = true;
    /// <summary>A slight shadow under the text drawn through <see cref="Text"/>.</summary>
    public static bool Shadow { get; set; } = true;
    /// <summary>Frames drawn (set by the suite each frame): a texture shows from the frame after it is made.</summary>
    public static int Frame;

    private static TtfFont? _regular, _bold;
    private static bool _loaded;
    private static string _status = "not loaded yet";
    public static string Status => _status;

    private static TtfFont? FontFor(Font font)
    {
        if (!_loaded)
        {
            _loaded = true;
            try
            {
                _regular = new TtfFont(Resource("fonts/BIZUDGothic-Regular-subset.ttf"));
                _bold = new TtfFont(Resource("fonts/BIZUDGothic-Bold-subset.ttf"));
                _status = "ready";
            }
            catch (Exception ex)
            {
                _regular = _bold = null;
                _status = "the font could not be read (" + ex.Message + "); the overlay's text is used";
            }
        }
        return font == Font.Display ? _bold ?? _regular : _regular;
    }

    private static byte[] Resource(string name)
    {
        using var s = typeof(SuiteText).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        var b = new byte[s.Length];
        s.ReadExactly(b);
        return b;
    }

    // ---- Drawing --------------------------------------------------------------------------------------------------

    /// <summary>As ChaosGate.Draw.Text, in the HD font when it can, with the shadow when it is on.</summary>
    public static void Text(Vector2 pos, Vector4 color, string text, Font font = Font.Body, float size = 0f, bool foreground = false)
    {
        (font, size) = Resolve(font, size);
        if (Shadow && color.W > 0.05f && !string.IsNullOrEmpty(text))
        {
            var o = ShadowOffset(size);
            Plain(pos + new Vector2(o, o), new Vector4(0, 0, 0, 0.55f * color.W), text, font, size, foreground);
        }
        Plain(pos, color, text, font, size, foreground);
    }

    /// <summary>As ChaosGate.Draw.Text in the HD font when it can, no shadow added (for parts with their own).</summary>
    public static void Plain(Vector2 pos, Vector4 color, string text, Font font = Font.Body, float size = 0f, bool foreground = false)
    {
        if (string.IsNullOrEmpty(text))
            return;
        var (f, sz) = Resolve(font, size);
        if (Atlas(f, sz, text) is not { } at || !at.Draw(pos, color, text, 0f, foreground))
            ChaosGate.Draw.Text(pos, color, text, font, size, foreground);
    }

    /// <summary>As ChaosGate.Draw.TextSpaced (extra space after each letter), with the shadow; returns its width.</summary>
    public static float TextSpaced(Vector2 pos, Vector4 color, string text, float spacing, Font font = Font.Body, float size = 0f, bool foreground = false)
    {
        if (string.IsNullOrEmpty(text))
            return 0;
        (font, size) = Resolve(font, size);
        if (Atlas(font, size, text) is { } at && at.Ready)
        {
            if (Shadow && color.W > 0.05f)
            {
                var o = ShadowOffset(size);
                at.Draw(pos + new Vector2(o, o), new Vector4(0, 0, 0, 0.55f * color.W), text, spacing, foreground);
            }
            at.Draw(pos, color, text, spacing, foreground);
            return at.Width(text, spacing);
        }
        if (Shadow && color.W > 0.05f)
        {
            var o = ShadowOffset(size);
            ChaosGate.Draw.TextSpaced(pos + new Vector2(o, o), new Vector4(0, 0, 0, 0.55f * color.W), text, spacing, font, size, foreground);
        }
        return ChaosGate.Draw.TextSpaced(pos, color, text, spacing, font, size, foreground);
    }

    /// <summary>The size <see cref="Text"/> draws the text at (width, line height; lines one under another).</summary>
    public static Vector2 Measure(string text, Font font, float size)
    {
        if (Covers(font, size, text) is { } ttf)
        {
            var scale = MathF.Round(size) / (ttf.Ascent - ttf.Descent);
            float w = 0, line = 0;
            var lines = 1;
            foreach (var r in text.EnumerateRunes())
            {
                if (r.Value == '\n')
                {
                    w = MathF.Max(w, line);
                    line = 0;
                    lines++;
                    continue;
                }
                if (r.Value != '\r')
                    line += ttf.Advance(ttf.GlyphOf(r.Value)) * scale;
            }
            return new Vector2(MathF.Max(w, line), MathF.Round(size) * lines);
        }
        Ui.PushFont(font, size);
        var v = Ui.CalcTextSize(text);
        Ui.PopFont();
        return v;
    }

    /// <summary>The HD font when it draws this text (on, loaded, a size it takes, every letter in it).</summary>
    private static TtfFont? Covers(Font font, float size, string text)
    {
        if (!HdFont || size < 5f || size > 200f || FontFor(font) is not { } ttf)
            return null;
        foreach (var r in text.EnumerateRunes())
            if (r.Value is '\n' or '\r' || !ttf.Has(r.Value))
                return null;
        return ttf;
    }

    // ---- The font in use: as Ui.PushFont / PopFont / CalcTextSize, remembered so text drawn or measured at the
    // current size (size 0) is in the HD font too.

    private static readonly Stack<(Font Font, float Size)> Fonts = new();

    public static void PushFont(Font font, float size = 0f)
    {
        var sz = size > 0 ? size : Fonts.Count > 0 ? Fonts.Peek().Size : 0f;
        Fonts.Push((font, sz));
        Ui.PushFont(font, size);
    }

    public static void PopFont()
    {
        if (Fonts.Count > 0)
            Fonts.Pop();
        Ui.PopFont();
    }

    /// <summary>As Ui.CalcTextSize, in the font pushed with <see cref="PushFont"/>.</summary>
    public static Vector2 Calc(string text) =>
        Fonts.Count > 0 && Fonts.Peek().Size > 0 && Covers(Fonts.Peek().Font, Fonts.Peek().Size, text) != null
            ? Measure(text, Fonts.Peek().Font, Fonts.Peek().Size)
            : Ui.CalcTextSize(text);

    /// <summary>Each frame, before the windows draw (a stack left over by a failed draw is let go).</summary>
    public static void NewFrame()
    {
        Frame++;
        Fonts.Clear();
    }

    /// <summary>Size 0 (the current size): the pushed font and size.</summary>
    private static (Font Font, float Size) Resolve(Font font, float size) =>
        size > 0 ? (font, size) : Fonts.Count > 0 ? Fonts.Peek() : (font, 0f);

    private static float ShadowOffset(float size) => MathF.Max(1f, MathF.Round((size > 0 ? size : 16f) * 0.07f));

    // ---- Sizes ----------------------------------------------------------------------------------------------------

    private static readonly Dictionary<(int Font, int Px), GlyphAtlas> Atlases = new();
    private const int MaxAtlases = 20;

    /// <summary>Frees every size's glyph texture (on unload: the atlases are static, so nothing else would).</summary>
    internal static void Release()
    {
        foreach (var a in Atlases.Values)
            a.Dispose();
        Atlases.Clear();
    }

    /// <summary>The atlas for this font and size, when the text can be drawn from it (null: the overlay's text).</summary>
    private static GlyphAtlas? Atlas(Font font, float size, string text)
    {
        if (!HdFont || size < 5f || size > 200f || FontFor(font) is not { } ttf)
            return null;
        var px = (int)MathF.Round(size);
        var key = (font == Font.Display && _bold != null ? 1 : 0, px);
        if (!Atlases.TryGetValue(key, out var at))
        {
            if (Atlases.Count >= MaxAtlases)
            {
                // Only a size not drawn for a few frames goes (its texture may still be in this frame's drawing).
                var old = Atlases.OrderBy(kv => kv.Value.LastUsed).First();
                if (old.Value.LastUsed > Frame - 3)
                    return null;
                old.Value.Dispose();
                Atlases.Remove(old.Key);
            }
            Atlases[key] = at = new GlyphAtlas(ttf, px);
        }
        at.LastUsed = Frame;
        return at.Prepare(text) ? at : null;
    }

    /// <summary>One size of one font: its glyphs in a texture, built on a worker; more are added when a text needs them.</summary>
    private sealed class GlyphAtlas : IDisposable
    {
        private readonly TtfFont _ttf;
        public readonly int Px;
        public int LastUsed;
        private readonly float _scale, _ascent;
        private readonly HashSet<int> _want = new();
        private Built? _live;
        private Task<Built?>? _building;
        private int _builtAt = int.MaxValue;
        private Built? _next;

        private sealed record Built(GameTexture Texture, Dictionary<int, Glyph> Glyphs, HashSet<int> Set);
        private readonly record struct Glyph(int X, int Y, int W, int H, int Left, int Top, float Advance);

        public GlyphAtlas(TtfFont ttf, int px)
        {
            _ttf = ttf;
            Px = px;
            _scale = px / (float)(ttf.Ascent - ttf.Descent);
            _ascent = ttf.Ascent * _scale;
            for (var c = 0x20; c <= 0x7E; c++)
                _want.Add(c);
            for (var c = 0xA0; c <= 0xFF; c++)
                if (ttf.Has(c))
                    _want.Add(c);
        }

        public bool Ready => _live != null;

        /// <summary>True when the text can be drawn now; else asks for what it lacks.</summary>
        public bool Prepare(string text)
        {
            Step();
            var missing = false;
            foreach (var r in text.EnumerateRunes())
            {
                var c = r.Value;
                if (c is '\n' or '\r')
                    return false;                       // lines one under another: the overlay's text
                if (!_ttf.Has(c))
                    return false;                       // not in the font: the overlay's text for this one
                if (_live == null || !_live.Set.Contains(c))
                {
                    missing = true;
                    _want.Add(c);
                }
            }
            if (missing && _building == null && _next == null)
                Build();
            return !missing && _live != null;
        }

        private void Build()
        {
            var set = new HashSet<int>(_want);
            var ttf = _ttf;
            var px = Px;
            var scale = _scale;
            _building = Task.Run(() => Rasterize(ttf, px, scale, set));
        }

        private void Step()
        {
            if (_building is { IsCompleted: true } b)
            {
                _building = null;
                _next = b.IsCompletedSuccessfully ? b.Result : null;
                _builtAt = Frame;
                if (_next == null)
                    _want.Clear();                      // couldn't be made: stays on the overlay's text
            }
            // A texture shows from the frame after it was made.
            if (_next != null && Frame > _builtAt)
            {
                _live?.Texture.Dispose();
                _live = _next;
                _next = null;
            }
        }

        private static Built? Rasterize(TtfFont ttf, int px, float scale, HashSet<int> set)
        {
            var glyphs = new Dictionary<int, Glyph>();
            var bitmaps = new List<(int C, byte[] Cov, int W, int H, int Left, int Top, float Adv)>();
            foreach (var c in set.OrderBy(c => c))
            {
                var g = ttf.GlyphOf(c);
                var adv = ttf.Advance(g) * scale;
                var bm = ttf.Raster(g, scale, out var w, out var h, out var left, out var top);
                bitmaps.Add((c, bm ?? Array.Empty<byte>(), bm == null ? 0 : w, bm == null ? 0 : h, left, top, adv));
            }
            // Rows, tallest first; 1 px apart.
            var width = px > 48 ? 2048 : 1024;
            int x = 1, y = 1, rowH = 0;
            var places = new Dictionary<int, (int X, int Y)>();
            foreach (var b in bitmaps.Where(b => b.W > 0).OrderByDescending(b => b.H))
            {
                if (x + b.W + 1 > width)
                {
                    x = 1;
                    y += rowH + 1;
                    rowH = 0;
                }
                places[b.C] = (x, y);
                x += b.W + 1;
                rowH = Math.Max(rowH, b.H);
            }
            var height = Math.Max(4, y + rowH + 1);
            if (height > GameTexture.MaxSize)
                return null;
            var rgba = new byte[width * height * 4];
            foreach (var b in bitmaps)
            {
                var (gx, gy) = places.TryGetValue(b.C, out var p) ? p : (0, 0);
                for (var row = 0; row < b.H; row++)
                    for (var col = 0; col < b.W; col++)
                    {
                        var o = ((gy + row) * width + gx + col) * 4;
                        rgba[o] = rgba[o + 1] = rgba[o + 2] = 255;
                        rgba[o + 3] = b.Cov[row * b.W + col];
                    }
                glyphs[b.C] = new Glyph(gx, gy, b.W, b.H, b.Left, b.Top, b.Adv);
            }
            var tex = UiSuite.SuiteTextures.Create(width, height, rgba);
            return tex == null ? null : new Built(tex, glyphs, set);
        }

        public float Width(string text, float spacing)
        {
            if (_live == null)
                return 0;
            float w = 0;
            foreach (var r in text.EnumerateRunes())
                if (_live.Glyphs.TryGetValue(r.Value, out var g))
                    w += g.Advance + spacing;
            return MathF.Max(0, w - spacing);
        }

        public bool Draw(Vector2 pos, Vector4 color, string text, float spacing, bool foreground)
        {
            if (_live is not { } live || live.Texture.IsDisposed)
                return false;
            var tw = (float)live.Texture.Width;
            var th = (float)live.Texture.Height;
            var pen = pos.X;
            var baseline = MathF.Round(pos.Y + _ascent);
            foreach (var r in text.EnumerateRunes())
            {
                if (!live.Glyphs.TryGetValue(r.Value, out var g))
                    continue;
                if (g.W > 0)
                {
                    var min = new Vector2(MathF.Round(pen) + g.Left, baseline + g.Top);
                    ChaosGate.Draw.Image(live.Texture, min, min + new Vector2(g.W, g.H),
                        new Vector2(g.X / tw, g.Y / th), new Vector2((g.X + g.W) / tw, (g.Y + g.H) / th), color, foreground);
                }
                pen += g.Advance + spacing;
            }
            return true;
        }

        public void Dispose()
        {
            _live?.Texture.Dispose();
            _next?.Texture.Dispose();
            _live = _next = null;
            // One still being made on a worker: waited for a moment and freed here, else freed when it's done.
            if (_building is { } b)
            {
                try { b.Wait(250); }
                catch (AggregateException) { }
                if (b.IsCompletedSuccessfully)
                    b.Result?.Texture.Dispose();
                else
                    b.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result?.Texture.Dispose(); }, TaskScheduler.Default);
            }
            _building = null;
        }
    }
}

/// <summary>A TrueType font read from its bytes: its Unicode map, advances and outlines (quadratic, flattened), and a
/// coverage rasterizer (the signed-area accumulation of font-rs) for one glyph at a scale.</summary>
internal sealed class TtfFont
{
    private readonly byte[] _d;
    private readonly int _glyf, _loca, _hmtx, _numHMetrics, _numGlyphs, _locFmt;
    private readonly Dictionary<int, int> _cmap = new();
    public readonly int Ascent, Descent, UnitsPerEm;

    private int U16(int o) => (_d[o] << 8) | _d[o + 1];
    private int I16(int o) => (short)U16(o);
    private int U32(int o) => (_d[o] << 24) | (_d[o + 1] << 16) | (_d[o + 2] << 8) | _d[o + 3];

    public TtfFont(byte[] d)
    {
        _d = d;
        var tables = new Dictionary<string, int>();
        var n = U16(4);
        for (var i = 0; i < n; i++)
            tables[Encoding.ASCII.GetString(d, 12 + 16 * i, 4)] = U32(12 + 16 * i + 8);
        int T(string tag) => tables.TryGetValue(tag, out var o) ? o : throw new InvalidDataException("no " + tag + " table");
        var head = T("head");
        var hhea = T("hhea");
        UnitsPerEm = U16(head + 18);
        _locFmt = I16(head + 50);
        Ascent = I16(hhea + 4);
        Descent = I16(hhea + 6);
        _numHMetrics = U16(hhea + 34);
        _numGlyphs = U16(T("maxp") + 4);
        _glyf = T("glyf");
        _loca = T("loca");
        _hmtx = T("hmtx");
        ReadCmap(T("cmap"));
        if (Ascent - Descent <= 0 || _cmap.Count == 0)
            throw new InvalidDataException("the font has no metrics or characters");
    }

    private void ReadCmap(int c)
    {
        var n = U16(c + 2);
        var sub = -1;
        for (var i = 0; i < n && sub < 0; i++)
        {
            var r = c + 4 + 8 * i;
            int pid = U16(r), eid = U16(r + 2);
            var off = c + U32(r + 4);
            if (U16(off) == 4 && (pid == 0 || (pid == 3 && eid == 1)))
                sub = off;
        }
        if (sub < 0)
            throw new InvalidDataException("no Unicode character map");
        var segX2 = U16(sub + 6);
        int ends = sub + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
        for (var s = 0; s < segX2 / 2; s++)
        {
            int end = U16(ends + 2 * s), start = U16(starts + 2 * s), delta = I16(deltas + 2 * s), ro = U16(ranges + 2 * s);
            if (start == 0xFFFF)
                break;
            for (var ch = start; ch <= end; ch++)
            {
                int g;
                if (ro == 0)
                    g = (ch + delta) & 0xFFFF;
                else
                {
                    g = U16(ranges + 2 * s + ro + 2 * (ch - start));
                    if (g != 0)
                        g = (g + delta) & 0xFFFF;
                }
                if (g != 0 && g < _numGlyphs)
                    _cmap[ch] = g;
            }
        }
    }

    public bool Has(int c) => _cmap.ContainsKey(c);
    public int GlyphOf(int c) => _cmap.TryGetValue(c, out var g) ? g : 0;
    public int Advance(int g) => U16(_hmtx + 4 * Math.Min(g, _numHMetrics - 1));

    private (int Start, int End) Loc(int g) => _locFmt == 0
        ? (U16(_loca + 2 * g) * 2, U16(_loca + 2 * g + 2) * 2)
        : (U32(_loca + 4 * g), U32(_loca + 4 * g + 4));

    /// <summary>The glyph's outline as line segments (pairs of points) in font units, y up.</summary>
    private void Outline(int g, List<Vector2> segs, Matrix3x2 m, int depth)
    {
        if (depth > 6 || g < 0 || g >= _numGlyphs)
            return;
        var (s, e) = Loc(g);
        if (e <= s)
            return;
        var o = _glyf + s;
        var contours = I16(o);
        if (contours < 0)
        {
            // Composite: its parts, each moved (and scaled) as it says.
            var p = o + 10;
            int flags;
            do
            {
                flags = U16(p);
                var part = U16(p + 2);
                p += 4;
                float dx, dy;
                if ((flags & 1) != 0) { dx = I16(p); dy = I16(p + 2); p += 4; }
                else { dx = (sbyte)_d[p]; dy = (sbyte)_d[p + 1]; p += 2; }
                if ((flags & 2) == 0)
                    dx = dy = 0;                                    // point matching: not used by these fonts
                float a = 1, b = 0, c = 0, d = 1;
                static float F2(int v) => (short)v / 16384f;
                if ((flags & 8) != 0) { a = d = F2(U16(p)); p += 2; }
                else if ((flags & 0x40) != 0) { a = F2(U16(p)); d = F2(U16(p + 2)); p += 4; }
                else if ((flags & 0x80) != 0) { a = F2(U16(p)); b = F2(U16(p + 2)); c = F2(U16(p + 4)); d = F2(U16(p + 6)); p += 8; }
                Outline(part, segs, new Matrix3x2(a, b, c, d, dx, dy) * m, depth + 1);
            } while ((flags & 0x20) != 0);
            return;
        }
        var q = o + 10;
        var endPts = new int[contours];
        for (var i = 0; i < contours; i++, q += 2)
            endPts[i] = U16(q);
        var np = contours == 0 ? 0 : endPts[^1] + 1;
        q += 2 + U16(q);
        var fl = new byte[np];
        for (var i = 0; i < np;)
        {
            var f = _d[q++];
            fl[i++] = f;
            if ((f & 8) != 0)
                for (int r = _d[q++]; r > 0 && i < np; r--)
                    fl[i++] = f;
        }
        var pts = new Vector2[np];
        int v = 0;
        for (var i = 0; i < np; i++)
        {
            var f = fl[i];
            if ((f & 2) != 0) { int dv = _d[q++]; v += (f & 16) != 0 ? dv : -dv; }
            else if ((f & 16) == 0) { v += I16(q); q += 2; }
            pts[i].X = v;
        }
        v = 0;
        for (var i = 0; i < np; i++)
        {
            var f = fl[i];
            if ((f & 4) != 0) { int dv = _d[q++]; v += (f & 32) != 0 ? dv : -dv; }
            else if ((f & 32) == 0) { v += I16(q); q += 2; }
            pts[i].Y = v;
        }
        for (var i = 0; i < np; i++)
            pts[i] = Vector2.Transform(pts[i], m);
        var start = 0;
        foreach (var end in endPts)
        {
            Contour(pts, fl, start, end, segs);
            start = end + 1;
        }
    }

    private static void Contour(Vector2[] pts, byte[] fl, int start, int end, List<Vector2> segs)
    {
        var n = end - start + 1;
        if (n < 2)
            return;
        Vector2 P(int i) => pts[start + (i % n + n) % n];
        bool On(int i) => (fl[start + (i % n + n) % n] & 1) != 0;
        var first = -1;
        for (var i = 0; i < n && first < 0; i++)
            if (On(i))
                first = i;
        Vector2 begin;
        int from, count;
        if (first >= 0) { begin = P(first); from = first + 1; count = n - 1; }
        else { begin = (P(n - 1) + P(0)) * 0.5f; from = 0; count = n; }
        var cur = begin;
        Vector2? ctrl = null;
        for (var k = 0; k < count; k++)
        {
            var i = from + k;
            var p = P(i);
            if (On(i))
            {
                if (ctrl is { } c) Quad(cur, c, p, segs); else { segs.Add(cur); segs.Add(p); }
                cur = p;
                ctrl = null;
            }
            else
            {
                if (ctrl is { } c)
                {
                    var mid = (c + p) * 0.5f;
                    Quad(cur, c, mid, segs);
                    cur = mid;
                }
                ctrl = p;
            }
        }
        if (ctrl is { } last) Quad(cur, last, begin, segs); else { segs.Add(cur); segs.Add(begin); }
    }

    private static void Quad(Vector2 a, Vector2 c, Vector2 b, List<Vector2> segs)
    {
        const int steps = 10;
        var prev = a;
        for (var i = 1; i <= steps; i++)
        {
            var t = i / (float)steps;
            var u = 1 - t;
            var p = u * u * a + 2 * u * t * c + t * t * b;
            segs.Add(prev);
            segs.Add(p);
            prev = p;
        }
    }

    /// <summary>The glyph's coverage (0..255, w x h, rows down) at the scale; left and top place it from the pen on the
    /// baseline (y down). Null for an empty glyph (a space).</summary>
    public byte[]? Raster(int g, float scale, out int w, out int h, out int left, out int top)
    {
        w = h = left = top = 0;
        var segs = new List<Vector2>();
        Outline(g, segs, Matrix3x2.Identity, 0);
        if (segs.Count == 0)
            return null;
        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        foreach (var p in segs)
        {
            xMin = MathF.Min(xMin, p.X); xMax = MathF.Max(xMax, p.X);
            yMin = MathF.Min(yMin, p.Y); yMax = MathF.Max(yMax, p.Y);
        }
        var x0 = (int)MathF.Floor(xMin * scale);
        var x1 = (int)MathF.Ceiling(xMax * scale);
        var y0 = (int)MathF.Floor(-yMax * scale);
        var y1 = (int)MathF.Ceiling(-yMin * scale);
        w = x1 - x0 + 2;
        h = y1 - y0 + 2;
        left = x0 - 1;
        top = y0 - 1;
        if (w <= 2 || h <= 2 || w > 1024 || h > 1024)
            return null;
        var acc = new float[w * h + w + 4];
        for (var i = 0; i < segs.Count; i += 2)
        {
            var a = new Vector2(segs[i].X * scale - x0 + 1, -segs[i].Y * scale - y0 + 1);
            var b = new Vector2(segs[i + 1].X * scale - x0 + 1, -segs[i + 1].Y * scale - y0 + 1);
            Line(acc, w, h, a, b);
        }
        var cov = new byte[w * h];
        float sum = 0;
        for (var i = 0; i < w * h; i++)
        {
            sum += acc[i];
            var c = MathF.Min(1f, MathF.Abs(sum));
            cov[i] = (byte)(MathF.Pow(c, 0.85f) * 255f + 0.5f);
        }
        return cov;
    }

    /// <summary>font-rs's line accumulation: each pixel the line crosses gets the signed area it covers to its right.</summary>
    private static void Line(float[] a, int w, int h, Vector2 p0, Vector2 p1)
    {
        if (MathF.Abs(p0.Y - p1.Y) <= float.Epsilon)
            return;
        float dir;
        if (p0.Y < p1.Y) dir = 1f;
        else { dir = -1f; (p0, p1) = (p1, p0); }
        var dxdy = (p1.X - p0.X) / (p1.Y - p0.Y);
        var x = p0.X;
        if (p0.Y < 0)
            x -= p0.Y * dxdy;
        var yEnd = Math.Min(h, (int)MathF.Ceiling(p1.Y));
        for (var y = Math.Max(0, (int)p0.Y); y < yEnd; y++)
        {
            var line = y * w;
            var dy = MathF.Min(y + 1, p1.Y) - MathF.Max(y, p0.Y);
            var xnext = x + dxdy * dy;
            var d = dy * dir;
            float xa = MathF.Min(x, xnext), xb = MathF.Max(x, xnext);
            var xaf = MathF.Floor(xa);
            var xai = (int)xaf;
            var xbc = MathF.Ceiling(xb);
            var xbi = (int)xbc;
            if (xai < 0 || xbi + 1 >= w + 2)
            {
                x = xnext;
                continue;
            }
            if (xbi <= xai + 1)
            {
                var xmf = 0.5f * (x + xnext) - xaf;
                a[line + xai] += d - d * xmf;
                a[line + xai + 1] += d * xmf;
            }
            else
            {
                var s = 1f / (xb - xa);
                var x0f = xa - xaf;
                var a0 = 0.5f * s * (1 - x0f) * (1 - x0f);
                var x1f = xb - xbc + 1;
                var am = 0.5f * s * x1f * x1f;
                a[line + xai] += d * a0;
                if (xbi == xai + 2)
                    a[line + xai + 1] += d * (1 - a0 - am);
                else
                {
                    var a1 = s * (1.5f - x0f);
                    a[line + xai + 1] += d * (a1 - a0);
                    for (var xi = xai + 2; xi < xbi - 1; xi++)
                        a[line + xi] += d * s;
                    var a2 = a1 + (xbi - xai - 3) * s;
                    a[line + xbi - 1] += d * (1 - a2 - am);
                }
                a[line + xbi] += d * am;
            }
            x = xnext;
        }
    }
}

/// <summary>The look of UI Suite's window headers: a line of runes with a moving light after the title (as in the
/// settings window), in the menu's colours, the settings window's, your own, or off (flat).</summary>
internal static class SuiteStyle
{
    /// <summary>0 off (flat), 1 the menu's colours, 2 the settings window's, 3 <see cref="GlyphColour"/>.</summary>
    public static int Glyphs { get; set; } = 1;
    public static Vector4 GlyphColour { get; set; } = new(0.55f, 0.85f, 1f, 1f);
}
