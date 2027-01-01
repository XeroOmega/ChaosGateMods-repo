using System.Numerics;
using UiMenu;

namespace WindowsPlus;

/// <summary>
/// Shops and storage on Windows+ (docs/ModularWindow/DESIGN.md, section 5): one window for every step, from the talk
/// prompt at the counter to the OK / Cancel of a purchase, fed by the Main menu part's reading of the game
/// (<see cref="GameShop.View"/>). Each step's modules:
/// <list type="bullet">
/// <item>Prompt: the command column with Talk (a click is the Talk key, once).</item>
/// <item>Commands: the command column (live: a click walks the game's cursor there, then confirms) and the greeting.</item>
/// <item>Talk: Talk lit, the NPC's words page under page (Next: the confirm key, once).</item>
/// <item>List: the command picked lit, the list (a click writes the game's cursor there, then confirms), the game's
/// other panels (Money, price, Possess), the item's description (inspector) and the help line ("How many will you buy?").</item>
/// <item>Confirm: the list as it was, dimmed, under the question with its OK / Cancel (each a cursor walk and a confirm).</item>
/// </list>
/// Every click is one game step (section 2); a command other than the one picked isn't a shortcut back and over (that
/// would be Back, then a walk and a confirm): it is shown, not clickable, in the list step.
/// </summary>
internal sealed class ShopFlow
{
    public readonly ModularWindow Window = new("shop", "SHOP") { Screen = "Shop" };
    private readonly ActionList _commands = new("commands", Dock.Left) { Heading = "" };
    private readonly TextReader _talk = new("talk", Dock.Body) { Width = 380f, MaxLines = 9, FollowEnd = true };
    private readonly ItemList _list = new("list", Dock.Body) { NameWidth = 200f, MinRows = 5 };
    private readonly TextReader _details = new("details", Dock.Right) { Width = 210f, MaxLines = 10 };
    private readonly Inspector _inspect = new("inspect", "list", Dock.Right) { Width = 210f, Lines = 5 };
    private readonly TextReader _help = new("help", Dock.Bottom) { Width = 400f, MaxLines = 3 };
    private readonly Confirm _confirm = new("confirm");
    private readonly Quantity _quantity = new("quantity", Dock.Bottom) { Label = "How many" };
    /// <summary>A line of the game's boxes that is the item's name or part of its description (spaces evened out).</summary>
    private static bool Said(string line, (string Title, string Text) d)
    {
        static string Even(string t) => string.Join(' ', t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var l = Even(line);
        return l.Length > 0 && (l == Even(d.Title) || Even(d.Text).Contains(l, StringComparison.Ordinal));
    }

    private const int VkUp = 0x26, VkDown = 0x28, VkLeft = 0x25, VkRight = 0x27;
    /// <summary>The list's rows: their index in the view's rows (the page's name is the list's heading, not a row).</summary>
    private readonly List<int> _rowOf = new();
    private bool _anchored;

    public ShopStep Step { get; private set; }

    /// <summary>Once a frame, before the window's frame: the modules for the game's step now. False: no shop up.</summary>
    public bool Update(double now)
    {
        var v = GameShop.View;
        var up = GameShop.Fresh(now) && v.Step != ShopStep.None;
        Step = up ? v.Step : ShopStep.None;
        if (!up)
        {
            if (Window.Life.State == WindowState.Closed)
                _anchored = false;
            return false;
        }
        // Where the game's window of the first step is: kept while the window stays (it springs, it doesn't jump).
        if (!_anchored || Window.Life.State == WindowState.Closed)
        {
            Window.Anchor = v.Anchor;
            _anchored = true;
        }
        Window.Scale = Math.Clamp(v.Body / 16f, 0.5f, 6f);
        Window.Title = v.Title.Length > 0 ? v.Title : "SHOP";
        Window.Context = "";
        Window.Footer = v.Step switch
        {
            ShopStep.Prompt => $"{(v.TalkKey.Length > 0 ? v.TalkKey : "Talk key")}: Talk",
            ShopStep.Talk => v.PageWaiting ? "Click the words or Next for the next page" : "",
            _ => "",
        };
        Window.Modules.Clear();
        // The back arrow: one press of the game's back key, while the game is still on this step. Not on the talk
        // prompt (the first window: nothing to go back to) nor while the NPC talks (its pages go on with Next).
        var step = v.Step;
        Window.BackKeyName = KeyName(v.BackKey);
        Window.Back = step is ShopStep.Commands or ShopStep.List or ShopStep.Confirm
            ? new KeyPress("Back", () => v.PressNow(v.BackKey), () => GameShop.View.Step == step)
            : null;
        BuildCommands(v, now);
        Window.Modules.Add(_commands);
        switch (v.Step)
        {
            case ShopStep.Prompt:
                break;
            case ShopStep.Commands:
            case ShopStep.Talk:
                if (TextOf(v) is { Length: > 0 } words)
                {
                    _talk.Speaker = v.TextTitle;
                    _talk.Text = words;
                    _talk.LastPage = false;
                    _talk.Next = v.Step == ShopStep.Talk
                        ? new KeyPress("Next page", () => v.PressNow(v.ConfirmKey), () => GameShop.View.Step == ShopStep.Talk)
                        : null;
                    Window.Modules.Add(_talk);
                }
                break;
            case ShopStep.List:
            case ShopStep.Confirm:
                BuildList(v, now);
                break;
        }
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

    private static string TextOf(ShopView v)
    {
        if (v.TextLines.Count == 0)
            return "";
        // Pages: a blank line between them, as the Main menu part's talk column does.
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < v.TextLines.Count; i++)
        {
            if (i > 0)
                sb.Append(v.PageStarts.Contains(i) ? "\n\n" : "\n");
            sb.Append(v.TextLines[i]);
        }
        return sb.ToString();
    }

    private void BuildCommands(ShopView v, double now)
    {
        _commands.Entries.Clear();
        _commands.Lit = v.CommandLit;
        for (var i = 0; i < v.Commands.Count; i++)
        {
            var label = v.Commands[i];
            IGameAction? action = null;
            if (v.Step == ShopStep.Prompt)
                action = new KeyPress("Talk", () => v.PressNow(v.TalkKeyVk), () => GameShop.View.Step == ShopStep.Prompt);
            else if (v.Step == ShopStep.Commands && v.CommandsLive)
                action = Pick(label, i, v.ChoiceCursor, _ => false, v, ShopStep.Commands);
            _commands.Entries.Add(new Entry(label, action));
        }
    }

    /// <summary>Tier A on one of the game's lists: its cursor written when it can be (the shop list), else walked with
    /// its keys; then its confirm key once, while the game is still in <paramref name="step"/>.</summary>
    private static IGameAction Pick(string label, int index, Func<int> cursor, Func<int, bool> write, ShopView v, ShopStep step)
    {
        var walk = new KeyWalk(cursor, v.PressNow);
        return new CursorConfirm(label, index, cursor, write, () => v.Press(v.ConfirmKey),
            () => GameShop.View.Step == step, walk.Step);
    }

    private void BuildList(ShopView v, double now)
    {
        var confirm = v.Step == ShopStep.Confirm;
        var text = TextOf(v);
        // "How many will you buy?": the count is the game's (its Up / Down keys); the list takes no picks meanwhile.
        var count = !confirm && text.Contains("How many", StringComparison.OrdinalIgnoreCase) ? v.Quantity() : -1;
        // The page's name ("Items", "Equipment") is the list's heading; the rest are its rows.
        _list.Heading = v.Rows.FirstOrDefault(r => r.Tab)?.Name ?? "";
        _list.Rows.Clear();
        _rowOf.Clear();
        _list.Lit = -1;
        for (var i = 0; i < v.Rows.Count; i++)
        {
            var r = v.Rows[i];
            if (r.Tab)
                continue;
            if (i == v.RowLit)
                _list.Lit = _list.Rows.Count;
            _rowOf.Add(i);
            _list.Rows.Add(new Entry(r.Name,
                !confirm && count < 0 && r.Index >= 0 && !r.Dim ? Pick(r.Name, r.Index, v.ShopCursor, v.WriteShopCursor, v, ShopStep.List) : null,
                Greyed: r.Dim, Right: r.Right, Right2: r.Right2));
        }
        // A page with nothing on it (storage's first page often): said so, the window stays as it is.
        if (_list.Rows.Count == 0)
            _list.Rows.Add(new Entry("Nothing on this page", Greyed: true));
        // Storage keeps its things on pages the game turns with Left / Right; Store / Withdraw / Deposit lit says it's storage.
        var lit = v.CommandLit >= 0 && v.CommandLit < v.Commands.Count ? v.Commands[v.CommandLit] : "";
        var pages = !confirm && count < 0 && (lit.Contains("Store", StringComparison.OrdinalIgnoreCase)
            || lit.Contains("Withdraw", StringComparison.OrdinalIgnoreCase) || lit.Contains("Deposit", StringComparison.OrdinalIgnoreCase));
        _list.PrevPage = pages ? new KeyPress("Previous page", () => v.PressNow(VkLeft), () => GameShop.View.Step == ShopStep.List) : null;
        _list.NextPage = pages ? new KeyPress("Next page", () => v.PressNow(VkRight), () => GameShop.View.Step == ShopStep.List) : null;
        Window.Modules.Add(_list);
        // The inspector follows the row under the mouse, else the lit one: the game's own description of that item.
        // The game's index of each row, as built now (the view is refilled each frame; the inspector may run after).
        var gameIndex = _rowOf.Select(k => k < v.Rows.Count ? v.Rows[k].Index : -1).ToArray();
        _inspect.Describe = i => i >= 0 && i < gameIndex.Length && gameIndex[i] >= 0 ? v.Describe(gameIndex[i]) : null;
        // The game's other boxes, less its description box (Buy / Sell): the inspector shows that already (it was
        // shown twice: Coyote, 2026-12-27).
        var litItem = v.RowLit >= 0 && v.RowLit < v.Rows.Count ? v.Rows[v.RowLit].Index : -1;
        var said = litItem >= 0 ? v.Describe(litItem) : null;
        var details = said is { } d ? v.Details.Where(t => !Said(t, d)).ToList() : v.Details;
        if (details.Count > 0)
        {
            _details.Speaker = "";
            _details.Text = string.Join("\n", details);
            _details.Next = null;
            Window.Modules.Add(_details);
        }
        Window.Modules.Add(_inspect);
        if (count >= 1)
        {
            // Each click is one press of the game's own key, so the game keeps its limit (99 less what you carry, money).
            _quantity.Value = count;
            _quantity.Min = 1;
            _quantity.Max = 999;
            _quantity.Set = to => new KeyPress(to > count ? "More" : "Less", () => v.PressNow(to > count ? VkUp : VkDown),
                () => GameShop.View.Step == ShopStep.List);
            Window.Modules.Add(_quantity);
        }
        if (!confirm && text.Length > 0)
        {
            _help.Speaker = "";
            _help.Text = (v.TextTitle.Length > 0 ? v.TextTitle + "\n" : "") + text;
            _help.Next = null;
            _help.MinLines = v.TextMinLines;
            Window.Modules.Add(_help);
        }
        if (confirm && v.Choices.Count > 0)
        {
            _confirm.Question = (v.TextTitle.Length > 0 ? v.TextTitle + " " : "") + string.Join(" ", v.TextLines);
            _confirm.Choices.Clear();
            for (var i = 0; i < v.Choices.Count; i++)
                _confirm.Choices.Add(new Entry(v.Choices[i], Pick(v.Choices[i], i, v.ChoiceCursor, _ => false, v, ShopStep.Confirm)));
            _confirm.Lit = v.ChoiceLit;
            Window.Modules.Add(_confirm);
        }
    }
}
