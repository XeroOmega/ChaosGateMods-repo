namespace UiMenu;

/// <summary>
/// Where the title art (THE WORLD logo and the sword, Plugin.TitleArt) is drawn: inside Title Bars' window, after its
/// frame, so the art sits over the frame's lines and under every menu window. Title Bars draws before UI Menu each
/// frame and calls <see cref="DrawHere"/>; when it didn't this frame (its edges off or not shown), UI Menu draws the art
/// in a window of its own instead.
/// </summary>
internal static class TitleArtHost
{
    /// <summary>Set by UI Menu while the art is shown: draws it into the current window.</summary>
    public static Action? Draw;

    /// <summary>The game time Title Bars last drew the art at.</summary>
    public static double HostedAt = -1;

    /// <summary>Title Bars, inside its window: the art drawn there this frame.</summary>
    public static void DrawHere(double now)
    {
        var d = Draw;
        if (d == null)
            return;
        HostedAt = now;
        d();
    }
}
