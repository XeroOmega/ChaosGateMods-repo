using System.Numerics;
using ChaosGate;
using XeroMods;

namespace VirtualHitboxes;

sealed partial class Plugin
{
    private static readonly Vector4 Green = new(0.29f, 0.87f, 0.50f, 1f), GreenBright = new(0.60f, 1f, 0.72f, 1f),
        GreenDim = new(0.29f, 0.87f, 0.50f, 0.55f), GreenFill = new(0.29f, 0.87f, 0.50f, 0.12f), Grey = new(0.7f, 0.7f, 0.7f, 0.6f);

    private static readonly string[] PinWindows =
    {
        "UiSuite/Main Menu##UiMenu", "UiSuite/Menu Sub-menu##UiMenu", "UiSuite/Screens", "UiSuite/Pages##UiMenu", "UiSuite/Chat",
        "UiSuite/Skill Bar",
    };

    private enum DragKind { None, Move, Resize }

    private string? _selectedKey;
    private HitboxData? _selected;
    private DragKind _drag;
    private int _corner;
    private Vector2 _dragStart;
    private readonly List<(HitboxData Box, BoxOverride? Start, float[]? Rect, float Scale)> _dragSet = new();
    private bool _backdropHovered, _edLmbWasDown = true;
    private bool _confirmReset;

    // ---- Update side: a key captured on the window thread goes to the selected box ---------------------------------

    private void EditorUpdate(double now)
    {
        var vk = Interlocked.Exchange(ref _capturedKey, 0);
        if (vk != 0 && _selected is { } b && vk != 0x1B)
            SetKey(b, vk);
    }

    private BoxOverride Override(string key)
    {
        if (!_config.Overrides.TryGetValue(key, out var o))
            _config.Overrides[key] = o = new BoxOverride();
        return o;
    }

    private void SetKey(HitboxData b, int vk)
    {
        if (b.Custom is { } c)
            c.VkCode = vk;
        else
            Override(b.Key).VkCode = vk;
        Changed();
    }

    // ---- Drawing ---------------------------------------------------------------------------------------------------

    public void Draw()
    {
        if (!Hosted)
            DrawWindow();
        DrawGameBackdrop();
        if (_editorActive)
        {
            DrawEditor();
            return;
        }
        if (_config.ShowInHudEditor && XeroInput.ActiveEditor == "HudEditor")
        {
            foreach (var b in _boxes)
                ChaosGate.Draw.Rect(b.Min, b.Max, GreenDim, b.Round, 1f, foreground: true);
            return;
        }
        if (_config.HoverHighlight && _hovered is { } h && h.HasAction && !h.SelfHover && MouseOnGame)
        {
            ChaosGate.Draw.RectFilled(h.Min, h.Max, _colors.Highlight with { W = _config.HoverAlpha }, h.Round, foreground: true);
            ChaosGate.Draw.Rect(h.Min, h.Max, _colors.Edge, h.Round, 1.5f, foreground: true);
        }
    }

    // ---- The Insert menu open ---------------------------------------------------------------------------------------
    // With ChaosGate's Insert menu (the plugin manager, settings windows) open, a click still belongs to the game where
    // none of the overlay's windows is under the mouse. An invisible window behind every other one tells: it is hovered
    // only where no window is in front of it. Drawn only while the Insert menu is open.

    private bool _overGame;
    private double _overGameAt = -10;

    /// <summary>The mouse is on the game itself: the Insert menu is closed, or it's open and no overlay window is under
    /// the mouse (last frame's answer).</summary>
    private bool MouseOnGame => !_ctx.Game.OverlayMenuOpen || _overGame && _ctx.Game.Time - _overGameAt < 0.1;

    private void DrawGameBackdrop()
    {
        if (!_ctx.Game.OverlayMenuOpen || _editorActive)
            return;
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(Ui.DisplaySize, Cond.Always);
        const WindowFlags flags = WindowFlags.NoDecoration | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
            | WindowFlags.NoMove | WindowFlags.NoBringToFrontOnFocus | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse;
        try
        {
            if (Ui.Begin("##vh-game-backdrop", flags))
            {
                _overGame = Ui.IsWindowHovered();
                _overGameAt = _ctx.Game.Time;
            }
        }
        finally
        {
            Ui.End();
        }
    }

    private void DrawEditor()
    {
        var display = Ui.DisplaySize;
        var mouse = Ui.MousePos;
        var down = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
        var click = down && !_edLmbWasDown && _backdropHovered && _ctx.Game.Time >= _suppressClickUntil;
        var released = !down && _edLmbWasDown;
        _edLmbWasDown = down;

        // A full-screen backdrop under the editor's windows: it takes the mouse from the game while editing, and the
        // boxes are drawn into it so the toolbar and properties stay on top.
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(display, Cond.Always);
        const WindowFlags backdrop = WindowFlags.NoDecoration | WindowFlags.NoBackground | WindowFlags.NoSavedSettings | WindowFlags.NoMove
            | WindowFlags.NoBringToFrontOnFocus | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse;
        if (Ui.Begin("##vh-backdrop", backdrop))
        {
            _backdropHovered = Ui.IsWindowHovered();
            ChaosGate.Draw.RectFilled(Vector2.Zero, display, new Vector4(0, 0, 0, 0.18f), 0f);
            if (released && _drag != DragKind.None)
            {
                _drag = DragKind.None;
                _dragSet.Clear();
                Changed();
            }
            else if (down && _drag != DragKind.None)
                DragTo(mouse);

            HitboxData? hit = null;
            var hitCorner = -1;
            foreach (var b in _boxes)
            {
                var sel = b == _selected;
                var hov = b.Contains(mouse);
                var off = (b.Custom?.Disabled ?? false) || (_config.Overrides.TryGetValue(b.Key, out var o) && o.Disabled);
                var line = off ? Grey : sel ? GreenBright : hov ? Green : GreenDim;
                ChaosGate.Draw.RectFilled(b.Min, b.Max, off ? new Vector4(0.5f, 0.5f, 0.5f, 0.08f) : sel ? GreenFill with { W = 0.24f } : GreenFill, b.Round);
                ChaosGate.Draw.Rect(b.Min, b.Max, line, b.Round, sel ? _config.EditorBorderThickness + 1 : _config.EditorBorderThickness);
                var label = b.Label + (b.VkCode > 0 ? $" [{VkName(b.VkCode)}]" : b.Click != null ? " [action]" : "")
                    + (b.TriggerMode == "DoubleClick" ? " [x2]" : "") + (b.Locked ? " [locked]" : "") + (off ? " [off]" : "");
                var lp = new Vector2(b.Min.X + 3, Math.Max(b.Min.Y - 17, 2));
                var ts = Ui.CalcTextSize(label);
                ChaosGate.Draw.RectFilled(lp - new Vector2(3, 1), lp + ts + new Vector2(3, 1), new Vector4(0, 0, 0, 0.75f), 2f);
                ChaosGate.Draw.Text(lp, line with { W = 1 }, label);
                if (!b.Locked && (sel || hov))
                {
                    Vector2[] cs = { b.Min, new(b.Max.X, b.Min.Y), new(b.Min.X, b.Max.Y), b.Max };
                    for (var c = 0; c < 4; c++)
                    {
                        var near = Vector2.Distance(cs[c], mouse) <= 9f;
                        ChaosGate.Draw.RectFilled(cs[c] - new Vector2(near ? 6 : 4), cs[c] + new Vector2(near ? 6 : 4), near ? GreenBright : Green, 2f);
                        if (near)
                        {
                            hit = b;
                            hitCorner = c;
                        }
                    }
                }
                if (hov && hitCorner < 0)
                    hit = b;
            }
            if (click)
            {
                if (hit != null)
                {
                    Select(hit);
                    if (!hit.Locked)
                        BeginDrag(hit, mouse, hitCorner);
                }
                else
                    Select(null);
            }
            ChaosGate.Draw.Text(new Vector2(16, display.Y - 26), GreenBright,
                "Virtual Hitboxes editor: drag a box to move it, a corner to resize it, Shift+drag to move every box of that screen. Ctrl+F6 closes.");
        }
        Ui.End();
        DrawToolbar();
        DrawProperties();
    }

    private void Select(HitboxData? b)
    {
        _selected = b;
        _selectedKey = b?.Key;
        _capturingKey = false;
    }

    private void BeginDrag(HitboxData b, Vector2 mouse, int corner)
    {
        _drag = corner >= 0 ? DragKind.Resize : DragKind.Move;
        _corner = corner;
        _dragStart = mouse;
        _dragSet.Clear();
        // Shift+drag moves the whole screen's boxes of the same owner (to line up a layout in one go).
        var group = _drag == DragKind.Move && ShiftHeld()
            ? _boxes.Where(x => x.Owner == b.Owner && x.Screen == b.Screen && x.Kind == b.Kind && !x.Locked).ToList()
            : new List<HitboxData> { b };
        foreach (var x in group)
        {
            if (x.Custom is { } c)
                _dragSet.Add((x, null, (float[])c.Rect.Clone(), c.Window.Length > 0 && WindowNow(c.Window) is { } w ? w.Scale : 1f));
            else
            {
                var o = _config.Overrides.TryGetValue(x.Key, out var cur) ? cur : new BoxOverride();
                _dragSet.Add((x, new BoxOverride { Dx = o.Dx, Dy = o.Dy, Dw = o.Dw, Dh = o.Dh }, null, 1f));
            }
        }
    }

    private static bool ShiftHeld() => (GetAsyncKeyState(0x10) & 0x8000) != 0;

    private void DragTo(Vector2 mouse)
    {
        var d = mouse - _dragStart;
        foreach (var (box, start, rect, scale) in _dragSet)
        {
            // Per corner: which edges follow the mouse (left, top, right, bottom).
            var (l, t, r, b) = _drag == DragKind.Move ? (1f, 1f, 1f, 1f) : _corner switch
            {
                0 => (1f, 1f, 0f, 0f),
                1 => (0f, 1f, 1f, 0f),
                2 => (1f, 0f, 0f, 1f),
                _ => (0f, 0f, 1f, 1f),
            };
            if (rect != null && box.Custom is { } c)
            {
                var k = 1f / Math.Max(0.01f, scale);
                // The edge that moves stops at the smallest size; the other stays put.
                var w = Math.Max(8f, rect[2] + d.X * (r - l) * k);
                var h = Math.Max(8f, rect[3] + d.Y * (b - t) * k);
                c.Rect[0] = l > 0 ? rect[0] + rect[2] - w : rect[0];
                c.Rect[1] = t > 0 ? rect[1] + rect[3] - h : rect[1];
                c.Rect[2] = w;
                c.Rect[3] = h;
            }
            else if (start != null)
            {
                var o = Override(box.Key);
                o.Dx = start.Dx + d.X * l;
                o.Dy = start.Dy + d.Y * t;
                o.Dw = start.Dw + d.X * (r - l);
                o.Dh = start.Dh + d.Y * (b - t);
            }
        }
    }

    private void DrawToolbar()
    {
        var display = Ui.DisplaySize;
        Ui.SetNextWindowPos(new Vector2(display.X / 2 - 230, 14), Cond.FirstUseEver);
        Ui.SetNextWindowBgAlpha(0.94f);
        var open = true;
        if (Ui.Begin("Virtual Hitboxes (Ctrl+F6)###vh-toolbar", ref open, WindowFlags.AlwaysAutoResize | WindowFlags.NoCollapse))
        {
            XeroInput.Window(Name + "/toolbar", Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);
            Ui.TextColored(GreenBright, $"Screen: {_screen}   Boxes: {_boxes.Count}");
            if (Ui.SmallButton("+ Box here"))
            {
                var c = new CustomBox
                {
                    Id = NewId(), Screen = _screen, Label = "Custom button",
                    Rect = new[] { display.X * 0.5f - 80f, display.Y * 0.5f - 20f, 160f, 40f },
                };
                _config.Custom.Add(c);
                _selectedKey = $"{Name}:custom/{c.Id}";
                Changed();
            }
            Ui.SameLine();
            if (Ui.SmallButton("+ Box on every screen"))
            {
                var c = new CustomBox { Id = NewId(), Screen = "*", Label = "Custom button", Rect = new[] { display.X * 0.5f - 80f, display.Y * 0.5f + 30f, 160f, 40f } };
                _config.Custom.Add(c);
                _selectedKey = $"{Name}:custom/{c.Id}";
                Changed();
            }
            Ui.SameLine();
            if (Ui.SmallButton("Close"))
                SetEditor(false);
            Ui.TextDisabled(_selected == null ? "Click a box to edit it." : "Esc cancels a key you're binding.");
        }
        Ui.End();
        if (!open)
            SetEditor(false);
    }

    private void DrawProperties()
    {
        if (_selected is not { } b)
        {
            XeroInput.RemoveWindow(Name + "/props");
            return;
        }
        var d = Ui.DisplaySize;
        Ui.SetNextWindowPos(new Vector2(Math.Clamp(b.Max.X + 12, 12, Math.Max(12, d.X - 340)), Math.Clamp(b.Min.Y, 12, Math.Max(12, d.Y - 380))), Cond.Appearing);
        Ui.SetNextWindowBgAlpha(0.95f);
        var open = true;
        if (Ui.Begin($"Box: {b.Label}###vh-props", ref open, WindowFlags.AlwaysAutoResize | WindowFlags.NoCollapse))
        {
            XeroInput.Window(Name + "/props", Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);
            Ui.TextColored(GreenBright, b.Kind switch
            {
                BoxKind.Published => $"From {b.Owner}, screen {b.Screen}",
                BoxKind.Hud => "The game's HUD",
                _ => b.Custom!.Screen == "*" ? "Your box, every screen" : $"Your box, screen {b.Custom.Screen}",
            });
            if (b.Window.Length > 0)
                Ui.TextDisabled("In window " + b.Window);
            Ui.Separator();
            DrawLabel(b);
            DrawKeyBinding(b);
            var dbl = b.TriggerMode == "DoubleClick";
            if (Ui.Checkbox("Double-click to trigger", ref dbl))
            {
                if (b.Custom is { } c)
                    c.TriggerMode = dbl ? "DoubleClick" : "SingleClick";
                else
                    Override(b.Key).TriggerMode = dbl ? "DoubleClick" : "";
                Changed();
            }
            var locked = b.Locked;
            if (Ui.Checkbox("Lock place and size", ref locked))
            {
                if (b.Custom is { } c)
                    c.Locked = locked;
                else
                    Override(b.Key).Locked = locked;
                Changed();
            }
            var off = b.Custom?.Disabled ?? (_config.Overrides.TryGetValue(b.Key, out var ov) && ov.Disabled);
            if (Ui.Checkbox("Turn this box off", ref off))
            {
                if (b.Custom is { } c)
                    c.Disabled = off;
                else
                    Override(b.Key).Disabled = off;
                Changed();
            }
            var round = b.Rounding;
            Ui.SetNextItemWidth(200);
            if (Ui.SliderFloat("Corner rounding", ref round, 0, Math.Max(4, Math.Min(b.Max.X - b.Min.X, b.Max.Y - b.Min.Y) / 2), "%.0f px"))
            {
                if (b.Custom is { } c)
                    c.Rounding = round;
                else
                    Override(b.Key).Rounding = round;
                b.Rounding = round;
                Changed();
            }
            Ui.SameLine();
            if (Ui.SmallButton("Pill"))
            {
                if (b.Custom is { } c)
                    c.Rounding = 999;
                else
                    Override(b.Key).Rounding = 999;
                Changed();
            }
            if (Ui.IsItemHovered())
                XeroMods.Tips.Set("Fully round ends: for round buttons like LB and RB. The rounded corners don't take clicks.");
            if (b.Custom is { } custom)
                DrawCustomPlace(custom);
            Ui.Separator();
            if (b.Custom is { } del)
            {
                if (Ui.SmallButton("Delete box"))
                {
                    _config.Custom.Remove(del);
                    Select(null);
                    Changed();
                }
            }
            else if (_config.Overrides.ContainsKey(b.Key) && Ui.SmallButton("Back to its own place and key"))
            {
                _config.Overrides.Remove(b.Key);
                Changed();
            }
            Ui.SameLine();
            if (Ui.SmallButton("Deselect"))
                Select(null);
        }
        Ui.End();
        if (!open)
            Select(null);
    }

    private void DrawLabel(HitboxData b)
    {
        var label = b.Custom?.Label ?? (_config.Overrides.TryGetValue(b.Key, out var o) && o.Label.Length > 0 ? o.Label : b.Label);
        if (Ui.InputText("Label", ref label, 64))
        {
            if (b.Custom is { } c)
                c.Label = label;
            else
                Override(b.Key).Label = label;
            Changed();
        }
    }

    private void DrawKeyBinding(HitboxData b)
    {
        Ui.Text(b.VkCode > 0 ? $"Key: {VkName(b.VkCode)}" : b.Click != null ? $"Action: {b.Owner}'s own" : "Key: none (highlight only)");
        if (_capturingKey)
            Ui.TextColored(GreenBright, "Press a key now (Esc cancels)...");
        else if (Ui.SmallButton("Press a key to bind..."))
            _capturingKey = true;
        Ui.SameLine();
        foreach (var (name, vk) in new[] { ("Enter", 0x0D), ("Esc", 0x1B), ("Space", 0x20), ("M", 0x4D) })
        {
            if (Ui.SmallButton(name))
                SetKey(b, vk);
            Ui.SameLine();
        }
        if (Ui.SmallButton("None"))
            SetKey(b, 0);
        if (b.Kind != BoxKind.Custom && _config.Overrides.TryGetValue(b.Key, out var o) && o.VkCode >= 0)
        {
            Ui.SameLine();
            if (Ui.SmallButton(b.Kind == BoxKind.Published ? "Its own action" : "Default"))
            {
                o.VkCode = -1;
                Changed();
            }
        }
    }

    private void DrawCustomPlace(CustomBox c)
    {
        Ui.Separator();
        var everywhere = c.Screen == "*";
        if (Ui.Checkbox("On every screen", ref everywhere))
        {
            c.Screen = everywhere ? "*" : _screen;
            Changed();
        }
        var win = c.Window;
        if (Ui.InputText("Pinned to window", ref win, 96))
        {
            Repin(c, win);
            Changed();
        }
        if (Ui.SmallButton("Not pinned"))
            Repin(c, "");
        foreach (var w in PinWindows)
        {
            Ui.SameLine();
            if (Ui.SmallButton(w["UiSuite/".Length..].Split("##")[0]))
                Repin(c, w);
        }
        var d = Ui.DisplaySize;
        var r = c.Rect;
        float x = r[0], y = r[1], wd = r[2], h = r[3];
        var lim = c.Window.Length > 0 ? 1200f : Math.Max(d.X, d.Y);
        var changed = Ui.SliderFloat("X", ref x, c.Window.Length > 0 ? -400f : 0f, lim, "%.0f")
            | Ui.SliderFloat("Y", ref y, c.Window.Length > 0 ? -400f : 0f, lim, "%.0f")
            | Ui.SliderFloat("Width", ref wd, 8f, lim, "%.0f")
            | Ui.SliderFloat("Height", ref h, 8f, lim, "%.0f");
        if (changed)
        {
            c.Rect = new[] { x, y, Math.Max(8, wd), Math.Max(8, h) };
            Changed();
        }
    }

    /// <summary>Pins a box to another window (or none) and keeps it where it is on screen.</summary>
    private void Repin(CustomBox c, string window)
    {
        if (c.Window == window)
            return;
        var screenMin = new Vector2(c.Rect[0], c.Rect[1]);
        var size = new Vector2(c.Rect[2], c.Rect[3]);
        if (c.Window.Length > 0 && WindowNow(c.Window) is { } from)
        {
            screenMin = from.Pos + screenMin * from.Scale;
            size *= from.Scale;
        }
        if (window.Length > 0 && WindowNow(window) is { } to)
        {
            screenMin = (screenMin - to.Pos) / to.Scale;
            size /= to.Scale;
        }
        c.Window = window;
        c.Rect = new[] { screenMin.X, screenMin.Y, size.X, size.Y };
        Changed();
    }

    internal static string VkName(int vk) => vk switch
    {
        0 => "None", 0x08 => "Backspace", 0x09 => "Tab", 0x0D => "Enter", 0x1B => "Esc", 0x20 => "Space",
        0x21 => "Page Up", 0x22 => "Page Down", 0x23 => "End", 0x24 => "Home", 0x25 => "Left", 0x26 => "Up", 0x27 => "Right",
        0x28 => "Down", 0x2D => "Insert", 0x2E => "Delete",
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x60 and <= 0x69 => $"Num {vk - 0x60}",
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        _ => $"Key {vk}",
    };

    // ---- Settings: Plugin.Settings.cs ------------------------------------------------------------------------------
}
