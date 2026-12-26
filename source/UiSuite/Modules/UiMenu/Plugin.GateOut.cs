using System.Numerics;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// Gate Out's OK / Cancel (in fields and dungeons), on the main menu itself: Cancel over the menu's Close button and OK
/// rising out of it just above, with the question ("Return to Town.") over them, while the rest of the menu dims and
/// takes no clicks. They are part of the menu's window, so they move and scale with it (HUD Layout Editor), and each is
/// a Virtual Hitboxes box on the screen "Gate Out": Confirm0, Confirm1 (the game's order).
/// <para>Two ways the game shows it: as a popup in its menu (the menu still drawn; ConfirmOurs), or, in this client, by
/// opening its shared OK / Cancel list with the question in the message bar (its menu still drawn, or closed). For that
/// one an OK / Cancel that comes up within a second of the menu sitting on Gate Out is taken as Gate Out's; the list and
/// the message bar then draw nothing of their own, and a menu the game closed is drawn again as it was.</para>
/// </summary>
internal sealed partial class Plugin
{
    private const int GateOutEntry = 26;
    private const string GateOutTitle = "Gate Out";

    // The main menu as last drawn with its cursor on Gate Out.
    private Vector2 _gateMenuPos, _gateMenuSize;
    private float _gateMenuS = 1f;
    private readonly List<int> _gateEntries = new();
    private double _gateRowAt = -10;

    // Gate Out's OK / Cancel up through the game's shared list (latched while it stays up).
    private bool _gateLatched;
    private double _gateSeenAt = -10, _gateSince = -10;
    private int _gateCursor;
    private readonly List<string> _gateQuestion = new(), _gateOptions = new();
    /// <summary>The menu's entries take no clicks and register no boxes (a confirm is up on it, or it's drawn again).</summary>
    private bool _menuFrozen;

    /// <summary>From the menu's drawing: where it is while its cursor is on Gate Out.</summary>
    private void NoteGateRow(Vector2 pos, Vector2 size, float s, IReadOnlyList<int> entries)
    {
        if (!_menu.GateFlag || _menu.ListPage || _menu.Cursor < 0 || _menu.Cursor >= entries.Count || entries[_menu.Cursor] != GateOutEntry)
            return;
        (_gateMenuPos, _gateMenuSize, _gateMenuS) = (pos, size, s);
        if (!_gateEntries.SequenceEqual(entries))
        {
            _gateEntries.Clear();
            _gateEntries.AddRange(entries);
        }
        _gateRowAt = _ctx.Game.Time;
    }

    /// <summary>From DetectConfirm, while an OK / Cancel is up: a new one is Gate Out's when the menu was on Gate Out a
    /// moment before.</summary>
    private void NoteGateConfirm(double now)
    {
        if (!ReplaceConfirm || !ReplaceMenu)
        {
            _gateLatched = false;
            return;
        }
        if (now - _gateSeenAt > 0.3)
        {
            _gateLatched = now - _gateRowAt < 1.0;
            _gateSince = now;
            // Until the list is read this frame (DrawChoices), the game's usual two.
            _gateOptions.Clear();
            _gateOptions.AddRange(ConfirmOptions);
            _gateCursor = 0;
            _gateQuestion.Clear();
        }
        if (_gateLatched)
            _gateSeenAt = now;
    }

    /// <summary>Gate Out's OK / Cancel is up through the game's shared list, and the menu draws it.</summary>
    private bool GateOutChoices => _gateLatched && _ctx.Game.Time - _gateSeenAt < 0.3 && !ConfirmOurs;

    /// <summary>The confirm on the menu at <paramref name="pos"/> (inside its window): <paramref name="options"/> in the
    /// game's order with its cursor, the last over the Close button, the others above it; a click picks through
    /// <paramref name="pick"/>. Opens over a moment from <paramref name="since"/>, rising out of the Close button.</summary>
    private void DrawMenuConfirm(Vector2 pos, Vector2 size, float s, MenuColors.Palette pal, IReadOnlyList<string> options, int cursor,
        Action<int> pick, double since)
    {
        if (options.Count == 0)
            return;
        _vhScreen = GateOutTitle;
        var t = PopOpen(since);
        var a = _config.Opacity * Math.Min(1f, t * 1.5f);
        var max = pos + size;
        // The Close button's place (as DrawMenuBody lays it out).
        var fy = max.Y - FooterH * s;
        var bw = size.X - 16 * s;
        var bh = FooterH * s - 14 * s;
        var closeMin = new Vector2(pos.X + 8 * s, fy + 7 * s);
        var gap = 6f * s;
        var stepUp = bh + gap;

        // The question over the buttons, on a solid plate: the dimmed entries under it ("Area Info", "Gate Out") read
        // through a see-through one (2026-12-25), so not even the Opacity setting thins it.
        var question = _gateQuestion.Count > 0 && !ConfirmOurs ? string.Join(" ", _gateQuestion)
            : MenuHook.Description(GateOutEntry, true) ?? "Return to Town.";
        var qfs = (14f * s) * _tk;
        var q = Fit(question, bw - 8 * s);
        var qH = qfs * 1.6f;
        var top = closeMin.Y - (options.Count - 1) * stepUp * t - qH * t;
        ChaosGate.Draw.RectFilled(new Vector2(pos.X + 4 * s, top - 4 * s), new Vector2(max.X - 4 * s, max.Y - 4 * s),
            pal.Plate with { W = Math.Min(1f, t * 1.5f) }, 4f * s);
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, top - 4 * s), new Vector2(max.X - 8 * s, top - 4 * s), pal.Line with { W = a }, 1f * s);
        var qs = SuiteText.Measure(q, Font.Body, qfs);
        SuiteText.Text(new Vector2(pos.X + (size.X - qs.X) / 2, top + (qH - qs.Y) / 2), pal.Text with { W = pal.Text.W * t * t },
            q, Font.Body, qfs);

        var bfs = (14f * s) * _tk;
        for (var i = 0; i < options.Count; i++)
        {
            // The last one over Close; each one before it a step higher, rising there as it opens.
            var up = (options.Count - 1 - i) * stepUp * t;
            var b0 = closeMin - new Vector2(0, up);
            var b1 = b0 + new Vector2(bw, bh);
            Ui.CursorScreenPos = b0;
            Ui.PushId("gateopt" + i);
            Ui.Dummy(b1 - b0);
            var hovered = Ui.IsItemHovered();
            var clicked = Ui.IsItemClicked();
            Ui.PopId();
            var idx = i;
            Clickable("Confirm" + i, options[i], b0, b1, MenuPanel, clicked, () => pick(idx));
            var on = i == cursor;
            ChaosGate.Draw.RectFilled(b0, b1, (on ? pal.Highlight : pal.Tab) with { W = (on ? 0.9f : 1f) * a }, 4f * s);
            if (hovered && !on)
                ChaosGate.Draw.RectFilled(b0, b1, pal.Highlight with { W = 0.35f * a }, 4f * s);
            ChaosGate.Draw.Rect(b0, b1, (on ? pal.TrimBright : pal.Edge) with { W = a }, 4f * s, (on ? 1.5f : 1f) * s);
            var ts = SuiteText.Measure(options[i], Font.Body, bfs);
            // Lit, the text is the menu's own lit row's (pal.Text): the trim colour on the highlight read dim.
            SuiteText.Text(new Vector2((b0.X + b1.X - ts.X) / 2, (b0.Y + b1.Y - ts.Y) / 2),
                (on ? pal.Text : Vector4.Lerp(pal.Text, pal.TextDim, 0.35f)) with { W = a }, options[i], Font.Body, bfs);
        }
    }

    /// <summary>The main menu as it was with its cursor on Gate Out (the game closed it for the question), dimmed, with
    /// the confirm on it.</summary>
    private void DrawFrozenMenu(MenuColors.Palette pal)
    {
        if (_gateEntries.Count == 0 || _ctx.Game.Time - _gateRowAt > 60)
            return;
        var pos = _gateMenuPos;
        var size = _gateMenuSize;
        var s = _gateMenuS;
        Look("menu");
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        _menuFrozen = true;
        try
        {
            if (Ui.Begin(MenuWindow, flags | UiSuite.ModuleContext.Pass(MenuWindow)))
            {
                RegisterWindow(MenuPanel);
                Ui.BeginDisabled(true);
                DrawMenuBody(pos, size, s, pal, _gateEntries, true, pos);
                Ui.EndDisabled();
                Dim(pos, pos + size, s, PopOpen(_gateSince));
                _menuFrozen = false;
                DrawMenuConfirm(pos, size, s, pal, _gateOptions, _gateCursor, PickChoice, _gateSince);
                _hoverMenu |= Ui.IsWindowHovered();
                DrawWindowFrame();
            }
            Ui.End();
        }
        finally
        {
            _menuFrozen = false;
            Ui.PopStyleVar(2);
        }
    }
}
