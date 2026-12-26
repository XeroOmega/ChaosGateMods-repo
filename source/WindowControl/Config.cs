namespace WindowControl;

/// <summary>Saved to data\pluginConfigs\WindowControl\config.json.</summary>
public sealed class Config
{
    public int Version { get; set; } = 1;

    /// <summary>The choice per window id: "&lt;plugin&gt;/&lt;part&gt;" or "game". A window not listed has no choice: every
    /// mod follows its own settings, as without Window Control.</summary>
    public Dictionary<string, string> Owners { get; set; } = new();
}
