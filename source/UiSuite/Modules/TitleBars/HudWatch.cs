using StatusLayout;

namespace TitleBars;

/// <summary>
/// Tells whether the game's in-world HUD is being drawn. In UI Suite this reads the shared HUD reader (the Status
/// Effects part's small hook before the game's HUD draw calls), so Title Screen Black Bars no longer takes one of
/// ChaosGate's four memory watch slots. The HUD is drawn only once you are in a town or field. Nothing in the game is
/// changed.
/// </summary>
internal sealed class HudWatch
{
    private readonly GameData _data;

    public HudWatch(GameData data) => _data = data;

    public string Status => _data.Status;
    /// <summary>The HUD hook is in, so <see cref="Live"/> can be trusted.</summary>
    public bool Working => _data.Hooks > 0;
    /// <summary>The HUD was drawn with your own entry this frame (within half a second).</summary>
    public bool Live => _data.Live;
}
