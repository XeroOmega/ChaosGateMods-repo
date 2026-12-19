namespace UiSuite;

/// <summary>
/// Hands this plugin's diagnostics to the separate Mod Tools plugin, which shows them and writes the reports. Nothing
/// here runs unless Mod Tools asks: a part puts a function under "ModTools.Probe:&lt;name&gt;" that Mod Tools calls while
/// its window is open, and reads the switches Mod Tools sets under "ModTools.Flag:&lt;key&gt;".
/// </summary>
internal static class ModToolsLink
{
    public static void Publish(string name, Func<Dictionary<string, object>> probe) =>
        AppDomain.CurrentDomain.SetData("ModTools.Probe:" + name, probe);

    public static void Remove(string name) => AppDomain.CurrentDomain.SetData("ModTools.Probe:" + name, null);

    public static bool Flag(string key) => AppDomain.CurrentDomain.GetData("ModTools.Flag:" + key) is true;

    public static Dictionary<string, object> Lines(params string[] lines) => new() { ["lines"] = lines };
}
