using System.Numerics;

namespace UiMenu;

/// <summary>
/// Character creation as the Main menu part reads it this frame (its state from <see cref="ScreenHook.ReadCreate"/>,
/// its texts from the creation windows' captures), for the creation modules: Class, Character Edit 1 (the look),
/// Character Edit 2 (point allocation) and Name, hosted by Windows Basic over the game's own panel for the step and by
/// Windows+ in its own window (docs/ModularWindow/DESIGN.md). The typed name is never logged.
/// </summary>
internal sealed class CreatePlusView
{
    public double At = -10;
    public CreateScreen Screen;

    /// <summary>CLASS: the lit hexagon (0..5, -1 unread) and its description bar's line.</summary>
    public int Class = -1;
    public string ClassLine = "";

    /// <summary>Character Edit 1: the choices (-1 unread) and its row (1 Type .. 4 Width, 5 Done).</summary>
    public int Type = -1, Color = -1, Height = -1, Width = -1, LookRow = -1;

    /// <summary>Character Edit 2: points left, its row (0..7 the stats, 8 Done, 9 Cancel), each stat's points added,
    /// and each stat's value as the game shows it (its texts; "" unread).</summary>
    public int Points = -1, PointsRow = -1;
    public readonly int[] Added = new int[8];
    public readonly string[] StatValues = new string[8];

    /// <summary>Name: the name typed so far (the game's field), its hint, and a question with its choices when one is up.</summary>
    public string Name = "";
    public string NameHint = "";
    public string Question = "";
    public readonly List<string> Choices = new();

    /// <summary>The game's panel for the step, in screen pixels (Windows Basic's panel covers it), and the size of the
    /// game's text there.</summary>
    public Vector2 PanelMin, PanelMax;
    public float Body = 16f;
    /// <summary>The bottom-right corner of the game's 4:3 picture, in screen pixels (Windows+ fits its window above it).</summary>
    public Vector2 PictureMax;

    /// <summary>Presses one of the game's keys now (false while another is under way); queues one.</summary>
    public Func<int, bool> PressNow = _ => false;
    public Action<int> Press = _ => { };
    public int ConfirmKey = 0x0D, BackKey = 0x1B;

    public CreatePlusView()
    {
        Array.Fill(StatValues, "");
    }
}

/// <summary>The bridge between the Main menu part (which reads creation) and the creation modules' hosts.</summary>
internal static class GameCreate
{
    /// <summary>Windows+ wants creation this frame (Windows Basic then hosts nothing of it, only reads it).</summary>
    public static double WantAt = -10;
    public static readonly CreatePlusView View = new();
    public static string Status = "";
    public static double StatusAt = -10;

    /// <summary>Radians the turn buttons asked for since the last frame (Windows Basic's or Windows+' modules; negative:
    /// left, as A), added and cleared by the model turn each frame.</summary>
    public static float TurnNudge;
    /// <summary>The model can be turned now (the setting on, a Character Edit step, the turn found): the turn buttons show.</summary>
    public static bool TurnOn;
    /// <summary>The model turn's finding (ModelTurn.Status), for the settings page.</summary>
    public static string TurnStatus = "";

    public static void Want(double now) => WantAt = now;
    public static bool Wanted(double now) => now - WantAt < 0.25 && now >= WantAt;
    public static bool Fresh(double now) => now - View.At < 0.1 && now >= View.At;
}

/// <summary>What creation's choices are called (client 0.1.825a: the game draws them as sprites, so their names are
/// kept here).</summary>
internal static class CreateNames
{
    public static readonly string[] Classes = { "Twin Blade", "Blademaster", "Heavy Blade", "Heavy Axe", "Long Arm", "Wavemaster" };
    // Ten, A..J, as the game's Character Edit (a look's model byte 0..9; testers saw A..H only: Coyote, 2026-12-27).
    public static readonly string[] Types = { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J" };
    public static readonly string[] Colors = { "Red", "Blue", "Orange", "Green", "Brown", "Pink" };
    /// <summary>The colour swatches (RGB), as the game's hexagons show them.</summary>
    public static readonly Vector4[] ColorSwatches =
    {
        new(0.86f, 0.22f, 0.24f, 1f), new(0.25f, 0.33f, 0.86f, 1f), new(0.98f, 0.66f, 0.22f, 1f),
        new(0.45f, 0.85f, 0.25f, 1f), new(0.80f, 0.50f, 0.36f, 1f), new(0.82f, 0.36f, 0.76f, 1f),
    };
    /// <summary>Height: T Tall, A Average, S Short; Width: B Big, N Normal, S Small (Xero's names).</summary>
    public static readonly string[] Heights = { "T", "A", "S" };
    public static readonly string[] HeightNames = { "Tall", "Average", "Short" };
    public static readonly string[] Widths = { "B", "N", "S" };
    public static readonly string[] WidthNames = { "Big", "Normal", "Small" };
    public static readonly string[] Stats = { "P. Atk", "P. Def", "P. Acc", "P. Eva", "M. Atk", "M. Def", "M. Acc", "M. Eva" };
    /// <summary>The look's rows (its row byte 1..5).</summary>
    public static readonly string[] LookRows = { "Type", "Color", "Height", "Width", "Done" };
}
