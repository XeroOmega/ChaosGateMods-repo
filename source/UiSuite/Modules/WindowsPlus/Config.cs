namespace WindowsPlus;

internal sealed class Config
{
    /// <summary>Settings version (1: Windows+ 2.5.0, the first).</summary>
    public int Version { get; set; } = 1;
    /// <summary>Display-only Virtual Hitboxes boxes for Windows+ buttons (key binds, the editor); the click is always
    /// Windows+'s own.</summary>
    public bool KeyBoxes { get; set; } = true;
    /// <summary>The largest a Windows+ window may be, as a share of the screen's height.</summary>
    public float MaxHeight { get; set; } = 0.8f;
    /// <summary>Shops and storage drawn by Windows+ (testing: off until it has been checked in game).</summary>
    public bool Shops { get; set; } = false;
    /// <summary>The Chaos Gate drawn by Windows+ (testing: off until it has been checked in game).</summary>
    public bool Gate { get; set; } = false;
    /// <summary>The login box drawn by Windows+ (testing: off until it has been checked in game).</summary>
    public bool Login { get; set; } = false;
    /// <summary>The World screen's menu drawn by Windows+ (testing: off until it has been checked in game).</summary>
    public bool World { get; set; } = false;
    /// <summary>RANKING drawn by Windows+ (testing: off until it has been checked in game).</summary>
    public bool Ranking { get; set; } = false;
    /// <summary>Character select drawn by Windows+ (testing: off until it has been checked in game).</summary>
    public bool Chars { get; set; } = false;
    /// <summary>Character creation's steps drawn by Windows+ (testing: off until it has been checked in game).</summary>
    public bool Create { get; set; } = false;
    /// <summary>The user's window templates (the template editor's presets); "Default" is built in and isn't here.</summary>
    public List<TemplatePreset> Templates { get; set; } = new();
    /// <summary>The preset every Windows+ window follows ("Default": the built-in look).</summary>
    public string ActiveTemplate { get; set; } = "Default";
}
