[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("SkillBarTest")]
namespace SkillBar;

// Saved to data\pluginConfigs\SkillBar\config.json.
internal sealed class Config
{
    public int Version { get; set; } = 3;

    /// <summary>Make the game's own shortcut prompt (the face buttons and their skill names) invisible.</summary>
    public bool HideGamePrompt { get; set; } = true;
    public bool ShowBar { get; set; } = true;

    /// <summary>0 row, 1 column, 2 cross (like the game), 3 two by two.</summary>
    public int Layout { get; set; }
    /// <summary>Show the slots of all four shoulder buttons, the one the game shows now lit.</summary>
    public bool AllShoulders { get; set; }
    /// <summary>0 Xbox letters, 1 PlayStation shapes, 2 plain letters, 3 keyboard keys.</summary>
    public int Glyphs { get; set; }
    /// <summary>Order of the slots in a row, column or grid: indexes into the game's buttons (0 right, 1 top, 2 left, 3 bottom).</summary>
    public int[] Order { get; set; } = { 2, 1, 0, 3 };

    /// <summary>0 match the game's menus (Menu Colours when it runs, the vanilla menus otherwise), 1 the neutral dark
    /// look of 1.0 and 1.1.</summary>
    public int ColourStyle { get; set; }

    public float Scale { get; set; } = 1.6f;
    public float Opacity { get; set; } = 0.85f;
    public float SlotWidth { get; set; } = 168f;
    /// <summary>The slot border: -1 the default look, else an index into SlotFrame.All.</summary>
    public int Frame { get; set; } = -1;
    /// <summary>Slots with their own border or border size, by the slot's place in the game's table (set, page, shoulder,
    /// button).</summary>
    public Dictionary<string, SlotLook> SlotLooks { get; set; } = new();
    public float Gap { get; set; } = 6f;
    public bool ShowHeader { get; set; } = true;
    public bool ShowCost { get; set; } = true;
    public bool HideEmpty { get; set; }
    public bool TextShadow { get; set; } = true;

    /// <summary>Top-left corner as a fraction of the game window; negative means the default place.</summary>
    public float X { get; set; } = -1f;
    public float Y { get; set; } = -1f;
    public bool MoveOnScreen { get; set; }

    /// <summary>Break apart: each face button is a window of its own, placed and moved on its own (in the HUD Layout
    /// Editor too). Until moved, each sits where it is in the bar.</summary>
    public bool BreakApart { get; set; }
    /// <summary>Each button's own top-left corner when broken apart, as a fraction of the game window (by the game's
    /// button: 0 right, 1 top, 2 left, 3 bottom); negative means its place in the bar.</summary>
    public float[] PieceX { get; set; } = { -1f, -1f, -1f, -1f };
    public float[] PieceY { get; set; } = { -1f, -1f, -1f, -1f };

    /// <summary>Show keyboard keys instead of controller buttons while no controller is connected.</summary>
    public bool KeysWithoutController { get; set; } = true;
    /// <summary>The keyboard key of each face button (0 right, 1 top, 2 left, 3 bottom), learned or typed.</summary>
    public string[] FaceKeys { get; set; } = { "", "", "", "" };
    /// <summary>The keyboard key that brings up each shoulder row, learned or typed; empty for none.</summary>
    public string[] ShoulderKeys { get; set; } = { "", "", "", "" };

    /// <summary>Let a controller (XInput) drive the shortcut picker while it is open.</summary>
    public bool PickerController { get; set; } = true;
    /// <summary>The keyboard (and a controller that sends the game's keys, as on Steam Deck) drives the picker.</summary>
    public bool PickerKeys { get; set; } = true;
    /// <summary>Circle (and controller B) confirms in the picker and Cross (A) goes back, instead of the other way.</summary>
    public bool PickerCircleConfirms { get; set; }
    /// <summary>While the picker is open the game gets no key presses or controller input (the character stands still).</summary>
    public bool PickerBlocksGame { get; set; } = true;

    /// <summary>The small button by the bar that opens the shortcut picker.</summary>
    public bool ShowPickerButton { get; set; } = true;
    /// <summary>The button's place relative to the bar's top-right corner, in pixels at size 100%, once it has been
    /// moved; until then it sits just above that corner.</summary>
    public bool ButtonMoved { get; set; }
    public float ButtonX { get; set; }
    public float ButtonY { get; set; }

    /// <summary>Saved shortcut layouts from the picker: a name and the whole shortcut table (96 slots of 22 bytes, hex).</summary>
    public List<ShortcutPreset> Presets { get; set; } = new();

    /// <summary>Where the function was found last time, so the next start skips the search.</summary>
    public int[]? Sites { get; set; }
    public string SitesKey { get; set; } = "";
}

internal sealed class ShortcutPreset
{
    public string Name { get; set; } = "";
    public string Table { get; set; } = "";
    public string Saved { get; set; } = "";
}

/// <summary>One shortcut slot's own border: -2 = the skill bar's, -1 = the plain look, else a border; and its size.</summary>
public sealed class SlotLook
{
    public int Frame { get; set; } = -2;
    public float Scale { get; set; } = 1f;

    internal bool IsPlain => Frame == -2 && Scale == 1f;
}
