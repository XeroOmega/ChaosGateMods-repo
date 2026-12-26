using System.Text.Json.Serialization;

namespace HudEditor;

/// <summary>A window's move that fits every screen size and shape. The move is kept as a fraction of the screen's height
/// (so it grows and shrinks with the picture), tied to the point of the screen the window was dropped near: its left
/// edge, centre or right edge (and top, middle or bottom), by which third of the screen the window's centre was in. Where
/// the window's own plugin puts it at another screen shape is followed the same way: a window the plugin puts at the left
/// edge and the player moved to the middle stays in the middle on a narrower screen.</summary>
// "NaN" is written for a place not learned yet (ChaosGate's config options don't allow it otherwise).
[JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)]
public sealed class PanelPlace
{
    /// <summary>The screen point the window is tied to, as a fraction of the screen's width and height: 0, 0.5 or 1.</summary>
    public float AnchorX { get; set; }
    public float AnchorY { get; set; }
    /// <summary>The move, in screen heights.</summary>
    public float MoveX { get; set; }
    public float MoveY { get; set; }
    /// <summary>Where the plugin had the window (its top-left before the move) from the anchor, in screen heights, when
    /// the move was set. NaN: not known yet (a move from an older config), taken from where the plugin first draws it.</summary>
    public float StockX { get; set; } = float.NaN;
    public float StockY { get; set; } = float.NaN;

    /// <summary>The third of the screen a point is in, as an anchor: 0, 0.5 or 1.</summary>
    public static float AnchorOf(float at, float size) => at < size / 3 ? 0 : at > size * 2 / 3 ? 1 : 0.5f;

    /// <summary>A move set at this screen size: the window's pixel move, where the plugin had it, where it is now (its
    /// moved centre picks the anchor when <paramref name="keep"/> has none).</summary>
    public static PanelPlace From(System.Numerics.Vector2 offset, System.Numerics.Vector2 stock, System.Numerics.Vector2 centre,
        System.Numerics.Vector2 screen, PanelPlace? keep = null)
    {
        var p = new PanelPlace
        {
            AnchorX = keep?.AnchorX ?? AnchorOf(centre.X, screen.X),
            AnchorY = keep?.AnchorY ?? AnchorOf(centre.Y, screen.Y),
            MoveX = offset.X / screen.Y,
            MoveY = offset.Y / screen.Y,
        };
        p.StockX = (stock.X - p.AnchorX * screen.X) / screen.Y;
        p.StockY = (stock.Y - p.AnchorY * screen.Y) / screen.Y;
        return p;
    }

    /// <summary>A move from an older config's pixels, made at <paramref name="madeAt"/>; where the plugin had the window is
    /// taken when it is next drawn.</summary>
    public static PanelPlace FromPixels(float x, float y, System.Numerics.Vector2 madeAt) =>
        new() { AnchorX = 0.5f, AnchorY = 0.5f, MoveX = x / madeAt.Y, MoveY = y / madeAt.Y };

    public bool StockKnown => float.IsFinite(StockX) && float.IsFinite(StockY);

    /// <summary>Takes where the plugin has the window now as where it had it when the move was set (an older config's),
    /// and the anchor from where the moved window's centre is.</summary>
    public void LearnStock(System.Numerics.Vector2 stock, System.Numerics.Vector2 centre, System.Numerics.Vector2 screen)
    {
        AnchorX = AnchorOf(centre.X, screen.X);
        AnchorY = AnchorOf(centre.Y, screen.Y);
        StockX = (stock.X - AnchorX * screen.X) / screen.Y;
        StockY = (stock.Y - AnchorY * screen.Y) / screen.Y;
    }

    /// <summary>The pixel move at this screen size, for a window the plugin has at <paramref name="stock"/> (top-left).</summary>
    public System.Numerics.Vector2 Offset(System.Numerics.Vector2 stock, System.Numerics.Vector2 screen)
    {
        var h = screen.Y;
        if (!StockKnown)
            return new System.Numerics.Vector2(MoveX, MoveY) * h;
        // Where the window would have been had the plugin kept it at the same place from the anchor, less where it has it.
        var x = MoveX * h + AnchorX * screen.X + StockX * h - stock.X;
        var y = MoveY * h + AnchorY * screen.Y + StockY * h - stock.Y;
        return new System.Numerics.Vector2(x, y);
    }
}
