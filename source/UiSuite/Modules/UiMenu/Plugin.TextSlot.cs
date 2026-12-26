using System.Numerics;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// Text slots: a place in one of UI Suite's windows that takes over the game's help box. A window offers its slot
/// every frame it is drawn (<see cref="OfferTextSlot"/>); while one is offered, the help box's title and lines go into
/// it instead of the box at the bottom of the screen (DrawHelpBox doesn't draw then), printed whole at once, with no
/// fade (the game's box fades its text in). The shop's right column is the first host: "How many will you buy?", and
/// under an OK / Cancel its question ("Health Drink x1", "Buy for 100 GP.").
/// <para>A held slot keeps its last text while the help box blinks out (the game writes a confirm's question a moment
/// after the options, and a read misses a frame now and then); its generation starts it over (a new confirm).</para>
/// </summary>
internal sealed partial class Plugin
{
    private sealed class TextSlot
    {
        public string Window = "";
        public Vector2 Min, Max;
        public float Size, Scale;
        public bool Hold, Foreground, Dialogs = true, Pages, Inline;
        /// <summary>Pages: where the page shown now starts in <see cref="Lines"/> (the earlier pages above it), and where
        /// every page after the first starts (a rule is drawn between pages).</summary>
        public int PageStart;
        public readonly List<int> PageStarts = new();
        /// <summary>A click on the text (an NPC's words): the next page, with the game's key; null when it isn't clickable.
        /// Panel: the host's window for the click.</summary>
        public Action? Advance;
        public string Panel = "";
        /// <summary>When its text last changed (a new page, or the game writing one out): once it holds still, the page
        /// waits for the key, and the pip shows.</summary>
        public double ChangedAt = -10;
        public double Generation = double.NaN, OfferedAt = -10, SeenAt = -10, TextAt = -10;
        public string Title = "";
        /// <summary>Text too long for the slot: the first line in view, when it last moved, and for which text.</summary>
        public int ScrollLine;
        public double ScrollAt;
        public string ScrollKey = "";
        public readonly List<string> Lines = new();
        public bool Empty => Title.Length + Lines.Count == 0;
        public void Clear()
        {
            Title = "";
            Lines.Clear();
            TextAt = -10;
            PageStart = 0;
            PageStarts.Clear();
        }
    }

    private readonly Dictionary<string, TextSlot> _slots = new();
    /// <summary>Seconds an offer stays good (the host's frames and ours don't line up one to one).</summary>
    private const double SlotLive = 0.25;
    /// <summary>Seconds a talk page must hold still before it counts as waiting for the key (the pip shows).</summary>
    private const double PageSettled = 0.25;
    /// <summary>Pages: seconds the box may be away between two pages of one talk.</summary>
    private const double PageGap = 1.0;
    /// <summary>Auto scroll: seconds at the top and the end, between lines, and the extra hold after a click.</summary>
    private const double ScrollPause = 2.5, ScrollStep = 1.4, ScrollHold = 4;

    /// <summary>A window's slot this frame: <paramref name="min"/>..<paramref name="max"/> on screen, inside
    /// <paramref name="window"/> (drawn into it again after the help box), its text <paramref name="size"/> (before the
    /// text scale). <paramref name="dialogs"/>: also an NPC's words (else only descriptions). <paramref name="hold"/>: keep the text when the help box blinks out, until
    /// <paramref name="generation"/> changes. <paramref name="foreground"/>: over everything (over a dimmed host).</summary>
    private void OfferTextSlot(string owner, string window, Vector2 min, Vector2 max, float size, float scale,
        bool hold = false, double generation = 0, bool foreground = false, bool dialogs = true, bool pages = false, bool inline = false,
        Action? advance = null, string panel = "")
    {
        if (!_slots.TryGetValue(owner, out var slot))
            _slots[owner] = slot = new TextSlot();
        if (slot.Generation != generation)
        {
            slot.Generation = generation;
            slot.Clear();
        }
        slot.Window = window;
        (slot.Min, slot.Max, slot.Size, slot.Scale) = (min, max, size, scale);
        (slot.Hold, slot.Foreground, slot.Dialogs, slot.Pages, slot.Inline) = (hold, foreground, dialogs, pages, inline);
        slot.OfferedAt = _ctx.Game.Time;
        (slot.Advance, slot.Panel) = (advance, panel);
    }

    /// <summary>The slot offered last, if any is offered now.</summary>
    private TextSlot? LiveSlot()
    {
        var now = _ctx.Game.Time;
        TextSlot? best = null;
        foreach (var slot in _slots.Values)
            if (now - slot.OfferedAt < SlotLive && (best == null || slot.OfferedAt > best.OfferedAt))
                best = slot;
        return best;
    }

    /// <summary>From DrawHelpBox: the box's text into the live slot. False when no slot is offered (draw the box).</summary>
    private bool TakeTextSlot(string title, List<string> lines, bool dialog, out string owner)
    {
        owner = "";
        if (LiveSlot() is not { } slot || (dialog && !slot.Dialogs))
            return false;
        owner = _slots.First(p => p.Value == slot).Key;
        FillSlot(slot, title, lines);
        return true;
    }

    /// <summary>A text into a slot (the help box's, or a window's own words: Hungry Grunty's), pages kept as above.</summary>
    private void FillSlot(TextSlot slot, string title, List<string> lines)
    {
        var now = _ctx.Game.Time;
        var t = title.Trim();
        var l = lines.Where(x => x.Trim().Length > 0).ToList();
        var gap = now - slot.SeenAt;
        slot.SeenAt = now;
        if (t.Length + l.Count == 0)
            return;
        // Pages (an NPC's words): the game shows one page at a time; each new one goes under the ones before, so the
        // slot holds the whole talk so far. Still the same page when its lines only grew (the game writing it out).
        if (slot.Pages && !slot.Empty && t == slot.Title && gap < PageGap)
        {
            var cur = slot.Lines.Skip(slot.PageStart).ToList();
            if (cur.SequenceEqual(l))
                return;
            slot.ChangedAt = now;
            var same = cur.Count > 0 && l.Count > 0 && Enumerable.Range(0, Math.Min(cur.Count, l.Count))
                .All(i => l[i].StartsWith(cur[i], StringComparison.Ordinal) || cur[i].StartsWith(l[i], StringComparison.Ordinal));
            if (!same)
            {
                slot.PageStart = slot.Lines.Count;
                if (slot.PageStart > 0 && !slot.PageStarts.Contains(slot.PageStart))
                    slot.PageStarts.Add(slot.PageStart);
            }
            slot.Lines.RemoveRange(slot.PageStart, slot.Lines.Count - slot.PageStart);
            slot.Lines.AddRange(l);
            return;
        }
        if (t != slot.Title || !l.SequenceEqual(slot.Lines))
        {
            if (slot.Empty)
                slot.TextAt = now;
            slot.ChangedAt = now;
            slot.Title = t;
            slot.Lines.Clear();
            slot.Lines.AddRange(l);
            slot.PageStart = 0;
            slot.PageStarts.Clear();
        }
    }

    /// <summary>After the help box: each live slot's text, in its window.</summary>
    private void DrawTextSlots()
    {
        var now = _ctx.Game.Time;
        foreach (var slot in _slots.Values)
        {
            if (now - slot.OfferedAt >= SlotLive)
            {
                if (!slot.Hold)
                    slot.Clear();
                continue;
            }
            // Gone with the help box, unless held (pages: a moment longer, the box may blink between them).
            if (!slot.Hold && now - slot.SeenAt > (slot.Pages ? PageGap : BoxLive))
                slot.Clear();
            // Inline: its host draws it, inside its own window (DrawSlotInline).
            if (slot.Empty || slot.Inline)
                continue;
            if (slot.Foreground)
                DrawSlotText(slot, true);
            else
            {
                // Into the host's window again (ImGui adds to a window begun twice in a frame), so it stays in its order.
                var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
                    | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
                try
                {
                    if (Ui.Begin(slot.Window, flags | UiSuite.ModuleContext.Pass(slot.Window)))
                        DrawSlotText(slot, false);
                }
                finally
                {
                    Ui.End();
                }
            }
        }
    }

    private bool SlotHasText(string owner) => _slots.TryGetValue(owner, out var slot) && !slot.Empty;

    /// <summary>An inline slot's text, drawn by its host inside its window (the host's window is drawn after the help
    /// box, so the text goes over its plate, not under it).</summary>
    private void DrawSlotInline(string owner)
    {
        if (_slots.TryGetValue(owner, out var slot) && !slot.Empty)
            DrawSlotText(slot, false);
    }

    /// <summary>The slot's box and its text, wrapped to its width and made smaller until it fits; in a window, text still
    /// too long at 75% scrolls by itself in whole lines, with a bar (over everything it goes to 60% and the rest is cut).</summary>
    private void DrawSlotText(TextSlot slot, bool fg)
    {
        var pal = Scheme;
        var s = slot.Scale;
        var (b0, b1) = (slot.Min, slot.Max);
        // Printed at once; only the box's first appearance is eased in, quickly.
        var textA = (float)Math.Clamp((_ctx.Game.Time - slot.TextAt) / 0.08, 0, 1);
        var a = _config.Opacity * textA;
        var pad = 8f * s;
        var textW = b1.X - b0.X - 2 * pad;
        float fs = 0, titleFs = 0, lineH = 0;
        // Lines as drawn; a Rule line is the divider between two pages of a talk (a blank line with a line through it).
        var wrapped = new List<(string Text, bool Title)>();
        const string Rule = "\u0001rule";
        void Wrap(string text, bool isTitle, float size)
        {
            SuiteText.PushFont(Font.Body, size * _tk);
            var line = "";
            foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && SuiteText.Calc(next).X > textW)
                {
                    wrapped.Add((line, isTitle));
                    line = word;
                }
                else
                    line = next;
            }
            if (line.Length > 0)
                wrapped.Add((Fit(line, textW), isTitle));
            SuiteText.PopFont();
        }
        for (var k = 0.85f; ; k -= 0.05f)
        {
            fs = slot.Size * k;
            titleFs = fs * 1.05f;
            lineH = fs * 1.3f;
            wrapped.Clear();
            if (slot.Title.Length > 0)
                Wrap(slot.Title, true, titleFs);
            for (var li = 0; li < slot.Lines.Count; li++)
            {
                if (slot.PageStarts.Contains(li))
                    wrapped.Add((Rule, false));
                Wrap(slot.Lines[li], false, fs);
            }
            // In a window it stops at 75% and scrolls; over everything (a confirm's question) it goes to 60% and cuts.
            if (k <= (fg ? 0.6f : 0.75f) || wrapped.Count * lineH + pad * 1.5f <= b1.Y - b0.Y)
                break;
        }
        var lineStarts = new List<int>();
        var scroll = !fg && wrapped.Count * lineH + pad * 1.5f > b1.Y - b0.Y;
        var sb = 6f * s;
        if (scroll)
        {
            // Wrapped again beside the scroll bar.
            textW -= sb;
            wrapped.Clear();
            if (slot.Title.Length > 0)
                Wrap(slot.Title, true, titleFs);
            for (var li = 0; li < slot.Lines.Count; li++)
            {
                if (lineStarts.Count < slot.Lines.Count)
                    lineStarts.Add(wrapped.Count);
                if (slot.PageStarts.Contains(li))
                    wrapped.Add((Rule, false));
                Wrap(slot.Lines[li], false, fs);
            }
        }
        var fits = Math.Max(1, (int)((b1.Y - b0.Y - pad * 1.5f) / lineH));
        if (!scroll && wrapped.Count > fits)
        {
            wrapped.RemoveRange(fits, wrapped.Count - fits);
            var (lastText, lastTitle) = wrapped[^1];
            SuiteText.PushFont(Font.Body, (lastTitle ? titleFs : fs) * _tk);
            wrapped[^1] = (Fit(lastText + "...", textW), lastTitle);
            SuiteText.PopFont();
        }

        ChaosGate.Draw.RectFilled(b0, b1, pal.Plate with { W = a }, 5f * s, fg);
        ChaosGate.Draw.Rect(b0, b1, pal.Edge with { W = a }, 5f * s, 1.5f * s, fg);
        // An NPC's words: a click on them is the game's key for the next page (a Virtual Hitboxes box, "Text").
        if (!fg && slot.Advance is { } advance)
        {
            var c1 = new Vector2(scroll ? b1.X - pad * 0.5f - sb * 1.5f : b1.X, b1.Y);
            Ui.CursorScreenPos = b0;
            Ui.PushId("slottext");
            Ui.Dummy(Vector2.Max(c1 - b0, Vector2.One));
            var hovered = Ui.IsItemHovered();
            var clickedText = Ui.IsItemClicked();
            Ui.PopId();
            Clickable("Text", "Next page", b0, c1, slot.Panel, clickedText, advance);
            if (hovered)
                ChaosGate.Draw.RectFilled(b0, c1, pal.Highlight with { W = 0.12f * a }, 5f * s);
        }
        // The divider between two pages: a thin line across the middle of its blank line.
        void DrawRule(float y)
        {
            var my = y + lineH * 0.5f;
            ChaosGate.Draw.Line(new Vector2(b0.X + pad, my), new Vector2(b1.X - pad - (scroll ? sb + pad * 0.5f : 0), my),
                pal.Line with { W = 0.55f * a }, 1f * s, fg);
        }
        // Waiting for the key (the page written out and holding still): a small pip blinks in the bottom right corner,
        // as the game's own ▼ does.
        if (!fg && slot.Advance != null && _ctx.Game.Time - slot.ChangedAt > PageSettled)
        {
            var blink = 0.55f + 0.45f * MathF.Cos((float)((_ctx.Game.Time - slot.ChangedAt - PageSettled) * Math.PI * 2 / 0.9));
            var bob = (1f - blink) * 1.5f * s;
            var pw = 5f * s;
            var px = b1.X - pad - (scroll ? sb + pad * 0.5f : 0) - pw;
            var py = b1.Y - pad * 0.8f - pw * 1.2f + bob;
            // In the window's colours: Menu Colours' trim (gold, silver, the theme's accent) with its edge round it; the
            // vanilla menus get the game's own red pip with a dark edge.
            var vanilla = pal.Name == "vanilla";
            var fill = vanilla ? new Vector4(0.91f, 0.22f, 0.2f, 1f) : pal.TrimBright;
            var edge = vanilla ? new Vector4(0.18f, 0.04f, 0.04f, 1f) : pal.Edge;
            var o = 1.2f * s;
            ChaosGate.Draw.Triangle(new Vector2(px - pw - o * 1.6f, py - o), new Vector2(px + pw + o * 1.6f, py - o),
                new Vector2(px, py + pw * 1.2f + o * 1.8f), edge with { W = 0.9f * blink * a }, fg);
            ChaosGate.Draw.Triangle(new Vector2(px - pw, py), new Vector2(px + pw, py), new Vector2(px, py + pw * 1.2f),
                fill with { W = blink * a }, fg);
        }
        if (scroll)
        {
            // Too long for the box: it scrolls by itself in whole lines, as the game's lists do, so no mouse is needed:
            // a pause at the top, a line at a time, a pause at the end, back to the top. A click on the bar's upper or
            // lower half steps a line and holds the auto scroll for a while.
            var now = _ctx.Game.Time;
            var key = slot.Title + "|" + string.Join("|", slot.Lines);
            var last = Math.Max(0, wrapped.Count - fits);
            // A new text starts at the top; a new page of the same talk at that page's first line.
            if (slot.ScrollKey != key)
            {
                var start = slot.PageStart > 0 && slot.PageStart < lineStarts.Count ? lineStarts[slot.PageStart] : 0;
                if (start == 0 || slot.ScrollKey.Length == 0 || !key.StartsWith(slot.ScrollKey.Split('|')[0], StringComparison.Ordinal))
                    start = 0;
                (slot.ScrollKey, slot.ScrollLine, slot.ScrollAt) = (key, Math.Min(start, last), now);
            }
            var wait = slot.ScrollLine == 0 || slot.ScrollLine >= last ? ScrollPause : ScrollStep;
            if (now - slot.ScrollAt >= wait)
            {
                slot.ScrollLine = slot.ScrollLine >= last ? 0 : slot.ScrollLine + 1;
                slot.ScrollAt = now;
            }
            slot.ScrollLine = Math.Clamp(slot.ScrollLine, 0, last);

            var y0 = b0.Y + pad * 0.8f;
            for (var i = slot.ScrollLine; i < Math.Min(wrapped.Count, slot.ScrollLine + fits); i++)
            {
                var (text, isTitle) = wrapped[i];
                if (text == Rule)
                {
                    DrawRule(y0);
                    y0 += lineH;
                    continue;
                }
                SuiteText.Text(new Vector2(b0.X + pad, y0), (isTitle ? pal.TrimBright : pal.Text) with { W = textA }, text, Font.Body,
                    (isTitle ? titleFs : fs) * _tk);
                y0 += lineH;
            }
            // The bar: its track and a thumb for the lines in view.
            var t0 = new Vector2(b1.X - pad * 0.5f - sb, b0.Y + pad * 0.6f);
            var t1 = new Vector2(b1.X - pad * 0.5f, b1.Y - pad * 0.6f);
            ChaosGate.Draw.RectFilled(t0, t1, pal.Line with { W = 0.35f * a }, sb * 0.5f);
            var trackH = t1.Y - t0.Y;
            var thumbH = Math.Max(sb, trackH * fits / wrapped.Count);
            var thumbY = t0.Y + (trackH - thumbH) * (last > 0 ? (float)slot.ScrollLine / last : 0);
            ChaosGate.Draw.RectFilled(new Vector2(t0.X, thumbY), new Vector2(t1.X, thumbY + thumbH), pal.TrimBright with { W = 0.85f * a }, sb * 0.5f);
            Ui.CursorScreenPos = t0 - new Vector2(sb * 0.5f, 0);
            Ui.PushId("slotbar");
            Ui.Dummy(t1 - t0 + new Vector2(sb * 0.5f, 0));
            var clicked = Ui.IsItemClicked();
            Ui.PopId();
            if (clicked)
            {
                var up = Ui.MousePos.Y < thumbY + thumbH * 0.5f;
                slot.ScrollLine = Math.Clamp(slot.ScrollLine + (up ? -1 : 1), 0, last);
                slot.ScrollAt = now + ScrollHold;
            }
            return;
        }
        var y = b0.Y + pad * 0.8f;
        foreach (var (text, isTitle) in wrapped)
        {
            if (text == Rule)
            {
                DrawRule(y);
                y += lineH;
                continue;
            }
            SuiteText.Text(new Vector2(b0.X + pad, y), (isTitle ? pal.TrimBright : pal.Text) with { W = textA }, text, Font.Body,
                (isTitle ? titleFs : fs) * _tk, fg);
            y += lineH;
        }
    }
}
