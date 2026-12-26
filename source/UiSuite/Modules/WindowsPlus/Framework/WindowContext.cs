using System.Numerics;
using ChaosGate;
using UiMenu;

namespace WindowsPlus;

/// <summary>
/// What a window and its modules get each frame: the time, the window's scale and text size, UI Suite's palette and
/// fonts, its alpha (open / close motion), the mouse, and the small event bus modules talk through (the list's lit row
/// to the inspector) without knowing each other.
/// </summary>
internal sealed class WindowContext
{
    public double Now;
    public float Dt;
    /// <summary>Pixels per unit at the window's scale (HUD Layout Editor scale included).</summary>
    public float S = 1f;
    /// <summary>The window look's text size (UI Suite's Windows page).</summary>
    public float Tk = 1f;
    public float Alpha = 1f;
    public MenuColors.Palette Pal = MenuColors.Vanilla;
    /// <summary>The template every Windows+ window follows (sizes, scroll boxes, look, motion).</summary>
    public WindowTemplate T = WindowTemplate.Default;
    /// <summary>A dimming module (a confirm) is up: everything but it takes no clicks.</summary>
    public bool Dimmed;
    /// <summary>The window is rolling up after its game window went: drawn, never clicked.</summary>
    public bool Closing;
    public readonly WindowEvents Events = new();

    /// <summary>The body text size in pixels.</summary>
    public float Fs => 16f * S * Tk * T.TextScale;
    public float LineH => Fs * 1.35f;

    // ---- Painting in UI Suite's look (the menu's art: plate, edge and trim, lit row) ----

    public Vector4 A(Vector4 c, float a = 1f) => c with { W = c.W * a * Alpha };

    public void Plate(RectF r) => Draw.RectFilled(r.Min, r.Max, A(Pal.Plate, Pal.PlateAlpha), T.Rounding * S);

    public void Edge(RectF r)
    {
        Draw.Rect(r.Min, r.Max, A(Pal.Edge), T.Rounding * S, 2f * S);
        Draw.Rect(r.Min + new Vector2(3, 3) * S, r.Max - new Vector2(3, 3) * S, A(Pal.Trim, 0.55f), MathF.Max(0, T.Rounding - 2) * S, 1f * S);
    }

    /// <summary>The lit row: a filled bar with a bright rim and a diamond at its left (as the menu's cursor bar).</summary>
    public void LitRow(RectF r, float a = 1f)
    {
        if (T.LitStyle == "Gradient")
        {
            // The classic look: a fade from the row's ends.
            Draw.Gradient(r.Min, r.Max, A(Pal.Highlight, 0.85f * a), A(Pal.Highlight, 0.15f * a), A(Pal.Highlight, 0.15f * a), A(Pal.Highlight, 0.85f * a));
            if (T.Diamond)
                Draw.Diamond(new Vector2(r.X + 9f * S, r.Y + r.H / 2), 4f * S, A(Pal.TrimBright, a));
            return;
        }
        Draw.RectFilled(r.Min, r.Max, A(Pal.Highlight, 0.9f * a), 4f * S);
        Draw.Rect(r.Min, r.Max, A(Pal.TrimBright, a), 4f * S, 1.25f * S);
        if (T.Diamond)
            Draw.Diamond(new Vector2(r.X + 9f * S, r.Y + r.H / 2), 3f * S, A(Pal.TrimBright, a));
    }

    /// <summary>A row under the mouse (not lit by the game): a faint fill.</summary>
    public void HoverRow(RectF r)
    {
        if (T.HoverFill)
            Draw.RectFilled(r.Min, r.Max, A(Pal.Highlight, 0.28f), 4f * S);
    }

    /// <summary>A row's height: the text line and the template's row padding.</summary>
    public float RowH(float extra = 0) => MathF.Round(LineH + (T.RowPad + extra) * S);

    public void Divider(float x0, float x1, float y) => Draw.Line(new Vector2(x0, y), new Vector2(x1, y), A(Pal.Line, 0.7f), 1f * S);

    public Vector2 Measure(string t, float size = 0, Font font = Font.Body) => SuiteText.Measure(t, font, size > 0 ? size : Fs);

    public void Text(Vector2 p, string t, Vector4 c, float size = 0, Font font = Font.Body) =>
        SuiteText.Text(p, A(c), t, font, size > 0 ? size : Fs);

    /// <summary>Text right-aligned to <paramref name="right"/>.</summary>
    public void TextRight(float right, float y, string t, Vector4 c, float size = 0)
    {
        var w = Measure(t, size).X;
        Text(new Vector2(right - w, y), t, c, size);
    }

    /// <summary>A small button (a key cap, + / -, a page arrow): its plate, its rim lit while hovered.</summary>
    public void Button(RectF r, string label, bool hovered, bool enabled = true, float size = 0)
    {
        var fs = size > 0 ? size : Fs * 0.85f;
        Draw.RectFilled(r.Min, r.Max, A(hovered && enabled ? Pal.Highlight : Pal.Plate, enabled ? 0.95f : 0.5f), 4f * S);
        Draw.Rect(r.Min, r.Max, A(hovered && enabled ? Pal.TrimBright : Pal.Line, enabled ? 1f : 0.4f), 4f * S, 1f * S);
        var ts = Measure(label, fs);
        Text(r.Min + (r.Size - ts) / 2, label, enabled ? Pal.Text : Pal.TextDim with { W = 0.5f }, fs);
    }

    /// <summary>Wraps <paramref name="text"/> to <paramref name="width"/> pixels (words, then characters for a word
    /// longer than the line); paragraphs at line breaks.</summary>
    public List<string> Wrap(string text, float width, float size = 0)
    {
        var lines = new List<string>();
        foreach (var para in text.Replace("\r", "").Split('\n'))
        {
            var line = "";
            foreach (var word in para.Split(' '))
            {
                var tryLine = line.Length == 0 ? word : line + " " + word;
                if (Measure(tryLine, size).X <= width || line.Length == 0 && Measure(word, size).X <= width)
                {
                    line = tryLine;
                    continue;
                }
                if (line.Length > 0)
                    lines.Add(line);
                line = "";
                // A word longer than the line: cut it.
                var w = word;
                while (Measure(w, size).X > width && w.Length > 1)
                {
                    var n = w.Length - 1;
                    while (n > 1 && Measure(w[..n], size).X > width)
                        n--;
                    lines.Add(w[..n]);
                    w = w[n..];
                }
                line = w;
            }
            lines.Add(line);
        }
        return lines;
    }
}

/// <summary>Modules tell each other what is selected or under the mouse, by module id.</summary>
internal sealed class WindowEvents
{
    private readonly Dictionary<string, int> _selected = new(), _hovered = new();

    public void Select(string module, int index) => _selected[module] = index;
    public int Selected(string module) => _selected.TryGetValue(module, out var i) ? i : -1;
    public void Hover(string module, int index) => _hovered[module] = index;
    public int Hovered(string module) => _hovered.TryGetValue(module, out var i) ? i : -1;
    /// <summary>The one to show: the hovered one, else the selected one.</summary>
    public int Focus(string module) => Hovered(module) is var h and >= 0 ? h : Selected(module);
    public void ClearHover() => _hovered.Clear();
}

/// <summary>What a module reports while it draws: its clickable parts, each with what a click does.</summary>
internal sealed class ModuleOutput
{
    internal readonly List<(string Id, RectF Rect, IGameAction Action, string Label)> Slots = new();
    /// <summary>The module wants the mouse wheel while the mouse is over it (it scrolls).</summary>
    public bool TakesWheel;

    /// <summary>A clickable part, in screen pixels; <paramref name="id"/> is stable within the module ("Row3").</summary>
    public void Slot(string id, RectF rect, IGameAction action, string? label = null) => Slots.Add((id, rect, action, label ?? action.Label));
}

/// <summary>A part of a window: draws itself in the region it is given and reports its clickable parts.</summary>
internal interface IWindowModule
{
    string Id { get; }
    Dock Dock { get; }
    /// <summary>It dims the rest and takes the clicks alone while it is up (a confirm).</summary>
    bool Dims { get; }
    LayoutRequest Measure(WindowContext c, float offeredWidth);
    /// <summary>Draws in <paramref name="region"/> (screen pixels). <paramref name="hot"/>: the slot id under the mouse
    /// last frame (this module's, or null).</summary>
    void Render(WindowContext c, RectF region, ModuleOutput o, string? hot);
    /// <summary>Mouse wheel notches over it (positive: up).</summary>
    void Wheel(int notches) { }
}
