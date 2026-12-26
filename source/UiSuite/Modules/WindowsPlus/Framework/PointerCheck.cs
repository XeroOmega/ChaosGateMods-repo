using System.Numerics;
using System.Runtime.InteropServices;
using ChaosGate;

namespace WindowsPlus;

/// <summary>
/// Whether the overlay's pointer (ImGui's) is where the system's cursor is, so a click lands on the button under the
/// mouse. After the game lost and got back its focus (another window in front), ImGui can keep a pointer from before
/// for a frame or more; a click then hit the button at the old place (the gate's Warp instead of Word List). A click is
/// taken only while the two agree. Without a game window (the harness) it always agrees.
/// </summary>
internal static partial class PointerCheck
{
    /// <summary>Set by Windows+ each frame: the game's window.</summary>
    public static nint GameWindow;
    /// <summary>How far apart the two may be, in display pixels.</summary>
    public const float Slack = 6f;

    /// <summary>The last check, for Mod Tools: the overlay's pointer, the system's (in display pixels), and the gap.</summary>
    public static string Last { get; private set; } = "not checked yet";

    public static bool Agrees()
    {
        var ui = Ui.MousePos;
        if (GameWindow == 0 || !GetCursorPos(out var p) || !ScreenToClient(GameWindow, ref p) || !GetClientRect(GameWindow, out var rc))
        {
            Last = "no game window (taken as agreeing)";
            return true;
        }
        var cw = rc.Right - rc.Left;
        var ch = rc.Bottom - rc.Top;
        var disp = Ui.DisplaySize;
        if (cw <= 0 || ch <= 0 || disp.X <= 0 || disp.Y <= 0)
        {
            Last = "no client size (taken as agreeing)";
            return true;
        }
        // The overlay may draw at another size than the window's client area: the cursor scaled into its pixels.
        var os = new Vector2(p.X * disp.X / cw, p.Y * disp.Y / ch);
        var gap = Vector2.Distance(os, ui);
        Last = $"overlay {ui.X:0},{ui.Y:0}, system {os.X:0},{os.Y:0}, {gap:0} px apart";
        return gap <= Slack;
    }

    /// <summary>The system's cursor in the overlay's pixels (null without a game window).</summary>
    public static Vector2? SystemCursor()
    {
        if (GameWindow == 0 || !GetCursorPos(out var p) || !ScreenToClient(GameWindow, ref p) || !GetClientRect(GameWindow, out var rc))
            return null;
        var cw = rc.Right - rc.Left;
        var ch = rc.Bottom - rc.Top;
        var disp = Ui.DisplaySize;
        if (cw <= 0 || ch <= 0)
            return null;
        return new Vector2(p.X * disp.X / cw, p.Y * disp.Y / ch);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point p);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ScreenToClient(nint hwnd, ref Point p);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(nint hwnd, out Rect r);
}
