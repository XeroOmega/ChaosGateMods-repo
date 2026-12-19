namespace UiSuite;

// Saved to data\pluginConfigs\UiSuite\config.json.
public sealed class Config
{
    public int Version { get; set; } = 1;

    /// <summary>Draw our menu in place of the game's top-level M menu (the game's own is hidden while ours shows).</summary>
    public bool ReplaceMenu { get; set; } = true;
    /// <summary>A small button on screen that opens the menu.</summary>
    public bool ShowMenuButton { get; set; } = true;

    /// <summary>0 follow Menu Colours (vanilla teal when it is off), 1 always vanilla.</summary>
    public int ColourStyle { get; set; }

    /// <summary>Where the menu's top-left corner is, as a fraction of the screen; negative for the default place.</summary>
    public float X { get; set; } = -1;
    public float Y { get; set; } = -1;
    public float Scale { get; set; } = 1f;
    public float Opacity { get; set; } = 0.92f;
    public float Width { get; set; } = 250f;

    public bool ButtonMoved { get; set; }
    public float ButtonX { get; set; }
    public float ButtonY { get; set; }

    /// <summary>0 a click picks the entry (moves the cursor, then presses the confirm key); 1 a click only moves the
    /// game's cursor and you press confirm yourself.</summary>
    public int ClickMode { get; set; }
    /// <summary>The game's keys, as Windows virtual-key codes: confirm, back, and the key that opens the menu.</summary>
    public int ConfirmKey { get; set; } = 0x0D;
    public int BackKey { get; set; } = 0x1B;
    public int MenuKey { get; set; } = 0x4D;

    // Optimize Equipment.
    public int OptClass { get; set; }
    public int OptLevel { get; set; }
    public int OptFocus { get; set; }

    // Where the menu was found in this client (reused while the exe is the same).
    public int[]? Sites { get; set; }
    public string SitesKey { get; set; } = "";
}
