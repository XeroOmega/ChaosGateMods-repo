using ChaosGate;

namespace XeroMods;

/// <summary>
/// Mouse-over help that fits: the text is wrapped to a width that fits a 4:3 screen (two fifths of the 4:3 area at
/// this height, never wider than the window), instead of one line across the whole screen.
/// </summary>
internal static class Tips
{
    private static string _last = "", _wrapped = "";
    private static float _lastWidth;

    public static void Set(string text)
    {
        var d = Ui.DisplaySize;
        var width = MathF.Max(240f, MathF.Min(d.X, d.Y * 4f / 3f) * 0.4f);
        if (text != _last || width != _lastWidth)
        {
            (_last, _lastWidth) = (text, width);
            _wrapped = Wrap(text, width);
        }
        Ui.SetTooltip(_wrapped);
    }

    private static readonly Dictionary<(string, float, float), string> Wrapped = new();

    /// <summary>The text wrapped to the width in the current font (remembered: pages wrap the same texts every frame).</summary>
    internal static string Wrap(string text, float width)
    {
        var key = (text, width, Ui.CalcTextSize("M").Y);
        if (Wrapped.TryGetValue(key, out var done))
            return done;
        if (Wrapped.Count > 1024)
            Wrapped.Clear();
        return Wrapped[key] = WrapNow(text, width);
    }

    private static string WrapNow(string text, float width)
    {
        var sb = new System.Text.StringBuilder(text.Length + 16);
        foreach (var para in text.Replace("\r", "").Split('\n'))
        {
            if (sb.Length > 0)
                sb.Append('\n');
            var line = "";
            foreach (var word in para.Split(' '))
            {
                var next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Ui.CalcTextSize(next).X > width)
                {
                    sb.Append(line).Append('\n');
                    line = word;
                }
                else
                    line = next;
            }
            sb.Append(line);
        }
        return sb.ToString();
    }
}
