using System.Numerics;
using ChaosGate;
namespace VirtualHitboxes;
public sealed partial class Plugin {
    static readonly Vector4 EditorGreen = new(0.29f, 0.87f, 0.50f, 1f), EditorGreenBright = new(0.55f, 1f, 0.70f, 1f),
        EditorGreenFill = new(0.29f, 0.87f, 0.50f, 0.14f), EditorGreenDim = new(0.29f, 0.87f, 0.50f, 0.55f);
    readonly EditorOverlay _editor = new(); int _resizeCorner = -1; bool _edLmbWasDown; Vector2 _tbMin, _tbMax, _pwMin, _pwMax;
    static Vector4 A(Vector4 c, float a) => new(c.X, c.Y, c.Z, a);
    static (Vector2 Min, Vector2 Max) GetEffectiveRect(HitboxData h) {
        float x = h.Left, y = h.Top, w = h.Width, ht = h.Height;
        if (!string.IsNullOrEmpty(h.ParentWindow) && AppDomain.CurrentDomain.GetData("HudEditor.Move:" + h.ParentWindow) is float[] { Length: >= 3 } m) {
            x = x * m[2] + m[0]; y = y * m[2] + m[1]; w *= m[2]; ht *= m[2];
        }
        return (new Vector2(x, y), new Vector2(x + w, y + ht));
    }
    public void Draw() {

        if (_editorActive) DrawEditorOverlay();
        else DrawHitboxHighlights();
    }
    void DrawHitboxHighlights() {
        if (_hoveredHitbox is null) return;
        var (min, max) = GetEffectiveRect(_hoveredHitbox);
        ChaosGate.Draw.RectFilled(min, max, A(_colors.Highlight, _config.HoverAlpha), 3f, foreground: true);
        ChaosGate.Draw.Rect(min, max, _colors.Edge, 3f, 2f, foreground: true);
        var lp = new Vector2(min.X + 4, Math.Max(min.Y - 20, 2));
        var ts = Ui.CalcTextSize(_hoveredHitbox.Label);
        ChaosGate.Draw.RectFilled(lp - new Vector2(4, 2), lp + ts + new Vector2(4, 2), new Vector4(0, 0, 0, 0.75f), 3f, foreground: true);
        ChaosGate.Draw.Text(lp, _colors.Text, _hoveredHitbox.Label, foreground: true);
    }
    void DrawEditorOverlay() {
        var display = Ui.DisplaySize; var mouse = Ui.MousePos;
        bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0, click = down && !_edLmbWasDown, rel = !down && _edLmbWasDown;
        _edLmbWasDown = down;
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always); Ui.SetNextWindowSize(display, Cond.Always);
        const WindowFlags fl = WindowFlags.NoDecoration | WindowFlags.NoBackground | WindowFlags.NoSavedSettings | WindowFlags.NoMove | WindowFlags.NoBringToFrontOnFocus | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse;
        Ui.Begin("##vh-bg", fl); Ui.End(); bool bg = !IsPointInRect(mouse, _tbMin, _tbMax) && (_editor.SelectedHitbox == null || !IsPointInRect(mouse, _pwMin, _pwMax));
        ChaosGate.Draw.RectFilled(Vector2.Zero, display, new Vector4(0, 0, 0, 0.22f), 0f, foreground: true);
        if (rel && _editor.State is EditorOverlay.EditorState.Dragging or EditorOverlay.EditorState.Resizing) { _editor.EndDrag(); _resizeCorner = -1; _saveDue = _ctx.Game.Time + 0.5; }
        else if (down && _editor.SelectedHitbox is { Locked: false } s) {
            if (_editor.State == EditorOverlay.EditorState.Dragging) _editor.UpdateDrag(mouse, Vector2.One);
            else if (_editor.State == EditorOverlay.EditorState.Resizing) UpdateCornerResize(s, mouse);
        }
        foreach (var h in _activeHitboxes) {
            var (min, max) = GetEffectiveRect(h); bool sel = _editor.SelectedHitbox == h, hov = IsPointInRect(mouse, min, max);
            ChaosGate.Draw.RectFilled(min, max, sel ? new Vector4(0.29f, 0.87f, 0.50f, 0.24f) : hov ? new Vector4(0.29f, 0.87f, 0.50f, 0.18f) : EditorGreenFill, 3f, foreground: true);
            ChaosGate.Draw.Rect(min, max, sel ? EditorGreenBright : hov ? EditorGreen : EditorGreenDim, 3f, sel ? _config.EditorBorderThickness + 1f : _config.EditorBorderThickness, foreground: true);
            var lbl = $"{h.Label} [{h.TriggerMode}]" + (h.VkCode > 0 ? $" [{VkName(h.VkCode)}]" : "") + (h.Locked ? " [Locked]" : "");
            var lp = new Vector2(min.X + 4, Math.Max(min.Y - 18, 2)); var ts = Ui.CalcTextSize(lbl);
            ChaosGate.Draw.RectFilled(lp - new Vector2(3, 1), lp + ts + new Vector2(3, 1), new Vector4(0, 0, 0, 0.78f), 2f, foreground: true);
            ChaosGate.Draw.Text(lp, sel ? EditorGreenBright : EditorGreen, lbl, foreground: true);
            if (!h.Locked) {
                var cs = new[] { min, new Vector2(max.X, min.Y), new Vector2(min.X, max.Y), max };
                for (int c = 0; c < 4; c++) {
                    bool near = Vector2.Distance(cs[c], mouse) <= 9f; var hf = new Vector2(near ? 6f : 4.5f);
                    ChaosGate.Draw.RectFilled(cs[c] - hf, cs[c] + hf, near ? EditorGreenBright : EditorGreen, 2f, foreground: true);
                    if (click && bg && near) { _resizeCorner = c; _editor.BeginResize(h, mouse, c); click = false; }
                }
            }
            if (click && bg && hov) { if (!h.Locked) _editor.BeginDrag(h, mouse); else _editor.Select(h); click = false; }
        }
        DrawEditorToolbar();
        DrawSelectedHitboxWindow();
    }
    void UpdateCornerResize(HitboxData h, Vector2 m) {
        float x1 = h.Left, y1 = h.Top, x2 = h.Right, y2 = h.Bottom;
        if (_resizeCorner is 0 or 2) x1 = Math.Min(m.X, x2 - 12);
        if (_resizeCorner is 1 or 3) x2 = Math.Max(m.X, x1 + 12);
        if (_resizeCorner is 0 or 1) y1 = Math.Min(m.Y, y2 - 12);
        if (_resizeCorner is 2 or 3) y2 = Math.Max(m.Y, y1 + 12);
        h.Rect[0] = x1; h.Rect[1] = y1; h.Rect[2] = x2 - x1; h.Rect[3] = y2 - y1; h.AutoDetected = false;
    }
    void DrawEditorToolbar() {
        var display = Ui.DisplaySize; Ui.SetNextWindowPos(new Vector2(display.X / 2 - 210, 16), Cond.FirstUseEver); Ui.SetNextWindowBgAlpha(0.94f);
        var open = true;
        if (Ui.Begin("Virtual Hitboxes Editor (Ctrl+F6)###vh-tb", ref open, WindowFlags.AlwaysAutoResize | WindowFlags.NoCollapse)) {
            var scr = string.IsNullOrEmpty(_screenDetector.CurrentScreen) ? "Default" : _screenDetector.CurrentScreen;
            Ui.TextColored(EditorGreenBright, $"Screen: {scr}  |  Hitboxes: {_activeHitboxes.Count}");
            if (Ui.SmallButton("Re-scan")) _reScanRequested = true;
            Ui.SameLine();
            if (Ui.SmallButton("+ Add Hitbox")) {
                var nb = new HitboxData { Id = $"{scr}.Custom{_activeHitboxes.Count + 1}", Label = "Custom Button", Rect = new[] { display.X * 0.5f - 80f, display.Y * 0.5f - 20f, 160f, 40f }, VkCode = 0x0D };
                _activeHitboxes.Add(nb); _editor.Select(nb); _saveDue = _ctx.Game.Time + 0.5;
            }
            Ui.SameLine(); if (Ui.SmallButton("Close")) SetEditorActive(false);
            if (_editor.SelectedHitbox is null) Ui.TextColored(EditorGreenDim, "Click any hitbox to edit its properties.");
            _tbMin = Ui.WindowPos; _tbMax = _tbMin + Ui.WindowSize;
        }
        Ui.End(); if (!open) SetEditorActive(false);
    }

    bool _capturingKey;
    static string VkName(int vk) => vk switch {
        0 => "None", 0x08 => "Backspace", 0x09 => "Tab", 0x0D => "Enter", 0x10 => "Shift", 0x11 => "Ctrl", 0x12 => "Alt",
        0x1B => "Esc", 0x20 => "Space", 0x21 => "Page Up", 0x22 => "Page Down", 0x23 => "End", 0x24 => "Home",
        0x25 => "Left Arrow", 0x26 => "Up Arrow", 0x27 => "Right Arrow", 0x28 => "Down Arrow", 0x2D => "Insert", 0x2E => "Delete",
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x70 and <= 0x7B => $"F{vk - 0x6F}",
        _ => $"Key {vk}"
    };
    void DrawSelectedHitboxWindow() {
        if (_editor.SelectedHitbox is not { } sel) return;
        var (min, max) = GetEffectiveRect(sel); var d = Ui.DisplaySize;
        Ui.SetNextWindowPos(new Vector2(Math.Clamp(max.X + 12f, 16f, Math.Max(16f, d.X - 300f)), Math.Clamp(min.Y, 16f, Math.Max(16f, d.Y - 320f))), Cond.Appearing);
        Ui.SetNextWindowBgAlpha(0.95f); bool open = true;
        if (Ui.Begin($"Hitbox Properties: {sel.Label}###vh-props", ref open, WindowFlags.AlwaysAutoResize | WindowFlags.NoCollapse)) {
            Ui.TextColored(EditorGreenBright, $"ID: {sel.Id}"); Ui.Separator();
            var lbl = sel.Label; if (Ui.InputText("Label", ref lbl, 64)) { sel.Label = lbl; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            var win = sel.ParentWindow; if (Ui.InputText("Window Lock", ref win, 96)) { sel.ParentWindow = win; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            if (Ui.SmallButton("Main Menu")) { sel.ParentWindow = "UiSuite/Main Menu##UiMenu"; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; } Ui.SameLine();
            if (Ui.SmallButton("Sub-menu")) { sel.ParentWindow = "UiSuite/Menu Sub-menu##UiMenu"; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; } Ui.SameLine();
            if (Ui.SmallButton("Screens")) { sel.ParentWindow = "UiSuite/Screens##UiMenu"; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; } Ui.SameLine();
            if (Ui.SmallButton("None")) { sel.ParentWindow = ""; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            Ui.Separator();
            float x = sel.Rect[0], y = sel.Rect[1], w = sel.Rect[2], h = sel.Rect[3];
            if (Ui.SliderFloat("X", ref x, 0f, d.X, "%.0f")) { sel.Rect[0] = x; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            if (Ui.SliderFloat("Y", ref y, 0f, d.Y, "%.0f")) { sel.Rect[1] = y; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            if (Ui.SliderFloat("Width", ref w, 12f, Math.Max(200f, d.X), "%.0f")) { sel.Rect[2] = Math.Max(12f, w); sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            if (Ui.SliderFloat("Height", ref h, 12f, Math.Max(200f, d.Y), "%.0f")) { sel.Rect[3] = Math.Max(12f, h); sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            Ui.Separator();
            Ui.Text($"Bound Key: {VkName(sel.VkCode)}");
            if (_capturingKey) {
                Ui.TextColored(EditorGreenBright, "Press any key now (Esc cancels)...");
                for (int k = 8; k <= 222; k++) {
                    if (k is 0x10 or 0x11 or 0x12) continue;
                    if ((GetAsyncKeyState(k) & 0x8000) != 0) {
                        if (k != 0x1B) { sel.VkCode = k; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
                        _capturingKey = false; break;
                    }
                }
            } else if (Ui.SmallButton("Press Key to Bind...")) _capturingKey = true;
            Ui.SameLine(); if (Ui.SmallButton("Enter")) { sel.VkCode = 0x0D; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            Ui.SameLine(); if (Ui.SmallButton("Esc")) { sel.VkCode = 0x1B; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            Ui.SameLine(); if (Ui.SmallButton("Space")) { sel.VkCode = 0x20; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            Ui.SameLine(); if (Ui.SmallButton("M")) { sel.VkCode = 0x4D; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            Ui.SameLine(); if (Ui.SmallButton("None")) { sel.VkCode = 0; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            bool dbl = sel.TriggerMode == "DoubleClick";
            if (Ui.Checkbox("Double-click to trigger", ref dbl)) { sel.TriggerMode = dbl ? "DoubleClick" : "SingleClick"; sel.AutoDetected = false; _saveDue = _ctx.Game.Time + 0.5; }
            var lk = sel.Locked;
            if (Ui.Checkbox("Lock hitbox position/size", ref lk)) { sel.Locked = lk; _saveDue = _ctx.Game.Time + 0.5; }
            Ui.Separator();
            if (Ui.SmallButton("Delete Hitbox")) { _activeHitboxes.Remove(sel); _editor.Deselect(); _saveDue = _ctx.Game.Time + 0.5; } Ui.SameLine();
            if (Ui.SmallButton("Deselect")) _editor.Deselect();
            _pwMin = Ui.WindowPos; _pwMax = _pwMin + Ui.WindowSize;
        }
        Ui.End();
        if (!open) _editor.Deselect();
    }
    static (Vector2 Pos, Vector2 Size) GetGameArea() => (Vector2.Zero, Ui.DisplaySize);
    static bool IsPointInRect(Vector2 p, Vector2 a, Vector2 b) => p.X >= a.X && p.X <= b.X && p.Y >= a.Y && p.Y <= b.Y;
    public void DrawSettings() {
        var ed = _editorActive; if (Ui.Checkbox("Edit hitboxes (Ctrl+F6)", ref ed)) SetEditorActive(ed);
        if (Ui.SmallButton("Re-scan Windows/Text")) _reScanRequested = true;
    }
}
