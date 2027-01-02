using System.Numerics;
using System.Text.RegularExpressions;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>
/// The World screen's RANKING in UI Suite's window (Windows Basic), or handed to Windows+ (GameRanking.View): the nine
/// categories with the game's cursor (a click walks it there and confirms), then a category's Top 100, each row its
/// place, name and score. The texts come from the sharp text capture (ScreenHook.Sharp), the cursor and the list from
/// the game's list (ScreenHook.ReadRanking); the game's boxes and its place numbers are skipped while UI Suite draws it.
/// The game keeps every key. A page UI Suite can't read stays the game's.
/// </summary>
internal sealed partial class Plugin
{
    private const string RankingWindowId = "Ranking##UiMenu";
    /// <summary>Its rows (in the game's units): from under the RANKING picture, a little closer than the game's 32.</summary>
    private const float RankingRow = 28f, RankingTop = 122f;
    private static readonly Regex RankingScore = new(@"^(.*?)\s{2,}(\S.*)$", RegexOptions.CultureInvariant);

    private double _rankingAt = -10;
    private string _rankingWhy = "";
    private readonly List<(string Name, string Score)> _rankingRows = new();

    /// <summary>UI Suite takes RANKING (Windows Basic's setting, or Windows+ wants it).</summary>
    private bool RankingOn => ReplaceRanking || GameRanking.Wanted(_ctx.Game.Time);

    private bool RankingLive => _ctx.Game.Time - _rankingAt < 0.25;

    /// <summary>The game's boxes are skipped while UI Suite drew RANKING lately.</summary>
    private bool RankingHides() => RankingLive;

    private int RankingCursor() => _screens.ReadRanking(out var c, out _, out _) ? (int)c : -1;

    /// <summary>True when UI Suite drew RANKING this frame (the captured texts aren't drawn then).</summary>
    private bool DrawRanking(List<ScreenHook.Text> texts)
    {
        var plus = GameRanking.Wanted(_ctx.Game.Time);
        GameRanking.StatusAt = _ctx.Game.Time;
        var title = texts.FirstOrDefault(t => t.Y < 50);
        var rows = texts.Where(t => t.Y >= 50).OrderBy(t => t.Y).ToList();
        if (title.Value is not { Length: > 0 } || rows.Count == 0)
        {
            _rankingWhy = GameRanking.Status = "its texts aren't up this frame";
            return false;
        }
        if (!_screens.ReadRanking(out var cursor, out var top, out var count))
        {
            _rankingWhy = GameRanking.Status = "its list can't be read (cursor, count)";
            return false;
        }
        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return false;
        _rankingWhy = "";
        GameRanking.Status = "found";
        var categories = title.Value.Trim() == "RANKING";
        _rankingRows.Clear();
        foreach (var r in rows)
        {
            var v = r.Value.Trim();
            var m = categories ? Match.Empty : RankingScore.Match(v);
            _rankingRows.Add(m.Success ? (m.Groups[1].Value.Trim(), m.Groups[2].Value) : (v, ""));
        }
        var now = _ctx.Game.Time;
        _rankingAt = now;
        _vhScreen ??= "RANKING";

        // The game's space: 512 x 448 over a 4:3 box of the full picture height (as its texts are placed).
        var h = area.Size.Y;
        var x0 = area.Pos.X + (area.Size.X - h * 4f / 3f) * 0.5f;
        Vector2 U(float x, float y) => new(x0 + x / 512f * (h * 4f / 3f), area.Pos.Y + y / 448f * h);
        var uy = h / 448f;
        // The character select text size (16 by default) as a share of a row.
        var fs = Math.Clamp(_config.CharTextSize / 16f * 14.5f * uy * LookScale("menu"), 8f, 120f);
        var s = fs / 21f;
        var pal = Scheme;
        Look("menu");
        var headH = HeaderH * s;
        var footH = BasicStyle.FooterH(s);
        var rowH = RankingRow * uy;
        var rows0 = U(0, RankingTop).Y;
        var p0 = new Vector2(U(100, 0).X, rows0 - headH - 8 * s);
        var p1 = new Vector2(U(412, 0).X, rows0 + rowH * _rankingRows.Count + 8 * s + footH);
        var lit = (int)(cursor - top);
        var hint = categories ? $"{KeyName(_config.ConfirmKey)} Open    {KeyName(_config.BackKey)} Back"
            : $"{KeyName(_config.BackKey)} Back    {top + 1}-{top + _rankingRows.Count} of {count}";

        if (plus)
        {
            var v = GameRanking.View;
            v.At = now;
            v.Title = title.Value.Trim();
            v.Categories = categories;
            v.Rows.Clear();
            v.Rows.AddRange(_rankingRows);
            (v.Cursor, v.Top, v.Count) = (cursor, top, count);
            v.Anchor = p0;
            v.Size = p1 - p0;
            v.Body = fs;
            v.ConfirmKey = _config.ConfirmKey;
            v.BackKey = _config.BackKey;
            v.ReadCursor = RankingCursor;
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
            return true;
        }

        CharWindow(RankingWindowId, p0, p1, title.Value.Trim(), s, pal, false, null, () =>
        {
            var a = _config.Opacity;
            var tf = fs * _tk;
            var pad = 14f * s;
            var placeW = SuiteText.Measure("100", Font.Body, tf).X + pad;
            for (var i = 0; i < _rankingRows.Count; i++)
            {
                var h0 = new Vector2(p0.X + pad * 0.5f, rows0 + i * rowH);
                var h1 = new Vector2(p1.X - pad * 0.5f, h0.Y + rowH);
                Ui.CursorScreenPos = h0;
                Ui.PushId("rank" + i);
                Ui.Dummy(h1 - h0);
                var hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                var (name, score) = _rankingRows[i];
                if (categories)
                {
                    var idx = (int)top + i;
                    Clickable("Ranking" + i, name, h0, h1, "UiSuite/" + RankingWindowId, clicked, () => RankingPick(idx));
                    if (hovered && i != lit)
                        BasicStyle.HoverRow(h0, h1, s, pal, a, rounding: 3f);
                }
                if (i == lit)
                    BasicStyle.LitRow(h0, h1, s, pal, a, diamond: categories);
                var col = i == lit ? pal.TrimBright : pal.Text;
                var cy = (h0.Y + h1.Y) * 0.5f - tf * 0.5f;
                if (categories)
                {
                    SuiteText.Text(new Vector2(h0.X + pad * 1.5f, cy), col, name, Font.Body, tf);
                    continue;
                }
                var place = (top + i + 1).ToString();
                var pw = SuiteText.Measure(place, Font.Body, tf).X;
                SuiteText.Text(new Vector2(h0.X + pad + placeW - pw - pad * 0.5f, cy), i == lit ? pal.TrimBright : pal.TextDim, place, Font.Body, tf);
                SuiteText.Text(new Vector2(h0.X + pad + placeW + pad * 0.5f, cy), col, name, Font.Body, tf);
                var sw = SuiteText.Measure(score, Font.Body, tf).X;
                SuiteText.Text(new Vector2(h1.X - pad - sw, cy), col, score, Font.Body, tf);
            }
            var bar = BasicStyle.ScrollBar(p1.X - 8 * s, rows0, rows0 + rowH * _rankingRows.Count, (int)top, _rankingRows.Count, (int)count,
                s, pal, a, arrows: false);
            _ = bar;
            BasicStyle.Footer(p0, p1, footH, hint, s, pal, a, fs * 0.75f * _tk);
        });
        return true;
    }

    /// <summary>A category clicked: the game's cursor walked there with its keys, then confirm.</summary>
    private void RankingPick(int index)
    {
        if (_step != Step.None || !RankingLive)
            return;
        if (RankingCursor() != index)
        {
            StartWalk(new Walk(RankingCursor, () => RankingLive && RankingCursor() >= 0, d => d > 0 ? VkDown : VkUp, index,
                _config.ClickMode == 1 ? null : () => RankingPick(index)), _ctx.Game.Time);
            return;
        }
        _wantCursor = index;
        _confirmAfterMouseUp = true;
        _cursorReady = () => RankingLive && RankingCursor() == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }
}
