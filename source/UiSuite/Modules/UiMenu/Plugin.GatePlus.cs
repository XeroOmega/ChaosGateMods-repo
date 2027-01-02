using System.Numerics;
using XeroMods;

namespace UiMenu;

/// <summary>
/// The Main menu part's half of Windows+' Chaos Gate (GameGate): while Windows+ wants it, the gate's captures run as
/// for UI Suite's own gate windows (the game's panels, cursor and description box hidden), and what they read goes into
/// <see cref="GameGate.View"/> instead of being drawn here: each panel's rows, the one with the cursor bar as the list,
/// STATUS's gems, and the description box's lines.
/// </summary>
internal sealed partial class Plugin
{
    private bool _gatePlusWired;

    /// <summary>Windows+ draws the gate now (it asked lately, and the gate's capture is in).</summary>
    private bool PlusGate => GameGate.Wanted(_ctx.Game.Time) && _screens.CanCapture && _screens.GateHooked;

    /// <summary>From DrawGate, every frame: whether the gate can be read for Windows+ (its settings page).</summary>
    private void GatePlusStatus(double now)
    {
        GameGate.Status = !_screens.CanCapture ? "the gate capture isn't available: " + _screens.Status
            : !_screens.GateHooked ? "the Chaos Gate isn't hooked: " + _screens.GateStatus
            : "found";
        GameGate.StatusAt = now;
    }

    /// <summary>From DrawGate, each frame Windows+ has the gate: the keys, the delegates set once.</summary>
    private void GatePlusBegin(double now)
    {
        var v = GameGate.View;
        v.ConfirmKey = _config.ConfirmKey;
        v.BackKey = _config.BackKey;
        v.TalkKeyVk = _config.TalkKey;
        v.TalkKey = KeyName(_config.TalkKey);
        if (_gatePlusWired)
            return;
        _gatePlusWired = true;
        // The same presses as the shop's (one at a time, never while the menu's own walk or press runs).
        v.PressNow = vk =>
        {
            if (_step != Step.None || _walk != null || _plusKey != 0)
                return false;
            Press(vk);
            return true;
        };
        v.Press = vk =>
        {
            if (_step == Step.None && _walk == null && _plusKey == 0)
                Press(vk);
            else if (_plusKey == 0)
                _plusKey = vk;
        };
    }

    /// <summary>The prompt ("Chaos Gate" over "Investigate"), into the view.</summary>
    private void GatePlusPrompt(double now)
    {
        _screens.ReadCaptured(_gateCardTexts);
        ShiftJisMarks.DecodeAll(_gateCardTexts);
        var texts = _gateCardTexts.Where(t => float.IsFinite(t.X) && float.IsFinite(t.Y) && t.Value.Trim().Length > 0).OrderBy(t => t.Y).ToList();
        if (texts.Count == 0)
            return;
        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return;
        var v = GameGate.View;
        v.Reset(now);
        v.Step = GateStep.Prompt;
        v.Title = texts[0].Value.Trim();
        // Each after the key's mark the game draws in front (": Investigate").
        v.Prompt.AddRange(texts.Skip(1).Select(t => t.Value.Trim().TrimStart(':').Trim()).Where(t => t.Length > 0));
        v.Anchor = HudSpace.ToScreen(area, texts[0].X * ShopUnit, texts[0].Y * ShopUnit, HudSpace.Side.Left);
        v.Body = ShopBody();
    }

    /// <summary>The gate's screens (its texts and sprites read this frame), into the view.</summary>
    private void GatePlusScreen((Vector2 Pos, Vector2 Size, float K) area, double now)
    {
        var scene = ReadScene(_gateSprites);
        var boxLive = ReadGateBox(now);
        ShiftJisMarks.DecodeAll(_gateTexts);
        var v = GameGate.View;
        v.Reset(now);
        v.Step = GateStep.Screen;
        v.Title = "Chaos Gate";
        v.Body = ShopBody();
        var h = area.Size.Y;
        var kx = h * 4f / 3f / GateW;
        var ky = h / GateH;
        var cx = area.Pos.X + area.Size.X / 2;
        Vector2 G(float x, float y) => new(cx + (x - GateW / 2) * kx, area.Pos.Y + y * ky);

        // Every text and sprite-font string ("Lv." "16"), with whether the game greys it (dark grey) or colours it.
        var items = new List<(float X, float Y, string Text, bool Grey, bool Coloured)>();
        foreach (var t in _gateTexts)
        {
            if (GateColour(t.Colour).W <= 0.01f || !float.IsFinite(t.X) || !float.IsFinite(t.Y) || t.Value.Trim().Length == 0)
                continue;
            var r = t.Colour & 0xFF;
            var g = (t.Colour >> 8) & 0xFF;
            var b = (t.Colour >> 16) & 0xFF;
            var grey = r == g && g == b;
            // Half alpha (40808080: a server above your level) is the game's grey too.
            var faint = (t.Colour >> 24) is > 0 and < 0x70;
            items.Add((t.X, t.Y, t.Value.Trim(), grey && r < 0x70 || faint, !grey && !faint));
        }
        foreach (var st in scene.Strings)
            if (st.Text.Trim().Length > 0)
                items.Add((st.X, st.Y, st.Text.Trim(), false, false));

        // STATUS: its host panel (the one holding its gem columns) is read as label rows with a gem per column.
        var host = new GateRect();
        if (scene.Columns.Count > 0)
        {
            // The panel holding the most columns, and only its columns: New Keyword's box round the Part being picked
            // is the same sprite as a gem column, in the Part panel.
            var best = scene.Panels.Select(p => (Panel: p, Cols: scene.Columns.Where(c => p.Holds(c.X + c.W / 2, c.Y + c.H / 2)).ToList()))
                .OrderByDescending(x => x.Cols.Count).FirstOrDefault();
            var cols = (best.Cols is { Count: > 0 } ? best.Cols : scene.Columns).OrderBy(c => c.X).ToList();
            var first = cols[0];
            host = best.Cols is { Count: > 0 } ? best.Panel : scene.Panels.FirstOrDefault(p => p.Holds(first.X, first.Y + first.H / 2));
            var labels = items.Where(t => (host.W > 0 ? host.Holds(t.X, t.Y) : t.Y >= first.Y && t.Y <= first.B) && t.X < first.X)
                .OrderBy(t => t.Y).ToList();
            foreach (var l in labels)
            {
                var y = l.Y + 8f;
                var gems = cols.Select(c => scene.Gems.FirstOrDefault(gm => Math.Abs(gm.X - (c.X + c.W / 2)) < 10 && Math.Abs(gm.Y - y) < 9).Colour).ToArray();
                v.Status.Add(new GateStatusRow(l.Text, gems));
            }
        }

        // The other panels, top to bottom then left to right: their rows by height, each row's texts left to right.
        foreach (var p in scene.Panels.Where(p => p != host).OrderBy(p => p.Y).ThenBy(p => p.X))
        {
            var inside = items.Where(t => p.Holds(t.X, t.Y)).OrderBy(t => t.Y).ThenBy(t => t.X).ToList();
            var bar = scene.Bars.Where(b => b.X >= p.X - 4 && b.R <= p.R + 4 && b.Y >= p.Y - 4 && b.B <= p.B + 4).Cast<GateRect?>().FirstOrDefault();
            var rows = new List<GateRowView>();
            var lit = -1;
            for (var i = 0; i < inside.Count;)
            {
                var y0 = inside[i].Y;
                var j = i;
                while (j < inside.Count && inside[j].Y - y0 < 6f)
                    j++;
                var row = inside.Skip(i).Take(j - i).OrderBy(t => t.X).ToList();
                var isLit = bar is { } br && y0 >= br.Y - 4 && y0 <= br.Y + 6;
                if (isLit)
                    lit = rows.Count;
                // A list row the game draws dark grey or in a colour (its pink) is one it won't take now.
                var name = row.MaxBy(t => t.Text.Length);
                rows.Add(new GateRowView(string.Join("  ", row.Select(t => t.Text)), bar != null && (name.Grey || name.Coloured), isLit));
                i = j;
            }
            if (rows.Count == 0)
                continue;
            if (bar != null && v.ListPanel < 0)
            {
                v.ListPanel = v.Panels.Count;
                v.Lit = lit;
                v.Scrolls = scene.Tracks.Any(t => t.X >= p.X - 4 && t.R <= p.R + 4 && t.Y >= p.Y - 4 && t.B <= p.B + 4);
            }
            v.Panels.Add(new GatePanelView(rows, bar != null, p.X, p.Y));
        }
        var top = scene.Panels.Count > 0 ? scene.Panels.OrderBy(p => p.Y).ThenBy(p => p.X).First() : new GateRect(40, 60, 0, 0);
        v.Anchor = G(top.X, top.Y);
        if (boxLive)
            v.Box.AddRange(_gateBoxLines.Select(l => l.Trim()).Where(l => l.Length > 0));
        GateNow = $"Windows+: {v.Panels.Count} panels (list {v.ListPanel}, lit {v.Lit}), {v.Status.Count} STATUS rows, {v.Box.Count} box lines";
    }
}
