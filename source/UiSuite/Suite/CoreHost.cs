using System.Reflection;
using ChaosGate;

namespace UiSuite;

/// <summary>
/// Whether ChaosGate has Xero's changes to its core files: the Core Pack (its framework is marked with the
/// <c>ChaosGateCorePatch</c> metadata "hud-layout X.Y.Z"), or a ChaosGate build with the same change built in (no
/// marker; its framework has <c>NativeApi.SmoothFieldsSet</c>, which that change adds). Vanilla ChaosGate has neither.
/// Read once, from the framework UI Suite is loaded by, as Smooth Fields does.
/// </summary>
internal static class CoreHost
{
    private static readonly Assembly Framework = typeof(PluginContext).Assembly;

    /// <summary>The Core Pack version the framework is marked with, or null.</summary>
    public static readonly Version? CorePack = CorePackOf(Framework);

    /// <summary>A ChaosGate build with Xero's change built in (no Core Pack marker).</summary>
    public static readonly bool BuiltIn = CorePack == null && HasBuiltIn(Framework);

    /// <summary>ChaosGate has Xero's changes (the Core Pack, or a build with them).</summary>
    public static bool Has => CorePack != null || BuiltIn;

    /// <summary>What was found, for the settings and the log.</summary>
    public static string Found => CorePack != null ? $"Core Pack hud-layout {CorePack}"
        : BuiltIn ? "a ChaosGate build with Xero's HUD layout change"
        : $"vanilla ChaosGate {Framework.GetName().Version?.ToString(3) ?? "?"} (no Core Pack)";

    internal static Version? CorePackOf(Assembly framework) =>
        framework.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Where(a => a.Key == "ChaosGateCorePatch" && a.Value is { } v && v.StartsWith("hud-layout ", StringComparison.Ordinal))
            .Select(a => Version.TryParse(a.Value!["hud-layout ".Length..], out var ver) ? ver : null)
            .FirstOrDefault(v => v != null);

    internal static bool HasBuiltIn(Assembly framework)
    {
        try { return framework.GetType("ChaosGate.NativeApi")?.GetField("SmoothFieldsSet") != null; }
        catch (Exception) { return false; }
    }
}
