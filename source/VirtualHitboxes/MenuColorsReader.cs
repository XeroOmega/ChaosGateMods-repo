using System.Numerics;

namespace VirtualHitboxes;

/// <summary>The mouse-over colours: UI Suite's menu palette when it publishes one ("UiMenu.Palette"), else MenuSkin's
/// highlight, else a neutral teal. Read again every two seconds, so a theme change or a plugin starting later shows.</summary>
internal sealed class MenuColorsReader
{
    private static readonly Vector4 DefaultHighlight = new(0.20f, 0.62f, 0.70f, 1f);
    private static readonly Vector4 DefaultEdge = new(0.55f, 0.85f, 0.95f, 1f);
    private static readonly Vector4 DefaultText = new(0.92f, 0.95f, 0.98f, 1f);

    private double _next;

    public Vector4 Highlight { get; private set; } = DefaultHighlight;
    public Vector4 Edge { get; private set; } = DefaultEdge;
    public Vector4 Text { get; private set; } = DefaultText;

    public void Probe(double now)
    {
        if (now < _next)
            return;
        _next = now + 2;
        if (AppDomain.CurrentDomain.GetData("UiMenu.Palette") is Dictionary<string, float[]> p)
        {
            Highlight = Read(p, "Highlight") ?? DefaultHighlight;
            Edge = Read(p, "TrimBright") ?? Read(p, "Edge") ?? DefaultEdge;
            Text = Read(p, "Text") ?? DefaultText;
            return;
        }
        if (VirtualHitboxesLink.MenuSkinHighlight is { } h)
        {
            Highlight = h with { W = 1f };
            Edge = Vector4.Lerp(h, Vector4.One, 0.45f) with { W = 1f };
            Text = DefaultText;
            return;
        }
        (Highlight, Edge, Text) = (DefaultHighlight, DefaultEdge, DefaultText);
    }

    private static Vector4? Read(Dictionary<string, float[]> p, string key) =>
        p.TryGetValue(key, out var c) && c is { Length: >= 4 } ? new Vector4(c[0], c[1], c[2], c[3]) : null;
}
