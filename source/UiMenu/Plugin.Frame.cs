using System.Numerics;
using ChaosGate;

namespace UiMenu;

public sealed partial class Plugin
{
    // UI Suite 1.5.0 or later publishes its chosen window frame here: (min, max, alpha) → true when drawn (Default: false).
    private const string WindowFrameKey = "UiSuite.WindowFrame.Draw";

    private bool _framed;
    private readonly Stack<(Vector2 Min, Vector2 Max, float Alpha)> _frameAt = new();

    /// <summary>The window's edge and trim, like the game's menu art; with a UI Suite window frame chosen, the frame is
    /// drawn instead, last (over the window's content at the edge).</summary>
    private void DrawEdge(Vector2 pos, Vector2 max, float s, MenuColors.Palette pal, float a)
    {
        _frameAt.Push((pos, max, a));
        if (_framed)
            return;
        ChaosGate.Draw.Rect(pos, max, pal.Edge with { W = a }, 6f * s, 2f * s);
        ChaosGate.Draw.Rect(pos + new Vector2(3, 3) * s, max - new Vector2(3, 3) * s, pal.Trim with { W = 0.55f * a }, 4f * s, 1f * s);
    }

    /// <summary>Call before Ui.End: the chosen frame round the window whose edge was drawn.</summary>
    private void DrawWindowFrame()
    {
        if (!_frameAt.TryPop(out var f))
            return;
        _framed = AppDomain.CurrentDomain.GetData(WindowFrameKey) is Func<Vector2, Vector2, float, bool> draw && SafeFrame(draw, f);
    }

    private static bool SafeFrame(Func<Vector2, Vector2, float, bool> draw, (Vector2 Min, Vector2 Max, float Alpha) f)
    {
        try { return draw(f.Min, f.Max, f.Alpha); }
        catch (Exception) { return false; }
    }
}
