using System.Numerics;

namespace UiMenu;

/// <summary>
/// The World screen's menu (LOBBY / GUILD / BBS / RANKING / QUIT) as the Main menu part reads it, for Windows+ (as
/// <see cref="LoginPlusView"/>): while Windows+ wants it (<see cref="GameWorld.Want"/>), the game's menu stays hidden
/// and this is filled instead of UI Suite's own list and help bar. The game keeps its cursor and keys.
/// </summary>
internal sealed class WorldPlusView
{
    public double At = -10;
    public readonly List<string> Entries = new();
    /// <summary>The game's cursor (0 LOBBY .. 4 QUIT).</summary>
    public int Cursor = -1;
    /// <summary>The game's help line for the lit entry ("Join a Lobby").</summary>
    public string Help = "";
    /// <summary>Where the game's menu is: its top left and size (screen pixels), and the text size there.</summary>
    public Vector2 Anchor, Size;
    public float Body = 16f;

    public Func<int, bool> PressNow = _ => false;
    public Action<int> Press = _ => { };
    public int ConfirmKey = 0x0D, BackKey = 0x1B;
}

/// <summary>
/// Character select as the Main menu part reads it, for Windows+: the card (the character's name as its title, the
/// details, the equipment), Start / Delete with the game's cursor, and a question ("Start this character?", "Return to
/// the desktop?") with Confirm / Cancel and its cursor. The game's lists, cursor bars and question panel stay hidden
/// while Windows+ draws them; the character model stays the game's.
/// </summary>
internal sealed class CharsPlusView
{
    public double At = -10;
    public string Title = "";
    public readonly List<string> Details = new(), Items = new();
    public string EquipHeading = "";
    /// <summary>Start / Delete (empty: none up) and the game's cursor in them (-1: not read).</summary>
    public readonly List<string> Commands = new();
    public int CommandCursor = -1;
    /// <summary>The question ("" none) and its choices, with the game's cursor in them.</summary>
    public string Question = "";
    public readonly List<string> Choices = new();
    public int ChoiceCursor = -1;
    /// <summary>The card's top left and size (screen pixels; the model's box is left of it), the text size there.</summary>
    public Vector2 Anchor, Size;
    public float Body = 16f;

    public Func<int, bool> PressNow = _ => false;
    public Action<int> Press = _ => { };
    public int ConfirmKey = 0x0D, BackKey = 0x1B;

    public void Clear()
    {
        Title = Question = EquipHeading = "";
        Details.Clear();
        Items.Clear();
        Commands.Clear();
        Choices.Clear();
        CommandCursor = ChoiceCursor = -1;
    }
}

internal static class GameWorld
{
    public static double WantAt = -10;
    public static readonly WorldPlusView View = new();
    /// <summary>The Main menu part's reading of the World menu hook, for Windows+' settings page.</summary>
    public static string Status = "";
    public static double StatusAt = -10;

    public static void Want(double now) => WantAt = now;
    public static bool Wanted(double now) => now - WantAt < 0.25 && now >= WantAt;
    public static bool Fresh(double now) => now - View.At < 0.1 && now >= View.At;
}

internal static class GameChars
{
    /// <summary>Back (Windows+'s own entry under the game's list; the game's cursor can't reach it) lit by the keyboard:
    /// Down at the list's end (or on the card with no list) lights it, Up goes back, Enter presses the back key. Set on
    /// the window thread; <see cref="BackArmed"/> (render thread, each frame) says when the keys may do that.</summary>
    public static volatile bool BackLit;
    public static volatile bool BackPress;
    /// <summary>Character select's card is up with no question, and the game's cursor is on its list's last entry
    /// (or there is no list): a Down may light Back.</summary>
    public static bool BackArmed => Environment.TickCount64 - Interlocked.Read(ref _armedMs) < 200;
    /// <summary>The card is up with no question (Back may stay lit).</summary>
    public static bool BackKeep => Environment.TickCount64 - Interlocked.Read(ref _keepMs) < 200;
    private static long _armedMs = -1000, _keepMs = -1000;
    /// <summary>Each frame Windows+ draws the card (render thread).</summary>
    public static void BackFrame(bool armed, bool keep)
    {
        var t = Environment.TickCount64;
        // The card just came (back): nothing lit from an earlier visit.
        if (t - Interlocked.Read(ref _keepMs) >= 200)
            BackLit = false;
        if (armed)
            Interlocked.Exchange(ref _armedMs, t);
        if (keep)
            Interlocked.Exchange(ref _keepMs, t);
        else
            BackLit = false;
    }
    public static double WantAt = -10;
    public static readonly CharsPlusView View = new();
    public static string Status = "";
    public static double StatusAt = -10;

    public static void Want(double now) => WantAt = now;
    public static bool Wanted(double now) => now - WantAt < 0.25 && now >= WantAt;
    public static bool Fresh(double now) => now - View.At < 0.1 && now >= View.At;
}

/// <summary>
/// The World screen's RANKING as the Main menu part reads it, for Windows+: its title ("RANKING", or a category's
/// "... - Top 100"), its rows in view (a category; or a place's name and score), the game's cursor in the whole list,
/// the first row in view and the list's length. The game's own boxes stay hidden while Windows+ draws it.
/// </summary>
internal sealed class RankingPlusView
{
    public double At = -10;
    public string Title = "";
    /// <summary>The categories page (a click opens one); else a category's Top 100 (nothing to pick).</summary>
    public bool Categories;
    public readonly List<(string Name, string Score)> Rows = new();
    public long Cursor = -1, Top, Count;
    public Vector2 Anchor, Size;
    public float Body = 16f;

    public Func<int, bool> PressNow = _ => false;
    public Action<int> Press = _ => { };
    public Func<int> ReadCursor = () => -1;
    public int ConfirmKey = 0x0D, BackKey = 0x1B;
}

internal static class GameRanking
{
    public static double WantAt = -10;
    public static readonly RankingPlusView View = new();
    public static string Status = "";
    public static double StatusAt = -10;

    public static void Want(double now) => WantAt = now;
    public static bool Wanted(double now) => now - WantAt < 0.25 && now >= WantAt;
    public static bool Fresh(double now) => now - View.At < 0.1 && now >= View.At;
}
