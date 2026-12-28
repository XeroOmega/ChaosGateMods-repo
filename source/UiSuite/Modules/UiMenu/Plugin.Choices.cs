using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>The shop's small command list (Talk / Buy / Sell, Deposit / Withdraw, OK / Cancel, the junk sale's choice):
/// the game still lays it out, moves its cursor and acts on its keys, but its panel, cursor bar and texts aren't drawn;
/// UI Suite draws the same choices at the same place in the menu's colours, the game's cursor lit.</summary>
internal sealed partial class Plugin
{
    private const string ChoiceWindow = "Shop choices##UiMenu", ChoicePanel = "UiSuite/" + ChoiceWindow;
    // Self-placed (as the shop window): it is drawn where the HUD Layout Editor moved it, so its clicks and its Virtual
    // Hitboxes boxes go with it (a panel the editor moves itself moves only its picture; the clicks stayed behind).
    private const string ChoiceSelfPlaced = "HudEditor.SelfPlaced:" + ChoicePanel, ChoiceMove = "HudEditor.Move:" + ChoicePanel;

    /// <summary>The editor's move of the shop's command / choice window (screen pixels), or zero.</summary>
    private static Vector2 ChoiceOffset => EditorMove(ChoiceMove) is { } mv ? new Vector2(mv.X, mv.Y) : Vector2.Zero;
    private static bool ChoiceHidden => EditorMove(ChoiceMove)?.Hidden ?? false;
    private readonly List<ScreenHook.Text> _choices = new();
    private uint _choiceSeen;
    private double _choiceAt = -10, _choiceGoodAt = -10;
    /// <summary>The last full list read: the game empties the list at the start of each of its frames and fills it
    /// again, so a read between can find it part filled (a start of the same texts); the full one is drawn then.</summary>
    private readonly List<ScreenHook.Text> _choicesHeld = new();
    private int _cursorHeld = -1;
    /// <summary>For Mod Tools: the choices UI Suite draws now ("" when none).</summary>
    private string ChoiceRead = "";

    private double _choicePopSince = -1;
    /// <summary>When an OK / Cancel was last seen, and when the one up now first showed.</summary>
    private double _confirmSeenAt = -10, _confirmStartAt = -10;

    private readonly List<ScreenHook.Text> _confirmProbe = new();

    /// <summary>Start of the frame, before the shop: an OK / Cancel up now (the game's two-entry list, or an OK / Cancel or
    /// Yes / No pair among the choices it lays out), so the shop holds on the confirm's first frame.</summary>
    private void DetectConfirm()
    {
        if (!ReplaceShopChoices || !_screens.ChoicesHooked)
            return;
        var now = _ctx.Game.Time;
        if (_screens.ChoiceFrames == _choiceSeen && now - _choiceAt >= BoxLive)
            return;
        _screens.ReadChoices(_confirmProbe, out _);
        if (!_screens.ConfirmListUp && !IsConfirmPair(_confirmProbe))
            return;
        if (now - _confirmSeenAt > 0.3)
            _confirmStartAt = now;
        _confirmSeenAt = now;
        NoteGateConfirm(now);
    }

    private static readonly string[][] ConfirmPairs = { new[] { "OK", "Cancel" }, new[] { "Yes", "No" } };

    private static bool IsConfirmPair(List<ScreenHook.Text> rows) =>
        rows.Count == 2 && ConfirmPairs.Any(p => rows.Select(r => r.Value.Trim()).OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
            .SequenceEqual(p.OrderBy(v => v, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase));

    private bool ChoicesLive => ReplaceShopChoices && _screens.ChoicesHooked && _ctx.Game.Time - _choiceAt < BoxLive;

    /// <summary>A click on a shop choice: the game's cursor is walked there with its up / down keys, then confirm is
    /// pressed once the mouse is up (the menu's own click rules).</summary>
    private void PickChoice(int index)
    {
        if (_step != Step.None || !ChoicesLive)
            return;
        if (_screens.ChoiceCursorNow != index)
        {
            StartWalk(new Walk(() => _screens.ChoiceCursorNow, () => ChoicesLive, d => d > 0 ? VkDown : VkUp, index,
                _config.ClickMode == 1 ? null : () => PickChoice(index)), _ctx.Game.Time);
            return;
        }
        _wantCursor = index;
        _confirmAfterMouseUp = true;
        _cursorReady = () => ChoicesLive && _screens.ChoiceCursorNow == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }

    private void DrawChoices()
    {
        ChoiceRead = "";
        _choiceWhy = "";
        if (!ReplaceShopChoices || !_screens.ChoicesHooked)
        {
            _choiceWhy = !ReplaceShopChoices ? "off" : "not hooked";
            return;
        }
        _screens.DrawChoicesFor(20);
        // Only while the game lays the list out (it stops when the list closes; its last texts stay behind).
        var now = _ctx.Game.Time;
        var seq = _screens.ChoiceFrames;
        if (seq != _choiceSeen)
            _choiceAt = now;
        _choiceSeen = seq;
        if (now - _choiceAt >= BoxLive)
        {
            _choicesHeld.Clear();
            _choiceWhy = "idle (the game lays out no list)";
            // Talk picked from the command list hides it: the window stays for the NPC's words (Plugin.ShopCommands).
            DrawMenuTalk();
            return;
        }
        var read = _screens.ReadChoices(_choices, out var cursor);
        bool Partial() => _choices.Count < _choicesHeld.Count && _choices.Select((c, i) => c.Value == _choicesHeld[i].Value).All(b => b);
        if (read && !Partial())
        {
            _choicesHeld.Clear();
            _choicesHeld.AddRange(_choices);
            _cursorHeld = cursor;
            _choiceGoodAt = now;
        }
        else if (_choicesHeld.Count > 0 && now - _choiceGoodAt < BoxHold * 2)
        {
            _choices.Clear();
            _choices.AddRange(_choicesHeld);
            if (cursor < 0)
                cursor = _cursorHeld;
        }
        else
        {
            _choiceWhy = "laid out but not read";
            return;
        }
        _choiceWhy = $"read {_choices.Count} choices";
        ChoiceRead = string.Join(" / ", _choices.Select(c => c.Value)) + $", cursor {cursor}";
        // A place the game's units can't hold (a text drawn some other way): leave it be rather than break the frame.
        if (_choices.Any(t => !float.IsFinite(t.X) || !float.IsFinite(t.Y) || Math.Abs(t.X) > 2000 || Math.Abs(t.Y) > 2000))
        {
            ChoiceRead += " (place unreadable, not drawn)";
            return;
        }

        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return;
        Vector2 At(float x, float y) => HudSpace.ToScreen(area, x * ShopUnit, y * ShopUnit, HudSpace.Side.Centre);
        var unit = area.Size.Y / (HudSpace.Height / ShopUnit);
        Look("shop");
        var fs = Math.Clamp(_config.ShopTextSize * unit * LookScale("shop"), 8f, 80f);
        float Width(string t) => SuiteText.Measure(t, Font.Body, fs * _tk).X;

        // Gate Out's OK / Cancel when the game closed its menu for it: drawn growing out of the menu's Gate Out row.
        if (GateOutChoices)
        {
            _gateOptions.Clear();
            _gateOptions.AddRange(_choices.Select(c => c.Value.Trim()));
            _gateCursor = Math.Clamp(cursor, 0, _gateOptions.Count - 1);
            // The menu draws it on itself; when the game closed its menu, the menu is drawn again here.
            if (!_drewMenuLastFrame)
                DrawFrozenMenu(Scheme);
            return;
        }

        // Rows by the game's places; the row step from the first two (or the font).
        var rows = _choices.OrderBy(c => c.Y).ToList();
        var step = rows.Count > 1 ? (At(0, rows[1].Y).Y - At(0, rows[0].Y).Y) : fs * 1.5f;
        if (step < fs)
            step = fs * 1.5f;
        var pad = _config.ShopMargin * unit;
        var x0 = rows.Min(r => At(r.X, r.Y).X);
        var y0 = At(0, rows[0].Y).Y;
        var w = Math.Max(rows.Max(r => Width(r.Value)), 70 * unit);
        var p0 = new Vector2(x0 - pad * 1.5f, y0 - (step - fs) * 0.5f - pad);
        var p1 = new Vector2(x0 + w + pad * 1.5f, y0 + step * rows.Count - (step - fs) * 0.5f + pad);

        var pal = Scheme;
        var fade = Math.Clamp((rows[0].Colour >> 24) / 128f, 0f, 1f);
        if (fade <= 0)
            fade = 1;
        var a = _config.Opacity * fade;
        var s = ShopScale;

        // An OK / Cancel (Yes / No) opens out of the closed tab of the UI Suite window that asked: the help box with the
        // question (a shop's "Buy for 100 GP." comes on a screen of its own), else the shop window. That window dims and
        // takes no clicks until an option is picked. The options are one under the other (the game's Up / Down walk
        // them), in the game's order, with its cursor.
        // A confirm: the game's two-entry list (its cursor kept by the bar cave), or an OK / Cancel or Yes / No pair.
        var confirm = _screens.ConfirmListUp || IsConfirmPair(_choices);
        if (confirm)
        {
            if (now - _confirmSeenAt > 0.3)
                _confirmStartAt = now;
            _confirmSeenAt = now;
        }
        // Windows+ draws the shops: the OK / Cancel the shop asked goes to it (Plugin.Plus).
        if (PlusShop && confirm && (_shopConfirm || now - _shopBoxAt < 0.3))
        {
            PlusChoices(rows, cursor);
            return;
        }
        // The shop asked: one dialog beside the shop window's snapshot, with the help box's question and the options.
        if (_shopConfirm)
        {
            DrawShopConfirm(rows, cursor, fs, s, pal);
            return;
        }
        // The window it opens out of: the shop window (live, or its snapshot) first, else the help box.
        var shopUp = now - _shopBoxAt < 0.3;
        var helpUp = !shopUp && now - _helpBoxAt < 0.3;
        var popping = confirm && (shopUp || helpUp);
        var showMin = p0;
        var showMax = p1;
        float? rowX = null;
        if (popping)
        {
            var anchor = helpUp ? _helpBoxRect : _shopBox;
            if (_choicePopSince < 0)
                _choicePopSince = now;
            var t = PopOpen(_choicePopSince);
            var (full, sMin, sMax) = FromTab(anchor.Min, anchor.Max, p1 - p0, s, t);
            var shift = full - p0;
            p0 += shift;
            p1 += shift;
            y0 += shift.Y;
            rowX = p0.X + pad * 1.5f;
            (showMin, showMax) = (sMin, sMax);
            a *= Math.Min(1f, t * 1.5f);
            _popParent = helpUp ? 1 : 2;
            _popT = t;
        }
        else
        {
            _choicePopSince = -1;
            _popParent = 0;
            _popT = 0;
            // A command list on its own: remembered, for the shop window that may open from it, and drawn as that
            // window's first column (Plugin.ShopCommands).
            // The shop window up this frame with the same commands in its column (the moment between the list and the
            // shop, both ways): the column shows them; no list of its own.
            var shopNow = _shopBoxAt == now;
            if (!confirm && shopNow && _config.ShopCommandTabs
                && rows.Select(r => r.Value.Trim()).SequenceEqual(_cmdSeen))
                return;
            if (!confirm && !shopNow)
            {
                _menuTalk = false;
                SeeCommands(rows, cursor);
                if (PlusShop)
                {
                    PlusCommands(rows.Select(r => r.Value.Trim()).ToList(), cursor, p0, live: true);
                    return;
                }
                if (_config.ShopCommandTabs)
                {
                    DrawCommandWindow(rows.Select(r => r.Value.Trim()).ToList(), cursor, p0, fade, live: true);
                    return;
                }
            }
        }
        // On its own (not opening out of a window): where the game put it, moved by the HUD Layout Editor.
        if (!popping)
        {
            AppDomain.CurrentDomain.SetData(ChoiceSelfPlaced, new[] { showMin.X, showMin.Y, showMax.X - showMin.X, showMax.Y - showMin.Y });
            if (ChoiceHidden)
                return;
            var off = ChoiceOffset;
            (p0, p1, showMin, showMax, y0) = (p0 + off, p1 + off, showMin + off, showMax + off, y0 + off.Y);
            rowX = (rowX ?? x0) + off.X;
        }
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(showMin, Cond.Always);
        Ui.SetNextWindowSize(Vector2.Max(showMax - showMin, Vector2.One), Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        try
        {
        if (Ui.Begin(ChoiceWindow, flags | UiSuite.ModuleContext.Pass(ChoiceWindow)))
        {
            RegisterWindow(ChoicePanel);
            BasicStyle.Plate(showMin, showMax, s, pal, a);
            DrawEdge(showMin, showMax, s, pal, a);
            // Virtual Hitboxes' screen for these boxes (the menu's when it is up too).
            _vhScreen ??= "Shop";
            for (var i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var p = new Vector2(rowX ?? At(r.X, r.Y).X, y0 + i * step);
                var h0 = new Vector2(p0.X + pad * 0.5f, p.Y - (step - fs) * 0.5f);
                var h1 = new Vector2(p1.X - pad * 0.5f, h0.Y + step);
                // Each row is a button: a click walks the game's cursor there and confirms (or only moves it, with
                // the menu's one-click-moves setting), with the game's own keys, one press at a time.
                Ui.CursorScreenPos = h0;
                Ui.PushId("choice" + i);
                Ui.Dummy(h1 - h0);
                var hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                var idx = i;
                Clickable("Choice" + i, r.Value, h0, h1, ChoicePanel, clicked, () => PickChoice(idx));
                if (hovered && i != cursor)
                    BasicStyle.HoverRow(h0, h1, s, pal, a, rounding: 3f);
                if (i == cursor)
                {
                    BasicStyle.LitRow(h0, h1, s, pal, a, diamond: false);
                    ChaosGate.Draw.Rect(h0, h1, pal.TrimBright with { W = a }, 3f * s, 1.5f * s);
                }
                var col = i == cursor ? pal.TrimBright : ShopColour(r.Colour, pal);
                SuiteText.Text(p, col with { W = fade }, r.Value, Font.Body, fs * _tk);
            }
            DrawWindowFrame();
        }
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar();
        }
    }
}
