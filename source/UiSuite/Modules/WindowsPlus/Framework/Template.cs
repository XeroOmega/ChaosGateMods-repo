using System.Numerics;
using UiMenu;

namespace WindowsPlus;

/// <summary>What kind of part a module is, for the template (its place is set per kind, so one setting moves the
/// command column of every window).</summary>
internal enum ModuleRole { Commands, List, Text, Inspector, Status, Quantity, Confirm, Other }

/// <summary>A module kind's place in the template: its column (null: where the window puts it), its order within the
/// column (lower first; ties keep the window's order) and whether it is shown.</summary>
public sealed class ModulePlace
{
    /// <summary>"" (the window's own), "Left", "Body", "Right" or "Bottom".</summary>
    public string Dock { get; set; } = "";
    public int Order { get; set; }
    public bool Shown { get; set; } = true;
}

/// <summary>How a scroll box shows that it scrolls.</summary>
public enum ScrollStyle { Bar, Arrows, Both, None }

/// <summary>
/// The look and arrangement every Windows+ window follows (sizes in units at the window's scale; colours on top of Menu
/// Colours). A preset is a name and one of these, kept in Windows+' settings; "Default" is these defaults and can't be
/// edited. Keys (property names) are only added, never changed. Every value is clamped by <see cref="Clamp"/> on load.
/// </summary>
public sealed class WindowTemplate
{
    // ---- Layout of modules ----
    /// <summary>Per module kind (ModuleRole name): its place. Missing: where the window puts it.</summary>
    public Dictionary<string, ModulePlace> Places { get; set; } = new();

    // ---- Sizes and spacing (units) ----
    public float Header { get; set; } = 34f;
    public float Footer { get; set; } = 30f;
    public float Pad { get; set; } = 8f;
    public float Gap { get; set; } = 6f;
    public float MinWidth { get; set; } = 220f;
    /// <summary>Extra height of a row (command, list) over the text line.</summary>
    public float RowPad { get; set; } = 7f;
    /// <summary>Text size, on top of the look's.</summary>
    public float TextScale { get; set; } = 1f;
    /// <summary>The window's size, on top of the look's.</summary>
    public float Scale { get; set; } = 1f;
    public float Rounding { get; set; } = 6f;

    // ---- Scroll boxes ----
    public ScrollStyle Scroll { get; set; } = ScrollStyle.Bar;
    /// <summary>The bar's width (units).</summary>
    public float BarWidth { get; set; } = 3f;
    /// <summary>Rows (lines) one wheel notch moves.</summary>
    public int WheelRows { get; set; } = 2;
    /// <summary>The most rows a list shows before it scrolls (0: as many as the window's height allows).</summary>
    public int MaxRows { get; set; } = 0;
    /// <summary>The fewest rows a list keeps when the window is short.</summary>
    public int MinRows { get; set; } = 4;
    /// <summary>The bar's thumb can be dragged (the view only, never the game's cursor).</summary>
    public bool DragBar { get; set; } = true;

    // ---- Look and colours (on top of Menu Colours) ----
    /// <summary>The plate's opacity, times Menu Colours'.</summary>
    public float PlateOpacity { get; set; } = 1f;
    /// <summary>Colour overrides as "#RRGGBB" or "#RRGGBBAA"; "" keeps Menu Colours'.</summary>
    public string Plate { get; set; } = "";
    public string Edge { get; set; } = "";
    public string Highlight { get; set; } = "";
    public string Text { get; set; } = "";
    public string Heading { get; set; } = "";
    /// <summary>The lit row's diamond.</summary>
    public bool Diamond { get; set; } = true;
    /// <summary>A faint fill under the mouse.</summary>
    public bool HoverFill { get; set; } = true;
    /// <summary>The header's gradient band.</summary>
    public bool HeaderBand { get; set; } = true;
    /// <summary>The lit row: "Bar" (a filled bar with a bright rim, Windows+'s) or "Gradient" (the classic fade from the
    /// row's ends).</summary>
    public string LitStyle { get; set; } = "Bar";
    /// <summary>Key hints in a footer line ("Esc: Back").</summary>
    public bool FooterHints { get; set; } = true;

    // ---- Motion (seconds; 0: at once) ----
    public float OpenTime { get; set; } = Motion.OpenTime;
    public float CloseTime { get; set; } = Motion.CloseTime;
    public float ResizeTime { get; set; } = Motion.ResizeTime;
    /// <summary>Opening unrolls out of the header (off: the whole window fades in).</summary>
    public bool Unroll { get; set; } = true;
    public bool Fade { get; set; } = true;

    public static readonly WindowTemplate Default = new();

    public WindowTemplate Copy()
    {
        var t = (WindowTemplate)MemberwiseClone();
        t.Places = Places.ToDictionary(p => p.Key, p => new ModulePlace { Dock = p.Value.Dock, Order = p.Value.Order, Shown = p.Value.Shown });
        return t;
    }

    /// <summary>Everything in range (a hand-edited file can't break a window).</summary>
    public WindowTemplate Clamp()
    {
        static float F(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        Header = F(Header, 20f, 80f, 34f);
        Footer = F(Footer, 16f, 60f, 30f);
        Pad = F(Pad, 0f, 32f, 8f);
        Gap = F(Gap, 0f, 32f, 6f);
        MinWidth = F(MinWidth, 120f, 800f, 220f);
        RowPad = F(RowPad, 0f, 30f, 7f);
        TextScale = F(TextScale, 0.6f, 2f, 1f);
        Scale = F(Scale, 0.5f, 2.5f, 1f);
        Rounding = F(Rounding, 0f, 20f, 6f);
        BarWidth = F(BarWidth, 1f, 16f, 3f);
        WheelRows = Math.Clamp(WheelRows, 1, 20);
        MaxRows = Math.Clamp(MaxRows, 0, 100);
        MinRows = Math.Clamp(MinRows, 1, 20);
        PlateOpacity = F(PlateOpacity, 0f, 1.5f, 1f);
        OpenTime = F(OpenTime, 0f, 2f, Motion.OpenTime);
        CloseTime = F(CloseTime, 0f, 2f, Motion.CloseTime);
        ResizeTime = F(ResizeTime, 0f, 1f, Motion.ResizeTime);
        if (!Enum.IsDefined(Scroll))
            Scroll = ScrollStyle.Bar;
        Places ??= new();
        foreach (var k in Places.Keys.ToList())
            if (Places[k] == null || !Enum.TryParse<ModuleRole>(k, out _))
                Places.Remove(k);
        foreach (var p in Places.Values)
        {
            p.Dock ??= "";
            if (p.Dock is not ("" or "Left" or "Body" or "Right" or "Bottom"))
                p.Dock = "";
            p.Order = Math.Clamp(p.Order, -99, 99);
        }
        if (LitStyle is not ("Bar" or "Gradient"))
            LitStyle = "Bar";
        Plate = Hex(Plate);
        Edge = Hex(Edge);
        Highlight = Hex(Highlight);
        Text = Hex(Text);
        Heading = Hex(Heading);
        return this;
    }

    private static string Hex(string? s) => ParseColour(s) is null ? "" : s!.Trim();

    public static Vector4? ParseColour(string? s)
    {
        s = s?.Trim().TrimStart('#');
        if (s is not { Length: 6 or 8 } || !uint.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var v))
            return null;
        if (s.Length == 6)
            v = (v << 8) | 0xFF;
        return new Vector4(((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
    }

    public static string ToHex(Vector4 c) =>
        $"#{(int)MathF.Round(c.X * 255):X2}{(int)MathF.Round(c.Y * 255):X2}{(int)MathF.Round(c.Z * 255):X2}"
        + (c.W < 0.999f ? $"{(int)MathF.Round(c.W * 255):X2}" : "");

    /// <summary>Menu Colours' palette with this template's colours over it.</summary>
    internal MenuColors.Palette Apply(MenuColors.Palette p)
    {
        Vector4 O(string hex, Vector4 v) => ParseColour(hex) ?? v;
        return p with
        {
            Plate = O(Plate, p.Plate),
            Edge = O(Edge, p.Edge),
            Highlight = O(Highlight, p.Highlight),
            Text = O(Text, p.Text),
            TrimBright = O(Heading, p.TrimBright),
            PlateAlpha = Math.Clamp(p.PlateAlpha * PlateOpacity, 0f, 1f),
        };
    }

    internal ShellMetrics Metrics(float s, bool footer) =>
        new(Header * s, footer ? Footer * s : 0f, Pad * s, Gap * s, MinWidth * s);

    internal static ModuleRole RoleOf(IWindowModule m) => m switch
    {
        ActionList => ModuleRole.Commands,
        ItemList => ModuleRole.List,
        TextReader => ModuleRole.Text,
        Inspector => ModuleRole.Inspector,
        Quantity => ModuleRole.Quantity,
        Confirm => ModuleRole.Confirm,
        IHasRole r => r.Role,
        _ => ModuleRole.Other,
    };

    /// <summary>The window's modules as this template places them: hidden ones left out, docks swapped, and each column
    /// sorted by order (stable). Overlays (a confirm) stay where they are and are never hidden: the game step needs them.</summary>
    internal List<(IWindowModule Module, Dock Dock)> Arrange(IReadOnlyList<IWindowModule> modules)
    {
        var list = new List<(IWindowModule Module, Dock Dock, int Order, int Index)>();
        for (var i = 0; i < modules.Count; i++)
        {
            var m = modules[i];
            var dock = m.Dock;
            var order = 0;
            if (dock != Dock.Overlay && !m.Dims && Places.TryGetValue(RoleOf(m).ToString(), out var p))
            {
                if (!p.Shown && RoleOf(m) is not (ModuleRole.Confirm or ModuleRole.Quantity))
                    continue;
                if (Enum.TryParse<Dock>(p.Dock, out var d) && d != Dock.Overlay)
                    dock = d;
                order = p.Order;
            }
            list.Add((m, dock, order, i));
        }
        return list.OrderBy(x => x.Order).ThenBy(x => x.Index).Select(x => (x.Module, x.Dock)).ToList();
    }
}

/// <summary>A module that names its kind itself (a flow's own module, such as the gate's STATUS).</summary>
internal interface IHasRole
{
    ModuleRole Role { get; }
}

/// <summary>A named template in Windows+' settings.</summary>
public sealed class TemplatePreset
{
    public string Name { get; set; } = "";
    public WindowTemplate Template { get; set; } = new();
}
