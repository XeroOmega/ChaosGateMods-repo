using System.Numerics;
using ChaosGate;

namespace UiSuite;

public sealed partial class Plugin
{
    // Sizes at scale 1, in pixels.
    private const float HeaderH = 34f, RowH = 30f, FooterH = 40f, Pad = 8f;

    private static readonly int[] SampleEntries = { 0, 1, 2, 3, 4, 6, 7, 8, 26 };

    public void Draw()
    {
        DrawMenu();
        DrawMenuButton();
    }

    private (Vector2 Pos, Vector2 Size) Picture()
    {
        var crt = _ctx.Game.Crt;
        if (crt.Available && crt.PictureSize.X > 0 && crt.PictureSize.Y > 0)
            return (crt.PicturePos, crt.PictureSize);
        return (Vector2.Zero, Ui.DisplaySize);
    }

    private Vector2 MenuSize(int rows) => new Vector2(_config.Width, HeaderH + Pad + rows * RowH + Pad + FooterH) * _config.Scale;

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

    private bool _dragging, _prevDown;
    private Vector2 _dragStartMouse, _dragStartPos;

    private void DrawMenu()
    {
        var live = _config.ReplaceMenu && _haveMenu && (_menu.TopLevel || _menu.PopupList) && _menu.Entries.Count > 0;
        var preview = !live && _ctx.Game.OverlayMenuOpen && _hook.Hooked;
        var entries = live ? _menu.Entries : (IReadOnlyList<int>)SampleEntries;
        var size = MenuSize(Math.Max(1, entries.Count));
        var stock = MenuStock(size);
        // Tell the HUD Layout Editor where the menu is, so it can move and size it (it sends the move back).
        AppDomain.CurrentDomain.SetData(MenuSelfPlaced, new[] { stock.X, stock.Y, size.X, size.Y });
        _drewMenuLastFrame = false;
        _hoverMenu = false;
        if (!live && !preview)
        {
            _dragging = false;
            return;
        }
        var pos = stock;
        var s = _config.Scale;
        if (EditorMove(MenuMove) is { } mv)
        {
            if (mv.Hidden)
                return;
            pos += new Vector2(mv.X, mv.Y);
            size *= mv.Scale;
            s *= mv.Scale;
        }
        var pal = Scheme;
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        if (Ui.Begin(MenuWindow + "##UiSuite", flags))
        {
            _drewMenuLastFrame = live;
            DrawMenuBody(pos, size, s, pal, entries, live, stock);
            _hoverMenu |= Ui.IsWindowHovered();
        }
        Ui.End();
        Ui.PopStyleVar(2);
        if (live && _menu.PopupList)
            DrawSubMenu(pos, size, s, pal);
    }

    // ---- The sub-menu (the game's popup: its options, as the game wrote them) --------------------------------------

    private const int SubRowsMax = 12;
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

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        if (Ui.Begin("Sub-menu##UiSuite", flags))
        {
            var a = _config.Opacity;
            var max = pos + size;
            ChaosGate.Draw.RectFilled(pos, max, pal.Plate with { W = pal.PlateAlpha * a }, 6f * s);
            ChaosGate.Draw.Rect(pos, max, pal.Edge with { W = a }, 6f * s, 2f * s);
            ChaosGate.Draw.Rect(pos + new Vector2(3, 3) * s, max - new Vector2(3, 3) * s, pal.Trim with { W = 0.55f * a }, 4f * s, 1f * s);
            var hMax = pos + new Vector2(size.X, HeaderH * s);
            ChaosGate.Draw.Gradient(pos + new Vector2(3, 3) * s, hMax - new Vector2(3, 0),
                pal.Tab with { W = a }, pal.Edge with { W = a }, pal.Edge with { W = a }, pal.Tab with { W = a });
            ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, hMax.Y), new Vector2(max.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);
            var title = _menu.Cursor >= 0 && _menu.Cursor < _menu.Entries.Count
                ? MenuHook.Label(_menu.Entries[_menu.Cursor], _menu.GateFlag).ToUpperInvariant() : "MENU";
            ChaosGate.Draw.TextSpaced(pos + new Vector2(14, 7) * s, pal.TrimBright, title, 2f * s, Font.Display, 18f * s);
            if (_menu.OptionsInAll > opts.Count)
                ChaosGate.Draw.Text(new Vector2(max.X - 70 * s, pos.Y + 10 * s), pal.TextDim, $"{opts.Count}/{_menu.OptionsInAll}", Font.Body, 13f * s);

            Ui.PushFont(Font.Body, 16f * s);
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
                    ChaosGate.Draw.Gradient(rMin, rMax, pal.Highlight with { W = 0.85f * a }, pal.Highlight with { W = 0.15f * a },
                        pal.Highlight with { W = 0.15f * a }, pal.Highlight with { W = 0.85f * a });
                    ChaosGate.Draw.Diamond(new Vector2(rMin.X + 9 * s, (rMin.Y + rMax.Y) / 2), 4.5f * s, pal.TrimBright);
                }
                else if (hovered)
                    ChaosGate.Draw.RectFilled(rMin, rMax, pal.Highlight with { W = 0.3f * a }, 3f * s);
                var label = Fit(opts[i], rMax.X - rMin.X - 30 * s);
                var ts = Ui.CalcTextSize(label);
                ChaosGate.Draw.Text(new Vector2(rMin.X + 22 * s, (rMin.Y + rMax.Y - ts.Y) / 2), current ? pal.Text : Vector4.Lerp(pal.Text, pal.TextDim, 0.35f), label, Font.Body, 16f * s);
                if (hovered && label != opts[i])
                    Ui.SetTooltip(opts[i]);
                if (clicked)
                    PickOption(i);
                y += RowH * s;
            }
            if (opts.Count == 0)
                ChaosGate.Draw.Text(new Vector2(pos.X + 22 * s, y + 6 * s), pal.TextDim, "...", Font.Body, 16f * s);
            // A scroll bar when there are more options than fit.
            if (opts.Count > SubRowsMax)
            {
                var top = hMax.Y + Pad * s;
                var h = SubRowsMax * RowH * s;
                var t0 = top + h * _subScroll / opts.Count;
                var t1 = top + h * Math.Min(opts.Count, _subScroll + SubRowsMax) / opts.Count;
                ChaosGate.Draw.RectFilled(new Vector2(max.X - 7 * s, top), new Vector2(max.X - 4 * s, top + h), pal.Track with { W = a }, 2f * s);
                ChaosGate.Draw.RectFilled(new Vector2(max.X - 7 * s, t0), new Vector2(max.X - 4 * s, t1), pal.TrimBright with { W = a }, 2f * s);
            }
            Ui.PopFont();

            var fy = max.Y - FooterH * s;
            ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = a }, 1f * s);
            Ui.PushStyleColor(StyleColor.Button, pal.Tab with { W = a });
            Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight with { W = a });
            Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright with { W = a });
            Ui.PushStyleColor(StyleColor.Text, pal.Text);
            Ui.PushFont(Font.Body, 14f * s);
            Ui.CursorScreenPos = new Vector2(pos.X + 8 * s, fy + 7 * s);
            if (Ui.Button("Back##sub", new Vector2(size.X - 16 * s, FooterH * s - 14 * s)))
                Press(_config.BackKey);
            Ui.PopFont();
            Ui.PopStyleColor(4);
            _hoverMenu |= Ui.IsWindowHovered();
        }
        Ui.End();
        Ui.PopStyleVar(2);
    }

    /// <summary>The text cut with "..." to fit the width, in the current font.</summary>
    private static string Fit(string text, float width)
    {
        if (Ui.CalcTextSize(text).X <= width)
            return text;
        for (var n = text.Length - 1; n > 1; n--)
        {
            var t = text[..n].TrimEnd() + "...";
            if (Ui.CalcTextSize(t).X <= width)
                return t;
        }
        return text;
    }

    private void DrawMenuBody(Vector2 pos, Vector2 size, float s, MenuColors.Palette pal, IReadOnlyList<int> entries, bool live, Vector2 stock)
    {
        var a = _config.Opacity;
        var max = pos + size;
        // Plate, edge and trim, like the game's menu art.
        ChaosGate.Draw.RectFilled(pos, max, pal.Plate with { W = pal.PlateAlpha * a }, 6f * s);
        ChaosGate.Draw.Rect(pos, max, pal.Edge with { W = a }, 6f * s, 2f * s);
        ChaosGate.Draw.Rect(pos + new Vector2(3, 3) * s, max - new Vector2(3, 3) * s, pal.Trim with { W = 0.55f * a }, 4f * s, 1f * s);

        // Header: drag it to move the menu.
        var hMax = pos + new Vector2(size.X, HeaderH * s);
        ChaosGate.Draw.Gradient(pos + new Vector2(3, 3) * s, hMax - new Vector2(3, 0),
            pal.Tab with { W = a }, pal.Edge with { W = a }, pal.Edge with { W = a }, pal.Tab with { W = a });
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, hMax.Y), new Vector2(max.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);
        ChaosGate.Draw.TextSpaced(pos + new Vector2(14, 7) * s, pal.TrimBright, live && _menu.GateFlag ? "MENU  \u00b7  FIELD" : "MENU", 2f * s, Font.Display, 18f * s);
        Ui.CursorScreenPos = pos;
        Ui.Dummy(new Vector2(size.X, HeaderH * s));
        var headerHovered = Ui.IsItemHovered();
        HeaderDrag(headerHovered, size, stock);
        if (headerHovered && !_dragging)
            Ui.SetTooltip("Drag to move the menu");

        // The game's own entries, in its order; the one its cursor is on lit.
        Ui.PushFont(Font.Body, 16f * s);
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
            var clicked = live && _menu.TopLevel && Ui.IsItemClicked();
            Ui.PopId();
            var current = live ? _menu.Cursor == i : i == 0;
            if (current)
            {
                ChaosGate.Draw.Gradient(rMin, rMax, pal.Highlight with { W = 0.85f * a }, pal.Highlight with { W = 0.15f * a },
                    pal.Highlight with { W = 0.15f * a }, pal.Highlight with { W = 0.85f * a });
                ChaosGate.Draw.Diamond(new Vector2(rMin.X + 9 * s, (rMin.Y + rMax.Y) / 2), 4.5f * s, pal.TrimBright);
            }
            else if (hovered && live)
                ChaosGate.Draw.RectFilled(rMin, rMax, pal.Highlight with { W = 0.3f * a }, 3f * s);
            var label = MenuHook.Label(id, live && _menu.GateFlag);
            var ts = Ui.CalcTextSize(label);
            ChaosGate.Draw.Text(new Vector2(rMin.X + 22 * s, (rMin.Y + rMax.Y - ts.Y) / 2), current ? pal.Text : Vector4.Lerp(pal.Text, pal.TextDim, 0.35f), label, Font.Body, 16f * s);
            if (clicked)
                Pick(i);
            y += RowH * s;
        }
        Ui.PopFont();

        // Footer: the suite's own buttons.
        var fy = max.Y - FooterH * s;
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = a }, 1f * s);
        var bw = (size.X - 16 * s - 6 * s) / 2;
        var bh = FooterH * s - 14 * s;
        Ui.PushStyleColor(StyleColor.Button, pal.Tab with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright with { W = a });
        Ui.PushStyleColor(StyleColor.Text, pal.Text);
        Ui.PushFont(Font.Body, 14f * s);
        Ui.CursorScreenPos = new Vector2(pos.X + 8 * s, fy + 7 * s);
        var picker = AppDomain.CurrentDomain.GetData(SkillBarToggle) as Action;
        Ui.BeginDisabled(picker == null);
        if (Ui.Button("Shortcuts##ui", new Vector2(bw, bh)))
            picker?.Invoke();
        Ui.EndDisabled();
        if (Ui.IsItemHovered())
            Ui.SetTooltip(picker == null ? "Needs Skill Bar 1.2.0 or later" : "Open Skill Bar's Shortcut Picker");
        Ui.SameLine(0, 6 * s);
        Ui.BeginDisabled(!live);
        if (Ui.Button("Close##ui", new Vector2(bw, bh)))
            Press(_config.BackKey);
        Ui.EndDisabled();
        Ui.PopFont();
        Ui.PopStyleColor(4);
    }

    private void HeaderDrag(bool hovered, Vector2 size, Vector2 stock)
    {
        var mouse = Ui.MousePos;
        var down = _ctx.Game.IsFocused && GetAsyncKeyState(0x01) < 0;
        var clicked = down && !_prevDown;
        _prevDown = down;
        if (!_dragging && hovered && clicked)
        {
            _dragging = true;
            _dragStartMouse = mouse;
            _dragStartPos = stock;
        }
        if (!_dragging)
            return;
        var disp = Ui.DisplaySize;
        var p = Vector2.Clamp(_dragStartPos + (mouse - _dragStartMouse), Vector2.Zero, Vector2.Max(Vector2.Zero, disp - size));
        _config.X = p.X / Math.Max(1f, disp.X);
        _config.Y = p.Y / Math.Max(1f, disp.Y);
        if (!down)
        {
            _dragging = false;
            Changed();
        }
    }

    // ---- The menu button ------------------------------------------------------------------------------------------

    private bool _btnPress, _btnDrag;
    private Vector2 _btnPressMouse, _btnPressOff;

    private void DrawMenuButton()
    {
        if (!_config.ShowMenuButton || !_hook.Hooked)
        {
            AppDomain.CurrentDomain.SetData(ButtonSelfPlaced, null);
            _btnPress = _btnDrag = false;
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
        {
            _btnPress = _btnDrag = false;
            return;
        }
        var pal = Scheme;
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
            | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        var clicked = false;
        if (Ui.Begin(ButtonWindow + "##UiSuite", flags))
        {
            Ui.PushStyleColor(StyleColor.Button, pal.Plate with { W = pal.PlateAlpha * _config.Opacity });
            Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Tab with { W = _config.Opacity });
            clicked = Ui.Button("##menubtn", size);
            Ui.PopStyleColor(2);
            var hovered = Ui.IsItemHovered();
            if (Ui.IsItemClicked())
            {
                _btnPress = true;
                _btnPressMouse = Ui.MousePos;
                _btnPressOff = stock;
            }
            var min = Ui.ItemRectMin;
            ChaosGate.Draw.Rect(min, min + size, pal.Trim with { W = 0.8f }, 3f, 1.2f);
            // Three bars: a menu.
            var ink = hovered ? pal.TrimBright : pal.Text;
            for (var k = 0; k < 3; k++)
            {
                var yy = min.Y + size.Y * (0.32f + 0.18f * k);
                ChaosGate.Draw.Line(new Vector2(min.X + size.X * 0.25f, yy), new Vector2(min.X + size.X * 0.75f, yy), ink, 2.2f * s);
            }
            if (hovered && !_btnDrag)
                Ui.SetTooltip("Menu (drag to move this button)");
        }
        Ui.End();
        Ui.PopStyleVar();

        var wasDrag = _btnDrag;
        if (_btnPress)
        {
            var mouse = Ui.MousePos;
            if (GetAsyncKeyState(0x01) < 0)
            {
                if (!_btnDrag && Vector2.Distance(mouse, _btnPressMouse) > 5)
                    _btnDrag = true;
                if (_btnDrag && disp.X > 0 && disp.Y > 0)
                {
                    var p = Vector2.Clamp(_btnPressOff + (mouse - _btnPressMouse), Vector2.Zero, disp - size);
                    _config.ButtonMoved = true;
                    _config.ButtonX = p.X / disp.X;
                    _config.ButtonY = p.Y / disp.Y;
                }
            }
            else
            {
                _btnPress = false;
                if (_btnDrag)
                {
                    _btnDrag = false;
                    Changed();
                }
            }
        }
        if (clicked && !wasDrag && !_btnDrag && !_ctx.Game.OverlayMenuOpen)
            Press(_config.MenuKey);
    }
}
