using System.Numerics;
using ChaosGate;

namespace UiMenu;

internal sealed partial class Plugin
{
    // Sizes at scale 1, in pixels.
    // Windows Basic's template: its built-in values give these (34, 30, 40, 8); a preset moves them by its own.
    private static float HeaderH => BasicStyle.T.Header;
    private static float RowH => 30f + 2f * (BasicStyle.T.RowPad - 7f);
    private static float FooterH => 40f + (BasicStyle.T.Footer - 30f);
    private static float Pad => BasicStyle.T.Pad;

    private static readonly int[] SampleEntries = { 0, 1, 2, 3, 4, 6, 7, 8, 26 };

    public void Draw()
    {
        var tNow = _ctx.Game.Time;
        Guard("template", () => TemplateFrame(tNow, (float)Math.Clamp(tNow - _templateAt, 0, 0.25)));
        _templateAt = tNow;
        Guard("window offers", PublishWindows);
        // Windows+' shops: the view starts empty each frame (Plugin.Plus).
        Guard("windows+ shop", PlusBegin);
        BeginBoxes();
        DrawMenu();
        DrawScreen();
        // Before the shop: whether an OK / Cancel is up this frame, so the shop window holds on its first frame.
        Guard("confirm", DetectConfirm);
        Guard("shop", DrawShop);
        Guard("help box", DrawHelpBox);
        Guard("text slots", DrawTextSlots);
        Guard("message bar", DrawMessageBar);
        Guard("chaos gate", DrawGate);
        Guard("town player card", DrawTown);
        Guard("party card", DrawParty);
        Guard("character select", DrawCharSelect);
        Guard("character select walk", WalkChars);
        Guard("World menu", DrawWorldMenu);
        Guard("login box", DrawLogin);
        Guard("title art", SyncTitleArt);
        Guard("sharp game text", DrawSharp);
        Guard("character creation", DrawCreate);
        Guard("shop choices", DrawChoices);
        Guard("shop command switch", StepCommandSwitch);
        Guard("windows+ shop text", PlusEnd);
        // Last: an NPC window that went this frame rolls back up (Plugin.NpcWindow).
        Guard("npc window close", NpcLinger);
        DrawMenuButton();
        EndBoxes();
    }

    private readonly HashSet<string> _drawFailed = new();

    /// <summary>One part's drawing; a failure is logged once (with where) and the other parts still draw.</summary>
    private void Guard(string part, Action draw)
    {
        var t0 = UiSuite.ModuleContext.Tapping ? UiSuite.ModuleContext.TapNow : -1;
        try
        {
            draw();
            if (t0 >= 0)
                UiSuite.ModuleContext.TapTime("Windows Basic: " + part, UiSuite.ModuleContext.TapNow - t0);
        }
        catch (Exception ex)
        {
            if (_drawFailed.Add(part + ex.GetType().Name + ex.StackTrace?.Split('\n').FirstOrDefault()))
                _ctx.Log.Error(ex, "UI Suite " + part + " drawing");
        }
    }

    private (Vector2 Pos, Vector2 Size) Picture()
    {
        var crt = _ctx.Game.Crt;
        if (crt.Available && crt.PictureSize.X > 0 && crt.PictureSize.Y > 0)
            return (crt.PicturePos, crt.PictureSize);
        return (Vector2.Zero, Ui.DisplaySize);
    }

    // Each window's size: the part's Size times the window's own (UI Suite's window looks, Right Ctrl + wheel).
    private float MenuScale => _config.Scale * LookScale("menu");
    private float ScreenScale => _config.Scale * LookScale("screens");
    private float PageScale => _config.Scale * LookScale("pages");

    private Vector2 MenuSize(int rows) => new Vector2(_config.Width, HeaderH + Pad + rows * RowH + Pad + FooterH) * MenuScale;

    /// <summary>Where the menu goes before the HUD Layout Editor moves it: where it was dragged, or right of centre.</summary>
    private Vector2 MenuStock(Vector2 size)
    {
        var (pp, ps) = Picture();
        var disp = Ui.DisplaySize;
        var p = _config.X >= 0 && _config.Y >= 0
            ? new Vector2(_config.X * disp.X, _config.Y * disp.Y)
            : pp + new Vector2(ps.X * 0.66f, ps.Y * 0.16f);
        return Vector2.Clamp(p, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - size));
    }

    private static (float X, float Y, float Scale, bool Hidden)? EditorMove(string key) =>
        AppDomain.CurrentDomain.GetData(key) is float[] { Length: 4 } mv && mv.All(float.IsFinite)
            ? (mv[0], mv[1], Math.Clamp(mv[2], 0.25f, 4f), mv[3] != 0)
            : null;


    private void DrawMenu()
    {
        var editingCard = CaptureOurs && _haveMenu && EditingCard;
        if (!editingCard)
            _cardTyping = false;
        // Renewed every frame the card's text box shows untouched; lapses by itself when it doesn't.
        Volatile.Write(ref _cardGuardUntil, editingCard && !_cardTyping && _ctx.Game.IsFocused ? Environment.TickCount64 + 200 : 0);
        if (CaptureOurs)
        {
            _drewMenuLastFrame = false;
            _hoverMenu = false;
            DrawCapturePage();
            return;
        }
        var live = ReplaceMenu && _haveMenu && (_menu.TopLevel || _menu.PopupList || ConfirmOurs) && _menu.Entries.Count > 0
            && (!_menu.ListPage || _config.ReplaceSocial);
        var preview = !live && _ctx.Game.OverlayMenuOpen && _hook.Hooked && (_menuWasOpen || UiSuite.WindowLooks.PreviewAll);
        var entries = live ? _menu.Entries : (IReadOnlyList<int>)SampleEntries;
        var size = MenuSize(Math.Max(1, entries.Count));
        var stock = MenuStock(size);
        // Tell the HUD Layout Editor where the menu is, so it can move and size it (it sends the move back).
        AppDomain.CurrentDomain.SetData(MenuSelfPlaced, new[] { stock.X, stock.Y, size.X, size.Y });
        _drewMenuLastFrame = false;
        _hoverMenu = false;
        if (!live && !preview)
            return;
        if (live)
            _vhScreen = ConfirmOurs ? GateOutTitle : _menu.PopupList ? "Sub-menu" : _menu.ListPage ? "Menu " + PageTitle(_menu.Page) : "Menu";
        var pos = stock;
        var s = MenuScale;
        if (EditorMove(MenuMove) is { } mv)
        {
            if (mv.Hidden)
                return;
            pos += new Vector2(mv.X, mv.Y);
            size *= mv.Scale;
            s *= mv.Scale;
        }
        var pal = Scheme;
        if (live)
            NoteGateRow(pos, size, s, entries);
        Look("menu");
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        if (Ui.Begin(MenuWindow, flags | UiSuite.ModuleContext.Pass(MenuWindow)))
        {
            _drewMenuLastFrame = live;
            RegisterWindow(MenuPanel);
            // While Gate Out's OK / Cancel is up, the menu dims and takes no clicks until an option is picked.
            // (Gate Out's through the game's shared list, too: Plugin.GateOut.)
            var gateList = live && GateOutChoices;
            var asking = live && ConfirmOurs || gateList;
            Ui.BeginDisabled(asking);
            _menuFrozen = asking;
            DrawMenuBody(pos, size, s, pal, entries, live, stock);
            _menuFrozen = false;
            Ui.EndDisabled();
            if (asking && _confirmSince >= 0)
                Dim(pos, pos + size, s, PopOpen(_confirmSince));
            else if (gateList)
                Dim(pos, pos + size, s, PopOpen(_gateSince));
            // Gate Out's OK / Cancel on the menu itself: Cancel over Close, OK rising above it (Plugin.GateOut).
            if (live && ConfirmOurs)
            {
                if (_confirmSince < 0)
                    _confirmSince = _ctx.Game.Time;
                DrawMenuConfirm(pos, size, s, pal, ConfirmOptions, Math.Clamp(_menu.PopupCursor, 0, 1), PickConfirm, _confirmSince);
            }
            else if (gateList)
                DrawMenuConfirm(pos, size, s, pal, _gateOptions, _gateCursor, PickChoice, _gateSince);
            _hoverMenu |= Ui.IsWindowHovered();
            DrawWindowFrame();
        }
        Ui.End();
        Ui.PopStyleVar(2);
        if (live && _menu.PopupList)
            DrawSubMenu(pos, size, s * LookScale("submenu"), pal);
        if (!(live && ConfirmOurs))
            _confirmSince = -1;
    }

    // ---- The sub-menu (the game's popup: its options, as the game wrote them) --------------------------------------

    private const int SubRowsMax = 12;
    private const string SubWindow = "Menu Sub-menu##UiMenu", SubPanel = "UiSuite/" + SubWindow;
    private int _subScroll;

    private void DrawSubMenu(Vector2 menuPos, Vector2 menuSize, float s, MenuColors.Palette pal)
    {
        var opts = _menu.Options;
        var rows = Math.Clamp(opts.Count, 1, SubRowsMax);
        var size = new Vector2(_config.Width * s, (HeaderH + Pad + rows * RowH + Pad + FooterH) * s);
        var disp = Ui.DisplaySize;
        var pos = new Vector2(menuPos.X + menuSize.X + 6 * s, menuPos.Y + HeaderH * s);
        if (pos.X + size.X > disp.X)
            pos.X = menuPos.X - size.X - 6 * s;
        pos = Vector2.Clamp(pos, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - size));

        // Keep the game's cursor in view.
        var cur = Math.Clamp(_menu.PopupCursor, 0, Math.Max(0, opts.Count - 1));
        if (cur < _subScroll)
            _subScroll = cur;
        if (cur >= _subScroll + SubRowsMax)
            _subScroll = cur - SubRowsMax + 1;
        _subScroll = Math.Clamp(_subScroll, 0, Math.Max(0, opts.Count - SubRowsMax));

        Look("submenu");
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        if (Ui.Begin(SubWindow, flags | UiSuite.ModuleContext.Pass(SubWindow)))
        {
            RegisterWindow(SubPanel);
            var a = _config.Opacity;
            var max = pos + size;
            BasicStyle.Plate(pos, max, s, pal, a);
            DrawEdge(pos, max, s, pal, a);
            var hMax = pos + new Vector2(size.X, HeaderH * s);
            BasicStyle.HeaderBand(pos + new Vector2(3, 3) * s, hMax - new Vector2(3, 0), pal, a);
            ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, hMax.Y), new Vector2(max.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);
            var title = _menu.Cursor >= 0 && _menu.Cursor < _menu.Entries.Count
                ? MenuHook.Label(_menu.Entries[_menu.Cursor], _menu.GateFlag).ToUpperInvariant() : "MENU";
            HeaderTitle(pos, max, s, pal, a, title, (_menu.OptionsInAll > opts.Count ? 80 : 44) * s, 0x5B1);
            if (_menu.OptionsInAll > opts.Count)
                SuiteText.Text(new Vector2(max.X - 70 * s, pos.Y + 10 * s), pal.TextDim, $"{opts.Count}/{_menu.OptionsInAll}", Font.Body, (13f * s) * _tk);

            SuiteText.PushFont(Font.Body, (16f * s) * _tk);
            var y = hMax.Y + Pad * s;
            for (var i = _subScroll; i < opts.Count && i < _subScroll + SubRowsMax; i++)
            {
                var rMin = new Vector2(pos.X + 8 * s, y);
                var rMax = new Vector2(max.X - 8 * s, y + RowH * s);
                Ui.CursorScreenPos = rMin;
                Ui.PushId("o" + i);
                Ui.Dummy(rMax - rMin);
                var hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                var current = cur == i;
                if (current)
                {
                    BasicStyle.LitRow(rMin, rMax, s, pal, a);
                }
                else if (hovered)
                    BasicStyle.HoverRow(rMin, rMax, s, pal, a, rounding: 3f);
                var label = Fit(opts[i], rMax.X - rMin.X - 30 * s);
                var ts = SuiteText.Calc(label);
                SuiteText.Text(new Vector2(rMin.X + 22 * s, (rMin.Y + rMax.Y - ts.Y) / 2), current ? pal.Text : Vector4.Lerp(pal.Text, pal.TextDim, 0.35f), label, Font.Body, (16f * s) * _tk);
                if (hovered && label != opts[i])
                    XeroMods.Tips.Set(opts[i]);
                var optIdx = i;
                Clickable($"Opt{i}", opts[i], rMin, rMax, SubPanel, clicked, () => PickOption(optIdx));
                y += RowH * s;
            }
            if (opts.Count == 0)
                SuiteText.Text(new Vector2(pos.X + 22 * s, y + 6 * s), pal.TextDim, "...", Font.Body, (16f * s) * _tk);
            // A scroll bar when there are more options than fit.
            if (opts.Count > SubRowsMax)
            {
                var top = hMax.Y + Pad * s;
                var h = SubRowsMax * RowH * s;
                // The view follows the game's cursor here, so a bar only (no arrows).
                BasicStyle.ScrollBar(max.X - 5.5f * s, top, top + h, _subScroll, SubRowsMax, opts.Count, s, pal, a, arrows: false);
            }
            SuiteText.PopFont();

            var fy = max.Y - FooterH * s;
            ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = a }, 1f * s);
            Ui.PushStyleColor(StyleColor.Button, pal.Tab with { W = a });
            Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight with { W = a });
            Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright with { W = a });
            Ui.PushStyleColor(StyleColor.Text, pal.Text);
            SuiteText.PushFont(Font.Body, (14f * s) * _tk);
            var (bx, bwSub) = FooterButton(pos, max, fy, s, pal, a, "Back");
            Ui.CursorScreenPos = new Vector2(bx, fy + 7 * s);
            var backMin = Ui.CursorScreenPos;
            var backClicked = Ui.Button("Back##sub", new Vector2(bwSub, FooterH * s - 14 * s));
            Clickable("SubBack", "Back", backMin, backMin + new Vector2(bwSub, FooterH * s - 14 * s), SubPanel, backClicked,
                () => Press(_config.BackKey));
            SuiteText.PopFont();
            Ui.PopStyleColor(4);
            _hoverMenu |= Ui.IsWindowHovered();
            DrawWindowFrame();
        }
        Ui.End();
        Ui.PopStyleVar(2);
    }

    /// <summary>The heading of a list page: the name of the entry that opens it.</summary>
    private static string PageTitle(int page) => page switch
    {
        0x62 => "SOCIAL",
        9 => "CARD",
        0x0C => "PARTY",
        _ => "MENU",
    };

    /// <summary>The text cut with "..." to fit the width, in the current font.</summary>
    private static string Fit(string text, float width)
    {
        if (SuiteText.Calc(text).X <= width)
            return text;
        for (var n = text.Length - 1; n > 1; n--)
        {
            var t = text[..n].TrimEnd() + "...";
            if (SuiteText.Calc(t).X <= width)
                return t;
        }
        return text;
    }

    private void DrawMenuBody(Vector2 pos, Vector2 size, float s, MenuColors.Palette pal, IReadOnlyList<int> entries, bool live, Vector2 stock)
    {
        var a = _config.Opacity;
        var max = pos + size;
        // Plate, edge and trim, like the game's menu art.
        BasicStyle.Plate(pos, max, s, pal, a);
        DrawEdge(pos, max, s, pal, a);

        // Header: drag it to move the menu.
        var hMax = pos + new Vector2(size.X, HeaderH * s);
        BasicStyle.HeaderBand(pos + new Vector2(3, 3) * s, hMax - new Vector2(3, 0), pal, a);
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, hMax.Y), new Vector2(max.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);
        var heading = live && _menu.ListPage ? PageTitle(_menu.Page) : live && _menu.GateFlag ? "MENU  \u00b7  FIELD" : "MENU";
        HeaderTitle(pos, max, s, pal, a, heading, 44 * s, 0x3E7);

        // The game's own entries, in its order; the one its cursor is on lit.
        SuiteText.PushFont(Font.Body, (16f * s) * _tk);
        var y = hMax.Y + Pad * s;
        for (var i = 0; i < entries.Count; i++)
        {
            var id = entries[i];
            var rMin = new Vector2(pos.X + 8 * s, y);
            var rMax = new Vector2(max.X - 8 * s, y + RowH * s);
            Ui.CursorScreenPos = rMin;
            Ui.PushId("e" + i);
            Ui.Dummy(rMax - rMin);
            var hovered = Ui.IsItemHovered();
            var clicked = Ui.IsItemClicked();
            Ui.PopId();
            var current = live ? _menu.Cursor == i : i == 0;
            if (current)
            {
                BasicStyle.LitRow(rMin, rMax, s, pal, a);
            }
            else if (hovered && live)
                BasicStyle.HoverRow(rMin, rMax, s, pal, a, rounding: 3f);
            var label = MenuHook.Label(id, live && _menu.GateFlag);
            var ts = SuiteText.Calc(label);
            SuiteText.Text(new Vector2(rMin.X + 22 * s, (rMin.Y + rMax.Y - ts.Y) / 2), current ? pal.Text : Vector4.Lerp(pal.Text, pal.TextDim, 0.35f), label, Font.Body, (16f * s) * _tk);
            if (hovered && _config.HelpTooltips && MenuHook.Description(id, live && _menu.GateFlag) is { } help)
                HelpTip(label, help, pal);
            if (live && _menu.TopLevel && !_menuFrozen)
            {
                var rowIdx = i;
                Clickable($"Row{i}", label, rMin, rMax, MenuPanel, clicked, () => Pick(rowIdx));
            }
            y += RowH * s;
        }
        SuiteText.PopFont();

        // Footer: Close.
        var fy = max.Y - FooterH * s;
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = a }, 1f * s);
        var closeAct = live && _menu.ListPage ? "Back" : "Close";
        var (bx, bw) = FooterButton(pos, max, fy, s, pal, a, closeAct);
        var bh = FooterH * s - 14 * s;
        Ui.PushStyleColor(StyleColor.Button, pal.Tab with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright with { W = a });
        Ui.PushStyleColor(StyleColor.Text, pal.Text);
        SuiteText.PushFont(Font.Body, (14f * s) * _tk);
        Ui.CursorScreenPos = new Vector2(bx, fy + 7 * s);
        Ui.BeginDisabled(!live);
        var closeLbl = (live && _menu.ListPage ? "Back" : "Close");
        var closeMin = Ui.CursorScreenPos;
        var closeClicked = Ui.Button(closeLbl + "##ui", new Vector2(bw, bh));
        if (live && !_menuFrozen)
            Clickable("Close", closeLbl, closeMin, closeMin + new Vector2(bw, bh), MenuPanel, closeClicked, () => Press(_config.BackKey));
        Ui.EndDisabled();
        SuiteText.PopFont();
        Ui.PopStyleColor(4);
    }

    // ---- The menu button ------------------------------------------------------------------------------------------


    private void DrawMenuButton()
    {
        if (!_config.ShowMenuButton || !_hook.Hooked)
        {
            AppDomain.CurrentDomain.SetData(ButtonSelfPlaced, null);
            return;
        }
        var s = Math.Clamp(_config.Scale, 0.75f, 2.5f);
        var size = new Vector2(34, 34) * s;
        var (pp, ps) = Picture();
        var disp = Ui.DisplaySize;
        var stock = _config.ButtonMoved
            ? new Vector2(_config.ButtonX * disp.X, _config.ButtonY * disp.Y)
            : pp + new Vector2(ps.X - size.X - 12 * s, ps.Y * 0.5f - size.Y / 2);
        if (disp.X > 0 && disp.Y > 0)
            stock = Vector2.Clamp(stock, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - size));
        AppDomain.CurrentDomain.SetData(ButtonSelfPlaced, new[] { stock.X, stock.Y, size.X, size.Y });

        // Shown out of menus, in the world; hidden while the menu (ours or the game's) is up.
        var visible = (_hook.State != 0 && !_menuVisible) || _ctx.Game.OverlayMenuOpen;
        var pos = stock;
        if (EditorMove(ButtonMove) is { } mv)
        {
            if (mv.Hidden)
                visible = false;
            pos += new Vector2(mv.X, mv.Y);
            size *= mv.Scale;
        }
        if (!visible)
            return;
        var pal = Scheme;
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
            | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        var clicked = false;
        if (Ui.Begin(ButtonWindow, flags | UiSuite.ModuleContext.Pass(ButtonWindow)))
        {
            Ui.PushStyleColor(StyleColor.Button, pal.Plate with { W = pal.PlateAlpha * _config.Opacity });
            Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Tab with { W = _config.Opacity });
            clicked = Ui.Button("##menubtn", size);
            Ui.PopStyleColor(2);
            var hovered = Ui.IsItemHovered();
            var min = Ui.ItemRectMin;
            ChaosGate.Draw.Rect(min, min + size, pal.Trim with { W = 0.8f }, 3f, 1.2f);
            // Three bars: a menu.
            var ink = hovered ? pal.TrimBright : pal.Text;
            for (var k = 0; k < 3; k++)
            {
                var yy = min.Y + size.Y * (0.32f + 0.18f * k);
                ChaosGate.Draw.Line(new Vector2(min.X + size.X * 0.25f, yy), new Vector2(min.X + size.X * 0.75f, yy), ink, 2.2f * s);
            }
            if (hovered)
                XeroMods.Tips.Set("Menu (move it with the HUD Layout Editor)");
        }
        Ui.End();
        Ui.PopStyleVar();

        if (clicked && !_ctx.Game.OverlayMenuOpen)
            OpenMenu();
    }

    /// <summary>A mouse-over box with the game's help line for an entry, in the menu's colours.</summary>
    private void HelpTip(string title, string help, MenuColors.Palette pal)
    {
        Ui.PushStyleColor((StyleColor)4, pal.Plate with { W = Math.Max(0.9f, pal.PlateAlpha) });
        Ui.PushStyleColor((StyleColor)5, pal.Edge);
        Ui.PushStyleColor(StyleColor.Text, pal.Text);
        SuiteText.PushFont(Font.Body, (15f * _config.Scale) * _tk);
        Ui.BeginTooltip();
        if (title.Length > 0)
            Ui.TextColored(pal.TrimBright, title);
        Ui.Text(help);
        Ui.EndTooltip();
        SuiteText.PopFont();
        Ui.PopStyleColor(3);
    }
}
