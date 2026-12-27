using System.Numerics;

namespace UiMenu;

/// <summary>Which step of a shop (or storage) the game is in, as the Main menu part reads it.</summary>
internal enum ShopStep { None, Prompt, Commands, Talk, List, Confirm }

/// <summary>A row of the shop's list: its texts and the game's index for it (-1: unknown, or not an entry); Tab: the
/// page's name over the list ("Items", "Equipment").</summary>
internal sealed record ShopRowView(string Name, string Right, string Right2, bool Dim, int Index, bool Tab = false);

/// <summary>
/// The shop as the Main menu part reads it this frame, for Windows+ (docs/ModularWindow/DESIGN.md, section 7: one owner
/// of the game's hooks). While Windows+ wants the shops (<see cref="GameShop.Want"/>), the Main menu part keeps every
/// capture (so the game's own windows stay hidden) but fills this instead of drawing its shop, command, choice and
/// question windows; Windows+ draws them. The game-side actions are the Main menu part's (its key presses and the shop
/// cursor write), handed over as delegates.
/// </summary>
internal sealed class ShopView
{
    public double At = -10;
    public ShopStep Step;
    public string Title = "SHOP";
    /// <summary>Where the game's window of this step is (screen pixels, top left), and the game's text size there.</summary>
    public Vector2 Anchor;
    public float Body = 14f;

    public readonly List<string> Commands = new();
    public int CommandLit = -1;
    /// <summary>The command list is up and takes picks (not just the column of the command picked).</summary>
    public bool CommandsLive;
    public string TalkKey = "";

    public readonly List<ShopRowView> Rows = new();
    public int RowLit = -1;
    public string Head = "", HeadRight = "", HeadRight2 = "";
    /// <summary>The game's other panels (Money, the price and count, Possess), a line each.</summary>
    public readonly List<string> Details = new();

    /// <summary>The help box's text taken for Windows+ (an item's help, "How many will you buy?", the NPC's words, the
    /// question of an OK / Cancel), with where each page after the first starts, and whether the page waits for the key.</summary>
    public string TextTitle = "";
    public readonly List<string> TextLines = new();
    public readonly List<int> PageStarts = new();
    public bool PageWaiting;
    /// <summary>The help box keeps room for this many lines (a list whose descriptions are one or two lines long keeps
    /// one height: Mistral's exchanges).</summary>
    public int TextMinLines = 1;

    public readonly List<string> Choices = new();
    public int ChoiceLit = -1;

    // ---- The game, through the Main menu part ----
    public Func<int> ShopCursor = () => -1;
    public Func<int, bool> WriteShopCursor = _ => false;
    public Func<int> ChoiceCursor = () => -1;
    /// <summary>One key press now, false when a press is still under way (try again next frame).</summary>
    public Func<int, bool> PressNow = _ => false;
    /// <summary>One key press now or as soon as the last one is done.</summary>
    public Action<int> Press = _ => { };
    public int ConfirmKey = 0x0D, BackKey = 0x1B, TalkKeyVk;
    /// <summary>A shop entry's name and the game's description of it (catalog), by its game index.</summary>
    public Func<int, (string Title, string Text)?> Describe = _ => null;
    /// <summary>The game's count in "How many will you buy?" (-1 when it can't be read).</summary>
    public Func<int> Quantity = () => -1;

    public void Reset(double now)
    {
        At = now;
        Step = ShopStep.None;
        Commands.Clear();
        CommandLit = -1;
        CommandsLive = false;
        Rows.Clear();
        RowLit = -1;
        Head = HeadRight = HeadRight2 = "";
        Details.Clear();
        TextTitle = "";
        TextLines.Clear();
        PageStarts.Clear();
        PageWaiting = false;
        TextMinLines = 1;
        Choices.Clear();
        ChoiceLit = -1;
    }
}

internal static class GameShop
{
    /// <summary>When Windows+ last said it draws the shops (each frame it does); good for a quarter second.</summary>
    public static double WantAt = -10;
    public static readonly ShopView View = new();
    /// <summary>The Main menu part's reading of the shop hooks, for Windows+' settings page ("" while it isn't running).</summary>
    public static string Status = "";
    public static double StatusAt = -10;

    public static void Want(double now) => WantAt = now;
    public static bool Wanted(double now) => now - WantAt < 0.25 && now >= WantAt;
    /// <summary>The view was filled this frame or the last (the Main menu part draws before Windows+).</summary>
    public static bool Fresh(double now) => now - View.At < 0.1 && now >= View.At;
}
