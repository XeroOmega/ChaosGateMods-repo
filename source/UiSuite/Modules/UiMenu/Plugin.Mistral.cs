using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>
/// Mistral (by the canal; the Treasure Dungeon exchange's window) in Windows+' window, as Hungry Grunty is: its
/// Talk / Shop / Identify is the command list (where the talk prompt was; a click walks its cursor with its keys and
/// confirms), and Talk keeps the window with Talk lit for its words, page under page. Its Shop and Identify steps, and
/// any other step, stay the game's (its panels shown again, its texts the sharp copy). With Windows+ off, Windows Basic
/// draws the same steps as Hungry Grunty's: Talk / Shop / Identify as the command window (its words in its column), the
/// exchange list as an NPC window page with the lit exchange's description beside it.
/// <para>The game still runs its window every frame and keeps every key and action; its texts come from the sharp text
/// capture, its panels are skipped while Windows+ draws it, and its step, cursor and words are read from its state
/// (ScreenHook.ReadMistral, ReadMistralText).</para>
/// </summary>
internal sealed partial class Plugin
{
    /// <summary>Its steps UI Suite knows: its Talk / Shop / Identify, its exchange list (Shop), and its talk.</summary>
    private const int MistralCommands = 0, MistralExchange = 1, MistralTalk = 6;

    /// <summary>The steps the game draws with only its text window (its words): its talk (6), and its other lines
    /// (seen: 11, "You don't have enough exchange items." and "you don't have any scrolls!"; 4, 5 and 9 take the same
    /// drawing in its code). Its Identify list (2), its Yes / No (3, 8) and its item cards (7, 10) aren't among them.</summary>
    private static bool MistralWordStep(int step) => step is MistralTalk or 4 or 5 or 9 or >= 11;

    private bool MistralOn => ReplaceShops && _config.ShopMistral && _screens.CanCapture && _screens.MistralFound;
    private readonly NpcPage _mistralPage = new();
    /// <summary>Windows Basic: its words are in the command window's column now.</summary>
    private bool _mistralSlotFilled;
    private double _mistralAt = -10, _mistralWordsAt = -10;
    /// <summary>When its window last ran (any step; DrawMistral).</summary>
    private double _mistralRunAt = -10;
    private string _mistralWhy = "";
    /// <summary>Its exchange list's lit row and the game's description of it, as drawn this frame (for the inspector).</summary>
    private (int Index, string Text) _mistralDesc = (-1, "");
    private byte _mistralDrawnSeen;
    /// <summary>Its commands as last shown, the one picked, and where its window was.</summary>
    private readonly List<string> _mistralCmds = new();
    private int _mistralPick = -1;
    private Vector2? _mistralCmdMin;
    private readonly List<string> _mistralWords = new();
    private string _mistralTitle = "";
    /// <summary>Its last words, kept between two pages (the game draws none for a moment).</summary>
    private readonly List<string> _mistralShown = new();
    private string _mistralShownTitle = "";

    /// <summary>Its words are UI Suite's to show: Windows+' window, or Windows Basic's command window when the help box
    /// and the shop words in it are UI Suite's (as Grunty's); otherwise the game's text window shows them.</summary>
    private bool MistralWordsOurs => _screens.MistralTextFound && (PlusShop || (_config.ShopTextSlot && ReplaceHelpBox));
    private bool MistralLive => _ctx.Game.Time - _mistralAt < 0.25;
    private bool MistralDrawing => _ctx.Game.Time - _mistralAt < 0.1;

    /// <summary>Its words, only while the game draws them (its text window keeps old texts behind after).</summary>
    private bool MistralWords()
    {
        var now = _ctx.Game.Time;
        var d = _screens.MistralTextDrawn;
        if (d != _mistralDrawnSeen)
            (_mistralDrawnSeen, _mistralWordsAt) = (d, now);
        if (now - _mistralWordsAt > 0.2)
        {
            _mistralTitle = "";
            _mistralWords.Clear();
            return false;
        }
        return _screens.ReadMistralText(out _mistralTitle, _mistralWords, out _) && _mistralTitle.Length + _mistralWords.Count > 0;
    }

    /// <summary>The game's panels are skipped only on a step Windows+ draws.</summary>
    private bool MistralHides()
    {
        if (!MistralOn || !_screens.ReadMistral(out var step, out _))
            return false;
        if (step == MistralCommands)
            return MistralWordsOurs || !MistralWords();
        if (step == MistralExchange)
            return _screens.MistralListFound && _mistralCmds.Count > 0;
        return MistralWordStep(step) && MistralWordsOurs && _mistralCmds.Count > 0 && MistralWords();
    }

    /// <summary>Why and when its last visit ended (the Vanilla probe's mistral line).</summary>
    private string _mistralEnded = "";

    private void MistralEndVisit(string why)
    {
        if (_mistralCmdMin != null || _mistralCmds.Count > 0)
            _mistralEnded = $"{why} at {_ctx.Game.Time:F1}";
        _mistralCmds.Clear();
        _mistralPick = -1;
        _mistralCmdMin = null;
        _mistralShown.Clear();
        _mistralShownTitle = "";
        if (_mistralSlotFilled && _slots.TryGetValue(CmdSlot, out var slot))
            slot.Clear();
        _mistralSlotFilled = false;
    }

    private void MistralIdle()
    {
        // Windows Basic: its words out of the command window's column once it's gone a moment (the prompt's shares it).
        if (_mistralSlotFilled && _ctx.Game.Time - _mistralAt > 0.6)
        {
            _mistralSlotFilled = false;
            if (_slots.TryGetValue(CmdSlot, out var slot))
                slot.Clear();
        }
        // A visit over (its talk can take a long while): the commands are kept that long.
        // (Its window runs on through its Shop and Identify, drawn by the game or not: counted from its last run.)
        if (_ctx.Game.Time - Math.Max(_mistralAt, _mistralRunAt) > 60 && _mistralCmds.Count > 0)
            MistralEndVisit("idle 60 s");
        // Its window closed (not run for a while: it runs on through its Shop and Identify) and the talk prompt back:
        // the next visit starts afresh, where the prompt is then.
        var now = _ctx.Game.Time;
        if (_mistralCmdMin != null && now - _mistralRunAt > 0.5 && now - _promptAt < 0.2)
            MistralEndVisit("window closed, prompt back");
        if (!MistralLive)
            _mistralWhy = MistralOn ? "idle" : !_config.ShopMistral ? "off" : !ReplaceShops ? "shops off"
                : !_screens.CanCapture ? "the game's texts can't be captured" : "not found";
    }

    /// <summary>From DrawSharp with its window's texts this frame; false: not drawn here (the sharp text copy is drawn).</summary>
    private bool DrawMistral(List<ScreenHook.Text> texts)
    {
        _mistralRunAt = _ctx.Game.Time;
        MistralIdle();
        if (!_screens.ReadMistral(out var step, out var cursor))
        {
            _mistralWhy = "no state: the game's own";
            return false;
        }
        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return false;
        Vector2 At(float x, float y) => HudSpace.ToScreen(area, x * ShopUnit, y * ShopUnit, HudSpace.Side.Centre);
        var all = texts.Where(t => t.Value.Trim().Length > 0 && float.IsFinite(t.X) && float.IsFinite(t.Y))
            .OrderBy(t => t.Y).ThenBy(t => t.X).ToList();
        var rows = all;
        // Its name is drawn above the list, off its column (seen: "Mistral" at x 60, the commands at x 53): the commands
        // are the rows of the largest column.
        if (step == MistralCommands && rows.Count > 1)
        {
            var col = rows.GroupBy(t => MathF.Round(t.X)).OrderByDescending(g => g.Count()).First().Key;
            rows = rows.Where(t => MathF.Round(t.X) == col).ToList();
        }
        var now = _ctx.Game.Time;
        var talk = MistralWordStep(step);
        if (step != MistralCommands && step != MistralExchange && !talk)
        {
            _mistralWhy = $"step {step}: the game's own";
            return false;
        }
        if (step == MistralExchange && !(_screens.MistralListFound && _mistralCmds.Count > 0 && all.Count > 0))
        {
            _mistralWhy = _screens.MistralListFound ? "exchange list, no visit or texts: the game's own" : "exchange list (its cursor not found): the game's own";
            return false;
        }
        // The game's talk prompt is up: no visit (its window keeps running there with its last words left behind).
        if (talk && now - _promptAt < 0.15)
        {
            MistralEndVisit("talk prompt");
            _mistralWhy = "talk prompt";
            return false;
        }
        var words = MistralWords();
        // Its last words are held only between two pages of its words (its lists show none: the game's window shows no
        // lines there once the words are over).
        var held = talk && !words && _mistralShown.Count > 0 && now - _mistralAt < 0.4;
        if (talk && !((words || held) && MistralWordsOurs && _mistralCmds.Count > 0))
        {
            _mistralWhy = $"step {step}{(words ? ", its words" : "")}: the game's own";
            return false;
        }
        if (step == MistralCommands && rows.Count == 0)
        {
            _mistralWhy = "no commands yet: the game's own";
            return false;
        }
        _mistralAt = now;
        _vhScreen ??= "Mistral";
        Look("shop");
        // Armed on its lists too, so its next words aren't drawn by the game for a frame first (as Grunty's).
        if (!words && !talk && MistralWordsOurs)
            _screens.HideMistralTextFor(30);
        if (words && MistralWordsOurs)
        {
            _screens.HideMistralTextFor(30);
            _mistralShownTitle = _mistralTitle.Trim();
            _mistralShown.Clear();
            _mistralShown.AddRange(_mistralWords.Select(w => w.Trim()).Where(w => w.Length > 0));
        }
        if (PlusShop)
        {
            if (step == MistralExchange)
                PlusMistralExchange(all);
            else
                PlusMistral(talk, words, held, rows, cursor, At);
            return true;
        }
        if (step == MistralExchange)
            BasicMistralExchange(all, At);
        else
            BasicMistral(talk, words, rows, cursor, At);
        return true;
    }

    // ---- Windows Basic -----------------------------------------------------------------------------------------------

    /// <summary>Talk / Shop / Identify as the command window (as a shop's), or Talk lit with its words in its column.</summary>
    private void BasicMistral(bool talk, bool words, List<ScreenHook.Text> rows, long cursor, Func<float, float, Vector2> at)
    {
        if (words && MistralWordsOurs)
            MistralSlotWords();
        if (talk)
        {
            _mistralWhy = words ? "words" : "words, between pages";
            DrawCommandWindow(_mistralCmds, Math.Clamp(_mistralPick, 0, _mistralCmds.Count - 1), _mistralCmdMin ?? _cmdBoxMin, 1f, live: false);
            return;
        }
        _mistralWhy = "Talk / Shop / Identify";
        var cmds = rows.Select(r => r.Value.Trim()).ToList();
        var c = Math.Clamp((int)cursor, 0, cmds.Count - 1);
        SeeCommands(rows, c);
        var z = CommandSizes();
        var game = at(rows.Min(r => r.X), rows[0].Y) - new Vector2(z.Inner, z.HeadH + 10 * z.S);
        // Where it was this visit (back from its Shop or Identify), else where the talk prompt was, else the game's list.
        var place = _mistralCmdMin ?? (_cmdBoxAt > 0 && _ctx.Game.Time - Math.Max(_cmdBoxAt, _promptAt) < 1.0 ? _cmdBoxMin : game);
        DrawCommandWindow(cmds, c, place, 1f, live: true, pick: i => MistralPick(MistralCommands, i));
        _mistralCmds.Clear();
        _mistralCmds.AddRange(cmds);
        _mistralPick = c;
        _mistralCmdMin = _cmdBoxMin;
    }

    /// <summary>Its words into the command window's text column, page under page as a shop's NPC talks.</summary>
    private void MistralSlotWords()
    {
        if (!_slots.TryGetValue(CmdSlot, out var slot))
            _slots[CmdSlot] = slot = new TextSlot { Pages = true, Inline = true };
        FillSlot(slot, _mistralTitle, _mistralWords);
        _mistralSlotFilled = true;
    }

    /// <summary>Its exchange list as an NPC window page: Talk / Shop / Identify in its column (Shop lit), a row each
    /// exchange (the item, what it takes), the lit one's description in the right column (the catalog's, else the
    /// game's line). A click on a row walks the game's cursor there and confirms once (its Yes / No is the game's).</summary>
    private void BasicMistralExchange(List<ScreenHook.Text> texts, Func<float, float, Vector2> at)
    {
        var (title, list, help) = MistralExchangeTexts(texts);
        var c = (int)_screens.ReadMistralList();
        _mistralWhy = $"exchange list, {list.Count} rows, cursor {c} (Windows Basic)";
        var p = _mistralPage;
        p.Clear();
        p.Title = title.Length > 0 ? title : _shopName.Length > 0 ? _shopName : "MISTRAL";
        p.Screen = "Mistral";
        p.Commands.AddRange(_mistralCmds);
        p.Command = _mistralPick;
        for (var i = 0; i < list.Count; i++)
            p.Rows.Add(new NpcRow(list[i][0].Value.Trim(), string.Join("  ", list[i].Skip(1).Select(t => t.Value.Trim())), list[i][0].Colour, i));
        p.Cursor = c;
        var text = string.Join(" ", help.Where(h => h.Length > 0));
        _mistralDesc = (c, text);
        if (c >= 0 && c < list.Count)
        {
            var name = System.Text.RegularExpressions.Regex.Replace(list[c][0].Value.Trim(), @"\s*x\d+$", "");
            var desc = _catalog?.DescriptionOf(name);
            p.Side.Add(string.IsNullOrEmpty(desc) ? text : desc);
        }
        var first = list.Count > 0 ? list[0][0] : texts[0];
        DrawNpcPage(p, at(first.X, first.Y), _mistralCmdMin,
            new NpcActions(Row: i => MistralPick(MistralExchange, i), Back: () => Press(_config.BackKey)));
    }

    /// <summary>Its exchange list's texts, as drawn: the title alone on its line, the column heads ("Item", "Required")
    /// as the first line of two, a line of two each exchange, then the description's lines.</summary>
    private static (string Title, List<List<ScreenHook.Text>> List, List<string> Help) MistralExchangeTexts(List<ScreenHook.Text> texts)
    {
        string title = "";
        var heads = false;
        var list = new List<List<ScreenHook.Text>>();
        var help = new List<string>();
        foreach (var line in texts.GroupBy(t => MathF.Round(t.Y)).OrderBy(g => g.Key).Select(g => g.OrderBy(t => t.X).ToList()))
        {
            if (line.Count >= 2)
            {
                if (heads)
                    list.Add(line);
                heads = true;
            }
            else if (list.Count > 0)
                help.Add(line[0].Value.Trim());
            else if (!heads && title.Length == 0)
                title = line[0].Value.Trim();
        }
        return (title, list, help);
    }

    /// <summary>Windows Basic: a click on one of its commands or exchanges walks the game's cursor there with its keys,
    /// then confirms once, while the game is still on that step (as Grunty's).</summary>
    private void MistralPick(int step, int index)
    {
        if (_step != Step.None || !MistralLive)
            return;
        int Current() => step == MistralExchange ? MistralListCursor() : MistralCursorAt(step);
        if (Current() != index)
        {
            StartWalk(new Walk(Current, () => MistralLive && Current() >= 0, d => d > 0 ? VkDown : VkUp, index,
                _config.ClickMode == 1 ? null : () => MistralPick(step, index)), _ctx.Game.Time);
            return;
        }
        _wantCursor = index;
        _confirmAfterMouseUp = true;
        _cursorReady = () => MistralLive && Current() == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }

    /// <summary>Its exchange list (Shop) into Windows+' view, Shop lit: its title, a row an exchange (the item and what
    /// it takes), the lit one's description under it. Its texts, as drawn: the title alone on its line, the column
    /// heads ("Item", "Required") as the first line of two, a line of two each exchange, then the description's lines.</summary>
    private void PlusMistralExchange(List<ScreenHook.Text> texts)
    {
        var v = GameShop.View;
        _plusMistral = true;
        v.Title = _shopName.Length > 0 ? _shopName : "MISTRAL";
        v.Body = ShopBody();
        string title = "";
        var heads = false;
        var list = new List<List<ScreenHook.Text>>();
        var help = new List<string>();
        foreach (var line in texts.GroupBy(t => MathF.Round(t.Y)).OrderBy(g => g.Key).Select(g => g.OrderBy(t => t.X).ToList()))
        {
            if (line.Count >= 2)
            {
                if (heads)
                    list.Add(line);
                heads = true;
            }
            else if (list.Count > 0)
                help.Add(line[0].Value.Trim());
            else if (!heads && title.Length == 0)
                title = line[0].Value.Trim();
        }
        var c = (int)_screens.ReadMistralList();
        _mistralWhy = $"exchange list, {list.Count} rows, cursor {c} (Windows+)";
        v.Step = ShopStep.List;
        v.Commands.AddRange(_mistralCmds);
        v.CommandLit = _mistralPick;
        v.Anchor = _mistralCmdMin ?? _cmdBoxMin;
        if (title.Length > 0)
            v.Rows.Add(new ShopRowView(title, "", "", false, -1, Tab: true));
        for (var i = 0; i < list.Count; i++)
        {
            var r = list[i];
            if (c == i)
                v.RowLit = v.Rows.Count;
            v.Rows.Add(new ShopRowView(r[0].Value.Trim(), string.Join("  ", r.Skip(1).Select(t => t.Value.Trim())), "", false, i));
        }
        v.TextLines.AddRange(help.Where(h => h.Length > 0));
        // Its descriptions are one or two lines: room for two, so the window keeps its height down the list.
        v.TextMinLines = 2;
        _mistralDesc = (c, string.Join(" ", help.Where(h => h.Length > 0)));
    }

    /// <summary>The inspector's text for its exchange <paramref name="index"/>: the item's description from the catalog
    /// (its name without the " x1"), else the game's description while that row is lit.</summary>
    private (string Title, string Text)? MistralDescribe(int index)
    {
        var row = GameShop.View.Rows.FirstOrDefault(r => r.Index == index && !r.Tab);
        if (row == null)
            return null;
        var name = System.Text.RegularExpressions.Regex.Replace(row.Name, @"\s*x\d+$", "");
        var text = _catalog?.DescriptionOf(name);
        if (string.IsNullOrEmpty(text) && _mistralDesc.Index == index)
            text = _mistralDesc.Text;
        return string.IsNullOrEmpty(text) ? null : (name, text);
    }

    /// <summary>Its step into Windows+' view: the command list, or its words (its talk, its other lines) with the
    /// command picked lit.</summary>
    private void PlusMistral(bool talk, bool words, bool held, List<ScreenHook.Text> rows, long cursor, Func<float, float, Vector2> at)
    {
        var v = GameShop.View;
        var now = _ctx.Game.Time;
        _plusMistral = true;
        v.Title = _shopName.Length > 0 ? _shopName : "MISTRAL";
        v.Body = ShopBody();
        void Words()
        {
            if (!words && !held)
                return;
            v.TextTitle = _mistralShownTitle;
            v.TextLines.AddRange(_mistralShown);
        }
        if (talk)
        {
            _mistralWhy = held ? "words, between pages (Windows+)" : "words (Windows+)";
            v.Step = ShopStep.Talk;
            v.Commands.AddRange(_mistralCmds);
            v.CommandLit = _mistralPick;
            v.Anchor = _mistralCmdMin ?? _cmdBoxMin;
            Words();
            v.PageWaiting = words;
            return;
        }
        _mistralWhy = "Talk / Shop / Identify (Windows+)";
        var cmds = rows.Select(r => r.Value.Trim()).ToList();
        var c = Math.Clamp((int)cursor, 0, cmds.Count - 1);
        var z = CommandSizes();
        var game = at(rows.Min(r => r.X), rows[0].Y) - new Vector2(z.Inner, z.HeadH + 10 * z.S);
        // Where it was this visit (back from its Shop or Identify), else where the talk prompt was (Windows+ keeps its
        // window where the prompt put it while the window stays up, so a later reopening comes back there too), else
        // where the game draws its list.
        var place = _mistralCmdMin ?? (now - _promptAt < 1.0 ? _promptAnchor : _cmdBoxAt > 0 && now - _cmdBoxAt < 1.0 ? _cmdBoxMin : game);
        (_cmdBoxMin, _cmdBoxAt) = (place, now);
        _mistralCmds.Clear();
        _mistralCmds.AddRange(cmds);
        _mistralPick = c;
        _mistralCmdMin = place;
        v.Step = ShopStep.Commands;
        v.CommandsLive = true;
        v.Commands.AddRange(_mistralCmds);
        v.CommandLit = c;
        v.Anchor = place;
        Words();
    }

    /// <summary>Its exchange list's cursor while it is on that list, else -1.</summary>
    private int MistralListCursor() =>
        _screens.ReadMistral(out var st, out _) && st == MistralExchange ? (int)_screens.ReadMistralList() : -1;

    /// <summary>Its list's cursor while it is on <paramref name="step"/>, else -1.</summary>
    private int MistralCursorAt(int step) =>
        _screens.ReadMistral(out var st, out var c) && st == step ? (int)c : -1;
}
