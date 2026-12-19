namespace FarView;

public sealed class Config
{
    public bool FullAnimation { get; set; } = true;
    public bool DrawDistanceOn { get; set; } = true;
    public float DrawDistance { get; set; } = 24000;
    public bool ShadowDistanceOn { get; set; } = true;
    public float ShadowDistance { get; set; } = 24000;
}
