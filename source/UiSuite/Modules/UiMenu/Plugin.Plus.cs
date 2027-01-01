using System.Numerics;
using XeroMods;

namespace UiMenu;

/// <summary>
/// The Main menu part's half of Windows+' shops (GameShop): while Windows+ wants them, the shop's steps are read as
/// always and put into <see cref="GameShop.View"/> instead of being drawn here. The captures, the help box and the
/// command list's reading stay here (one owner of the game's hooks); nothing is drawn for them by this part then.
/// </summary>
internal sealed partial class Plugin
{
    private const string PlusSlot = "Windows+";
    private int _plusKey;
    private bool _plusWired;
    /// <summary>This frame's view is Hungry Grunty's (its cursors are read from its state, not the shop's).</summary>
    private bool _plusGrunty;
    /// <summary>This frame's view is Mistral's (Plugin.Mistral; its cursor read from its state).</summary>
    private bool _plusMistral;
    /// <summary>Where Windows+' window was put for the talk prompt (it keeps that place for the visit).</summary>
    private Vector2 _promptAnchor;
    /// <summary>Grunty's last words, kept between two pages (the game draws none for a moment).</summary>
    private string _plusGruntyTitle = "";
    private readonly List<string> _plusGruntyWords = new();

    /// <summary>Windows+ draws the shops now (it asked lately, and the hooks it needs are in).</summary>
    private bool PlusShop => GameShop.Wanted(_ctx.Game.Time) && _screens.CanCapture && (_screens.ShopHooked || _screens.TalkHooked);

    /// <summary>The help box goes to Windows+ only while its shop window shows (else it is drawn as the setting says).</summary>
    private bool PlusHelp => PlusShop && _ctx.Game.Time - _plusShownAt < 0.5;
    private double _plusShownAt = -10;

    /// <summary>Start of each frame: the view starts empty, a key waiting goes, the delegates are set once.</summary>
    private void PlusBegin()
    {
        var now = _ctx.Game.Time;
        GameShop.Status = !_screens.CanCapture ? "the shop capture isn't available: " + _screens.Status
            : !(_screens.ShopHooked || _screens.TalkHooked) ? "the shop isn't hooked: " + _screens.Status
            : "found";
        GameShop.StatusAt = now;
        if (_plusKey != 0 && _step == Step.None && _walk == null)
        {
            var k = _plusKey;
            _plusKey = 0;
            Press(k);
        }
        var v = GameShop.View;
        if (v.Step != ShopStep.None)
            _plusShownAt = now;
        v.Reset(now);
        _plusGrunty = false;
        _plusMistral = false;
        v.ConfirmKey = _config.ConfirmKey;
        v.BackKey = _config.BackKey;
        v.TalkKeyVk = _config.TalkKey;
        v.TalkKey = KeyName(_config.TalkKey);
        if (_plusWired)
            return;
        _plusWired = true;
        // Grunty's lists are walked with its keys (its cursor isn't written); its Talk / Feed and Yes / No are its own.
        v.ShopCursor = () => _plusMistral ? MistralListCursor() : _plusGrunty ? GruntyCursorAt(2) : _screens.ReadShop(out var c, out _, out _) ? (int)c : -1;
        v.WriteShopCursor = to => !_plusGrunty && !_plusMistral && _screens.ReadShop(out var c, out var n, out _) && to >= 0 && to < n && _screens.SetShopCursor(c, to);
        v.ChoiceCursor = () => _plusMistral ? MistralCursorAt(MistralCommands)
            : _plusGrunty ? Math.Max(GruntyCursorAt(0), GruntyCursorAt(3))
            : ChoicesLive ? _screens.ChoiceCursorNow : -1;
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
        v.Quantity = () => _screens.ReadShopQuantity();
        // The catalog's texts keep the game's colour codes (#Y yellow .. #W back to white): left out here, as on screen
        // the inspector draws plain text ("#YPhysical Accuracy#W" showed: Xero 2026-12-28).
        v.Describe = index => describe(index) is { } d
            ? (ScreenHook.StripColourCodes(d.Title), ScreenHook.StripColourCodes(d.Text)) : null;
        (string Title, string Text)? describe(int index)
        {
            if (_plusGrunty)
            {
                // A feed: the catalog's description of the item by its name.
                var row = _gruntyPage.Rows.FirstOrDefault(r => r.Index == index);
                var text = row.Name == null ? null : _catalog?.DescriptionOf(row.Name);
                return string.IsNullOrEmpty(text) ? null : (row.Name!, text);
            }
            // Mistral's exchanges aren't the shop's list: by its own rows.
            if (_plusMistral)
                return MistralDescribe(index);
            if (!_screens.ReadShop(out _, out var n, out var list) || index < 0 || index >= n
                || !_screens.ReadShopItem(list, index, out var cat, out var id))
                return null;
            var name = _catalog?.FindItem(cat, id);
            var help = _catalog?.ItemDescription(cat, id);
            return name == null && string.IsNullOrEmpty(help) ? null : (name ?? "", help ?? "");
        }
    }

    /// <summary>The help box's text into Windows+' slot this frame (never drawn here: inline, and its host is Windows+).</summary>
    private void PlusOfferText(bool pages, bool hold = false, double generation = 0) =>
        OfferTextSlot(PlusSlot, "", Vector2.Zero, Vector2.One, 14f, 1f, hold: hold, generation: generation, pages: pages, inline: true);

    /// <summary>End of the frame: the slot's text into the view.</summary>
    private void PlusEnd()
    {
        var v = GameShop.View;
        // Grunty's words went in with its step (its own text window, not the help box).
        if (_plusGrunty || _plusMistral || v.Step == ShopStep.None || !_slots.TryGetValue(PlusSlot, out var slot) || slot.Empty)
            return;
        v.TextTitle = slot.Title;
        v.TextLines.AddRange(slot.Lines);
        v.PageStarts.AddRange(slot.PageStarts);
        v.PageWaiting = slot.Pages && _ctx.Game.Time - slot.ChangedAt > PageSettled;
    }

    private static readonly System.Text.RegularExpressions.Regex CountText =
        new(@"^\d+\s*/\s*\d+$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private void PlusPrompt(Vector2 gamePlace)
    {
        _promptAt = _ctx.Game.Time;
        var v = GameShop.View;
        v.Step = ShopStep.Prompt;
        v.Title = _shopName;
        v.Commands.Add("Talk");
        v.CommandLit = 0;
        v.Anchor = _cmdBoxAt > 0 ? _cmdBoxMin : gamePlace;
        _promptAnchor = v.Anchor;
        v.Body = ShopBody();
    }

    /// <summary>The command list on its own (Talk / Buy / Sell): live, its cursor; the greeting in the text.</summary>
    private void PlusCommands(IReadOnlyList<string> cmds, int cursor, Vector2 at, bool live)
    {
        var v = GameShop.View;
        if (v.Step is ShopStep.List or ShopStep.Confirm)
            return;
        v.Step = live ? ShopStep.Commands : ShopStep.Talk;
        v.Title = _shopName;
        v.Commands.Clear();
        v.Commands.AddRange(cmds);
        v.CommandLit = cursor;
        v.CommandsLive = live;
        v.Anchor = at;
        v.Body = ShopBody();
        if (live)
            (_cmdBoxMin, _cmdBoxAt) = (at, _ctx.Game.Time);
        PlusOfferText(pages: true);
    }

    /// <summary>The shop's texts for Windows+: the coin and bag marks this part draws as icons (Plugin.ShopSymbols)
    /// back to words ("50 GP x1", "Have 33"), which Windows+ draws as text.</summary>
    private static string Plain(string v)
    {
        if (!IsSymbol(v))
            return v;
        v = v.Replace(CoinMark.ToString(), " GP ").Replace(BagMark.ToString(), " Have ");
        while (v.Contains("  ", StringComparison.Ordinal))
            v = v.Replace("  ", " ", StringComparison.Ordinal);
        return v.Trim();
    }

    private float ShopBody()
    {
        var area = HudSpace.Area(_ctx.Game);
        var unit = area.Size.Y > 0 ? area.Size.Y / (HudSpace.Height / ShopUnit) : 1f;
        return Math.Clamp(_config.ShopTextSize * unit, 8f, 120f);
    }

    /// <summary>From DrawShop: the list step (or, frozen, the list under an OK / Cancel).</summary>
    private void PlusList(string title, List<ShopSection> left, List<ShopSection> right, string? cursorName, long cursor, long count,
        Vector2 stock, Vector2 size, bool frozen)
    {
        var v = GameShop.View;
        var now = _ctx.Game.Time;
        v.Step = frozen ? ShopStep.Confirm : ShopStep.List;
        // A list without a name row of its own (storage's) keeps the name the counter had.
        v.Title = title == "SHOP" && _shopName.Length > 0 ? _shopName : title;
        v.Anchor = stock;
        v.Body = ShopBody();
        (_shopBox, _shopBoxAt) = ((stock, stock + size), now);
        v.Commands.AddRange(_cmdShown);
        v.CommandLit = _cmdPick;
        var listSec = cursorName == null ? null
            : left.Concat(right).FirstOrDefault(x => x.Rows.Any(r => r.Count > 0 && r[0].Value == cursorName));
        // No cursor known (a snapshot without one): the first left section is the list, shown, not clickable.
        listSec ??= left.FirstOrDefault(x => x.Rows.Count > 1);
        var cursorRow = cursorName == null ? -1 : listSec?.Rows.FindIndex(r => r.Count > 0 && r[0].Value == cursorName) ?? -1;
        if (listSec != null)
        {
            var table = listSec.Rows.Any(r => r.Count > 1);
            bool Dim(Cell c) => ShopColour(c.Colour, MenuColors.Vanilla) == MenuColors.Vanilla.TextDim;
            // The page's name: one text over a table, or dim on its own (an empty storage page has only it).
            bool Tab(List<Cell> r) => r.Count == 1 && (table || Dim(r[0]));
            // How full the bag and the storage are ("30/40   6/99"), over storage's list: a detail, not an entry.
            bool Counts(List<Cell> r) => r.Count > 0 && r.All(c => CountText.IsMatch(Plain(c.Value)));
            // Every entry of the game's list shown (no scrolling): a row's index is its place among the entries, so
            // an item the catalog doesn't know (storage's extra items) is still lit and clickable.
            var entries = Enumerable.Range(0, listSec.Rows.Count)
                .Where(i => listSec.Rows[i].Count > 0 && !Tab(listSec.Rows[i]) && !Counts(listSec.Rows[i])).ToList();
            var byPlace = !frozen && count > 0 && entries.Count == count && cursor >= 0 && cursor < count;
            if (cursorRow < 0 && byPlace)
                cursorRow = entries[(int)cursor];
            for (var ri = 0; ri < listSec.Rows.Count; ri++)
            {
                var r = listSec.Rows[ri];
                if (r.Count == 0)
                    continue;
                if (Counts(r))
                {
                    v.Details.Add(string.Join("  ", r.Select(c => Plain(c.Value))));
                    continue;
                }
                var tab = Tab(r);
                var index = tab ? -1 : byPlace ? entries.IndexOf(ri) : cursorRow >= 0 ? (int)cursor + (ri - cursorRow) : -1;
                if (index >= count)
                    index = -1;
                v.Rows.Add(new ShopRowView(Plain(r[0].Value), r.Count > 1 ? Plain(r[1].Value) : "",
                    r.Count > 2 ? string.Join(" ", r.Skip(2).Select(c => Plain(c.Value))) : "", tab || Dim(r[0]), index, tab));
                if (ri == cursorRow)
                    v.RowLit = v.Rows.Count - 1;
            }
        }
        foreach (var sec in left.Concat(right).Where(x => x != listSec))
            foreach (var r in sec.Rows.Where(r => r.Count > 0))
                v.Details.Add(string.Join("  ", r.Select(c => Plain(c.Value))));
        if (frozen)
            PlusOfferText(pages: false, hold: true, generation: _confirmStartAt);
        else
            PlusOfferText(pages: false);
    }

    /// <summary>From DrawGrunty: Hungry Grunty's step as a shop's. Talk / Feed is the command list, its words the talk
    /// (page under page), the feed list the list (how many you have on the right, the ones you can't feed dimmed, the
    /// game's line about it as the help line) and its Yes / No the confirm over the list as it was.</summary>
    private void PlusGrunty(bool talk, bool held, long step, List<ScreenHook.Text> rows, long cursor, long top, long count,
        long yesNo, bool words, Func<float, float, Vector2> at)
    {
        var v = GameShop.View;
        var now = _ctx.Game.Time;
        _plusGrunty = true;
        v.Title = GruntyName;
        v.Body = ShopBody();
        if (words)
        {
            _plusGruntyTitle = _gruntyTitle.Trim();
            _plusGruntyWords.Clear();
            _plusGruntyWords.AddRange(_gruntyWords.Select(w => w.Trim()).Where(w => w.Length > 0));
        }
        void Words()
        {
            if (!words && !held)
                return;
            v.TextTitle = _plusGruntyTitle;
            v.TextLines.AddRange(_plusGruntyWords);
        }
        void Picked()
        {
            v.Commands.AddRange(_gruntyCmds);
            v.CommandLit = _gruntyPick;
        }
        if (talk)
        {
            _gruntyWhy = held ? "talk, between pages (Windows+)" : "talk (Windows+)";
            v.Step = ShopStep.Talk;
            Picked();
            v.Anchor = _gruntyCmdMin ?? _cmdBoxMin;
            Words();
            v.PageWaiting = words;
            return;
        }
        switch (step)
        {
            case 0:
            {
                _gruntyWhy = "Talk / Feed (Windows+)";
                var cmds = rows.Select(r => r.Value.Trim()).ToList();
                var c = Math.Clamp((int)cursor, 0, cmds.Count - 1);
                var z = CommandSizes();
                var game = at(rows.Min(r => r.X), rows[0].Y) - new Vector2(z.Inner, z.HeadH + 10 * z.S);
                // Where the talk prompt was, else where the game draws its list.
                var place = _cmdBoxAt > 0 && now - Math.Max(_cmdBoxAt, _promptAt) < 1.0 ? _cmdBoxMin : game;
                (_cmdBoxMin, _cmdBoxAt) = (place, now);
                _gruntyCmds.Clear();
                _gruntyCmds.AddRange(cmds);
                _gruntyPick = c;
                _gruntyCmdMin = place;
                v.Step = ShopStep.Commands;
                v.CommandsLive = true;
                Picked();
                v.Anchor = place;
                Words();
                break;
            }
            case 2:
                _gruntyWhy = "feed list (Windows+)";
                _gruntyList.Clear();
                _gruntyList.AddRange(rows);
                (_gruntyListCursor, _gruntyListTop, _gruntyListCount, _gruntyListAt) = (cursor, top, count, now);
                GruntyPage(_gruntyList, cursor, top, count);
                v.Step = ShopStep.List;
                Picked();
                v.Anchor = GruntyListAt(_gruntyList, at);
                PlusGruntyRows();
                v.TextLines.AddRange(_gruntyPage.Side);
                break;
            default:
                _gruntyWhy = "Yes / No (Windows+)";
                var snap = _gruntyList.Count > 0 && now - _gruntyListAt < 30 ? _gruntyList : new List<ScreenHook.Text>();
                GruntyPage(snap, _gruntyListCursor, _gruntyListTop, _gruntyListCount);
                v.Step = ShopStep.Confirm;
                Picked();
                v.Anchor = snap.Count > 0 ? GruntyListAt(snap, at) : at(rows.Min(r => r.X), rows[0].Y);
                PlusGruntyRows();
                v.Choices.AddRange(rows.Select(r => r.Value.Trim()));
                v.ChoiceLit = (int)Math.Clamp(yesNo, 0, rows.Count - 1);
                Words();
                break;
        }
    }

    private void PlusGruntyRows()
    {
        var v = GameShop.View;
        var p = _gruntyPage;
        for (var i = 0; i < p.Rows.Count; i++)
        {
            var r = p.Rows[i];
            var dim = !r.Enabled || ShopColour(r.Colour, MenuColors.Vanilla) == MenuColors.Vanilla.TextDim;
            v.Rows.Add(new ShopRowView(r.Name, r.Count, "", dim, r.Enabled ? r.Index : -1));
        }
        v.RowLit = p.Cursor >= 0 && p.Cursor < p.Rows.Count ? p.Cursor : -1;
    }

    /// <summary>From DrawChoices: the OK / Cancel the shop asked.</summary>
    private void PlusChoices(List<ScreenHook.Text> rows, int cursor)
    {
        var v = GameShop.View;
        v.Step = ShopStep.Confirm;
        v.Choices.Clear();
        v.Choices.AddRange(rows.Select(r => r.Value.Trim()));
        v.ChoiceLit = cursor;
        PlusOfferText(pages: false, hold: true, generation: _confirmStartAt);
    }
}
