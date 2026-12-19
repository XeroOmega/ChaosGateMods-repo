[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("ChatTest")]
namespace ChatboxReplacer;

// Saved to data\pluginConfigs\ChatboxReplacer\config.json.
internal sealed class Config
{
    public int Version { get; set; } = 4;

    /// <summary>Stop the game drawing its own chat log while this plugin is on.</summary>
    public bool HideGameChat { get; set; } = true;
    public bool Collapsed { get; set; }
    /// <summary>Collapsed, the bar stays at the bottom edge (true) or the top edge (false).</summary>
    public bool CollapseToBottom { get; set; } = true;
    /// <summary>0: close to the game's own chat window (flat, square, white highlights). 1: clean, rounded, ChaosGate accent.</summary>
    public int Style { get; set; }
    /// <summary>Use the Menu Colours plugin's background and accent while it is on; the game's own colours otherwise.</summary>
    public bool FollowMenuColours { get; set; } = true;

    /// <summary>Top-left corner as a fraction of the game window (1.0.0: of the game's picture); negative means the default place.</summary>
    public float X { get; set; } = -1f;
    public float Y { get; set; } = -1f;
    /// <summary>Size in pixels before the HUD Layout Editor's scale; 0 means the size of the game's chat area.</summary>
    public float Width { get; set; }
    public float Height { get; set; }
    public bool Locked { get; set; }

    public float FontSize { get; set; } = 16f;
    public float Opacity { get; set; } = 0.55f;
    /// <summary>Background opacity while following Menu Colours (its menus are nearly solid).</summary>
    public float SkinOpacity { get; set; } = 0.85f;
    public bool TextShadow { get; set; } = true;
    public bool Timestamps { get; set; }
    public bool ShowChannelTag { get; set; } = true;
    public bool CollapseWhenIdle { get; set; }
    public int IdleSeconds { get; set; } = 20;
    /// <summary>0 none, then F5..F12.</summary>
    public int CollapseKey { get; set; }
    public int Tab { get; set; }

    // RGB, 0..1.
    // The game's own defaults (chat_log_*_color in its settings).
    public float[] AreaColor { get; set; } = { 1.00f, 1.00f, 1.00f };
    public float[] PartyColor { get; set; } = { 0.451f, 0.725f, 1.00f };
    public float[] WorldColor { get; set; } = { 1.00f, 0.431f, 0.431f };
    public float[] TellColor { get; set; } = { 1.00f, 0.922f, 0.392f };
    public float[] SystemColor { get; set; } = { 1.00f, 1.00f, 1.00f };
    public float[] NameColor { get; set; } = { 0.55f, 0.80f, 1.00f };
    public bool NamesInChannelColor { get; set; } = true;

    // ---- Look (UI Suite 1.1) --------------------------------------------------------------------------------------
    /// <summary>Window shape: see Plugin.Shapes.</summary>
    public int Shape { get; set; }
    /// <summary>Size of the rounding, cut or slant, in pixels before scale.</summary>
    public float Corner { get; set; } = 8f;
    /// <summary>Background gradient: see Plugin.Gradients. Default bottom up, like the game's Gradient window.</summary>
    public int Gradient { get; set; } = 1;
    /// <summary>How much the faint end of the gradient fades (0 none, 1 fully clear).</summary>
    public float GradientStrength { get; set; } = 0.8f;
    /// <summary>0 automatic (with Menu Colours), 1 on, 2 off.</summary>
    public int TitleStrip { get; set; }
    /// <summary>0 automatic (with Menu Colours or a shape that isn't square), 1 on, 2 off.</summary>
    public int Border { get; set; }
    public float BorderOpacity { get; set; } = 0.85f;
    /// <summary>See Plugin.TextStyles.</summary>
    public int TextStyle { get; set; } = 1;
    /// <summary>0 body, 1 display, 2 mono.</summary>
    public int TextFont { get; set; }
    public float TextOpacity { get; set; } = 1f;
    /// <summary>Use the colours below for the window instead of the game's black and white (Menu Colours still wins
    /// while it is followed and on).</summary>
    public bool CustomColours { get; set; }
    public float[] BackgroundColor { get; set; } = { 0f, 0f, 0f };
    public float[] TitleColor { get; set; } = { 0.16f, 0.16f, 0.18f };
    public float[] BorderColor { get; set; } = { 0.62f, 0.64f, 0.70f };
    public float[] AccentColor { get; set; } = { 1f, 1f, 1f };
    public float[] LabelColor { get; set; } = { 0.92f, 0.93f, 0.96f };

    // ---- Tabs -----------------------------------------------------------------------------------------------------
    /// <summary>Tab numbers (into Plugin.Tabs) in the order they show in the chat box.</summary>
    public int[] TabOrder { get; set; } = { 0, 1, 2, 3, 4, 5 };
    /// <summary>Tabs pulled out into windows of their own.</summary>
    public List<DetachedTab> Detached { get; set; } = new();

    /// <summary>Shows each line's channel and kind numbers, to check the tabs on a new client.</summary>
    public bool Debug { get; set; }

    /// <summary>Where the chat function was found last time, so the next start skips the search.</summary>
    public int FunctionRva { get; set; }
    public string FunctionKey { get; set; } = "";
}

/// <summary>A tab in a window of its own. Place as a fraction of the game window, size in pixels.</summary>
internal sealed class DetachedTab
{
    public int Tab { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Width { get; set; } = 360f;
    public float Height { get; set; } = 180f;
}
