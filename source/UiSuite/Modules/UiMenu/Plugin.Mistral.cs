using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>
/// Mistral (by the canal; the Treasure Dungeon exchange's window) in Windows+' window, as Hungry Grunty is: its
/// Talk / Shop / Identify is the command list (where the talk prompt was; a click walks its cursor with its keys and
/// confirms), and Talk keeps the window with Talk lit for its words, page under page. Its Shop and Identify steps, and
/// any other step, stay the game's (its panels shown again, its texts the sharp copy), as does all of it with Windows+
/// off.
/// <para>The game still runs its window every frame and keeps every key and action; its texts come from the sharp text
/// capture, its panels are skipped while Windows+ draws it, and its step, cursor and words are read from its state
/// (ScreenHook.ReadMistral, ReadMistralText).</para>
/// </summary>
internal sealed partial class Plugin
{
    /// <summary>Its steps UI Suite knows: its Talk / Shop / Identify, and its talk.</summary>
    private const int MistralCommands = 0, MistralTalk = 6;

    private bool MistralOn => ReplaceShops && _config.ShopMistral && PlusShop && _screens.MistralFound;
    private double _mistralAt = -10, _mistralWordsAt = -10;
    /// <summary>When its window last ran (any step; DrawMistral).</summary>
    private double _mistralRunAt = -10;
    private string _mistralWhy = "";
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

    private bool MistralWordsOurs => _screens.MistralTextFound;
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
        return step == MistralTalk && MistralWordsOurs && _mistralCmds.Count > 0 && MistralWords();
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
    }

    private void MistralIdle()
    {
        // A visit over (its talk can take a long while): the commands are kept that long.
        if (_ctx.Game.Time - _mistralAt > 60 && _mistralCmds.Count > 0)
            MistralEndVisit("idle 60 s");
        // Its window closed (not run for a while: it runs on through its Shop and Identify) and the talk prompt back:
        // the next visit starts afresh, where the prompt is then.
        var now = _ctx.Game.Time;
        if (_mistralCmdMin != null && now - _mistralRunAt > 0.5 && now - _promptAt < 0.2)
            MistralEndVisit("window closed, prompt back");
        if (!MistralLive)
            _mistralWhy = MistralOn ? "idle" : !_config.ShopMistral ? "off" : !ReplaceShops ? "shops off"
                : !PlusShop ? "Windows+ isn't drawing the shops" : "not found";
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
        var rows = texts.Where(t => t.Value.Trim().Length > 0 && float.IsFinite(t.X) && float.IsFinite(t.Y))
            .OrderBy(t => t.Y).ThenBy(t => t.X).ToList();
        // Its name is drawn above the list, off its column (seen: "Mistral" at x 60, the commands at x 53): the commands
        // are the rows of the largest column.
        if (rows.Count > 1)
        {
            var col = rows.GroupBy(t => MathF.Round(t.X)).OrderByDescending(g => g.Count()).First().Key;
            rows = rows.Where(t => MathF.Round(t.X) == col).ToList();
        }
        var now = _ctx.Game.Time;
        var talk = step == MistralTalk;
        if (step != MistralCommands && !talk)
        {
            _mistralWhy = $"step {step}: the game's own";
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
        // Its last words are held only between two pages of its talk (its list shows none: the game's window shows no
        // lines there once the talk is over).
        var held = talk && !words && _mistralShown.Count > 0 && now - _mistralAt < 0.4;
        if (talk && !((words || held) && MistralWordsOurs && _mistralCmds.Count > 0))
        {
            _mistralWhy = $"talk{(words ? ", its words" : "")}: the game's own";
            return false;
        }
        if (!talk && rows.Count == 0)
        {
            _mistralWhy = "no commands yet: the game's own";
            return false;
        }
        _mistralAt = now;
        _vhScreen ??= "Mistral";
        Look("shop");
        if (words && MistralWordsOurs)
        {
            _screens.HideMistralTextFor(30);
            _mistralShownTitle = _mistralTitle.Trim();
            _mistralShown.Clear();
            _mistralShown.AddRange(_mistralWords.Select(w => w.Trim()).Where(w => w.Length > 0));
        }
        PlusMistral(talk, words, held, rows, cursor, At);
        return true;
    }

    /// <summary>Its step into Windows+' view: the command list, or its talk with Talk lit.</summary>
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
            _mistralWhy = held ? "talk, between pages (Windows+)" : "talk (Windows+)";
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
        // Where it was this visit (back from its Shop or Identify), else where the talk prompt was, else where the game
        // draws its list.
        // (The prompt's place: Windows+ keeps its window where the prompt put it while the window stays up, so a later
        // reopening, back from its Shop or Identify, comes back there too.)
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

    /// <summary>Its list's cursor while it is on <paramref name="step"/>, else -1.</summary>
    private int MistralCursorAt(int step) =>
        _screens.ReadMistral(out var st, out var c) && st == step ? (int)c : -1;
}
