using UiMenu;

namespace WindowsPlus;

/// <summary>
/// The World screen's menu on Windows+, fed by the Main menu part's reading of it (<see cref="GameWorld.View"/>), over
/// the game's: LOBBY / GUILD / BBS / RANKING / QUIT with the game's cursor lit, and the lit entry's help line in the
/// footer. A click walks the game's cursor to the entry with its keys and confirms once (one step, as the gate's
/// lists); Back is the game's back key, once (it asks "Return to the desktop?").
/// </summary>
internal sealed class WorldFlow
{
    public readonly ModularWindow Window = new("world", "MENU") { Screen = "World menu" };
    private readonly ActionList _list = new("entries", Dock.Body) { Heading = "" };

    public bool Up { get; private set; }

    public bool Update(double now)
    {
        var v = GameWorld.View;
        Up = GameWorld.Fresh(now) && v.Cursor >= 0 && v.Entries.Count > 0;
        if (!Up)
            return false;
        Window.Anchor = v.Anchor;
        Window.Scale = Math.Clamp(v.Body / 16f * 0.5f, 0.5f, 6f);
        Window.Title = "MENU";
        Window.Context = "";
        Window.Footer = v.Help;
        Window.Modules.Clear();
        var count = v.Entries.Count;
        bool Same() => GameWorld.Fresh(_now) && GameWorld.View.Entries.Count == count;
        int Cursor() => Same() ? GameWorld.View.Cursor : -1;
        _list.Entries.Clear();
        _list.Lit = v.Cursor;
        for (var i = 0; i < count; i++)
        {
            var label = v.Entries[i];
            // The cursor is read from the game's memory: a move shows at once, the default retry is enough.
            var walk = new KeyWalk(Cursor, v.PressNow);
            _list.Entries.Add(new Entry(label, new CursorConfirm(label, i, Cursor, _ => false, () => v.Press(v.ConfirmKey), Same, walk.Step)));
        }
        Window.Modules.Add(_list);
        _now = now;
        return true;
    }

    private double _now;
}

/// <summary>
/// The World screen's RANKING on Windows+, fed by the Main menu part's reading of it (<see cref="GameRanking.View"/>):
/// the categories with the game's cursor (a click walks it there and opens that one), then a category's Top 100 with
/// each place, name and score (the game's lit row lit; nothing to pick). Back is the game's back key, once.
/// </summary>
internal sealed class RankingFlow
{
    public readonly ModularWindow Window = new("ranking", "RANKING") { Screen = "RANKING" };
    // The categories as a list the window's width (an ActionList is a narrow command column).
    private readonly ItemList _list = new("rows") { MinRows = 9, NameWidth = 220f };
    private readonly ItemList _top = new("top") { Heading = "Place   Name", HeadRight = "Score", MinRows = 9, NameWidth = 220f };

    public bool Up { get; private set; }

    public bool Update(double now)
    {
        var v = GameRanking.View;
        Up = GameRanking.Fresh(now) && v.Rows.Count > 0;
        if (!Up)
            return false;
        _now = now;
        Window.Anchor = v.Anchor;
        // Windows Basic's box for it (in the gold frame, under the RANKING picture): at least that big.
        Window.MinSize = v.Size;
        Window.Scale = Math.Clamp(v.Body / 16f * 0.75f, 0.5f, 6f);
        Window.Title = v.Title;
        Window.Back = new KeyPress("Back", () => v.PressNow(v.BackKey));
        Window.Context = "";
        Window.Footer = v.Categories ? "" : $"{v.Top + 1}-{v.Top + v.Rows.Count} of {v.Count}";
        Window.Modules.Clear();
        var count = v.Count;
        var categories = v.Categories;
        bool Same() => GameRanking.Fresh(_now) && GameRanking.View.Count == count && GameRanking.View.Categories == categories;
        int Cursor() => Same() ? v.ReadCursor() : -1;
        if (!categories)
        {
            // The game's rows in view, its lit one lit (the view moves with the game's cursor).
            _top.Rows.Clear();
            for (var i = 0; i < v.Rows.Count; i++)
                _top.Rows.Add(new Entry($"{v.Top + i + 1,3}   {v.Rows[i].Name}", null, Right: v.Rows[i].Score));
            _top.Lit = (int)(v.Cursor - v.Top);
            Window.Modules.Add(_top);
            return true;
        }
        _list.Rows.Clear();
        _list.Lit = (int)(v.Cursor - v.Top);
        for (var i = 0; i < v.Rows.Count; i++)
        {
            var name = v.Rows[i].Name;
            var walk = new KeyWalk(Cursor, v.PressNow);
            _list.Rows.Add(new Entry(name, new CursorConfirm(name, (int)v.Top + i, Cursor, _ => false, () => v.Press(v.ConfirmKey), Same, walk.Step)));
        }
        Window.Modules.Add(_list);
        return true;
    }

    private double _now;
}

/// <summary>
/// Character select on Windows+, fed by the Main menu part's reading of it (<see cref="GameChars.View"/>): one window
/// where the game's card is (right of the character, who stays the game's): the name as its title, the details and the
/// equipment, Start / Delete with the game's cursor, and its questions ("Start this character?", "Return to the
/// desktop?") as a Confirm over the window with the game's cursor in Confirm / Cancel. A click on an entry walks the
/// game's cursor there and confirms once; with nothing to choose, Select is one confirm (it brings up Start / Delete);
/// Back is the game's back key, once.
/// </summary>
internal sealed class CharFlow
{
    public readonly ModularWindow Window = new("chars", "CHARACTER") { Screen = "Character select" };
    private readonly TextReader _details = new("details", Dock.Body) { Width = 340f, MaxLines = 8 };
    private readonly TextReader _equip = new("equipment", Dock.Body) { Width = 340f, MaxLines = 6 };
    private readonly ActionList _commands = new("commands", Dock.Right) { Heading = "" };
    private readonly Confirm _confirm = new("question");

    public bool Up { get; private set; }

    public bool Update(double now)
    {
        var v = GameChars.View;
        Up = GameChars.Fresh(now) && (v.Details.Count > 0 || v.Commands.Count > 0 || v.Question.Length > 0);
        if (!Up)
            return false;
        _now = now;
        Window.Anchor = v.Anchor;
        Window.Scale = Math.Clamp(v.Body / 16f * 0.75f, 0.5f, 6f);
        Window.Title = v.Title.Length > 0 ? v.Title : "CHARACTER";
        Window.Context = "";
        Window.Modules.Clear();

        if (v.Details.Count > 0)
        {
            _details.Speaker = "";
            _details.Text = string.Join("\n", v.Details);
            _details.Next = null;
            Window.Modules.Add(_details);
        }
        if (v.Items.Count > 0)
        {
            _equip.Speaker = v.EquipHeading.Length > 0 ? v.EquipHeading : "Equipment";
            _equip.Text = string.Join("\n", v.Items);
            _equip.Next = null;
            Window.Modules.Add(_equip);
        }

        var back = new KeyPress("Back", () => v.PressNow(v.BackKey), () => GameChars.Fresh(_now) && GameChars.View.Question.Length == 0);
        // The back arrow too (as its Back entry: greyed while a question is up, where the question's own answers go back).
        Window.Back = back;
        _commands.Entries.Clear();
        _commands.Lit = -1;
        if (v.Commands.Count > 0)
        {
            var key = string.Join("|", v.Commands);
            bool Same() => GameChars.Fresh(_now) && GameChars.View.Question.Length == 0 && string.Join("|", GameChars.View.Commands) == key;
            int Cursor() => Same() ? GameChars.View.CommandCursor : -1;
            _commands.Lit = v.CommandCursor;
            for (var i = 0; i < v.Commands.Count; i++)
                _commands.Entries.Add(new Entry(v.Commands[i], Pick(v, v.Commands[i], i, Cursor, Same)));
        }
        else if (v.Question.Length == 0)
        {
            // Nothing to choose on the card: its confirm brings up Start / Delete. Lit, as it is what the confirm key does
            // (the game has no cursor on this page; its back key is Back).
            _commands.Entries.Add(new Entry("Select", new KeyPress("Select", () => v.PressNow(v.ConfirmKey),
                () => GameChars.Fresh(_now) && GameChars.View.Commands.Count == 0 && GameChars.View.Question.Length == 0)));
            _commands.Lit = 0;
        }
        _commands.Entries.Add(new Entry("Back", back, Greyed: v.Question.Length > 0));
        // Back by the keyboard (the game's cursor can't reach it): Down at the list's end lights it, Up goes back, Enter
        // presses it (UiMenu's key filter keeps those keys from the game while it is lit).
        var noQuestion = v.Question.Length == 0 && v.Choices.Count == 0;
        var atEnd = v.Commands.Count == 0 || v.CommandCursor == v.Commands.Count - 1;
        GameChars.BackFrame(noQuestion && atEnd, noQuestion);
        if (GameChars.BackLit)
            _commands.Lit = _commands.Entries.Count - 1;
        if (GameChars.BackPress)
        {
            GameChars.BackPress = false;
            GameChars.BackLit = false;
            if (noQuestion)
                v.PressNow(v.BackKey);
        }
        Window.Modules.Add(_commands);

        if (v.Question.Length > 0 || v.Choices.Count > 0)
        {
            var key = v.Question + "|" + string.Join("|", v.Choices);
            bool Same() => GameChars.Fresh(_now) && GameChars.View.Question + "|" + string.Join("|", GameChars.View.Choices) == key;
            int Cursor() => Same() ? GameChars.View.ChoiceCursor : -1;
            _confirm.Question = v.Question;
            _confirm.Lit = v.ChoiceCursor;
            _confirm.Choices.Clear();
            for (var i = 0; i < v.Choices.Count; i++)
                _confirm.Choices.Add(new Entry(v.Choices[i], Pick(v, v.Choices[i], i, Cursor, Same)));
            Window.Modules.Add(_confirm);
        }
        Window.Footer = v.Question.Length > 0 ? "" : v.Commands.Count > 0 ? "Click an entry, or use your keys"
            : $"{KeyName(v.ConfirmKey)}: Select (Start / Delete), {KeyName(v.BackKey)}: Back";
        return true;
    }

    private static string KeyName(int vk) => vk switch
    {
        0x1B => "Esc",
        0x0D => "Enter",
        0x08 => "Backspace",
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        _ => $"Key {vk:X2}",
    };

    private static IGameAction Pick(CharsPlusView v, string label, int i, Func<int> cursor, Func<bool> same)
    {
        // The lists' cursors are recorded as the game draws them: a frame or two behind its key.
        var walk = new KeyWalk(cursor, v.PressNow, 0.5);
        return new CursorConfirm(label, i, cursor, _ => false, () => v.Press(v.ConfirmKey), same, walk.Step);
    }

    private double _now;
}
