using System.Numerics;
using System.Text.RegularExpressions;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>
/// Hungry Grunty (the Grunty in town you feed) as the shop's windows, step by step like a shop: its Talk / Feed list is
/// the command window (where the talk prompt was), Feed opens the feed list out of it (the command column on its left,
/// Feed lit, the list with how many you have, the ones you can't feed dimmed, and the game's line about it under the
/// list), and the Yes / No unrolls out of that window's corner while the list waits dimmed. Talk keeps the command window
/// with Talk lit for the Grunty's words, as a shop does (Plugin.ShopCommands).
/// <para>The game still runs its window every frame and keeps every key and action; its texts come from the sharp text
/// capture (ScreenHook.Sharp), its panels, bar and labels are skipped while UI Suite draws it, and the step and cursors
/// are read from its state (ScreenHook.ReadGrunty). A step UI Suite doesn't know stays the game's.</para>
/// </summary>
internal sealed partial class Plugin
{
    /// <summary>Its Virtual Hitboxes screen (Talk / Feed: Choice0..; the feed list: Command0.., Row0.., Back; Yes / No:
    /// Confirm0.., Back).</summary>
    private const string GruntyScreen = "Hungry Grunty";
    /// <summary>The Grunty's name on its windows (the game draws it as a label).</summary>
    private const string GruntyName = "HUNGRY GRUNTY";
    /// <summary>In the game's units: the feed list is above this, its line about the list below.</summary>
    private const float GruntyPromptY = 330f;

    private bool GruntyOn => ReplaceShops && _config.ShopGrunty && _screens.CanCapture && _screens.GruntyFound;
    private double _gruntyAt = -10, _gruntyListAt = -10;
    private string _gruntyWhy = "";
    private readonly List<ScreenHook.Text> _gruntyList = new();
    private long _gruntyListCursor, _gruntyListTop, _gruntyListCount;
    private readonly NpcPage _gruntyPage = new();
    private int _gruntySwitchTo = -1;
    private double _gruntySwitchAt = -10;
    /// <summary>Talk / Feed as last shown, the one picked, and where its window was (its talk and the feed list open there).</summary>
    private readonly List<string> _gruntyCmds = new();
    private int _gruntyPick = -1;
    private Vector2? _gruntyCmdMin;
    /// <summary>Its words or question this frame (its text window).</summary>
    private readonly List<string> _gruntyWords = new();
    private string _gruntyTitle = "";

    /// <summary>Its words go into the command window's text column (the help box's own switches), else they stay the game's.</summary>
    private bool GruntyWordsInWindow => _config.ShopTextSlot && ReplaceHelpBox && _screens.GruntyTextFound;

    /// <summary>Its words are drawn by UI Suite: in the command window's column, or in Windows+' window.</summary>
    private bool GruntyWordsOurs => GruntyWordsInWindow || (PlusShop && _screens.GruntyTextFound);

    private byte _gruntyDrawnSeen;
    private double _gruntyWordsAt = -10;
    /// <summary>Its words went into the command window's column this visit (cleared with the visit).</summary>
    private bool _gruntySlotFilled;

    /// <summary>Its words, only while the game draws them (its text window keeps old, freed texts behind after).</summary>
    private bool GruntyWords()
    {
        var now = _ctx.Game.Time;
        var d = _screens.GruntyTextDrawn;
        if (d != _gruntyDrawnSeen)
            (_gruntyDrawnSeen, _gruntyWordsAt) = (d, now);
        if (now - _gruntyWordsAt > 0.2)
        {
            _gruntyTitle = "";
            _gruntyWords.Clear();
            return false;
        }
        return _screens.ReadGruntyText(out _gruntyTitle, _gruntyWords, out _) && _gruntyTitle.Length + _gruntyWords.Count > 0;
    }

    /// <summary>UI Suite draws the Grunty's window this frame or the last.</summary>
    private bool GruntyDrawing => _ctx.Game.Time - _gruntyAt < 0.1;
    private bool GruntyLive => _ctx.Game.Time - _gruntyAt < 0.25;

    /// <summary>The game's panels are skipped only on a step UI Suite draws.</summary>
    private bool GruntyHides()
    {
        if (!_screens.ReadGrunty(out var step, out _, out _, out _, out _))
            return false;
        if (step is 2 or 3)
            return true;
        if (step == 0)
            return GruntyWordsOurs || !GruntyWords();
        // Its talk: drawn as the command window with the words, when they can go there.
        return GruntyWordsOurs && _gruntyCmds.Count > 0 && GruntyWords();
    }

    /// <summary>A visit over: Talk / Feed forgotten, its words out of the command window's column (the talk prompt's
    /// window shares it).</summary>
    private void GruntyEndVisit()
    {
        _gruntyCmds.Clear();
        _gruntyPick = -1;
        _gruntyCmdMin = null;
        if (_gruntySlotFilled && _slots.TryGetValue(CmdSlot, out var s))
            s.Clear();
        _gruntySlotFilled = false;
    }

    private void GruntyIdle()
    {
        if (_gruntySlotFilled && _ctx.Game.Time - _gruntyAt > 0.6)
        {
            _gruntySlotFilled = false;
            if (_slots.TryGetValue(CmdSlot, out var s))
                s.Clear();
        }
        // A visit over: the next one starts from its talk prompt again (which ends it at once); its talk in the game's
        // dialog box can take a long while with its window down, so the commands are kept that long.
        if (_ctx.Game.Time - _gruntyAt > 60 && _gruntyCmds.Count > 0)
        {
            _gruntyCmds.Clear();
            _gruntyPick = -1;
            _gruntyCmdMin = null;
        }
        if (!GruntyLive)
            _gruntyWhy = GruntyOn ? "idle" : !_config.ShopGrunty ? "off" : !ReplaceShops ? "shops off" : "not found";
    }

    /// <summary>From DrawSharp with the window's texts this frame; false: not drawn (the sharp text copy is drawn instead).</summary>
    private bool DrawGrunty(List<ScreenHook.Text> texts)
    {
        GruntyIdle();
        if (!_screens.ReadGrunty(out var step, out var cursor, out var top, out var yesNo, out var count))
        {
            _gruntyWhy = "no state: the game's own";
            return false;
        }
        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return false;
        Vector2 At(float x, float y) => HudSpace.ToScreen(area, x * ShopUnit, y * ShopUnit, HudSpace.Side.Centre);
        var rows = texts.Where(t => t.Value.Trim().Length > 0 && float.IsFinite(t.X) && float.IsFinite(t.Y))
            .OrderBy(t => t.Y).ThenBy(t => t.X).ToList();
        // Its talk (after Talk, or Feed's words before the list, or after Yes / No): no texts of its own, only its words.
        var talk = rows.Count == 0 || step is not (0 or 2 or 3);
        // The game's talk prompt is up: no visit (Grunty's window keeps running there with its last words left behind).
        if (talk && _ctx.Game.Time - _promptAt < 0.15)
        {
            GruntyEndVisit();
            _gruntyWhy = "talk prompt";
            return false;
        }
        var words = GruntyWords();
        // Between two pages the game draws no words for a moment: the window waits for the next one.
        var held = !words && _gruntySlotFilled && _ctx.Game.Time - _gruntyAt < 0.4;
        if (talk && !((words || held) && GruntyWordsOurs && _gruntyCmds.Count > 0))
        {
            _gruntyWhy = $"step {step}{(words ? ", its words" : "")}: the game's own";
            return false;
        }
        var now = _ctx.Game.Time;
        _gruntyAt = now;
        _shopName = GruntyName;
        _vhScreen ??= GruntyScreen;
        Look("shop");
        // Its words are UI Suite's to show from here (the column, the Yes / No's question). Kept armed on its own steps
        // too (Talk / Feed, the list), so the next words (Feed's before the list, Talk again) aren't drawn by the game
        // for a frame before UI Suite has read them: the game's text box flashed there.
        if ((words || !talk) && (GruntyWordsOurs || step == 3))
            _screens.HideGruntyTextFor(30);
        // Windows+ draws it: every step goes into its view (Plugin.Plus), nothing is drawn here.
        if (PlusShop)
        {
            PlusGrunty(talk, held, step, rows, cursor, top, count, yesNo, words, At);
            return true;
        }
        if (talk)
        {
            _gruntyWhy = held ? "talk (between pages)" : "talk";
            if (words)
                GruntySlotWords();
            DrawCommandWindow(_gruntyCmds, Math.Clamp(_gruntyPick, 0, _gruntyCmds.Count - 1), _gruntyCmdMin ?? _cmdBoxMin, 1f, live: false);
            return true;
        }
        switch (step)
        {
            case 0:
                _gruntyWhy = "Talk / Feed";
                if (words && GruntyWordsInWindow)
                    GruntySlotWords();
                // A command clicked in the feed list's column: back here, then that one.
                if (_gruntySwitchTo >= 0)
                {
                    var to = _gruntySwitchTo;
                    _gruntySwitchTo = -1;
                    if (now - _gruntySwitchAt < 2)
                        GruntyPick(0, to);
                }
                GruntyCommands(rows, (int)cursor, At);
                break;
            case 2:
                _gruntyWhy = "feed list";
                _gruntyList.Clear();
                _gruntyList.AddRange(rows);
                (_gruntyListCursor, _gruntyListTop, _gruntyListCount, _gruntyListAt) = (cursor, top, count, now);
                GruntyPage(_gruntyList, cursor, top, count);
                DrawNpcPage(_gruntyPage, GruntyListAt(_gruntyList, At), _gruntyCmdMin,
                    new NpcActions(Row: i => GruntyPick(2, i), Command: GruntySwitch, Back: () => Press(_config.BackKey)));
                break;
            default:
                _gruntyWhy = "Yes / No";
                // The list as it was, dimmed, with the question in its right column and Yes / No under it.
                var snap = _gruntyList.Count > 0 && now - _gruntyListAt < 30 ? _gruntyList : new List<ScreenHook.Text>();
                GruntyPage(snap, _gruntyListCursor, _gruntyListTop, _gruntyListCount);
                _gruntyPage.Options.AddRange(rows.Select(r => r.Value.Trim()));
                _gruntyPage.Option = (int)Math.Clamp(yesNo, 0, rows.Count - 1);
                if (words)
                {
                    if (_gruntyTitle.Trim().Length > 0)
                        _gruntyPage.Question.Add(_gruntyTitle.Trim());
                    _gruntyPage.Question.AddRange(_gruntyWords.Select(w => w.Trim()).Where(w => w.Length > 0));
                }
                DrawNpcPage(_gruntyPage, snap.Count > 0 ? GruntyListAt(snap, At) : At(rows.Min(r => r.X), rows[0].Y), _gruntyCmdMin,
                    new NpcActions(Option: i => GruntyPick(3, i), Back: () => Press(_config.BackKey)));
                break;
        }
        return true;
    }

    // ---- Step one: Talk / Feed, as the command window ----------------------------------------------------------------

    private void GruntyCommands(List<ScreenHook.Text> rows, int cursor, Func<float, float, Vector2> at)
    {
        var cmds = rows.Select(r => r.Value.Trim()).ToList();
        cursor = Math.Clamp(cursor, 0, cmds.Count - 1);
        // As a shop's command list: Talk then keeps the window for the Grunty's words, Feed puts it on the list's left.
        SeeCommands(rows, cursor);
        var z = CommandSizes();
        var game = at(rows.Min(r => r.X), rows[0].Y) - new Vector2(z.Inner, z.HeadH + 10 * z.S);
        // Where the talk prompt was (the command window's place), else where the game draws its list.
        var place = _cmdBoxAt > 0 && _ctx.Game.Time - Math.Max(_cmdBoxAt, _promptAt) < 1.0 ? _cmdBoxMin : game;
        DrawCommandWindow(cmds, cursor, place, 1f, live: true, pick: i => GruntyPick(0, i));
        _gruntyCmds.Clear();
        _gruntyCmds.AddRange(cmds);
        _gruntyPick = cursor;
        _gruntyCmdMin = _cmdBoxMin;
    }

    /// <summary>Its words into the command window's text column, page under page as a shop's NPC talks.</summary>
    private void GruntySlotWords()
    {
        if (!_slots.TryGetValue(CmdSlot, out var slot))
            _slots[CmdSlot] = slot = new TextSlot { Pages = true, Inline = true };
        FillSlot(slot, _gruntyTitle, _gruntyWords);
        _gruntySlotFilled = true;
    }

    // ---- Step two: the feed list, out of the command window --------------------------------------------------------

    private static readonly Regex GruntyCount = new(@"^(.*?)\s+(x\s*\d+)$", RegexOptions.CultureInvariant);

    /// <summary>The feed list as an NPC window page (Plugin.NpcWindow): Talk / Feed in its column, the list with how many
    /// you have (the ones you can't feed dimmed, as the game has them), the game's line about it in the right column.</summary>
    private void GruntyPage(List<ScreenHook.Text> rows, long cursor, long top, long count)
    {
        var p = _gruntyPage;
        p.Clear();
        p.Title = GruntyName;
        p.Screen = GruntyScreen;
        p.Commands.AddRange(_gruntyCmds);
        p.Command = _gruntyPick;
        var list = rows.Where(r => r.Y < GruntyPromptY).ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var v = list[i].Value.Trim();
            var m = GruntyCount.Match(v);
            var index = (int)(top + i);
            p.Rows.Add(new NpcRow(m.Success ? m.Groups[1].Value : v, m.Success ? m.Groups[2].Value.Replace(" ", "") : "",
                list[i].Colour, index, index < count));
        }
        p.Cursor = (int)(cursor - top);
        p.Side.AddRange(rows.Where(r => r.Y >= GruntyPromptY).Select(r => r.Value.Trim()));
        // The game breaks its line in two; the right column wraps it to its own width.
        if (p.Side.Count > 1)
        {
            var joined = string.Join(" ", p.Side);
            p.Side.Clear();
            p.Side.Add(joined);
        }
    }

    /// <summary>Where the game draws the list's first row, on screen.</summary>
    private static Vector2 GruntyListAt(List<ScreenHook.Text> rows, Func<float, float, Vector2> at)
    {
        var list = rows.Where(r => r.Y < GruntyPromptY).ToList();
        var first = list.Count > 0 ? list : rows;
        return first.Count > 0 ? at(first.Min(r => r.X), first[0].Y) : Vector2.Zero;
    }

    /// <summary>Another command clicked in the feed list's column: back to Talk / Feed, then that one.</summary>
    private void GruntySwitch(int index)
    {
        if (_step != Step.None || _walk != null || index == _gruntyPick)
            return;
        _gruntySwitchTo = index;
        _gruntySwitchAt = _ctx.Game.Time;
        Press(_config.BackKey);
    }

    // ---- Clicks: the game's cursor walked there with its keys, then confirm --------------------------------------------

    private int GruntyCursorAt(int step) =>
        _screens.ReadGrunty(out var st, out var c, out _, out var yn, out _) && st == step ? (int)(step == 3 ? yn : c) : -1;

    private void GruntyPick(int step, int index)
    {
        if (_step != Step.None || !GruntyLive)
            return;
        int Current() => GruntyCursorAt(step);
        if (Current() != index)
        {
            StartWalk(new Walk(Current, () => GruntyLive && Current() >= 0, d => d > 0 ? VkDown : VkUp, index,
                _config.ClickMode == 1 ? null : () => GruntyPick(step, index)), _ctx.Game.Time);
            return;
        }
        _wantCursor = index;
        _confirmAfterMouseUp = true;
        _cursorReady = () => GruntyLive && Current() == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }
}
