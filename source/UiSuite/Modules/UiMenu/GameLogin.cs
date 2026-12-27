using System.Numerics;

namespace UiMenu;

/// <summary>
/// The login box as the Main menu part reads it (ScreenHook.ReadLogin), for Windows+ (as <see cref="GateView"/>): while
/// Windows+ wants it (<see cref="GameLogin.Want"/>), this is filled instead of UI Suite's own login box. Of the Password
/// row only how many characters the game holds is here, never the characters. The game keeps the box and every key;
/// the actions are the Main menu part's key presses.
/// </summary>
internal sealed class LoginPlusView
{
    public double At = -10;
    public string User = "", Status = "";
    /// <summary>Random runes, one per character of the Password row (a new one for each character typed).</summary>
    public readonly List<uint> Glyphs = new();
    /// <summary>Players Online (-1: not known yet).</summary>
    public int Players = -1;
    /// <summary>The game's focused row: 0 Username, 1 Password.</summary>
    public int Focus;
    /// <summary>Logging in (no caret); Reset Password; its Confirm step.</summary>
    public bool Busy, Reset, Confirm;
    /// <summary>The game's box: its top left and size (screen pixels), and its text size there.</summary>
    public Vector2 Anchor, Size;
    public float Body = 16f;

    public Func<int, bool> PressNow = _ => false;
    public int ConfirmKey = 0x0D;
}

internal static class GameLogin
{
    /// <summary>When Windows+ last said it draws the login box (each frame it does); good for a quarter second.</summary>
    public static double WantAt = -10;
    public static readonly LoginPlusView View = new();
    /// <summary>The Main menu part's reading of the login hook, for Windows+' settings page ("" while it isn't running).</summary>
    public static string Status = "";
    public static double StatusAt = -10;

    public static void Want(double now) => WantAt = now;
    public static bool Wanted(double now) => now - WantAt < 0.25 && now >= WantAt;
    /// <summary>The view was filled this frame or the last.</summary>
    public static bool Fresh(double now) => now - View.At < 0.1 && now >= View.At;
}
