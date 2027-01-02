using System.Numerics;
using ChaosGate;
using XeroMods;

namespace HudEditor;

public sealed partial class Plugin
{
    private string _presetName = "";

    private static readonly Vector4 Shade = new(0f, 0f, 0f, 0.28f);

    private static Vector4 A(Vector4 c, float a) => new(c.X, c.Y, c.Z, a);

    public void Draw()
    {
        XeroMods.ModLink.HookList.Beat("HudEditor");
        DrawWindow();
        DrawHitboxes();
        // The game-look copies, under the editor's boxes; while editing, closed ones show with sample entries.
        _look?.Draw(_editing);
        _chatCopy?.Draw(_editing);
        if (_highlight is { } h)
        {
            var (pos, size) = Area();
            var ppu = size / new Vector2(HudLayout.Width, HudLayout.Height);
            var min = pos + new Vector2(h.Left, h.Top) * ppu;
            var max = pos + new Vector2(h.Right, h.Bottom) * ppu;
            ChaosGate.Draw.RectFilled(min, max, A(Colors.Warn, 0.25f), foreground: true);
            ChaosGate.Draw.Rect(min, max, Colors.Warn, 0, 2, foreground: true);
            _highlight = null;
        }
        if (!_editing)
            return;
        DrawBackdrop();
        DrawToolbar();
    }

    private void DrawBackdrop()
    {
        // An invisible window over the whole game: it takes the mouse from the game while editing, and any other window
        // drawn above it (the toolbar, the plugin manager) still works.
        var display = Ui.DisplaySize;
        Ui.SetNextWindowPos(Vector2.Zero, Cond.Always);
        Ui.SetNextWindowSize(display, Cond.Always);
        const WindowFlags flags = WindowFlags.NoDecoration | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
            | WindowFlags.NoMove | WindowFlags.NoBringToFrontOnFocus | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse;
        if (Ui.Begin("##hud-editor-backdrop", flags))
        {
            _backdropHovered = Ui.IsWindowHovered();
            ChaosGate.Draw.RectFilled(Vector2.Zero, display, Shade);
            var (areaPos, areaSize) = Area();
            ChaosGate.Draw.Rect(areaPos, areaPos + areaSize, A(Colors.Dim, 0.6f), 0, 1);
            var mouse = Ui.MousePos;
            var elements = Elements(onlyDrawn: true);
            var hovered = _drag.Kind != DragKind.None ? null : Under(elements, mouse);
            // Biggest first, so small boxes inside big ones stay on top.
            foreach (var e in elements.OrderByDescending(e => e.Size.X * e.Size.Y * e.Scale * e.Scale))
                DrawBox(e, e.Id == _selected, e == hovered || e.Id == _drag.Id, mouse);
        }
        else
        {
            _backdropHovered = false;
        }
        Ui.End();
    }

    private void DrawBox(Element e, bool selected, bool hot, Vector2 mouse)
    {
        var accent = e.Hidden ? Colors.Bad : e.Locked ? Colors.Dim : e.Piece != null ? Colors.Accent : Colors.Accent2;
        var min = e.Min;
        var max = e.Max;
        // A locked box is drawn faded, without its outline (unless it's selected, so its toolbar's Lock can be found).
        var faded = e.Locked && !selected;
        if (e.Ghost)
        {
            // A stand-in for a window that isn't up: a faded card (its body and a title strip), nothing to click in it.
            ChaosGate.Draw.RectFilled(min, max, new Vector4(0.05f, 0.05f, 0.07f, selected || hot ? 0.55f : 0.4f), 4);
            ChaosGate.Draw.RectFilled(min, new Vector2(max.X, MathF.Min(max.Y, min.Y + 6)), A(accent, 0.35f), 4);
        }
        ChaosGate.Draw.RectFilled(min, max, A(accent, selected ? 0.22f : faded ? 0.04f : hot ? 0.16f : 0.07f), 3);
        if (!faded)
            ChaosGate.Draw.Rect(min, max, A(accent, selected || hot ? 1f : e.Ghost ? 0.35f : 0.55f), 3, selected ? 2.5f : 1.5f);
        var label = $"{e.Label}  {e.Scale * 100:0}%{(e.Hidden ? "  (hidden)" : "")}{(e.Locked ? "  (locked)" : "")}"
            + (e.Ghost ? "  (not up now)" : "");
        var textPos = new Vector2(min.X + 6, Math.Max(min.Y + 4, 2));
        var textSize = Ui.CalcTextSize(label);
        // The label and the icons go over everything: a plugin's window lies over its own box and would hide them.
        ChaosGate.Draw.RectFilled(textPos - new Vector2(4, 2), textPos + textSize + new Vector2(4, 2), new Vector4(0, 0, 0, 0.65f), 3, foreground: true);
        ChaosGate.Draw.Text(textPos, e.Ghost ? Colors.Dim : Colors.Text, label, foreground: true);
        DrawIcons(e, mouse);
        if ((!selected && !hot) || e.Locked)
            return;
        for (var c = 0; c < 4; c++)
        {
            var p = Corner(e, c);
            var near = Vector2.Distance(p, mouse) <= Handle * 1.4f;
            var half = new Vector2(near ? Handle : Handle * 0.75f);
            ChaosGate.Draw.RectFilled(p - half, p + half, near ? Colors.Text : accent, 2);
            ChaosGate.Draw.Rect(p - half, p + half, new Vector4(0, 0, 0, 0.8f), 2, 1);
        }
    }

    // ---- The two locks on each box: Lock (its place) and Stand-in (a box kept while the window isn't up) ------------

    private const float IconSize = 20f;
    private readonly Vector2[] _shackle = new Vector2[9];

    /// <summary>Icon 0 (the lock) and 1 (the stand-in), in the box's top-right corner.</summary>
    private static (Vector2 Min, Vector2 Max) IconRect(Element e, int i)
    {
        var x = e.Max.X - 4 - (2 - i) * (IconSize + 3);
        var y = MathF.Max(e.Min.Y + 4, 2);
        return (new Vector2(x, y), new Vector2(x + IconSize, y + IconSize));
    }

    /// <summary>Which icon of the box is under p, or -1.</summary>
    private static int IconAt(Element e, Vector2 p)
    {
        for (var i = 0; i < 2; i++)
        {
            var (a, b) = IconRect(e, i);
            if (p.X >= a.X && p.Y >= a.Y && p.X < b.X && p.Y < b.Y)
                return i;
        }
        return -1;
    }

    private void DrawIcons(Element e, Vector2 mouse)
    {
        var over = _drag.Kind == DragKind.None ? IconAt(e, mouse) : -1;
        for (var i = 0; i < 2; i++)
        {
            var (a, b) = IconRect(e, i);
            var on = i == 0 ? e.Locked : e.StandIn;
            ChaosGate.Draw.RectFilled(a, b, over == i ? new Vector4(0.2f, 0.2f, 0.25f, 0.9f) : new Vector4(0, 0, 0, 0.65f), 3, foreground: true);
            var c = on ? Colors.Accent : A(Colors.Text, 0.55f);
            var m = (a + b) / 2;
            if (i == 0)
            {
                // A padlock: its body, and the shackle shut over it or lifted open to the right.
                ChaosGate.Draw.RectFilled(m + new Vector2(-6, -1), m + new Vector2(6, 8), c, 2, foreground: true);
                var lift = on ? 0f : 4f;
                var shackle = _shackle;
                for (var k = 0; k < 9; k++)
                {
                    var t = MathF.PI + MathF.PI * k / 8;
                    shackle[k] = m + new Vector2(MathF.Cos(t) * 4, -2 - lift + MathF.Sin(t) * 5);
                }
                shackle[0] = on ? shackle[0] with { Y = m.Y - 1 } : shackle[0];
                shackle[8] = shackle[8] with { Y = m.Y - 1 };
                ChaosGate.Draw.Polyline(shackle, c, 2f, foreground: true);
            }
            else
            {
                // A window card: an outline with its title strip; filled when its stand-in is kept.
                var w0 = m + new Vector2(-7, -6);
                var w1 = m + new Vector2(7, 7);
                if (on)
                    ChaosGate.Draw.RectFilled(w0, w1, A(c, 0.35f), 1, foreground: true);
                ChaosGate.Draw.Rect(w0, w1, c, 1, 1.5f, foreground: true);
                ChaosGate.Draw.RectFilled(w0, new Vector2(w1.X, w0.Y + 3), c, 1, foreground: true);
            }
            if (over == i)
                XeroMods.Tips.Set(i == 0
                    ? (on ? "Locked: it can't be moved, sized or reset here. Click to unlock it."
                          : "Lock its place: it can't be moved, sized or reset here (and a plugin window can't be dragged by itself) until you unlock it.")
                    : (on ? "Stand-in kept: its box stays here, faded, while the window isn't up, so you can place and size it any time. Click to let it go (its place and size stay)."
                          : "Keep a stand-in: its box stays here, faded, while the window isn't up, so you can place and size a window that only pops up now and then. It comes up where you left it."));
        }
    }

    private void DrawToolbar()
    {
        var display = Ui.DisplaySize;
        Ui.SetNextWindowPos(new Vector2(display.X / 2 - 230, 16), Cond.FirstUseEver);
        Ui.SetNextWindowBgAlpha(0.92f);
        var open = true;
        if (Ui.Begin("HUD Layout Editor###hud-editor-toolbar", ref open,
                WindowFlags.AlwaysAutoResize | WindowFlags.NoCollapse | WindowFlags.NoFocusOnAppearing))
        {
            _toolbarMin = Ui.WindowPos;
            _toolbarMax = _toolbarMin + Ui.WindowSize;
            XeroInput.Window(EditorName + "/toolbar", _toolbarMin, _toolbarMax);
            Ui.TextColored(Colors.Dim, "Drag a box to move it. Drag a corner, or scroll over it, to resize. Its icons: lock, stand-in.");
            Ui.TextColored(Colors.Dim, "Right-click a box to reset it. Hold Shift to stop snapping.");
            Ui.Separator();
            var elements = Elements(onlyDrawn: true);
            var sel = elements.FirstOrDefault(e => e.Id == _selected);
            if (sel != null)
            {
                Ui.Text(sel.Label);
                Ui.SameLine();
                var locked = sel.Locked;
                if (Ui.Checkbox("Lock##sel", ref locked))
                {
                    sel.Locked = locked;
                    Changed();
                }
                if (Ui.IsItemHovered())
                    XeroMods.Tips.Set("Keep it where it is: it can't be moved, sized or reset here (and a plugin window can't be dragged by itself) until you unlock it.");
                Ui.SameLine();
                var standIn = sel.StandIn;
                if (Ui.Checkbox("Stand-in##sel", ref standIn))
                {
                    sel.StandIn = standIn;
                    Changed();
                }
                if (Ui.IsItemHovered())
                    XeroMods.Tips.Set("Keep a faded stand-in of its box here while the window isn't up, so you can place and size a window that only pops up now and then. It comes up where you left it. Turn it off and the stand-in goes (its place and size stay).");
                Ui.BeginDisabled(sel.Locked);
                var scale = sel.Scale * 100;
                Ui.SetNextItemWidth(180);
                if (Ui.SliderFloat("Size##sel", ref scale, MinScale * 100, MaxScale * 100, "%.0f%%"))
                {
                    sel.Scale = Math.Clamp(scale / 100, MinScale, MaxScale);
                    Changed();
                }
                Ui.SameLine();
                var hidden = sel.Hidden;
                if (Ui.Checkbox("Hide##sel", ref hidden))
                {
                    PushUndo();
                    sel.Hidden = hidden;
                    Changed();
                }
                if (sel.Piece is { } piece)
                {
                    Ui.SameLine();
                    var click = piece.Clickable;
                    if (Ui.Checkbox("Clickable##sel", ref click))
                    {
                        piece.Clickable = click;
                        Changed();
                    }
                    if (Ui.IsItemHovered())
                        XeroMods.Tips.Set("Clicks on the moved piece go to it. Leave off for display-only pieces.");
                }
                if (Ui.Button("Reset this"))
                {
                    PushUndo();
                    sel.Offset = Vector2.Zero;
                    sel.Scale = 1;
                    if (sel.Panel != null)
                        sel.Panel.Place = null;
                    sel.Hidden = false;
                    Changed();
                }
                Ui.EndDisabled();
                Ui.SameLine();
            }
            else
            {
                Ui.TextDisabled("Click a box to select it.");
            }
            Ui.BeginDisabled(_undo.Count == 0);
            if (Ui.Button("Undo"))
                Undo();
            Ui.EndDisabled();
            Ui.SameLine();
            var snap = _config.Snap;
            if (Ui.Checkbox("Snap", ref snap))
            {
                _config.Snap = snap;
                Changed();
            }
            Ui.SameLine();
            if (Ui.Button("Done"))
                open = false;
            StatusLine();
        }
        else
        {
            _toolbarMin = _toolbarMax = Vector2.Zero;
        }
        Ui.End();
        if (!open)
            SetEditing(false);
    }

    private void StatusLine()
    {
        if (HudStatus() is { } s)
            Ui.TextColored(s.Color, s.Text);
    }

    /// <summary>What is keeping the HUD layout from working, if anything.</summary>
    private (string Text, Vector4 Color)? HudStatus()
    {
        switch (HudLayout.Status)
        {
            case HudLayoutStatus.Off:
                // ChaosGate 0.8.37 switches the hooks on for the next start when asked; the 0.8.36 core files read
                // overlay.ini only.
                return (_ctx.GetType().GetMethod("RequestHudLayout") != null
                    ? "Restart the game to turn HUD layout on."
                    : "HUD layout is off in overlay.ini ([hudlayout] enabled=0).", Colors.Warn);
            case HudLayoutStatus.OtherPlugin:
                return ("Another plugin controls the HUD layout.", Colors.Warn);
            case HudLayoutStatus.Starting:
                return ("Waiting for the game to draw its HUD...", Colors.Dim);
        }
        return null;
    }

    private void PieceRow(PieceSetting p, bool custom)
    {
        var locked = p.Locked;
        if (Ui.Checkbox("Lock", ref locked))
        {
            p.Locked = locked;
            Changed();
        }
        Ui.SameLine();
        Ui.BeginDisabled(p.Locked);
        var scale = p.Scale * 100;
        Ui.SetNextItemWidth(160);
        if (Ui.SliderFloat("##size", ref scale, MinScale * 100, MaxScale * 100, "%.0f%%"))
        {
            p.Scale = Math.Clamp(scale / 100, MinScale, MaxScale);
            Changed();
        }
        Ui.SameLine();
        var hidden = p.Hidden;
        if (Ui.Checkbox("Hide", ref hidden))
        {
            p.Hidden = hidden;
            Changed();
        }
        Ui.SameLine();
        var click = p.Clickable;
        if (Ui.Checkbox("Clickable", ref click))
        {
            p.Clickable = click;
            Changed();
        }
        Ui.SameLine();
        if (Ui.SmallButton("Reset"))
        {
            PushUndo();
            (p.OffsetX, p.OffsetY, p.Scale, p.Hidden) = (0, 0, 1, false);
            Changed();
        }
        Ui.EndDisabled();
        if (custom)
        {
            Ui.SameLine();
            if (Ui.SmallButton("Remove"))
            {
                PushUndo();
                _config.Pieces.Remove(p);
                Changed();
            }
            var name = p.Name;
            Ui.SetNextItemWidth(160);
            if (Ui.InputText("Name", ref name, 48))
            {
                p.Name = name;
                Changed();
            }
        }
    }

    private void PanelRow(PanelSetting p)
    {
        var locked = p.Locked;
        if (Ui.Checkbox("Lock", ref locked))
        {
            p.Locked = locked;
            Changed();
        }
        Ui.SameLine();
        Ui.BeginDisabled(p.Locked);
        var scale = p.Scale * 100;
        Ui.SetNextItemWidth(160);
        if (Ui.SliderFloat("##size", ref scale, MinScale * 100, MaxScale * 100, "%.0f%%"))
        {
            p.Scale = Math.Clamp(scale / 100, MinScale, MaxScale);
            Changed();
        }
        Ui.SameLine();
        var hidden = p.Hidden;
        if (Ui.Checkbox("Hide", ref hidden))
        {
            p.Hidden = hidden;
            Changed();
        }
        Ui.SameLine();
        if (Ui.SmallButton("Reset"))
        {
            PushUndo();
            (p.OffsetX, p.OffsetY, p.Scale, p.Hidden, p.Place) = (0, 0, 1, false, null);
            Changed();
        }
        Ui.EndDisabled();
    }
}
