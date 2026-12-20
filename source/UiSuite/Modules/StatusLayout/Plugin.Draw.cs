using System.Numerics;
using ChaosGate;

namespace StatusLayout;

internal sealed partial class Plugin
{
    private enum DragKind { None, Pending, Move, Size }
    private bool _editing;
    private DragKind _drag;
    private Vector2 _dragStartMouse;
    private Vector2 _dragStartPos;
    private float _dragStartSize, _dragSpan;
    private int _pressedIcon = -1;
    private int _selected = -1;     // a place index
    private bool _prevDown;

    internal void SetEditing(bool on)
    {
        _editing = on;
        _overBox = false;
        _drag = DragKind.None;
        _selected = -1;
        while (_wheel.TryDequeue(out _)) { }
    }

    private static bool Inside(Vector2 p, Vector2 min, Vector2 max) => p.X >= min.X && p.Y >= min.Y && p.X < max.X && p.Y < max.Y;
    private static readonly Vector2[] Outline = { new(-1, 0), new(1, 0), new(0, -1), new(0, 1), new(1, 1) };
    private static Vector4 V(float[] c, float a = 1f) => new(c[0], c[1], c[2], a);

    public void Draw()
    {
        if (!_config.Enabled && !_editing)
            return;
        // Like the game's own HUD: hidden while a game menu is up, unless you're placing the box.
        if (_data.GameMenuOpen && !_editing)
            return;
        var tex = _icons.Texture;
        var shown = Shown();
        if (shown.Count == 0 && !_editing)
            return;
        // Draw calls land on the current window, so the box gets a clear one over the whole window that takes no input.
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(Ui.DisplaySize, Cond.Always);
        const WindowFlags boxFlags = WindowFlags.NoDecoration | WindowFlags.NoInputs | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
            | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoBringToFrontOnFocus;
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        var open = Ui.Begin("Status effects##StatusLayoutBox", boxFlags);
        Ui.PopStyleVar();
        if (open)
            DrawIcons(shown, tex);
        Ui.End();
        if (_editing)
            DrawEditor(shown);
    }

    private void DrawIcons(List<(int Place, int Bit, bool Hidden)> shown, GameTexture? tex)
    {
        var now = _ctx.Game.Time;
        var size = new Vector2(_config.IconSize);
        var a = _config.Opacity;
        for (var n = 0; n < shown.Count; n++)
        {
            var (place, bit, hidden) = shown[n];
            var min = Cell(n);
            var max = min + size;
            var alpha = hidden ? 0.3f * a : a;
            if (tex != null)
            {
                var (uv0, uv1) = _icons.Uv(bit);
                ChaosGate.Draw.Image(tex, min, max, uv0, uv1, new Vector4(1, 1, 1, alpha));
            }
            else
            {
                ChaosGate.Draw.RectFilled(min, max, new Vector4(0.15f, 0.15f, 0.2f, 0.6f * alpha), 3);
                ChaosGate.Draw.Text(min + new Vector2(3, 2), new Vector4(1, 1, 1, alpha), $"#{place + 1}", Font.Mono, MathF.Max(10, _config.IconSize * 0.35f));
            }
            if (hidden)
            {
                ChaosGate.Draw.Line(min, max, new Vector4(1, 0.4f, 0.4f, 0.8f), 2);
                continue;
            }
            DrawTimer(bit, min, max, now, a);
        }
    }

    // ---- Timers ---------------------------------------------------------------------------------------------------

    private void DrawTimer(int bit, Vector2 min, Vector2 max, double now, float a)
    {
        if (_config.Timers == TimerMode.Off)
            return;
        int raw;
        if (_editing && !HudUp)
            raw = 0;
        else
            raw = HudUp ? _data.Timer(bit) : -1;
        if (_editing && raw <= 0 && bit is >= GameData.FirstTimed and <= GameData.LastTimed)
            raw = 255 - (bit - GameData.FirstTimed) * 12; // a sample, so you can see where timers go
        if (raw <= 0)
            return;
        var w = max.X - min.X;
        if (_config.Timers is TimerMode.Bars or TimerMode.Both)
        {
            var h = MathF.Max(2, MathF.Round(w * 0.1f));
            var top = new Vector2(min.X, max.Y + 1);
            ChaosGate.Draw.RectFilled(top, top + new Vector2(w, h), new Vector4(0.35f, 0.1f, 0.1f, 0.85f * a));
            ChaosGate.Draw.RectFilled(top, top + new Vector2(w * raw / 255f, h), V(_config.BarColor, a));
        }
        if (_config.Timers is not (TimerMode.Numbers or TimerMode.Both))
            return;
        var secs = _tracks[bit]?.Seconds(now);
        string text;
        var warn = false;
        if (secs is { } s && !_editing)
        {
            var whole = (int)Math.Ceiling(s - 0.05);
            warn = whole <= _config.WarnSeconds;
            text = _config.MinutesSeconds && whole >= 60 ? $"{whole / 60}:{whole % 60:00}" : whole.ToString();
        }
        else
            text = $"{(int)Math.Round(raw * 100 / 255.0)}%";

        var size = MathF.Max(_config.MinTextSize, (max.Y - min.Y) * _config.TextScale) * UiSuite.WindowLooks.Text("status");
        Ui.PushFont(Font.Mono, size);
        var ts = Ui.CalcTextSize(text);
        Ui.PopFont();
        var barRoom = _config.Timers == TimerMode.Both ? MathF.Max(2, MathF.Round(w * 0.1f)) + 2 : 0;
        var cx = (min.X + max.X) * 0.5f - ts.X * 0.5f;
        var ty = _config.TextPlace switch
        {
            0 => max.Y + 1 + barRoom,
            2 => (min.Y + max.Y) * 0.5f - ts.Y * 0.5f,
            _ => max.Y - ts.Y * 0.92f,
        };
        var at = new Vector2(MathF.Round(cx), MathF.Round(ty));
        var shadow = new Vector4(0, 0, 0, 0.85f * a);
        foreach (var o in Outline)
            ChaosGate.Draw.Text(at + o, shadow, text, Font.Mono, size);
        ChaosGate.Draw.Text(at, warn ? V(_config.WarnColor, a) : V(_config.TextColor, a), text, Font.Mono, size);
    }

    // ---- Edit mode ------------------------------------------------------------------------------------------------

    private void DrawEditor(List<(int Place, int Bit, bool Hidden)> shown)
    {
        var disp = Ui.DisplaySize;
        var mouse = Ui.MousePos;
        var down = _ctx.Game.IsFocused && GetAsyncKeyState(VK_LBUTTON) < 0;
        var pressed = down && !_prevDown;
        var released = !down && _prevDown;
        _prevDown = down;
        var shift = GetAsyncKeyState(VK_SHIFT) < 0;

        // A clear window over the whole window takes the mouse while editing, so the game doesn't get the clicks.
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(disp, Cond.Always);
        const WindowFlags flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
            | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse | WindowFlags.NoBringToFrontOnFocus;
        var overCanvas = false;
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        var canvasOpen = Ui.Begin("##StatusLayoutCanvas", flags);
        Ui.PopStyleVar();
        if (canvasOpen)
        {
            overCanvas = Ui.IsWindowHovered();
            DrawEditorCanvas(shown, mouse, down, pressed, released, shift, overCanvas);
        }
        Ui.End();
        DrawToolbar();
    }

    private void DrawEditorCanvas(List<(int Place, int Bit, bool Hidden)> shown, Vector2 mouse, bool down, bool pressed, bool released,
        bool shift, bool overCanvas)
    {
        var disp = Ui.DisplaySize;

        var size = new Vector2(_config.IconSize);
        var cells = new List<(int Place, Vector2 Min, Vector2 Max)>();
        Vector2 bMin = new(float.MaxValue), bMax = new(float.MinValue);
        for (var n = 0; n < shown.Count; n++)
        {
            var mn = Cell(n);
            cells.Add((shown[n].Place, mn, mn + size));
            if (!shown[n].Hidden)
            {
                bMin = Vector2.Min(bMin, mn);
                bMax = Vector2.Max(bMax, mn + size);
            }
        }
        if (bMin.X > bMax.X)
        {
            bMin = Cell(0);
            bMax = bMin + size;
        }
        var accent = Colors.Accent;
        const float grip = 12f;
        var gripMin = bMax - new Vector2(grip * 0.6f);
        var gripMax = bMax + new Vector2(grip);
        ChaosGate.Draw.RectFilled(bMin - new Vector2(4), bMax + new Vector2(4), accent with { W = 0.10f }, 3);
        ChaosGate.Draw.Rect(bMin - new Vector2(4), bMax + new Vector2(4), accent with { W = 0.9f }, 3, 1.5f);
        foreach (var (place, mn, mx) in cells)
        {
            var hover = Inside(mouse, mn, mx);
            var sel = place == _selected;
            if (hover || sel)
            {
                ChaosGate.Draw.Rect(mn, mx, sel ? new Vector4(1, 0.85f, 0.3f, 1) : new Vector4(1, 1, 1, 0.9f), 0, sel ? 2f : 1f);
                var label = $"#{place + 1}";
                ChaosGate.Draw.Text(mn + new Vector2(2, 1), new Vector4(0, 0, 0, 0.9f), label, Font.Mono, 13);
                ChaosGate.Draw.Text(mn + new Vector2(1, 0), new Vector4(1, 1, 0.6f, 1), label, Font.Mono, 13);
            }
        }
        ChaosGate.Draw.Triangle(new Vector2(gripMax.X, gripMin.Y), gripMax, new Vector2(gripMin.X, gripMax.Y), accent);

        // Mouse: drag the box to move it, the corner to size the icons, click an icon to pick it.
        var input = overCanvas;
        if (pressed && input)
        {
            _dragStartMouse = mouse;
            _pressedIcon = cells.FindIndex(c => Inside(mouse, c.Min, c.Max));
            if (Inside(mouse, gripMin, gripMax))
            {
                _drag = DragKind.Size;
                _dragStartSize = _config.IconSize;
                _dragSpan = MathF.Max(8, (bMax - bMin).Length());
            }
            else if (_pressedIcon >= 0 || Inside(mouse, bMin - new Vector2(4), bMax + new Vector2(4)))
            {
                _drag = DragKind.Pending;
                _dragStartPos = new Vector2(_config.X, _config.Y);
            }
            else
                _selected = -1;
        }
        if (_drag != DragKind.None && down)
        {
            var delta = mouse - _dragStartMouse;
            if (_drag == DragKind.Pending && delta.Length() > 4)
                _drag = DragKind.Move;
            if (_drag == DragKind.Move)
            {
                var px = _dragStartPos * disp + delta;
                if (shift)
                    px = new Vector2(MathF.Round(px.X / 8) * 8, MathF.Round(px.Y / 8) * 8);
                _config.X = Math.Clamp(px.X / MathF.Max(1, disp.X), 0f, 1f);
                _config.Y = Math.Clamp(px.Y / MathF.Max(1, disp.Y), 0f, 1f);
            }
            else if (_drag == DragKind.Size)
            {
                var grow = (_dragSpan + (delta.X + delta.Y) * 0.7f) / _dragSpan;
                _config.IconSize = Math.Clamp(MathF.Round(_dragStartSize * grow), 8f, 256f);
            }
        }
        if (_drag != DragKind.None && (released || !down))
        {
            if (_drag == DragKind.Pending && _pressedIcon >= 0)
                _selected = cells[_pressedIcon].Place;
            else if (_drag != DragKind.Pending)
                Changed();
            _drag = DragKind.None;
        }

        _overBox = overCanvas && Inside(mouse, bMin - new Vector2(16), bMax + new Vector2(16));
        // Scroll over the box: icon size.
        while (_wheel.TryDequeue(out var w))
        {
            if (!Inside(mouse, bMin - new Vector2(16), bMax + new Vector2(16)))
                continue;
            _config.IconSize = Math.Clamp(MathF.Round(_config.IconSize + w / 120f * 2), 8f, 256f);
            Changed();
        }
    }

    private void DrawToolbar()
    {
        var disp = Ui.DisplaySize;
        Ui.SetNextWindowPos(new Vector2(disp.X * 0.5f - 260, 60), Cond.FirstUseEver);
        Ui.SetNextWindowBgAlpha(0.92f);
        if (Ui.Begin("Status effects layout##toolbar", WindowFlags.AlwaysAutoResize | WindowFlags.NoSavedSettings | WindowFlags.NoCollapse))
        {
            StatusLines();
            Ui.TextDisabled("Drag the box to move it, its corner or the mouse wheel to size it, click an icon to pick it.");
            DrawLayoutControls(compact: true);
            if (_selected >= 0)
            {
                var hidden = Array.IndexOf(_config.Hidden, _selected) >= 0;
                Ui.SeparatorText($"Icon #{_selected + 1}");
                if (Ui.Button("Earlier")) MovePlace(_selected, -1);
                Ui.SameLine();
                if (Ui.Button("Later")) MovePlace(_selected, 1);
                Ui.SameLine();
                if (Ui.Button("First")) MovePlace(_selected, -99);
                Ui.SameLine();
                if (Ui.Button("Last")) MovePlace(_selected, 99);
                Ui.SameLine();
                if (Ui.Button(hidden ? "Show" : "Hide")) ToggleHidden(_selected);
            }
            Ui.Separator();
            if (Ui.Button("Reset layout"))
                ResetLayout();
            Ui.SameLine();
            if (Ui.Button("Done"))
                SetEditing(false);
        }
        Ui.End();
    }

    /// <summary>Rows, direction, size and gap; shared by the toolbar and the settings window.</summary>
    private void DrawLayoutControls(bool compact)
    {
        var width = compact ? 150 : 200;
        Ui.SetNextItemWidth(width);
        var per = _config.PerLine;
        if (Ui.SliderInt(_config.FillColumns ? "Icons per column" : "Icons per row", ref per, 1, Places.Length))
        {
            _config.PerLine = per;
            Changed();
        }
        if (Ui.RadioButton("Rows", !_config.FillColumns)) { _config.FillColumns = false; Changed(); }
        Ui.SameLine();
        if (Ui.RadioButton("Columns", _config.FillColumns)) { _config.FillColumns = true; Changed(); }
        Ui.SameLine();
        Ui.TextDisabled("  |  ");
        Ui.SameLine();
        if (Ui.RadioButton("Up", _config.GrowUp)) { _config.GrowUp = true; Changed(); }
        Ui.SameLine();
        if (Ui.RadioButton("Down", !_config.GrowUp)) { _config.GrowUp = false; Changed(); }
        Ui.SameLine();
        if (Ui.RadioButton("Right", !_config.GrowLeft)) { _config.GrowLeft = false; Changed(); }
        Ui.SameLine();
        if (Ui.RadioButton("Left", _config.GrowLeft)) { _config.GrowLeft = true; Changed(); }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("Which way new rows and columns grow from the first icon.");
        Ui.SetNextItemWidth(width);
        var icon = _config.IconSize;
        if (Ui.SliderFloat("Icon size", ref icon, 8, 128, "%.0f px"))
        {
            _config.IconSize = icon;
            Changed();
        }
        Ui.SetNextItemWidth(width);
        var gap = _config.Gap;
        if (Ui.SliderFloat("Gap", ref gap, -16, 48, "%.0f px"))
        {
            _config.Gap = gap;
            Changed();
        }
    }
}
