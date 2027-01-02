using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ChaosGate;

namespace SmoothFields;

// The work is in the overlay (it swaps a smoothed copy of the game's GS pipeline in at draw time); this plugin asks for
// it and keeps its two settings in overlay.ini [smoothfields]. With Core Pack 1.4.0 or later the settings reach the
// overlay live; with older core files the overlay reads them at game start.
public sealed partial class Plugin : IChaosPlugin
{
    private const string Section = "smoothfields";
    private const float DefaultSoftness = 1f;
    private const int DefaultTaps = 4;

    [LibraryImport("kernel32.dll", EntryPoint = "WritePrivateProfileStringW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WriteIni(string section, string key, string? value, string path);

    [LibraryImport("kernel32.dll", EntryPoint = "GetPrivateProfileStringW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint ReadIni(string section, string key, string fallback, [Out] char[] buffer, uint size, string path);

    private PluginContext _ctx = null!;
    private string _ini = "";
    private bool _next;
    private float _softness = DefaultSoftness, _startSoftness;
    private int _taps = DefaultTaps, _startTaps;
    private string? _error;

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        // ConfigDirectory is data\pluginConfigs\SmoothFields; overlay.ini sits in data.
        _ini = Path.GetFullPath(Path.Combine(context.ConfigDirectory, "..", "..", "overlay.ini"));
        _softness = Snap(ReadFloat("softness", DefaultSoftness));
        _taps = (int)Math.Clamp(ReadFloat("taps", DefaultTaps), 2, 8);
        (_startSoftness, _startTaps) = (_softness, _taps);
        _next = _ctx.RequestSmoothFields(true);
    }

    // Nothing to withdraw: ChaosGate drops the request itself when the plugin is turned off, updated or removed (a
    // request withdrawn here would also be gone after a normal game exit).
    public void Dispose() => _window?.Dispose();

    /// <summary>The Core Pack version the framework is marked with, or null.</summary>
    private static readonly Version? Core = typeof(PluginContext).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Where(a => a.Key == "ChaosGateCorePatch" && a.Value is { } v && v.StartsWith("hud-layout ", StringComparison.Ordinal))
        .Select(a => Version.TryParse(a.Value!["hud-layout ".Length..], out var ver) ? ver : null).FirstOrDefault(v => v != null);

    /// <summary>A ChaosGate release with the change built in (no Core Pack marker): its framework has the live
    /// settings slot, and that change came with the always-in hooks, so it does both.</summary>
    private static readonly bool Upstream = Core == null
        && typeof(PluginContext).Assembly.GetType("ChaosGate.NativeApi")?.GetField("SmoothFieldsSet") != null;

    /// <summary>The core files take settings live: Core Pack 1.4.0 or later, or a ChaosGate release with it built in.</summary>
    private static readonly bool Live = Upstream || Core >= new Version(1, 4, 0);
    /// <summary>On and off apply live too, without a restart: Core Pack 1.4.1 or later (its overlay's hooks are always
    /// in), or a ChaosGate release with it built in.</summary>
    /// <summary>ChaosGate 0.8.48 and later (built in) put the hooks in only when a plugin asked at start, so the first
    /// turn-on needs a restart there; after that, off and on again are live (ChaosGate says when a restart is needed).</summary>
    private static readonly bool HotSwap = Core >= new Version(1, 4, 1);

    // 0 is sharp; the averaged area is otherwise 1 to 3 copy texels wide, as the overlay reads it.
    private static float Snap(float v) => v < 0.5f ? 0f : Math.Clamp(v, 1f, 3f);

    private float ReadFloat(string key, float fallback)
    {
        var buffer = new char[32];
        var n = ReadIni(Section, key, "", buffer, (uint)buffer.Length, _ini);
        return float.TryParse(new string(buffer, 0, (int)n), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
               && float.IsFinite(v) ? v : fallback;
    }

    private float _storedSoftness = float.NaN;
    private int _storedTaps = -1;

    private void Store()
    {
        // A slider being dragged reports every frame: overlay.ini is written only when a value really changed.
        if (_error == null && _softness == _storedSoftness && _taps == _storedTaps)
            return;
        (_storedSoftness, _storedTaps) = (_softness, _taps);
        var ok = WriteIni(Section, "softness", _softness == DefaultSoftness ? null : _softness.ToString("0.00", CultureInfo.InvariantCulture), _ini)
                 & WriteIni(Section, "taps", _taps == DefaultTaps ? null : _taps.ToString(CultureInfo.InvariantCulture), _ini);
        _error = ok ? null : $"overlay.ini could not be written (error {Marshal.GetLastPInvokeError()})";
        if (Live)
        {
            // Asking again hands the new overlay.ini values to the overlay now.
            if (ok)
                _ctx.RequestSmoothFields(true);
            return;
        }
        var changed = MathF.Abs(_softness - _startSoftness) > 0.001f || _taps != _startTaps;
        _ctx.RestartNeeded(changed ? "Restart the game to use the new Smooth Fields settings." : null);
    }

    private XeroMods.SettingsWindow? _window;

    private XeroMods.SettingsWindow Window => _window ??= new XeroMods.SettingsWindow("Smooth Fields", "v" + _ctx.Manifest.Version, "SmoothFields",
        ("Smooth Fields", "A smoother distance blur in fields.")) { About = new[]
        {
            ("What it is", "Makes the far-away blur in field areas look smooth. Without it, trees, rocks and shadows get blocky, flickering edges where the blur starts."),
            ("Settings", "Softness picks how soft the distance looks, from sharp (no blur at all) to very soft. Quality trades a little speed for a cleaner result."),
            ("Needs", "Needs the Vulkan renderer and the Core Pack. Built into ChaosGate 0.8.48 and later; older ChaosGate needs the Core Pack. Changes to its settings show at once; turning it on the first time may need one restart."),
        },
        ConfigDirectory = _ctx.ConfigDirectory };

    /// <summary>ChaosGate's own settings window for the plugin: opens the wide one, with a short summary.</summary>
    public void DrawSettings() => Window.DrawLauncher(() =>
    {
        XeroMods.Kit.Status(_next ? "Smooth Fields: on" : "Smooth Fields: could not turn on (see the ChaosGate log)", _next ? Colors.Good : Colors.Warn);
        XeroMods.Kit.Status($"Softness {(_softness < 0.5f ? "sharp" : _softness.ToString("0.00", CultureInfo.InvariantCulture))}, quality {_taps}", Colors.Dim);
    });

    public void Draw() => Window.Draw(_ctx.Game.OverlayMenuOpen, DrawPage);

    private void DrawPage(int page)
    {
        XeroMods.Kit.Card("Distance blur", "In fields the game blurs the distance by redrawing it from a small copy of the picture. The game reads that copy at one spot per pixel of the copy, which makes blocky, flickering edges around near objects. Smooth Fields averages an area instead.");
        if (XeroMods.Kit.Slider("Softness", ref _softness, 0f, 3f, _softness < 0.5f ? "sharp" : "%.2f", DefaultSoftness,
                "0 (sharp) turns the distance blur off: far terrain is drawn at full detail. 1 averages the blur's own pixels; higher is blurrier and steadier."))
        {
            _softness = Snap(_softness);
            Store();
        }
        if (XeroMods.Kit.SliderInt("Quality", ref _taps, 2, 8, "%d", DefaultTaps,
                "Samples per side for each pixel of the copy (up to 64 in all). Higher is smoother and costs more GPU time in fields."))
            Store();
        if (XeroMods.Kit.Action("Both settings", "Defaults", "Softness and Quality back to their defaults."))
        {
            (_softness, _taps) = (DefaultSoftness, DefaultTaps);
            Store();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Status");
        XeroMods.Kit.Status(Core != null ? $"Core files: Core Pack (hud-layout {Core})"
            : Upstream ? "Core files: built into this ChaosGate release" : "Core files: neither the Core Pack nor a ChaosGate release with Smooth Fields built in",
            Core != null || Upstream ? Colors.Good : Colors.Dim);
        if (_error != null)
            XeroMods.Kit.Status(_error, Colors.Warn);
        if (!_next)
            XeroMods.Kit.Status("Could not turn on: see the ChaosGate log.", Colors.Warn);
        else if (HotSwap)
            XeroMods.Kit.Status("Changes apply at once, and so does turning the plugin on or off: no restart.", Colors.Good);
        else if (Live)
            XeroMods.Kit.Status("Changes apply at once.", Colors.Good);
        else
            XeroMods.Kit.Status("Settings apply from the next game start.", Colors.Dim);
        if (_next && !HotSwap && Live)
            XeroMods.Kit.Note(Upstream ? "Turning the plugin on the first time needs one game restart; after that, turning it off and on again applies at once."
                : "Turning the plugin on the first time needs one game restart (Core Pack 1.4.1 needs none).");
        else if (_next && !Live)
        {
            XeroMods.Kit.Note("Core Pack 1.4.0 applies them at once.");
            XeroMods.Kit.Note("To turn Smooth Fields off, disable this plugin and restart the game.");
        }
        XeroMods.Kit.EndCard();
    }
}
