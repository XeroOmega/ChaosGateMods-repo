using System.Numerics;
using ChaosGate;

namespace UiMenu;

/// <summary>Member Address and the Card's sub-screens (Send Card, Edit Card, Card Requests). The game still runs its own
/// drawing of them every frame, but with its alpha at 0 and its texts captured (the same way as Status and Equipment),
/// and keeps everything else: its cursor, keys, prompts and every action. UI Menu draws the captured texts where the
/// game puts them, in its own window and colours. The list's rows can be clicked: UI Menu walks the game's cursor there
/// with its arrow keys, and a second click presses confirm. Pictures (other players' portraits) come in a later build.</summary>
internal sealed partial class Plugin
{
    private readonly List<ScreenHook.Text> _pageTexts = new();
    private int _pageClickRow = -1;
    private double _pageClickAt;

    /// <summary>A capture page UI Menu draws now: the game's drawing of it is hidden and captured.</summary>
    private bool CaptureOurs => _haveMenu && _menu.CapturePage && _config.ReplaceMenu && _config.ReplaceSocial
        && _screens.CanCapture && !(EditorMove(ScreenMove)?.Hidden ?? false);

    private static string PageHeading(int page, long popup) => (page, popup) switch
    {
        (10, _) => "MEMBER ADDRESS",
        (9, 0) => "SEND CARD",
        (9, 1) => "EDIT CARD",
        (9, 2) => "CARD REQUESTS",
        _ => "CARD",
    };

    /// <summary>Edit Card: a text box, no list; its keys are Enter (save) and Escape (leave), which don't type.</summary>
    private bool EditingCard => _menu.Page == 9 && _menu.Popup == 1;

    private const string PagesWindow = "Pages##UiMenu", PagesPanel = "UiSuite/" + PagesWindow;

    // Edit Card: keys go to the game's text box only once it was clicked (so walking or a hotkey pressed as the page
    // opens doesn't type into the card). Esc and Enter always go through. Set on the render thread, read on the window's.
    private long _cardGuardUntil;
    private bool _cardTyping;
    private bool CardGuard => Environment.TickCount64 < Volatile.Read(ref _cardGuardUntil);

    private void DrawCapturePage()
    {
        _screens.ReadCaptured(_pageTexts);
        var s = PageScale;
        var size = PageSize(s);
        var pos = ScreenStock(size);
        if (EditorMove(ScreenMove) is { } mv)
        {
            pos += new Vector2(mv.X, mv.Y);
            size *= mv.Scale;
            s *= mv.Scale;
        }
        var pal = Scheme;
        Look("pages");
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        if (Ui.Begin(PagesWindow, flags))
        {
            _drewMenuLastFrame = true;
            RegisterWindow(PagesPanel);
            _vhScreen = "Page " + PageHeading(_menu.Page, _menu.Popup);
            DrawCapturePageBody(pos, size, s, pal);
            _hoverMenu |= Ui.IsWindowHovered();
            DrawWindowFrame();
        }
        Ui.End();
        Ui.PopStyleVar(2);
    }

    /// <summary>The window fits the game's texts at about their own size (no bigger than the screens' window).</summary>
    private Vector2 PageSize(float s)
    {
        var full = ScreenSize();
        if (_pageTexts.Count == 0)
            return full;
        var w = _pageTexts.Max(t => t.X) - _pageTexts.Min(t => t.X) + 110f;
        var h = _pageTexts.Max(t => t.Y) - _pageTexts.Min(t => t.Y) + 17f;
        const float k = 1.25f;
        var size = new Vector2(Math.Max(w * k * s + 28 * s, 300 * s), h * k * s + (HeaderH + Pad + 8 + FooterH) * s);
        return Vector2.Min(size, full);
    }

    private void DrawCapturePageBody(Vector2 pos, Vector2 size, float s, MenuColors.Palette pal)
    {
        var a = _config.Opacity;
        var max = pos + size;
        ChaosGate.Draw.RectFilled(pos, max, pal.Plate with { W = pal.PlateAlpha * a }, 6f * s);
        DrawEdge(pos, max, s, pal, a);
        var hMax = pos + new Vector2(size.X, HeaderH * s);
        ChaosGate.Draw.Gradient(pos + new Vector2(3, 3) * s, hMax - new Vector2(3, 0),
            pal.Tab with { W = a }, pal.Edge with { W = a }, pal.Edge with { W = a }, pal.Tab with { W = a });
        ChaosGate.Draw.TextSpaced(pos + new Vector2(14, 7) * s, pal.TrimBright, PageHeading(_menu.Page, _menu.Popup), 2f * s, Font.Display, (18f * s) * _tk);
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, hMax.Y), new Vector2(max.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);

        var texts = _pageTexts;
        var fy = max.Y - FooterH * s;
        var top = hMax.Y + Pad * s;
        var left = pos.X + 14 * s;
        if (texts.Count > 0)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            var scales = new List<float>();
            foreach (var t in texts)
            {
                x0 = Math.Min(x0, t.X);
                y0 = Math.Min(y0, t.Y);
                x1 = Math.Max(x1, t.X);
                y1 = Math.Max(y1, t.Y);
                scales.Add(t.Scale);
            }
            scales.Sort();
            var median = scales[scales.Count / 2];
            // One scale for places and letters, so the game's layout keeps its proportions (as on Status).
            var w = size.X - 28 * s;
            var h = fy - top - 8 * s;
            var k = Math.Min(w / (x1 - x0 + 110f), h / (y1 - y0 + 17f));
            var fs = Math.Clamp(14f * k, 9f * s, 22f * s);

            // The list: hover lights a row, a click walks the game's cursor there, a second click confirms.
            var rows = EditingCard ? new List<ScreenHook.Text>() : PageRows.ListRows(texts);
            // Card pages: the player's own face, top right, as the game's card shows it.
            if (_menu.Page == 9 && _config.ShowPortrait && PortraitName() is { } face && _portraits.Get(face) is { } ptex)
            {
                var psize = 58f * s;
                var f0 = new Vector2(max.X - 14 * s - psize, top);
                ChaosGate.Draw.Image(ptex, f0, f0 + new Vector2(psize, psize), Vector2.Zero, new Vector2(0.68f, 0.68f), new Vector4(1, 1, 1, a));
                ChaosGate.Draw.Rect(f0, f0 + new Vector2(psize, psize), pal.TrimBright with { W = a }, psize / 2, 1.5f * s);
            }
            if (EditingCard)
            {
                // The text area: a click lets the keyboard into the game's text box.
                var e0 = new Vector2(left - 6 * s, top - 3 * s);
                var e1 = new Vector2(max.X - 14 * s, fy - 6 * s);
                Ui.CursorScreenPos = e0;
                Ui.Dummy(e1 - e0);
                var typeClicked = Ui.IsItemClicked();
                Clickable("Text", "Card text", e0, e1, PagesPanel, typeClicked, () => _cardTyping = true);
                ChaosGate.Draw.Rect(e0, e1, (_cardTyping ? pal.TrimBright : pal.Line) with { W = a }, 3f * s, (_cardTyping ? 1.5f : 1f) * s);
            }
            // Where the game's cursor is among the rows: its highlight when it shows one, else its cursor number.
            var lit = PageRows.LitRow(rows);
            var offset = lit >= 0 ? _menu.PopupCursor - lit : 0;
            // Member Address: a row is its name only (its other columns are other members' details, not buttons).
            var namesOnly = _menu.Page == 10;
            if (namesOnly)
                Ui.PushFont(Font.Body, fs * _tk);
            for (var i = 0; i < rows.Count; i++)
            {
                var t = rows[i];
                var p0 = new Vector2(left + (t.X - x0) * k - 6 * s, top + (t.Y - y0) * k - 3 * s);
                var p1 = new Vector2(max.X - 14 * s, p0.Y + fs + 6 * s);
                if (namesOnly)
                    p1.X = Math.Min(p1.X, p0.X + Math.Max(Ui.CalcTextSize(t.Value).X, 60 * s) + 16 * s);
                Ui.CursorScreenPos = p0;
                Ui.PushId("pr" + i);
                Ui.Dummy(p1 - p0);
                var hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                if (i + offset == _menu.PopupCursor)
                {
                    ChaosGate.Draw.Gradient(p0, p1, pal.Highlight with { W = 0.85f * a }, pal.Highlight with { W = 0.15f * a },
                        pal.Highlight with { W = 0.15f * a }, pal.Highlight with { W = 0.85f * a });
                    ChaosGate.Draw.Rect(p0, p1, pal.TrimBright with { W = a }, 3f * s, 1.5f * s);
                }
                else if (hovered)
                    ChaosGate.Draw.RectFilled(p0, p1, pal.Highlight with { W = 0.3f * a }, 3f * s);
                var rowIdx = i + offset;
                Clickable($"Row{i}", t.Value, p0, p1, PagesPanel, clicked, () => ClickPageRow(rowIdx));
            }
            if (namesOnly)
                Ui.PopFont();
            foreach (var t in texts)
            {
                var big = median > 0 && t.Scale > median * 1.15f;
                var p = new Vector2(left + (t.X - x0) * k, top + (t.Y - y0) * k);
                ChaosGate.Draw.Text(p, TextColour(t.Colour, pal), t.Value, Font.Body, (big ? fs * 1.2f : fs) * _tk);
            }
        }
        else
            ChaosGate.Draw.Text(new Vector2(left, top), pal.TextDim, "...", Font.Body, (15f * s) * _tk);

        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = a }, 1f * s);
        Ui.PushStyleColor(StyleColor.Button, pal.Tab with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright with { W = a });
        Ui.PushStyleColor(StyleColor.Text, pal.Text);
        Ui.PushFont(Font.Body, (14f * s) * _tk);
        var bw = 120 * s;
        Ui.CursorScreenPos = new Vector2(max.X - 8 * s - bw, fy + 7 * s);
        var bsize = new Vector2(bw, FooterH * s - 14 * s);
        var backMin = Ui.CursorScreenPos;
        var editing = EditingCard;
        // Escape leaves the text box (the back key may be a letter, which would type).
        Clickable("Back", "Back", backMin, backMin + bsize, PagesPanel, Ui.Button("Back##page", bsize),
            editing ? () => PressInText(0x1B) : () => Press(_config.BackKey));
        if (editing)
        {
            Ui.CursorScreenPos = new Vector2(max.X - 16 * s - 2 * bw, fy + 7 * s);
            var saveMin = Ui.CursorScreenPos;
            // Enter: the game's confirm saves the description.
            Clickable("Save", "Save", saveMin, saveMin + bsize, PagesPanel, Ui.Button("Save##page", bsize), () => PressInText(0x0D));
        }
        Ui.PopFont();
        Ui.PopStyleColor(4);
        ChaosGate.Draw.Text(new Vector2(pos.X + 14 * s, fy + 12 * s), pal.TextDim,
            editing ? (_cardTyping ? "Typing into the card." : "Click the text to type.") : "The game's keys work as always.", Font.Body, (13f * s) * _tk);
    }

    /// <summary>A click on a row: the game's cursor walks there with its arrow keys; a second click on it soon after (or
    /// a click on the row it's already on, twice) presses confirm.</summary>
    private void ClickPageRow(int index)
    {
        var now = _ctx.Game.Time;
        var twice = _pageClickRow == index && now - _pageClickAt < 0.4;
        _pageClickRow = index;
        _pageClickAt = now;
        if (_step != Step.None || !_haveMenu || !_menu.CapturePage)
            return;
        var (page, popup) = (_menu.Page, _menu.Popup);
        if (_menu.PopupCursor != index)
        {
            StartWalk(new Walk(() => _menu.PopupCursor, () => _haveMenu && _menu.Page == page && _menu.Popup == popup,
                d => d > 0 ? VkDown : VkUp, index, twice ? () => ConfirmPageRow(index) : null), now);
            return;
        }
        if (twice)
            ConfirmPageRow(index);
    }

    /// <summary>A key press that goes through while the game's text box is open (Enter or Escape only).</summary>
    private void PressInText(int vk)
    {
        if (_step != Step.None)
            return;
        _wantCursor = -1;
        _real = false;
        _key = vk;
        _keyInText = true;
        _step = Step.Down;
        _stepAt = _ctx.Game.Time;
    }

    private void ConfirmPageRow(int index)
    {
        if (_step != Step.None)
            return;
        _wantCursor = index;
        _cursorReady = () => _haveMenu && _menu.PopupCursor == index;
        _real = false;
        _confirmAfterMouseUp = true;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }
}
