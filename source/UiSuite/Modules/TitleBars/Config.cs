namespace TitleBars;

internal sealed class Config
{
    /// <summary>0 title screen, 1 every menu before the world, 2 always, 3 never.</summary>
    public int Mode { get; set; } = 0;
    /// <summary>0 16:9, 1 16:10, 2 4:3.</summary>
    public int Ratio { get; set; } = 0;
    public float Opacity { get; set; } = 1f;
    public bool Fade { get; set; } = true;
}
