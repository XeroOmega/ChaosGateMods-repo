using System.Numerics;
using ChaosGate;
using UiMenu;

namespace WindowsPlus;

/// <summary>
/// The Chaos Gate on Windows+ (docs/ModularWindow/DESIGN.md, Phase 3.3): one window for its prompt and every screen,
/// fed by the Main menu part's reading of the gate (<see cref="GameGate.View"/>). Each step's modules:
/// <list type="bullet">
/// <item>Prompt: "Investigate" (a click is the Talk key, once).</item>
/// <item>Screen: the panel with the game's cursor bar as the list (the menu's Random Word / New Keyword / Word List /
/// Warp History / Switch Server, Warp / Cancel / Word List on the word screen, a word or server list): a click walks the
/// game's cursor there with its keys, then confirms once. Back is the game's back key, once. The other panels (Part A /
/// B / C, Battle Level, Element) as text, STATUS as its rows of gems, the description box ("Warp to this server?") at
/// the bottom.</item>
/// </list>
/// Every click is one game step; greyed rows (the game's dark grey or pink) take none.
/// </summary>
internal sealed class GateFlow
{
    public readonly ModularWindow Window = new("gate", "Chaos Gate") { Screen = "Chaos Gate" };
    private readonly ActionList _commands = new("commands", Dock.Left) { Heading = "" };
    private readonly ItemList _list = new("list", Dock.Body) { NameWidth = 300f, MinRows = 4 };
    private readonly List<TextReader> _panels = new();
    private readonly GateStatus _status = new("status", Dock.Right);
    private readonly TextReader _box = new("box", Dock.Bottom) { Width = 440f, MaxLines = 3 };
    private bool _anchored;
    /// <summary>The last pick the gate's confirm was pressed for: the list then, its lit row, when. Still the same list
    /// and row a while after: the game didn't take the press (once at the Word List), so the footer says so; no press
    /// is repeated on its own (it could land on the next screen).</summary>
    private ((float, float, int) List, int Lit, string Text, double At)? _sent;
    private const double AnswerTime = 5.0;

    public GateFlow() => Window.Runner.Finished += a =>
    {
        if (a is CursorConfirm { Confirmed: true })
            _sent = (ListKey(GameGate.View), GameGate.View.Lit, LitText(GameGate.View), GameGate.View.At);
    };

    public GateStep Step { get; private set; }

    /// <summary>Once a frame, before the window's frame: the modules for the gate's step now. False: no gate up.</summary>
    public bool Update(double now)
    {
        var v = GameGate.View;
        var up = GameGate.Fresh(now) && v.Step != GateStep.None;
        Step = up ? v.Step : GateStep.None;
        if (!up)
        {
            if (Window.Life.State == WindowState.Closed)
                _anchored = false;
            return false;
        }
        if (!_anchored || Window.Life.State == WindowState.Closed)
        {
            Window.Anchor = v.Anchor;
            _anchored = true;
        }
        Window.Scale = Math.Clamp(v.Body / 16f, 0.5f, 6f);
        Window.Title = v.Title.Length > 0 ? v.Title : "Chaos Gate";
        Window.Context = "";
        Window.Modules.Clear();
        var back = KeyName(v.BackKey);
        // The back arrow on its screens (its Back entry stays too); none on the prompt, the first window.
        Window.BackKeyName = back;
        Window.Back = v.Step == GateStep.Screen
            ? new KeyPress("Back", () => v.PressNow(v.BackKey), () => GameGate.View.Step == GateStep.Screen)
            : null;
        if (v.Step == GateStep.Prompt)
        {
            Window.Footer = $"{(v.TalkKey.Length > 0 ? v.TalkKey : "Talk key")}: {(v.Prompt.Count > 0 ? v.Prompt[0] : "Investigate")}";
            _commands.Entries.Clear();
            _commands.Lit = -1;
            foreach (var p in v.Prompt.DefaultIfEmpty("Investigate"))
                _commands.Entries.Add(new Entry(p, new KeyPress(p, () => v.PressNow(v.TalkKeyVk), () => GameGate.View.Step == GateStep.Prompt)));
            Window.Modules.Add(_commands);
            return true;
        }
        Window.Footer = $"{back}: Back";
        if (_sent is { } sent)
        {
            if (ListKey(v) != sent.List || v.Lit != sent.Lit || LitText(v) != sent.Text)
                _sent = null;
            else if (now - sent.At > AnswerTime)
                Window.Footer = "The game didn't take that click: click it again";
        }
        BuildList(v);
        BuildPanels(v);
        if (v.Status.Count > 0)
        {
            _status.Rows.Clear();
            _status.Rows.AddRange(v.Status);
            Window.Modules.Add(_status);
        }
        if (v.Box.Count > 0)
        {
            _box.Speaker = "";
            _box.Text = string.Join("\n", v.Box);
            _box.Next = null;
            Window.Modules.Add(_box);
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

    /// <summary>The list as it is up now (its place and length), for the actions: a pick only while it is the same list.</summary>
    private static (float, float, int) ListKey(GateView v) =>
        v.ListPanel >= 0 && v.ListPanel < v.Panels.Count ? (v.Panels[v.ListPanel].X, v.Panels[v.ListPanel].Y, v.Panels[v.ListPanel].Rows.Count) : (0, 0, -1);

    /// <summary>The lit row's text ("Word List" turns into "Remove" when its pick is taken).</summary>
    private static string LitText(GateView v) =>
        v.ListPanel >= 0 && v.ListPanel < v.Panels.Count && v.Lit >= 0 && v.Lit < v.Panels[v.ListPanel].Rows.Count
            ? v.Panels[v.ListPanel].Rows[v.Lit].Text : "";

    private void BuildList(GateView v)
    {
        var back = new KeyPress("Back", () => v.PressNow(v.BackKey), () => GameGate.View.Step == GateStep.Screen);
        if (v.ListPanel < 0)
        {
            // No list up (a moment between screens): Back only.
            _commands.Entries.Clear();
            _commands.Lit = -1;
            _commands.Entries.Add(new Entry("Back", back));
            Window.Modules.Add(_commands);
            return;
        }
        var panel = v.Panels[v.ListPanel];
        var key = ListKey(v);
        bool Same() => GameGate.View.Step == GateStep.Screen && ListKey(GameGate.View) == key;
        int Cursor() => Same() ? GameGate.View.Lit : -1;
        IGameAction Pick(string label, int i)
        {
            // The gate's cursor is read from its drawing (its bar), a few frames behind its key: a long retry, so a
            // press that has landed isn't pressed again (one click walked two rows with the 0.25 s default).
            var walk = new KeyWalk(Cursor, v.PressNow, 0.9);
            return new CursorConfirm(label, i, Cursor, _ => false, () => v.Press(v.ConfirmKey), Same, walk.Step);
        }
        // A short list (the menu's commands, Warp / Cancel / Word List, the servers) is a command column; a long or
        // scrolling one (Warp History, a word list) is a list.
        if (!v.Scrolls && panel.Rows.Count <= 6)
        {
            _commands.Entries.Clear();
            _commands.Lit = v.Lit;
            for (var i = 0; i < panel.Rows.Count; i++)
            {
                var r = panel.Rows[i];
                _commands.Entries.Add(new Entry(r.Text, r.Dim ? null : Pick(r.Text, i), Greyed: r.Dim));
            }
            // A Back row only where the game's list has one (the keyboard can reach it); otherwise the header's back
            // arrow and the footer's key do it (a row the game's cursor never lands on looked stuck to the keyboard).
            Window.Modules.Add(_commands);
            return;
        }
        _list.Heading = "";
        _list.Rows.Clear();
        _list.Lit = v.Lit;
        for (var i = 0; i < panel.Rows.Count; i++)
        {
            var r = panel.Rows[i];
            _list.Rows.Add(new Entry(r.Text, r.Dim ? null : Pick(r.Text, i), Greyed: r.Dim));
        }
        // The game scrolls its list with its cursor (Up / Down at its ends): a page arrow is one press of each.
        _list.PrevPage = v.Scrolls ? new KeyPress("Up", () => v.PressNow(0x26), Same) : null;
        _list.NextPage = v.Scrolls ? new KeyPress("Down", () => v.PressNow(0x28), Same) : null;
        Window.Modules.Add(_list);
    }

    /// <summary>The panels other than the list: above it (Part A / B / C) in the body, beside it (Battle Level,
    /// Element) on the right.</summary>
    private void BuildPanels(GateView v)
    {
        var n = 0;
        for (var i = 0; i < v.Panels.Count; i++)
        {
            if (i == v.ListPanel)
                continue;
            if (_panels.Count <= n)
                _panels.Add(new TextReader("panel" + n, Dock.Right) { Width = 260f, MaxLines = 6 });
            var reader = _panels[n++];
            var p = v.Panels[i];
            reader.Speaker = "";
            // A label ending in ':' ("Battle Level:", "Element:") and its value under it go on one line.
            var lines = new List<string>();
            foreach (var r in p.Rows)
                if (lines.Count > 0 && lines[^1].EndsWith(':'))
                    lines[^1] += " " + r.Text;
                else
                    lines.Add(r.Text);
            reader.Text = string.Join("\n", lines);
            reader.Next = null;
            Window.Modules.Add(reader);
        }
    }
}

/// <summary>
/// STATUS: each row's label (Field Type, Dungeon, Weather...) with a gem per column of the word (Part A / B / C), lit
/// in the colour of the game's gem there, an empty ring where it has none. Nothing to click.
/// </summary>
internal sealed class GateStatus : IWindowModule, IHasRole
{
    public GateStatus(string id, Dock dock) => (Id, Dock) = (id, dock);

    public ModuleRole Role => ModuleRole.Status;

    public string Id { get; }
    public Dock Dock { get; }
    public bool Dims => false;
    public readonly List<GateStatusRow> Rows = new();

    private float RowH(WindowContext c) => MathF.Round(c.LineH);
    private int Cols => Rows.Count > 0 ? Rows.Max(r => r.Gems.Length) : 0;

    public LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var label = Rows.Select(r => c.Measure(r.Label).X).DefaultIfEmpty(0).Max();
        var w = label + 24f * c.S + Cols * 22f * c.S;
        var h = c.LineH + Rows.Count * RowH(c) + 4 * c.S;
        return new LayoutRequest(MathF.Min(w, offeredWidth), w, h);
    }

    public void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var s = c.S;
        c.Text(new Vector2(region.X + 8 * s, region.Y), "STATUS", c.Pal.Heading, c.Fs * 0.85f);
        var y = region.Y + c.LineH;
        var rh = RowH(c);
        var gx = region.R - 8 * s - Cols * 22f * s;
        foreach (var r in Rows)
        {
            c.Text(new Vector2(region.X + 8 * s, y + (rh - c.Fs) * 0.5f), r.Label, c.Pal.Text);
            for (var k = 0; k < r.Gems.Length; k++)
            {
                var at = new Vector2(gx + k * 22f * s + 11f * s, y + rh / 2);
                var g = r.Gems[k];
                if (g.W > 0)
                {
                    Draw.Diamond(at, 7f * s, c.A(g with { W = 0.3f }));
                    Draw.Diamond(at, 4.5f * s, c.A(g with { W = 1f }));
                }
                else
                    Draw.Diamond(at, 3f * s, c.A(c.Pal.TextDim, 0.35f));
            }
            y += rh;
        }
    }
}
