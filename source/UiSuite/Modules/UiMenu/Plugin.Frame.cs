using System.Numerics;
using ChaosGate;
using UiSuite;

namespace UiMenu;

internal sealed partial class Plugin
{
    // The window being drawn (UI Suite's window looks: its own frame and text size) and its text size.
    private string _lookKey = "menu";
    private float _tk = 1f;
    private readonly HashSet<string> _framed = new();
    private readonly Stack<(Vector2 Min, Vector2 Max, float Alpha, string Key)> _frameAt = new();

    /// <summary>Starts drawing one of the menu's windows: its frame and text size follow that window's look.</summary>
    private void Look(string key)
    {
        _lookKey = key;
        _tk = WindowLooks.Text(key);
    }

    /// <summary>The window's edge and trim, like the game's menu art; with a UI Suite window frame chosen, the frame is
    /// drawn instead, last (over the window's content at the edge).</summary>
    private void DrawEdge(Vector2 pos, Vector2 max, float s, MenuColors.Palette pal, float a)
    {
        _frameAt.Push((pos, max, a, _lookKey));
        if (_framed.Contains(_lookKey))
            return;
        ChaosGate.Draw.Rect(pos, max, pal.Edge with { W = a }, 6f * s, 2f * s);
        ChaosGate.Draw.Rect(pos + new Vector2(3, 3) * s, max - new Vector2(3, 3) * s, pal.Trim with { W = 0.55f * a }, 4f * s, 1f * s);
    }

    /// <summary>Call before Ui.End: the chosen frame round the window whose edge was drawn, and the window's Look button
    /// while the Insert menu is open.</summary>
    private void DrawWindowFrame()
    {
        if (!_frameAt.TryPop(out var f))
            return;
        bool drawn;
        try { drawn = WindowFrames.Draw(f.Key, f.Min, f.Max, f.Alpha); }
        catch (Exception) { drawn = false; }
        if (drawn)
            _framed.Add(f.Key);
        else
            _framed.Remove(f.Key);
        WindowLooks.LookButton(f.Key);
    }
}
