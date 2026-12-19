namespace StatusLayout;

internal enum TimerMode { Numbers, Bars, Both, Off }

// Saved to data\pluginConfigs\StatusLayout\config.json.
internal sealed class Config
{
    /// <summary>2 from 1.1.0, when the box became the plugin's own.</summary>
    public int Version { get; set; } = 2;
    public bool Enabled { get; set; } = true;

    // ---- Where and how ----
    /// <summary>Where the first icon's corner sits, as a part of the window's width and height (0..1).</summary>
    public float X { get; set; } = 0.012f;
    public float Y { get; set; } = 0.78f;
    /// <summary>Icon size in pixels.</summary>
    public float IconSize { get; set; } = 32f;
    /// <summary>Space between icons in pixels; negative overlaps them.</summary>
    public float Gap { get; set; } = 2f;
    /// <summary>Icons per row (or per column when <see cref="FillColumns"/>).</summary>
    public int PerLine { get; set; } = 10;
    public bool FillColumns { get; set; }
    /// <summary>New rows go up or down from the first icon; new columns go right or left.</summary>
    public bool GrowUp { get; set; } = true;
    public bool GrowLeft { get; set; }
    public float Opacity { get; set; } = 1f;
    /// <summary>The game's 21 icon places, in the order to show them (indexes into <see cref="Plugin.Places"/>).</summary>
    public int[] Order { get; set; } = Enumerable.Range(0, 21).ToArray();
    /// <summary>Places never shown, by the same index.</summary>
    public int[] Hidden { get; set; } = Array.Empty<int>();

    // ---- Timers ----
    public TimerMode Timers { get; set; } = TimerMode.Numbers;
    /// <summary>Text height as a part of the icon's height.</summary>
    public float TextScale { get; set; } = 0.5f;
    public float MinTextSize { get; set; } = 12f;
    /// <summary>0 below the icon, 1 over the icon's lower half, 2 centred on the icon.</summary>
    public int TextPlace { get; set; } = 1;
    /// <summary>Show 1:05 instead of 65 from a minute up.</summary>
    public bool MinutesSeconds { get; set; } = true;
    /// <summary>Turn the number red in the last seconds.</summary>
    public int WarnSeconds { get; set; } = 5;
    public float[] TextColor { get; set; } = { 1f, 1f, 1f };
    public float[] WarnColor { get; set; } = { 1f, 0.42f, 0.36f };
    public float[] BarColor { get; set; } = { 0.36f, 0.85f, 0.45f };
}
