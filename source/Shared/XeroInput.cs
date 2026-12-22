using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace XeroMods;

/// <summary>
/// Shared by Xero's mods (UI Suite, HUD Layout Editor, Virtual Hitboxes) so their windows and editors work together. It
/// talks only through AppDomain data, so each mod loads and works the same when the others are not installed. Compiled
/// into each mod from source/Shared; the key names carry a version so a later layout can sit beside this one.
/// </summary>
internal static partial class XeroInput
{
    /// <summary>The on-screen editor that is open now ("HudEditor", "VirtualHitboxes"), or null. One at a time.</summary>
    public const string EditorKey = "XeroMods.Input.v1.ActiveEditor";
    /// <summary>Windows that take the mouse, by "&lt;plugin&gt;/&lt;window&gt;": double[] { x0, y0, x1, y1, tick ms }.</summary>
    public const string WindowsKey = "XeroMods.Input.v1.Windows";

    // A window not drawn for this long is gone.
    private const long WindowTtlMs = 250;

    private const int VkShift = 0x10, VkControl = 0x11, VkMenu = 0x12, VkRControl = 0xA3, VkF6 = 0x75, VkF7 = 0x76;

    [LibraryImport("user32.dll")]
    private static partial short GetKeyState(int key);

    private static bool Down(int vk) => (GetKeyState(vk) & 0x8000) != 0;

    public static bool CtrlHeld => Down(VkControl);
    public static bool RightCtrlHeld => Down(VkRControl);
    public static bool AnyModifierHeld => Down(VkControl) || Down(VkMenu) || Down(VkShift);

    /// <summary>Ctrl+F6 (Virtual Hitboxes) and Ctrl+F7 (HUD Layout Editor) belong to the editors; other hotkeys and key
    /// blockers let them through.</summary>
    public static bool IsEditorHotkey(int vk) => (vk == VkF6 || vk == VkF7) && CtrlHeld;

    // ---- One on-screen editor at a time ------------------------------------------------------------------------------

    public static string? ActiveEditor => AppDomain.CurrentDomain.GetData(EditorKey) as string;

    /// <summary>Marks this editor as the open one; any other open editor sees it and closes itself.</summary>
    public static void EnterEditor(string name) => AppDomain.CurrentDomain.SetData(EditorKey, name);

    public static void LeaveEditor(string name)
    {
        if (ActiveEditor == name)
            AppDomain.CurrentDomain.SetData(EditorKey, null);
    }

    /// <summary>True when a different editor is open (so this one should close).</summary>
    public static bool OtherEditorOpen(string name) => ActiveEditor is { } a && a != name;

    // ---- Windows that take the mouse ---------------------------------------------------------------------------------

    private static ConcurrentDictionary<string, double[]> Windows
    {
        get
        {
            if (AppDomain.CurrentDomain.GetData(WindowsKey) is ConcurrentDictionary<string, double[]> d)
                return d;
            d = new ConcurrentDictionary<string, double[]>();
            AppDomain.CurrentDomain.SetData(WindowsKey, d);
            return d;
        }
    }

    /// <summary>Call each frame a window is drawn, with where it is on screen (render thread).</summary>
    public static void Window(string key, Vector2 min, Vector2 max) =>
        Windows[key] = new double[] { min.X, min.Y, max.X, max.Y, Environment.TickCount64 };

    public static void RemoveWindow(string key) => Windows.TryRemove(key, out _);

    public static void RemoveWindows(string prefix)
    {
        foreach (var k in Windows.Keys)
            if (k.StartsWith(prefix, StringComparison.Ordinal))
                Windows.TryRemove(k, out _);
    }

    /// <summary>The window under the point, other than <paramref name="except"/> (an exact key or a "plugin/" prefix);
    /// null when there is none.</summary>
    public static string? WindowAt(Vector2 p, string? except = null)
    {
        var now = Environment.TickCount64;
        foreach (var (k, r) in Windows)
        {
            if (r.Length < 5 || now - (long)r[4] > WindowTtlMs)
                continue;
            if (except != null && (k == except || (except.EndsWith('/') && k.StartsWith(except, StringComparison.Ordinal))))
                continue;
            if (p.X >= r[0] && p.X < r[2] && p.Y >= r[1] && p.Y < r[3])
                return k;
        }
        return null;
    }

    /// <summary>Where a window is now, if it was drawn in the last moment.</summary>
    public static (Vector2 Min, Vector2 Max)? WindowRect(string key)
    {
        if (!Windows.TryGetValue(key, out var r) || r.Length < 5 || Environment.TickCount64 - (long)r[4] > WindowTtlMs)
            return null;
        return (new Vector2((float)r[0], (float)r[1]), new Vector2((float)r[2], (float)r[3]));
    }
}

/// <summary>
/// Commands from Re-Fragmented Companion (or a script): it writes data\pluginConfigs\&lt;Mod&gt;\companion-command.json
/// as { "Command": "ToggleEditor", "Issued": &lt;unix ms&gt; }, written to a temp file and renamed. The mod reads it about
/// once a second, deletes it, and acts only on the commands it knows. Nothing is pressed in the game.
/// </summary>
internal sealed class CompanionCommands
{
    public const string FileName = "companion-command.json";
    private readonly string _path;
    private double _next;

    public CompanionCommands(string configDirectory) => _path = Path.Combine(configDirectory, FileName);

    /// <summary>The command waiting, or null (render thread, cheap: one file check a second).</summary>
    public string? Poll(double now)
    {
        if (now < _next)
            return null;
        _next = now + 1;
        try
        {
            if (!File.Exists(_path))
                return null;
            var text = File.ReadAllText(_path);
            File.Delete(_path);
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (!root.TryGetProperty("Command", out var c) || c.ValueKind != JsonValueKind.String)
                return null;
            if (root.TryGetProperty("Issued", out var i) && i.TryGetInt64(out var issued) && issued > 0
                && Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - issued) > 30_000)
                return null;
            var cmd = c.GetString();
            return cmd is { Length: > 0 and < 64 } ? cmd : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
