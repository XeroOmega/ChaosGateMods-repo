using System.Numerics;
using ChaosGate;

namespace SkillBar;

internal sealed partial class Plugin
{
    internal static readonly string[] LayoutNames = { "Row", "Column", "Cross (like the game)", "Two by two" };
    internal static readonly string[] GlyphNames = { "Xbox (A B X Y)", "PlayStation (shapes)", "Plain letters", "Keyboard keys" };

    // The game's button positions: 0 right, 1 top, 2 left, 3 bottom.
    private static readonly string[] XboxLetters = { "B", "Y", "X", "A" };
    private static readonly Vector4[] XboxColors =
    {
        new(0.89f, 0.28f, 0.24f, 1f), new(0.96f, 0.77f, 0.20f, 1f), new(0.24f, 0.56f, 0.89f, 1f), new(0.42f, 0.76f, 0.29f, 1f),
    };
    private static readonly Vector4[] PsColors =
    {
        new(0.93f, 0.36f, 0.38f, 1f), new(0.27f, 0.80f, 0.62f, 1f), new(0.88f, 0.52f, 0.78f, 1f), new(0.42f, 0.62f, 0.95f, 1f),
    };
    // The shoulder each row belongs to: the game's shoulder 0..3 shows glyph 4, 6, 5, 7.
    private static readonly string[] XboxShoulders = { "LB", "RB", "LT", "RT" };
    private static readonly string[] PsShoulders = { "L1", "R1", "L2", "R2" };

    private static readonly Vector2[] CrossCells = { new(2, 1), new(1, 0), new(0, 1), new(1, 2) };

    // The game's default keyboard keys (Xero, 2026-12-19): Circle X, Triangle M, Square F, Cross Z; L1 Q, R1 E, L2 1, R2 2.
    // Shown until the bar has learned or been told the player's own keys.
    internal static readonly string[] DefaultFaceKeys = { "X", "M", "F", "Z" };
    internal static readonly string[] DefaultShoulderKeys = { "Q", "E", "1", "2" };

    private string ShoulderName(int combo)
    {
        combo = Math.Clamp(combo, 0, 3);
        if (KeyboardGlyphs)
            return _config.ShoulderKeys[combo].Length > 0 ? _config.ShoulderKeys[combo] : DefaultShoulderKeys[combo];
        return (_config.Glyphs == 1 ? PsShoulders : XboxShoulders)[combo];
    }

    internal string ButtonName(int button)
    {
        if (KeyboardGlyphs)
            return _config.FaceKeys[button].Length > 0 ? _config.FaceKeys[button] : DefaultFaceKeys[button];
        return _config.Glyphs == 1 ? new[] { "Circle", "Triangle", "Square", "Cross" }[button] : XboxLetters[button];
    }

    private (Vector2 Pos, Vector2 Size) Picture()
    {
        var crt = _ctx.Game.Crt;
        if (crt.Available && crt.PictureSize.X > 0 && crt.PictureSize.Y > 0)
            return (crt.PicturePos, crt.PictureSize);
        return (Vector2.Zero, Ui.DisplaySize);
    }

    // Sizes at scale 1, in pixels.
    private float SlotH => 46f;
    private float HeaderH => _config.ShowHeader ? 20f : 0f;

    private int Rows => _config.AllShoulders && _config.Layout != 2 ? 4 : 1;

    /// <summary>The bar's size at scale 1.</summary>
    private Vector2 BaseSize()
    {
        var w = _config.SlotWidth;
        var g = _config.Gap;
        Vector2 group = _config.Layout switch
        {
            1 => new Vector2(w, SlotH * 4 + g * 3),
            2 => new Vector2(w * 3 + g * 2, SlotH * 3 + g * 2),
            3 => new Vector2(w * 2 + g, SlotH * 2 + g),
            _ => new Vector2(w * 4 + g * 3, SlotH),
        };
        var rows = Rows;
        if (rows > 1)
        {
            if (_config.Layout == 1)
                group.X = group.X * rows + g * 2 * (rows - 1);
            else
                group.Y = group.Y * rows + g * 2 * (rows - 1);
        }
        return group + new Vector2(0, HeaderH);
    }

    // Where the bar sits before any HUD Layout Editor move.
    private (Vector2 Pos, Vector2 Size) Stock()
    {
        var size = BaseSize() * _config.Scale;
        var disp = Ui.DisplaySize;
        Vector2 pos;
        if (_config.X >= 0 && _config.Y >= 0 && disp.X > 0 && disp.Y > 0)
            pos = new Vector2(_config.X * disp.X, _config.Y * disp.Y);
        else
        {
            // Bottom right of the game's picture, where the game draws its prompt.
            var (pp, ps) = Picture();
            var margin = new Vector2(ps.X * 0.025f, ps.Y * 0.04f);
            pos = pp + ps - size - margin;
        }
        if (disp.X > 0 && disp.Y > 0)
            pos = Vector2.Clamp(pos, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - Vector2.Min(size, disp)));
        return (pos, size);
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    private bool _dragging, _prevDown;
    private Vector2 _dragStartMouse, _dragStartPos;

    private int _frame;

    public void Draw()
    {
        _frame++;
        // Window Control picked the game's own prompt (or another mod's): no bar, picker or button.
        if (!_may)
        {
            _barShown = false;
            _pickerOpen = false;   // so it no longer holds the game's keys
            return;
        }
        DrawPicker();
        DrawBarWindow();
        DrawPickerButton();
    }

    // Where the bar was drawn this frame (or would be, when it is hidden), and whether it was drawn.
    private Vector2 _barPos, _barSize;
    private bool _barShown;

    private bool _piecesOut;

    private void DrawBarWindow()
    {
        if (_config.BreakApart)
        {
            DrawPieces();
            return;
        }
        if (_piecesOut)
        {
            _piecesOut = false;
            for (var b = 0; b < 4; b++)
                AppDomain.CurrentDomain.SetData("HudEditor.SelfPlaced:" + PieceKey(b), null);
        }
        var (stockPos, stockSize) = Stock();
        _barPos = stockPos;
        _barSize = stockSize;
        _barShown = false;
        // Tell the HUD Layout Editor where the bar is, so it can move and size it (it sends the move back).
        AppDomain.CurrentDomain.SetData(SelfPlacedKey, new[] { stockPos.X, stockPos.Y, stockSize.X, stockSize.Y });

        var preview = _config.MoveOnScreen || (_ctx.Game.OverlayMenuOpen && _haveSnap);
        if (!_config.ShowBar || (!PromptActive && !preview) || !_hooks.Hooked && !_config.MoveOnScreen)
        {
            _dragging = false;
            return;
        }
        float offX = 0, offY = 0, editorScale = 1;
        if (AppDomain.CurrentDomain.GetData(MoveKey) is float[] { Length: 4 } mv && mv.All(float.IsFinite))
        {
            if (mv[3] != 0)
                return;
            (offX, offY, editorScale) = (mv[0], mv[1], Math.Clamp(mv[2], 0.25f, 4f));
        }
        var pos = stockPos + new Vector2(offX, offY);
        var scale = _config.Scale * editorScale;
        var size = stockSize * editorScale;
        _barPos = pos;
        _barSize = size;
        _barShown = true;

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
            | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse | WindowFlags.NoBringToFrontOnFocus;
        if (!_config.MoveOnScreen)
            flags |= WindowFlags.NoInputs;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        if (Ui.Begin(WindowName, flags | UiSuite.ModuleContext.Pass(WindowName)))
        {
            if (_config.MoveOnScreen)
                XeroMods.XeroInput.Window(PanelKey, Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);
            DrawBar(pos, scale);
            if (_config.MoveOnScreen && !ModuleContext.LockedInEditor(PanelKey))
                DragToMove(pos, size, stockPos, -1);
        }
        Ui.End();
        Ui.PopStyleVar();
    }

    // ---- Broken apart: one window per face button ------------------------------------------------------------------

    private int PieceRows => _config.AllShoulders ? 4 : 1;

    /// <summary>Button <paramref name="b"/>'s slot in the bar (the bar's layout and order), from below its header.</summary>
    private Vector2 CellOf(int b, float w, float h, float g)
    {
        var k = Math.Max(0, Array.IndexOf(_config.Order, b));
        Vector2 cell = _config.Layout switch
        {
            1 => new Vector2(0, k),
            2 => CrossCells[b],
            3 => new Vector2(k % 2, k / 2),
            _ => new Vector2(k, 0),
        };
        return new Vector2(cell.X * (w + g), cell.Y * (h + g));
    }

    /// <summary>Button <paramref name="b"/>'s own place before any HUD Layout Editor move: where it was dragged, else its
    /// place in the bar.</summary>
    private Vector2 PieceStock(int b, Vector2 size)
    {
        var disp = Ui.DisplaySize;
        Vector2 pos;
        if (_config.PieceX[b] >= 0 && _config.PieceY[b] >= 0 && disp.X > 0 && disp.Y > 0)
            pos = new Vector2(_config.PieceX[b] * disp.X, _config.PieceY[b] * disp.Y);
        else
        {
            var s = _config.Scale;
            pos = Stock().Pos + new Vector2(0, HeaderH * s) + CellOf(b, _config.SlotWidth * s, SlotH * s, _config.Gap * s);
        }
        return disp.X > 0 && disp.Y > 0 ? Vector2.Clamp(pos, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - Vector2.Min(size, disp))) : pos;
    }

    private void DrawPieces()
    {
        // The bar itself isn't drawn: the HUD Layout Editor shows the four buttons' boxes instead of its.
        AppDomain.CurrentDomain.SetData(SelfPlacedKey, null);
        _piecesOut = true;
        var s0 = _config.Scale;
        var size0 = new Vector2(_config.SlotWidth, SlotH * PieceRows + _config.Gap * (PieceRows - 1)) * s0;
        var preview = _config.MoveOnScreen || (_ctx.Game.OverlayMenuOpen && _haveSnap);
        var show = _config.ShowBar && (PromptActive || preview) && (_hooks.Hooked || _config.MoveOnScreen);
        Vector2 lo = new(float.MaxValue), hi = new(float.MinValue);
        Vector2 slo = new(float.MaxValue), shi = new(float.MinValue);
        var any = false;
        for (var b = 0; b < 4; b++)
        {
            var key = PieceKey(b);
            var stock = PieceStock(b, size0);
            AppDomain.CurrentDomain.SetData("HudEditor.SelfPlaced:" + key, new[] { stock.X, stock.Y, size0.X, size0.Y });
            slo = Vector2.Min(slo, stock);
            shi = Vector2.Max(shi, stock + size0);
            if (!show)
                continue;
            float offX = 0, offY = 0, editorScale = 1;
            if (AppDomain.CurrentDomain.GetData("HudEditor.Move:" + key) is float[] { Length: 4 } mv && mv.All(float.IsFinite))
            {
                if (mv[3] != 0)
                    continue;
                (offX, offY, editorScale) = (mv[0], mv[1], Math.Clamp(mv[2], 0.25f, 4f));
            }
            var pos = stock + new Vector2(offX, offY);
            var size = size0 * editorScale;
            any = true;
            lo = Vector2.Min(lo, pos);
            hi = Vector2.Max(hi, pos + size);
            var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
                | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse | WindowFlags.NoBringToFrontOnFocus;
            if (!_config.MoveOnScreen)
                flags |= WindowFlags.NoInputs;
            Ui.SetNextWindowPos(pos, Cond.Always);
            Ui.SetNextWindowSize(size, Cond.Always);
            Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
            if (Ui.Begin(PieceNames[b], flags | UiSuite.ModuleContext.Pass(PieceNames[b])))
            {
                if (_config.MoveOnScreen)
                    XeroMods.XeroInput.Window(key, Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);
                DrawPiece(pos, s0 * editorScale, b);
                if (_config.MoveOnScreen && !ModuleContext.LockedInEditor(key))
                    DragToMove(pos, size, stock, b);
            }
            Ui.End();
            Ui.PopStyleVar();
        }
        // The picker's button sits by the buttons' top-right corner, as by the bar's.
        (_barPos, _barSize) = any ? (lo, hi - lo) : (slo, shi - slo);
        _barShown = any;
        if (!show)
            _dragging = false;
    }

    /// <summary>One button's slot (with every shoulder button's, stacked, when those are shown; the lit one is the
    /// game's now).</summary>
    private void DrawPiece(Vector2 origin, float s, int button)
    {
        var alpha = _config.Opacity;
        var w = _config.SlotWidth * s;
        var h = SlotH * s;
        var g = _config.Gap * s;
        var current = _haveSnap ? _snap.Combo : 0;
        SuiteText.PushFont(Font.Body, (15f * s) * TextK);
        var rows = PieceRows;
        for (var r = 0; r < rows; r++)
        {
            var combo = rows == 1 ? current : r;
            var lit = combo == current;
            var min = origin + new Vector2(0, r * (h + g));
            var view = _haveSnap ? _views[combo, button] : default;
            var pressed = lit && _haveSnap && _snap.Press[GameHooks.SlotOf(button, _swap)] > 0;
            var slotIdx = _haveSnap ? GameHooks.Index(_snap.Set, _snap.Page, combo, GameHooks.SlotOf(button, _swap)) : -1;
            DrawSlot(min, new Vector2(w, h), s, button, view, alpha * (lit ? 1f : 0.55f), pressed, rows > 1 ? ShoulderName(combo) : null, slotIdx);
        }
        SuiteText.PopFont();
    }

    // What is being dragged on screen: -1 the bar, 0..3 a broken-apart button.
    private int _dragWhich = -1;

    private void DragToMove(Vector2 pos, Vector2 size, Vector2 stockPos, int which)
    {
        var mouse = Ui.MousePos;
        var accent = Colors.Accent;
        ChaosGate.Draw.Rect(pos - new Vector2(2, 2), pos + size + new Vector2(2, 2), accent with { W = 0.9f }, 3f, 1.5f);
        var hovered = Ui.IsWindowHovered();
        var down = _ctx.Game.IsFocused && GetAsyncKeyState(0x01) < 0;
        // One press per frame: the first window drawn that frame reads it (the buttons share it).
        if (_pressFrame != _frame)
        {
            _pressFrame = _frame;
            _pressClicked = down && !_prevDown;
            _prevDown = down;
        }
        var clicked = _pressClicked;
        if (!_dragging && hovered && clicked)
        {
            _dragging = true;
            _dragWhich = which;
            _dragStartMouse = mouse;
            _dragStartPos = stockPos;
        }
        if (_dragging && _dragWhich == which)
        {
            var disp = Ui.DisplaySize;
            var p = Vector2.Clamp(_dragStartPos + (mouse - _dragStartMouse), Vector2.Zero, Vector2.Max(Vector2.Zero, disp - size));
            var fx = p.X / Math.Max(1f, disp.X);
            var fy = p.Y / Math.Max(1f, disp.Y);
            if (which < 0)
                (_config.X, _config.Y) = (fx, fy);
            else
                (_config.PieceX[which], _config.PieceY[which]) = (fx, fy);
            if (!down)
            {
                _dragging = false;
                Changed();
            }
        }
    }

    private int _pressFrame = -1;
    private bool _pressClicked;

    private void DrawBar(Vector2 origin, float s)
    {
        var alpha = _config.Opacity;
        var w = _config.SlotWidth * s;
        var h = SlotH * s;
        var g = _config.Gap * s;
        var current = _haveSnap ? _snap.Combo : 0;
        SuiteText.PushFont(Font.Body, (15f * s) * TextK);
        if (_config.ShowHeader)
            DrawHeader(origin, s, alpha);
        var top = origin + new Vector2(0, HeaderH * s);

        var rows = Rows;
        for (var r = 0; r < rows; r++)
        {
            var combo = rows == 1 ? current : r;
            var lit = combo == current;
            Vector2 groupOrigin;
            Vector2 groupSize = _config.Layout switch
            {
                1 => new Vector2(w, h * 4 + g * 3),
                2 => new Vector2(w * 3 + g * 2, h * 3 + g * 2),
                3 => new Vector2(w * 2 + g, h * 2 + g),
                _ => new Vector2(w * 4 + g * 3, h),
            };
            groupOrigin = _config.Layout == 1
                ? top + new Vector2(r * (groupSize.X + g * 2), 0)
                : top + new Vector2(0, r * (groupSize.Y + g * 2));
            var rowAlpha = alpha * (lit ? 1f : 0.55f);
            for (var k = 0; k < 4; k++)
            {
                var button = _config.Layout == 2 ? k : _config.Order[k];
                Vector2 cell = _config.Layout switch
                {
                    1 => new Vector2(0, k),
                    2 => CrossCells[button],
                    3 => new Vector2(k % 2, k / 2),
                    _ => new Vector2(k, 0),
                };
                var min = groupOrigin + new Vector2(cell.X * (w + g), cell.Y * (h + g));
                var view = _haveSnap ? _views[combo, button] : default;
                var pressed = lit && _haveSnap && _snap.Press[GameHooks.SlotOf(button, _swap)] > 0;
                var slotIdx = _haveSnap ? GameHooks.Index(_snap.Set, _snap.Page, combo, GameHooks.SlotOf(button, _swap)) : -1;
                DrawSlot(min, new Vector2(w, h), s, button, view, rowAlpha, pressed, rows > 1 && k == 0 ? ShoulderName(combo) : null, slotIdx);
            }
        }
        SuiteText.PopFont();
    }

    private void DrawHeader(Vector2 origin, float s, float alpha)
    {
        if (!_haveSnap)
            return;
        SuiteText.PushFont(Font.Body, (13f * s) * TextK);
        var parts = new List<string> { $"Set {_snap.Set + 1}" };
        if (Rows == 1)
            parts.Add(ShoulderName(_snap.Combo));
        if (_snap.Page == 1)
            parts.Add("Page 2");
        var text = string.Join("  \u00b7  ", parts);
        var color = Scheme.Trim with { W = 0.9f * alpha };
        Shadowed(origin + new Vector2(4 * s, 2 * s), color, text, alpha);
        SuiteText.PopFont();
    }

    private void Shadowed(Vector2 at, Vector4 color, string text, float alpha)
    {
        if (_config.TextShadow)
            SuiteText.Plain(at + new Vector2(1, 1), new Vector4(0, 0, 0, 0.8f * alpha), text);
        SuiteText.Plain(at, color, text);
    }

    /// <summary>The skill bar's text size (UI Suite's window looks).</summary>
    private static float TextK => UiSuite.WindowLooks.Text("skillbar");

    /// <summary>A slot's border (its own, else the bar's) and its size.</summary>
    private (int Frame, float Scale) SlotLookOf(int slotIdx)
    {
        if (slotIdx >= 0 && _config.SlotLooks.TryGetValue(slotIdx.ToString(), out var l) && l != null)
            return (l.Frame == -2 ? _config.Frame : l.Frame, float.IsFinite(l.Scale) ? Math.Clamp(l.Scale, 0.5f, 1.6f) : 1f);
        return (_config.Frame, 1f);
    }

    private void DrawSlot(Vector2 min, Vector2 size, float s, int button, SlotView v, float alpha, bool pressed, string? tag, int slotIdx = -1)
    {
        DrawSlotBody(min, size, s, button, v, alpha, pressed, tag, slotIdx);
        // A Selectable slot (the game's Targeting Mode, kept per slot) gets a flag at its top right; Active has none.
        if (v.Kind is 4 or 5)
        {
            var h = MathF.Max(8f, size.Y * 0.38f);
            DrawSelectableFlag(new Vector2(min.X + size.X - h * 0.75f - 3 * s, min.Y + 2 * s), h, alpha);
        }
    }

    private void DrawSlotBody(Vector2 min, Vector2 size, float s, int button, SlotView v, float alpha, bool pressed, string? tag, int slotIdx)
    {
        var empty = v.Kind == 0;
        if (empty && _config.HideEmpty && !_config.MoveOnScreen)
            return;
        var (frame, scale) = SlotLookOf(slotIdx);
        if (frame >= 0 && frame < SlotFrame.All.Length && _frames.Get(frame) is { } frameTex)
        {
            // The slot's own border size: the border and what it holds grow or shrink about the slot's middle.
            var fsize = size * scale;
            DrawFramedSlot(min + (size - fsize) * 0.5f, fsize, s, button, v, alpha, pressed, tag, SlotFrame.All[frame], frameTex);
            return;
        }
        var max = min + size;
        var round = 6f * s;
        var dim = !empty && !v.Usable;
        // Panel.
        var sc = Scheme;
        var classic = _config.ColourStyle == 1;
        var bg = sc.Plate with { W = sc.PlateAlpha * alpha };
        var edge = pressed ? (classic ? new Vector4(1f, 1f, 1f, 0.95f * alpha) : sc.TrimBright with { W = 0.95f * alpha })
            : sc.Line with { W = (classic ? (empty ? 0.25f : 0.45f) : (empty ? 0.35f : 0.8f)) * alpha };
        ChaosGate.Draw.RectFilled(min, max, bg, round);
        if (!empty)
            ChaosGate.Draw.Gradient(min + new Vector2(round * 0.5f, 0), new Vector2(max.X - round * 0.5f, min.Y + size.Y * 0.5f),
                new Vector4(1, 1, 1, 0.06f * alpha), new Vector4(1, 1, 1, 0.06f * alpha), new Vector4(1, 1, 1, 0), new Vector4(1, 1, 1, 0));
        ChaosGate.Draw.Rect(min, max, edge, round, pressed ? 2f * s : 1f * s);

        // Button glyph.
        var r = size.Y * 0.30f;
        var c = new Vector2(min.X + size.Y * 0.5f, min.Y + size.Y * 0.5f);
        DrawGlyph(c, r, button, alpha * (dim ? 0.55f : 1f));
        if (tag != null)
        {
            SuiteText.PushFont(Font.Body, (10f * s) * TextK);
            var ts = SuiteText.Calc(tag);
            ChaosGate.Draw.RectFilled(min + new Vector2(2 * s, 2 * s), min + new Vector2(2 * s, 2 * s) + ts + new Vector2(4 * s, 0),
                new Vector4(0, 0, 0, 0.6f * alpha), 2f * s);
            SuiteText.Plain(min + new Vector2(4 * s, 2 * s), new Vector4(0.9f, 0.9f, 0.95f, alpha), tag);
            SuiteText.PopFont();
        }

        // Name and cost.
        var textMin = new Vector2(min.X + size.Y, min.Y);
        var textW = max.X - textMin.X - 6 * s;
        var nameColor = empty ? sc.TextDim with { W = 0.45f * alpha }
            : dim ? new Vector4(0.78f, 0.45f, 0.45f, 0.85f * alpha)
            : sc.Text with { W = alpha };
        string? badge = null;
        if (!empty && _config.ShowCost)
            badge = v.Cost > 0 ? $"{v.Cost} SP" : v.Count > 0 ? $"x{v.Count}" : null;
        var name = empty ? "\u2014" : v.Name;
        var lineH = SuiteText.Calc("Ag").Y;
        if (badge != null)
        {
            SuiteText.PushFont(Font.Body, (11.5f * s) * TextK);
            var bs = SuiteText.Calc(badge);
            var bMin = new Vector2(max.X - bs.X - 9 * s, min.Y + 4 * s);
            var bMax = bMin + bs + new Vector2(6 * s, 1 * s);
            var bCol = v.Cost > 0
                ? (dim ? new Vector4(0.55f, 0.22f, 0.22f, 0.9f * alpha) : sc.Highlight with { W = 0.9f * alpha })
                : sc.Tab with { W = 0.9f * alpha };
            ChaosGate.Draw.RectFilled(bMin, bMax, bCol, 3f * s);
            SuiteText.Plain(bMin + new Vector2(3 * s, 0), new Vector4(1, 1, 1, alpha), badge);
            SuiteText.PopFont();
        }
        var (nameSize, lines) = FitName(name, textW, size.Y * (badge != null ? 0.8f : 0.92f));
        SuiteText.PushFont(Font.Body, nameSize);
        lineH = nameSize;
        var blockH = lines.Count * lineH;
        var y = min.Y + (size.Y - blockH) * 0.5f + (badge != null && lines.Count > 1 ? 3 * s : 0);
        foreach (var line in lines)
        {
            Shadowed(new Vector2(textMin.X, y), nameColor, line, alpha);
            y += lineH;
        }
        SuiteText.PopFont();
    }

    private void DrawGlyph(Vector2 c, float r, int button, float alpha)
    {
        if (KeyboardGlyphs)
        {
            DrawKeycap(c, r, _config.FaceKeys[button].Length > 0 ? _config.FaceKeys[button] : DefaultFaceKeys[button], alpha);
            return;
        }
        switch (_config.Glyphs)
        {
            case 1:
            {
                var col = PsColors[button] with { W = alpha };
                ChaosGate.Draw.Hexagon(c, r * 1.08f, new Vector4(0.02f, 0.02f, 0.03f, 0.85f * alpha));
                var t = Math.Max(1.5f, r * 0.16f);
                var k = r * 0.48f;
                switch (button)
                {
                    case 0:
                        Circle(c, k, col, t);
                        break;
                    case 1:
                        Span<Vector2> tri = stackalloc Vector2[3]
                        {
                            c + new Vector2(0, -k * 1.05f), c + new Vector2(k, k * 0.75f), c + new Vector2(-k, k * 0.75f),
                        };
                        ChaosGate.Draw.Polyline(tri, col, t, true);
                        break;
                    case 2:
                        ChaosGate.Draw.Rect(c - new Vector2(k * 0.85f), c + new Vector2(k * 0.85f), col, 0, t);
                        break;
                    default:
                        ChaosGate.Draw.Line(c + new Vector2(-k, -k), c + new Vector2(k, k), col, t);
                        ChaosGate.Draw.Line(c + new Vector2(-k, k), c + new Vector2(k, -k), col, t);
                        break;
                }
                break;
            }
            default:
            {
                var plain = _config.Glyphs == 2;
                var fill = plain ? new Vector4(0.82f, 0.84f, 0.90f, alpha) : XboxColors[button] with { W = alpha };
                Disc(c, r, new Vector4(0, 0, 0, 0.5f * alpha), 1.12f);
                Disc(c, r, fill, 1f);
                SuiteText.PushFont(Font.Body, (r * 1.25f) * TextK);
                var letter = XboxLetters[button];
                var ls = SuiteText.Calc(letter);
                var ink = plain ? new Vector4(0.08f, 0.09f, 0.12f, alpha) : new Vector4(1, 1, 1, alpha);
                SuiteText.Plain(c - ls * 0.5f + new Vector2(0.5f, 0), ink, letter);
                SuiteText.PopFont();
                break;
            }
        }
    }

    // A key cap: a rounded square (wider for long names) in the menu colours with the key's name.
    private void DrawKeycap(Vector2 c, float r, string label, float alpha)
    {
        var sc = Scheme;
        SuiteText.PushFont(Font.Body, (r * (label.Length <= 2 ? 1.05f : label.Length <= 4 ? 0.8f : 0.62f)) * TextK);
        var ts = SuiteText.Calc(label);
        var half = new Vector2(MathF.Max(r * 0.95f, ts.X * 0.5f + r * 0.3f), r * 0.95f);
        ChaosGate.Draw.RectFilled(c - half + new Vector2(0, r * 0.12f), c + half + new Vector2(0, r * 0.12f), new Vector4(0, 0, 0, 0.55f * alpha), r * 0.3f);
        ChaosGate.Draw.RectFilled(c - half, c + half, Vector4.Lerp(sc.Tab, sc.Text, 0.12f) with { W = 0.95f * alpha }, r * 0.3f);
        ChaosGate.Draw.Rect(c - half, c + half, sc.Line with { W = 0.9f * alpha }, r * 0.3f, MathF.Max(1f, r * 0.08f));
        SuiteText.Plain(c - ts * 0.5f, sc.Text with { W = alpha }, label);
        SuiteText.PopFont();
    }

    private static void Disc(Vector2 c, float r, Vector4 color, float grow)
    {
        Span<Vector2> p = stackalloc Vector2[24];
        for (var i = 0; i < p.Length; i++)
        {
            var a = i * MathF.Tau / p.Length;
            p[i] = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r * grow;
        }
        ChaosGate.Draw.Polygon(p, color);
    }

    private static void Circle(Vector2 c, float r, Vector4 color, float thickness)
    {
        Span<Vector2> p = stackalloc Vector2[24];
        for (var i = 0; i < p.Length; i++)
        {
            var a = i * MathF.Tau / p.Length;
            p[i] = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
        }
        ChaosGate.Draw.Polyline(p, color, thickness, true);
    }

    // Word wrap into at most maxLines lines; the last one ends in "..." when cut.
    private static List<string> Wrap(string text, float width, int maxLines)
    {
        var lines = new List<string>();
        if (SuiteText.Calc(text).X <= width || maxLines <= 1)
        {
            lines.Add(Fit(text, width));
            return lines;
        }
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var cur = "";
        var i = 0;
        for (; i < words.Length; i++)
        {
            var next = cur.Length == 0 ? words[i] : cur + " " + words[i];
            if (SuiteText.Calc(next).X <= width || cur.Length == 0)
                cur = next;
            else
            {
                lines.Add(Fit(cur, width));
                cur = words[i];
                if (lines.Count == maxLines - 1)
                {
                    cur = string.Join(' ', words[i..]);
                    i = words.Length;
                    break;
                }
            }
        }
        lines.Add(Fit(cur, width));
        return lines;
    }

    private static string Fit(string text, float width)
    {
        if (SuiteText.Calc(text).X <= width)
            return text;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (SuiteText.Calc(text[..mid] + "...").X <= width)
                lo = mid;
            else
                hi = mid - 1;
        }
        return text[..lo].TrimEnd() + "...";
    }
}
