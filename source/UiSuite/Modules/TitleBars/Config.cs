namespace TitleBars;

internal sealed class Config
{
    /// <summary>0 title screen, 1 every menu before the world (the title menu after login and character select), 2 always,
    /// 3 never.</summary>
    public int Mode { get; set; } = 1;
    /// <summary>Settings version: 1 since UI Suite 2.5.0 (the edges show on every menu before the world; files from
    /// before had "title screen" as the default).</summary>
    public int Version { get; set; } = 0;
    /// <summary>0 16:9, 1 16:10, 2 4:3.</summary>
    public int Ratio { get; set; } = 0;
    public float Opacity { get; set; } = 1f;
    public bool Fade { get; set; } = true;
    /// <summary>0 a rune frame round the game's picture (art in the edges), 1 plain black bars.</summary>
    public int Style { get; set; } = 0;
    /// <summary>The frame's colour: 0 gold (the title's), 1 teal (the menus'), 2 silver.</summary>
    public int Tint { get; set; } = 0;
    /// <summary>Runes drifting in the edges, with a light passing over them.</summary>
    public bool Runes { get; set; } = true;
    /// <summary>The game's picture on the title screens: its height as a share of the window, and its width as a
    /// share of the computed one (window width x the ultrawide squeeze twice).</summary>
    public float PictureHeight { get; set; } = 0.7924f;
    public float PictureWidth { get; set; } = 1.005f;
    /// <summary>The title screens' background (parchment, the World screen's landscape) hidden: its textures swapped
    /// for empty ones; the sword, the logo and the menus stay.</summary>
    public bool HideBackground { get; set; }
}
