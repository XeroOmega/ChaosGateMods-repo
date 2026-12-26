using System.Numerics;

namespace UiMenu;

/// <summary>Which of the Chaos Gate's windows is up, as the Main menu part reads it: its prompt ("Chaos Gate:
/// Investigate"), or its screens (the menu, a word list, the word screen with STATUS).</summary>
internal enum GateStep { None, Prompt, Screen }

/// <summary>A row of one of the gate's panels: its texts left to right (joined), whether the game greys it, and
/// whether its cursor bar is on it.</summary>
internal sealed record GateRowView(string Text, bool Dim, bool Lit);

/// <summary>One of the gate's panels: its rows top to bottom; List: the game's cursor bar is in it (the commands, a
/// word list, the servers), so its rows are what the gate's keys pick.</summary>
internal sealed record GatePanelView(List<GateRowView> Rows, bool List, float X, float Y);

/// <summary>A row of STATUS: its label and the colour of the gem in each column (W 0: no gem there).</summary>
internal sealed record GateStatusRow(string Label, Vector4[] Gems);

/// <summary>
/// The Chaos Gate as the Main menu part reads it this frame, for Windows+ (as <see cref="ShopView"/>): while Windows+
/// wants the gate (<see cref="GameGate.Want"/>), its captures stay on (the game's own panels hidden) and this is filled
/// instead of UI Suite's own gate windows. The game keeps its keys; the actions are the Main menu part's key presses.
/// </summary>
internal sealed class GateView
{
    public double At = -10;
    public GateStep Step;
    public string Title = "Chaos Gate";
    /// <summary>Where the game's first panel is (screen pixels, top left), and the game's text size there.</summary>
    public Vector2 Anchor;
    public float Body = 14f;

    /// <summary>The prompt's texts (under its name): what the Talk key does ("Investigate").</summary>
    public readonly List<string> Prompt = new();
    /// <summary>The panels, top to bottom then left to right (the list one too).</summary>
    public readonly List<GatePanelView> Panels = new();
    /// <summary>The list panel's index in <see cref="Panels"/> (-1: none), and its lit row (-1: none read).</summary>
    public int ListPanel = -1, Lit = -1;
    /// <summary>The list has a scroll bar (Warp History, a long word list).</summary>
    public bool Scrolls;
    public readonly List<GateStatusRow> Status = new();
    /// <summary>The description box at the bottom ("Warp to this server?", a server's name), a line each.</summary>
    public readonly List<string> Box = new();

    // ---- The game, through the Main menu part ----
    public Func<int, bool> PressNow = _ => false;
    public Action<int> Press = _ => { };
    public int ConfirmKey = 0x0D, BackKey = 0x1B, TalkKeyVk;
    public string TalkKey = "";

    public void Reset(double now)
    {
        At = now;
        Step = GateStep.None;
        Prompt.Clear();
        Panels.Clear();
        ListPanel = Lit = -1;
        Scrolls = false;
        Status.Clear();
        Box.Clear();
    }
}

internal static class GameGate
{
    /// <summary>When Windows+ last said it draws the gate (each frame it does); good for a quarter second.</summary>
    public static double WantAt = -10;
    public static readonly GateView View = new();
    /// <summary>The Main menu part's reading of the gate hooks, for Windows+' settings page ("" while it isn't running).</summary>
    public static string Status = "";
    public static double StatusAt = -10;

    public static void Want(double now) => WantAt = now;
    public static bool Wanted(double now) => now - WantAt < 0.25 && now >= WantAt;
    /// <summary>The view was filled this frame or the last.</summary>
    public static bool Fresh(double now) => now - View.At < 0.1 && now >= View.At;
}
