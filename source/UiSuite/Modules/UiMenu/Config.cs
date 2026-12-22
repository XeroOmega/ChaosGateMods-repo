namespace UiMenu;

// Saved to data\pluginConfigs\UiSuite\ui-menu.json (first copied from the separate UI Menu plugin's config.json).
public sealed class Config
{
    public int Version { get; set; } = 2;

    /// <summary>Draw our menu in place of the game's top-level M menu (the game's own is hidden while ours shows).</summary>
    public bool ReplaceMenu { get; set; } = true;
    /// <summary>A small button on screen that opens the menu.</summary>
    public bool ShowMenuButton { get; set; } = true;
    /// <summary>The game's help for an entry shows on mouse-over; the game's help line is hidden while ours shows.</summary>
    public bool HelpTooltips { get; set; } = true;

    /// <summary>Draw UI Menu's own Skills, Items, Key Items and Discard screens in place of the game's (bit per screen
    /// id: 2 Skills, 3 Items, 4 Key Items, 5 Discard).</summary>
    public bool ReplaceScreens { get; set; } = true;
    public int ScreenMask { get; set; } = 0xFC;
    /// <summary>Also show the selected entry's help under the list (for a controller, where nothing is under the mouse).</summary>
    public bool SelectedHelp { get; set; }
    public float ScreenWidth { get; set; } = 460f;
    public float ScreenHeight { get; set; } = 420f;
    /// <summary>The face picture for each character, by the name the game shows on Status (texture name, e.g. xfl1a_rd).</summary>
    public bool ShowPortrait { get; set; } = true;
    public bool ShortcutOpensPicker { get; set; } = true;
    /// <summary>UI Menu draws the Social, Card and Party lists too.</summary>
    public bool ReplaceSocial { get; set; } = true;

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

    /// <summary>With the game's own menu and screens showing (Replace off), Virtual Hitboxes gets a box per entry so
    /// they can be clicked too. Where the game draws them, in its HUD units (4096 x 3584 over the picture): the first
    /// entry's top-left, the row height and the width. Fine-tune in Virtual Hitboxes' editor (Shift+drag moves all).</summary>
    public bool VanillaBoxes { get; set; } = true;
    public float VanillaMenuX { get; set; } = 2760f;
    public float VanillaMenuY { get; set; } = 760f;
    public float VanillaMenuRow { get; set; } = 176f;
    public float VanillaMenuW { get; set; } = 1000f;
    public float VanillaListX { get; set; } = 320f;
    public float VanillaListY { get; set; } = 900f;
    public float VanillaListRow { get; set; } = 136f;
    public float VanillaListW { get; set; } = 1500f;
    public float VanillaTabY { get; set; } = 560f;

    /// <summary>Status and Equipment: the window fits the game's texts instead of the screens' full width.</summary>
    public bool FitCaptured { get; set; } = true;

    // Where the menu was found in this client (reused while the exe is the same).
    public int[]? Sites { get; set; }
    public string SitesKey { get; set; } = "";
}
