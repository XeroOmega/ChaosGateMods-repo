using System.Numerics;
using ChaosGate;

namespace UiSuite;

/// <summary>Rows for the settings window that the shared kit (<see cref="XeroMods.Kit"/>) has no control for: a long
/// list with &lt; and &gt; to step through it, and a colour. Each is a <see cref="XeroMods.Kit.Row"/> with its controls in
/// the control column.</summary>
internal static class SettingsRows
{
    /// <summary>One of a long list (a combo) with &lt; and &gt; stepping through it (round the ends), and Reset when it isn't
    /// <paramref name="def"/>. True when changed.</summary>
    public static bool Stepper(string label, ref int pick, IReadOnlyList<string> items, int def, string? help)
    {
        if (items.Count == 0 || !XeroMods.Kit.Row(label, help))
            return false;
        var k = XeroMods.Kit.K;
        var changed = false;
        Ui.PushId(label);
        var p = Math.Clamp(pick, 0, items.Count - 1);
        Ui.SetNextItemWidth(MathF.Max(120 * k, Ui.ContentRegionAvail.X - 150 * k));
        if (Ui.Combo("##v", ref p, items))
        {
            pick = p;
            changed = true;
        }
        Ui.SameLine(0, 4 * k);
        if (Ui.SmallButton("<"))
        {
            pick = pick <= 0 ? items.Count - 1 : pick - 1;
            changed = true;
        }
        Ui.SameLine(0, 4 * k);
        if (Ui.SmallButton(">"))
        {
            pick = pick >= items.Count - 1 ? 0 : pick + 1;
            changed = true;
        }
        if (pick != def && def >= 0 && def < items.Count)
        {
            Ui.SameLine(0, 6 * k);
            if (Ui.SmallButton("Reset"))
            {
                pick = def;
                changed = true;
            }
            if (Ui.IsItemHovered())
                Ui.SetTooltip("Back to " + items[def]);
        }
        Ui.PopId();
        return changed;
    }

    /// <summary>A colour (RGB, 0..1) with the colour editor in the control column. True when changed.</summary>
    public static bool Colour(string label, float[] rgb, string? help = null)
    {
        if (!XeroMods.Kit.Row(label, help))
            return false;
        Ui.PushId(label);
        var c = new Vector4(rgb[0], rgb[1], rgb[2], 1);
        Ui.SetNextItemWidth(MathF.Max(160 * XeroMods.Kit.K, Ui.ContentRegionAvail.X - 30 * XeroMods.Kit.K));
        var hit = Ui.ColorEdit("##c", ref c);
        Ui.PopId();
        if (!hit)
            return false;
        rgb[0] = c.X;
        rgb[1] = c.Y;
        rgb[2] = c.Z;
        return true;
    }
}
