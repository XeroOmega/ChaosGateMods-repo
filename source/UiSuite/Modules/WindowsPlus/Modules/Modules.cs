using System.Numerics;
using ChaosGate;

namespace WindowsPlus;

/// <summary>An entry of an <see cref="ActionList"/> or a row of an <see cref="ItemList"/>: its texts and what a click
/// does. Greyed entries (the game's greyed ones) are drawn dim and take no click.</summary>
internal sealed record Entry(string Label, IGameAction? Action = null, bool Greyed = false, string Right = "", string Right2 = "",
    string Detail = "");

/// <summary>
/// ActionList: a column of commands (Talk / Buy / Sell, Feed, the gate's menu, the town player menu). The game's lit
/// entry (<see cref="Lit"/>) is drawn as the menu's cursor bar; the mouse only adds a faint hover. A click runs the entry's
/// action (tier A: the game's cursor to it and its confirm once).
/// </summary>
internal sealed class ActionList : IWindowModule
{
    public ActionList(string id, Dock dock = Dock.Left) => (Id, Dock) = (id, dock);

    public string Id { get; }
    public Dock Dock { get; }
    public bool Dims => false;
    public List<Entry> Entries = new();
    /// <summary>The game's cursor in the list (-1: none lit).</summary>
    public int Lit = -1;
    public string Heading = "";

    private static float RowH(WindowContext c) => c.RowH(1f);

    public LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var w = Entries.Select(e => c.Measure(e.Label).X).DefaultIfEmpty(0).Max() + 40f * c.S;
        if (Heading.Length > 0)
            w = MathF.Max(w, c.Measure(Heading, c.Fs * 0.85f).X + 16f * c.S);
        var h = Entries.Count * RowH(c) + (Heading.Length > 0 ? c.LineH : 0);
        return new LayoutRequest(MathF.Min(w, 120f * c.S), MathF.Max(w, 120f * c.S), h);
    }

    public void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var y = region.Y;
        if (Heading.Length > 0)
        {
            c.Text(new Vector2(region.X + 6 * c.S, y), Heading, c.Pal.Heading, c.Fs * 0.85f);
            y += c.LineH;
        }
        var rh = RowH(c);
        for (var i = 0; i < Entries.Count; i++)
        {
            var e = Entries[i];
            var r = new RectF(region.X, y, region.W, rh - 2 * c.S);
            if (i == Lit)
                c.LitRow(r);
            else if (hot == "Row" + i && !e.Greyed)
                c.HoverRow(r);
            var col = e.Greyed ? c.Pal.TextDim with { W = 0.45f } : i == Lit ? c.Pal.Text : c.Pal.Text with { W = 0.9f };
            c.Text(new Vector2(r.X + 20 * c.S, r.Y + (r.H - c.Fs) * 0.5f), e.Label, col);
            if (e.Action != null && !e.Greyed)
                o.Slot("Row" + i, r, e.Action, e.Label);
            if (hot == "Row" + i)
                c.Events.Hover(Id, i);
            y += rh;
        }
        if (Lit >= 0)
            c.Events.Select(Id, Lit);
    }
}

/// <summary>
/// ItemList: rows with a name and up to two right-aligned columns (price, count), the game's lit row, scrolling when the
/// window can't hold it (the wheel moves the view only, never the game's cursor; the view follows the lit row).
/// </summary>
internal sealed class ItemList : IWindowModule
{
    public ItemList(string id, Dock dock = Dock.Body) => (Id, Dock) = (id, dock);

    public string Id { get; }
    public Dock Dock { get; }
    public bool Dims => false;
    public List<Entry> Rows = new();
    public int Lit = -1;
    public string Heading = "", HeadRight = "", HeadRight2 = "";
    /// <summary>The list's pages (storage's Items, Equipment, ...): "&lt;" and "&gt;" at the heading's ends, each one
    /// game step (its Left / Right); null: no pages.</summary>
    public IGameAction? PrevPage, NextPage;
    /// <summary>Rows shown at least before it scrolls (the window's smallest height), with the template's default (4);
    /// the template's "fewest rows" moves every list's by as much.</summary>
    public int MinRows = 4;
    /// <summary>The preferred width of the name column, in units (grows to the longest name).</summary>
    public float NameWidth = 180f;

    /// <summary>Its scroll box (the view; the shell's template draws it).</summary>
    public readonly ScrollBox View = new();
    private WindowTemplate _t = WindowTemplate.Default;

    private static float RowH(WindowContext c) => c.RowH(-1f);
    private int Fewest(WindowContext c) => Math.Max(1, MinRows - WindowTemplate.Default.MinRows + c.T.MinRows);
    private float HeadH(WindowContext c) => Heading.Length > 0 || HeadRight.Length > 0 || PrevPage != null || NextPage != null
        ? c.LineH + (PrevPage != null || NextPage != null ? 8 : 4) * c.S : 0;

    private (float W1, float W2) Cols(WindowContext c)
    {
        float W(Func<Entry, string> f, string head) =>
            Rows.Select(r => c.Measure(f(r)).X).Append(head.Length > 0 ? c.Measure(head, c.Fs * 0.85f).X : 0).Max();
        var w1 = Rows.Any(r => r.Right.Length > 0) ? W(r => r.Right, HeadRight) : 0;
        var w2 = Rows.Any(r => r.Right2.Length > 0) ? W(r => r.Right2, HeadRight2) : 0;
        return (w1, w2);
    }

    public LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var (w1, w2) = Cols(c);
        var name = Rows.Select(r => c.Measure(r.Label).X).DefaultIfEmpty(0).Max();
        var cols = (w1 > 0 ? w1 + 18 * c.S : 0) + (w2 > 0 ? w2 + 18 * c.S : 0);
        var w = MathF.Max(NameWidth * c.S, name) + cols + 34 * c.S;
        var rh = RowH(c);
        var n = Math.Max(1, Rows.Count);
        // The template's most rows: past them it scrolls, whatever room the window has.
        if (c.T.MaxRows > 0)
            n = Math.Min(n, Math.Max(c.T.MaxRows, 1));
        var h = HeadH(c) + n * rh;
        var minH = HeadH(c) + Math.Min(n, Fewest(c)) * rh;
        return new LayoutRequest(MathF.Min(w, 200f * c.S + cols), w, h, Scrolls: true, MinHeight: minH);
    }

    public void Wheel(int notches) => View.Wheel(notches, _t);

    public void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var s = c.S;
        var (w1, w2) = Cols(c);
        var right2 = region.R - 8 * s;
        var right1 = w2 > 0 ? right2 - w2 - 18 * s : right2;
        var y = region.Y;
        var hh = HeadH(c);
        if (hh > 0)
        {
            var hs = c.Fs * 0.85f;
            var headX = region.X + 8 * s;
            if (PrevPage != null || NextPage != null)
            {
                // "<  Items  >": the page name between the arrows, as the game's own lists show their pages.
                var bw = c.Measure("<").X + 18 * s;
                var prev = new RectF(region.X + 2 * s, y + 1 * s, bw, hh - 5 * s);
                var next = new RectF(region.R - bw - 2 * s, y + 1 * s, bw, hh - 5 * s);
                if (PrevPage != null)
                {
                    c.Button(prev, "<", hot == "PagePrev", PrevPage.Available, c.Fs);
                    o.Slot("PagePrev", prev, PrevPage, "Previous page");
                }
                if (NextPage != null)
                {
                    c.Button(next, ">", hot == "PageNext", NextPage.Available, c.Fs);
                    o.Slot("PageNext", next, NextPage, "Next page");
                }
                var tw = c.Measure(Heading, hs).X;
                headX = MathF.Max(prev.R + 8 * s, (prev.R + next.X - tw) * 0.5f);
            }
            c.Text(new Vector2(headX, y + (hh - 4 * s - hs) * 0.5f), Heading, c.Pal.Heading, hs);
            if (HeadRight.Length > 0 && w1 > 0)
                c.TextRight(right1, y, HeadRight, c.Pal.Heading, hs);
            if (HeadRight2.Length > 0 && w2 > 0)
                c.TextRight(right2, y, HeadRight2, c.Pal.Heading, hs);
            c.Divider(region.X + 4 * s, region.R - 4 * s, y + hh - 2 * s);
            y += hh;
        }
        _t = c.T;
        var rh = RowH(c);
        View.Count = Rows.Count;
        View.Fit = ScrollBox.FitIn(region.B - y, rh, c.T);
        // Follow the game's cursor when it moves (keys, controller); the wheel, arrows and bar move the view only.
        View.Follow(Lit);
        View.Clamp();
        var gutter = View.Gutter(c);
        var scrolls = gutter > 0;
        var nameRight = (w1 > 0 ? right1 - w1 : right2) - 12 * s - gutter;
        var listTop = y;
        for (var i = View.Top; i < View.Last; i++)
        {
            var e = Rows[i];
            var r = new RectF(region.X, y, region.W - gutter, rh - 2 * s);
            if (i == Lit)
                c.LitRow(r);
            else if (hot == "Row" + i && !e.Greyed)
                c.HoverRow(r);
            var col = e.Greyed ? c.Pal.TextDim with { W = 0.45f } : c.Pal.Text;
            var ty = r.Y + (r.H - c.Fs) * 0.5f;
            c.Text(new Vector2(r.X + 20 * s, ty), Fit(c, e.Label, nameRight - r.X - 20 * s), col);
            if (w1 > 0)
                c.TextRight(right1 - gutter, ty, e.Right, col);
            if (w2 > 0)
                c.TextRight(right2 - gutter, ty, e.Right2, e.Greyed ? col : c.Pal.TextDim);
            if (e.Action != null && !e.Greyed)
                o.Slot("Row" + i, r, e.Action, e.Label);
            if (hot == "Row" + i)
                c.Events.Hover(Id, i);
            y += rh;
        }
        _ = scrolls;
        View.Render(c, new RectF(region.X, listTop, region.W, MathF.Min(region.B, listTop + View.Fit * rh) - listTop), o, hot, Id);
        if (Lit >= 0)
            c.Events.Select(Id, Lit);
    }

    /// <summary>The text cut with "..." to fit <paramref name="w"/> pixels.</summary>
    internal static string Fit(WindowContext c, string t, float w)
    {
        if (w <= 0 || c.Measure(t).X <= w)
            return t;
        var n = t.Length;
        while (n > 1 && c.Measure(t[..n] + "...").X > w)
            n--;
        return t[..n] + "...";
    }
}

/// <summary>
/// TextReader: words in pages (an NPC's talk, a description), wrapped to the window's width; past its height it
/// scrolls with the wheel. Page buttons show only when the flow gives the actions (the game's own "next page").
/// </summary>
internal sealed class TextReader : IWindowModule
{
    public TextReader(string id, Dock dock = Dock.Body) => (Id, Dock) = (id, dock);

    public string Id { get; }
    public Dock Dock { get; }
    public bool Dims => false;
    public string Text = "";
    public string Speaker = "";
    /// <summary>The flow's page step (the game's confirm on its talk box); null: no button.</summary>
    public IGameAction? Next;
    /// <summary>The page text is the last one (the button reads "Close" then).</summary>
    public bool LastPage;
    public int MaxLines = 8;
    /// <summary>Room kept for at least this many lines, so a page of one line and one of two take the same height.</summary>
    public int MinLines = 1;
    public float Width = 360f;
    /// <summary>When the text grows by a page, scroll to its end (Render clamps it).</summary>
    public bool FollowEnd;

    public readonly ScrollBox View = new();
    private WindowTemplate _t = WindowTemplate.Default;
    private bool _toEnd;
    private List<string> _lines = new();
    private readonly Dictionary<(float, float), List<string>> _wraps = new();
    private (string Text, float W, float Fs) _wrapped;

    private List<string> Lines(WindowContext c, float w)
    {
        if (_wrapped.Text != Text)
        {
            // A page added under the ones before (an NPC's next page): the view goes to the end, so the new page
            // shows; other text starts at the top. A new width only wraps again (the view stays).
            var before = _wrapped.Text ?? "";
            var grew = FollowEnd && before.Length > 0 && Text.Length > before.Length
                && Text.StartsWith(before, StringComparison.Ordinal);
            _wrapped = (Text, 0, 0);
            _wraps.Clear();
            _toEnd = grew;
            if (!grew)
                View.Top = 0;
        }
        var key = (MathF.Round(w), c.Fs);
        if (!_wraps.TryGetValue(key, out _lines!))
        {
            if (_wraps.Count > 8)
                _wraps.Clear();
            _lines = c.Wrap(Text, w);
            _wraps[key] = _lines;
        }
        return _lines;
    }

    private float BarH(WindowContext c) => Next != null ? c.LineH + 8 * c.S : 0;

    public LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var w = MathF.Min(Width * c.S, offeredWidth);
        var lines = Math.Max(Lines(c, w - 16 * c.S).Count, Math.Min(MinLines, MaxLines));
        var head = Speaker.Length > 0 ? c.LineH : 0;
        var h = head + Math.Max(1, lines) * c.LineH + BarH(c) + 4 * c.S;
        var minH = head + Math.Min(Math.Max(1, lines), 2) * c.LineH + BarH(c) + 4 * c.S;
        return new LayoutRequest(200f * c.S, w, MathF.Min(h, head + MaxLines * c.LineH + BarH(c) + 4 * c.S), lines > 2, minH);
    }

    public void Wheel(int notches) => View.Wheel(notches, _t);

    public void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var s = c.S;
        var y = region.Y;
        if (Speaker.Length > 0)
        {
            c.Text(new Vector2(region.X + 8 * s, y), Speaker, c.Pal.Heading, c.Fs * 0.9f);
            y += c.LineH;
        }
        _t = c.T;
        var fit = Math.Max(1, (int)((region.B - y - BarH(c) + 0.5f) / c.LineH));
        // Wrapped at the width left of the scroll box's gutter (once it scrolls at the full width).
        var lines = Lines(c, region.W - 16 * s);
        View.Count = lines.Count;
        View.Fit = fit;
        var gutter = View.Gutter(c);
        if (gutter > 0)
        {
            lines = Lines(c, region.W - 16 * s - gutter);
            View.Count = lines.Count;
        }
        if (_toEnd)
        {
            View.ToEnd();
            _toEnd = false;
        }
        View.Clamp();
        var textTop = y;
        for (var i = View.Top; i < View.Last; i++, y += c.LineH)
            c.Text(new Vector2(region.X + 8 * s, y), lines[i], c.Pal.Text);
        if (View.Scrolls)
        {
            c.TextRight(region.R - 8 * s - gutter, region.B - BarH(c) - c.LineH, $"{View.Top + 1}-{View.Last} / {lines.Count}",
                c.Pal.TextDim, c.Fs * 0.75f);
            View.Render(c, new RectF(region.X, textTop, region.W, fit * c.LineH), o, hot, Id);
        }
        if (Next != null)
        {
            var label = LastPage ? "Close" : "Next";
            var bw = c.Measure(label).X + 28 * s;
            var r = new RectF(region.R - bw - 4 * s, region.B - BarH(c) + 2 * s, bw, BarH(c) - 6 * s);
            c.Button(r, label, hot == "Next", Next.Available);
            o.Slot("Next", r, Next, label);
        }
    }
}

/// <summary>
/// Inspector: the description of what another module has under the mouse (or lit): its title and the game's text for it
/// (the shop's help text, an item's description), from the flow's <see cref="Describe"/>. It shows only what the game
/// shows for that step.
/// </summary>
internal sealed class Inspector : IWindowModule
{
    public Inspector(string id, string follows, Dock dock = Dock.Right) => (Id, Follows, Dock) = (id, follows, dock);

    public string Id { get; }
    public string Follows { get; }
    public Dock Dock { get; }
    public bool Dims => false;
    /// <summary>The index of the followed module's row to (title, text); null: nothing to say.</summary>
    public Func<int, (string Title, string Text)?> Describe = _ => null;
    public float Width = 220f;
    public int Lines = 6;

    public LayoutRequest Measure(WindowContext c, float offeredWidth) =>
        new(160f * c.S, Width * c.S, c.LineH * (Lines + 1) + 12 * c.S, Scrolls: true, MinHeight: c.LineH * 3);

    public void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var s = c.S;
        Draw.RectFilled(region.Min, region.Max, c.A(c.Pal.Edge, 0.55f), 4f * s);
        Draw.Rect(region.Min, region.Max, c.A(c.Pal.Line, 0.6f), 4f * s, 1f * s);
        var i = c.Events.Focus(Follows);
        if (i < 0 || Describe(i) is not { } d)
        {
            c.Text(new Vector2(region.X + 8 * s, region.Y + 6 * s), "-", c.Pal.TextDim);
            return;
        }
        var y = region.Y + 6 * s;
        if (d.Title.Length > 0)
        {
            c.Text(new Vector2(region.X + 8 * s, y), ItemList.Fit(c, d.Title, region.W - 16 * s), c.Pal.Heading);
            y += c.LineH;
            c.Divider(region.X + 6 * s, region.R - 6 * s, y - 2 * s);
            y += 2 * s;
        }
        var fs = c.Fs * 0.9f;
        var lh = c.LineH * 0.9f;
        var lines = c.Wrap(d.Text, region.W - 16 * s, fs);
        foreach (var line in lines)
        {
            if (y + lh > region.B - 2 * s)
            {
                c.Text(new Vector2(region.R - 20 * s, region.B - lh), "...", c.Pal.TextDim, fs);
                break;
            }
            c.Text(new Vector2(region.X + 8 * s, y), line, c.Pal.Text, fs);
            y += lh;
        }
    }
}

/// <summary>
/// Quantity: the amount to buy, sell or feed, with - / + and the total. A click on - or + is one game step through the
/// flow's <see cref="Set"/>: the shop presses the game's own Up / Down once (its limit isn't stored where it could be
/// checked, so the value isn't written); OK stays the player's click on the Confirm.
/// </summary>
internal sealed class Quantity : IWindowModule
{
    public Quantity(string id, Dock dock = Dock.Bottom) => (Id, Dock) = (id, dock);

    public string Id { get; }
    public Dock Dock { get; }
    public bool Dims => false;
    public string Label = "Quantity";
    public int Value = 1, Min = 1, Max = 99;
    /// <summary>The total shown after it ("1200 GP"), from the value; empty: none.</summary>
    public Func<int, string> Total = _ => "";
    /// <summary>The action that writes <c>value</c> into the game (null: buttons greyed).</summary>
    public Func<int, IGameAction>? Set;

    public LayoutRequest Measure(WindowContext c, float offeredWidth) =>
        new(220f * c.S, 300f * c.S, c.LineH + 12 * c.S);

    public void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var s = c.S;
        var y = region.Y + (region.H - c.Fs) * 0.5f;
        c.Text(new Vector2(region.X + 8 * s, y), Label, c.Pal.TextDim);
        var bh = region.H - 6 * s;
        var bw = bh * 1.3f;
        var x = region.X + 8 * s + c.Measure(Label).X + 16 * s;
        var minus = new RectF(x, region.Y + 3 * s, bw, bh);
        var vw = c.Measure("9999").X + 12 * s;
        var plus = new RectF(x + bw + vw, region.Y + 3 * s, bw, bh);
        var canDown = Set != null && Value > Min;
        var canUp = Set != null && Value < Max;
        c.Button(minus, "-", hot == "Minus", canDown, c.Fs);
        c.Button(plus, "+", hot == "Plus", canUp, c.Fs);
        var v = Value.ToString();
        c.Text(new Vector2(minus.R + (vw - c.Measure(v).X) * 0.5f, y), v, c.Pal.Text);
        if (canDown)
            o.Slot("Minus", minus, Set!(Value - 1), "Less");
        if (canUp)
            o.Slot("Plus", plus, Set!(Value + 1), "More");
        var total = Total(Value);
        if (total.Length > 0)
            c.TextRight(region.R - 8 * s, y, total, c.Pal.Text);
    }
}

/// <summary>
/// Confirm: the game's question (OK / Cancel, Yes / No) over the body's bottom right corner, its answers one under the
/// other as the game's own lists are; while it is up the rest of the window dims and takes no clicks, as the game takes
/// no other input then.
/// </summary>
internal sealed class Confirm : IWindowModule
{
    public Confirm(string id) => Id = id;

    public string Id { get; }
    public Dock Dock => Dock.Overlay;
    public bool Dims => true;
    public string Question = "";
    public List<Entry> Choices = new();
    public int Lit = -1;

    public LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var q = c.Wrap(Question, 260f * c.S).Count;
        var widest = Choices.Count == 0 ? 0f : Choices.Max(e => c.Measure(e.Label).X + 30 * c.S);
        var w = MathF.Max(MathF.Min(c.Measure(Question).X, 260f * c.S), MathF.Max(widest, 120f * c.S)) + 28 * c.S;
        var rows = Choices.Count * (c.LineH + 4 * c.S) + Math.Max(0, Choices.Count - 1) * 6 * c.S;
        return new LayoutRequest(w, w, q * c.LineH + rows + 24 * c.S);
    }

    public void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var s = c.S;
        Draw.RectFilled(region.Min, region.Max, c.A(c.Pal.Plate, 0.98f), 6f * s);
        Draw.Rect(region.Min, region.Max, c.A(c.Pal.TrimBright), 6f * s, 1.5f * s);
        var y = region.Y + 8 * s;
        foreach (var line in c.Wrap(Question, region.W - 28 * s))
        {
            c.Text(new Vector2(region.X + 14 * s, y), line, c.Pal.Text);
            y += c.LineH;
        }
        if (Choices.Count == 0)
            return;
        // One under the other, as the game's own lists (Up / Down move between them; a row would confuse).
        var bh = c.LineH + 4 * s;
        var gap = 6 * s;
        var bw = region.W - 28 * s;
        var x = region.X + 14 * s;
        var by = region.B - 8 * s - Choices.Count * bh - (Choices.Count - 1) * gap;
        for (var i = 0; i < Choices.Count; i++, by += bh + gap)
        {
            var e = Choices[i];
            var r = new RectF(x, by, bw, bh);
            if (i == Lit)
                c.LitRow(r, 0.9f);
            c.Button(r, e.Label, hot == "Choice" + i || i == Lit, !e.Greyed && e.Action != null);
            if (e.Action != null && !e.Greyed)
                o.Slot("Choice" + i, r, e.Action, e.Label);
        }
    }
}
