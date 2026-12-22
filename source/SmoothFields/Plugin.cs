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
    public void Dispose() { }

    /// <summary>The core files take settings live: Core Pack 1.4.0 or later marks the framework so.</summary>
    private static readonly bool Live = typeof(PluginContext).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Any(a => a.Key == "ChaosGateCorePatch" && a.Value is { } v && v.StartsWith("hud-layout ", StringComparison.Ordinal)
                  && Version.TryParse(v["hud-layout ".Length..], out var ver) && ver >= new Version(1, 4, 0));

    // 0 is sharp; the averaged area is otherwise 1 to 3 copy texels wide, as the overlay reads it.
    private static float Snap(float v) => v < 0.5f ? 0f : Math.Clamp(v, 1f, 3f);

    private float ReadFloat(string key, float fallback)
    {
        var buffer = new char[32];
        var n = ReadIni(Section, key, "", buffer, (uint)buffer.Length, _ini);
        return float.TryParse(new string(buffer, 0, (int)n), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
               && float.IsFinite(v) ? v : fallback;
    }

    private void Store()
    {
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

    public void DrawSettings()
    {
        Ui.TextWrapped("In fields the game blurs the distance by redrawing it from a small copy of the picture. The game reads that copy at one spot per pixel of the copy, which makes blocky, flickering edges around near objects. Smooth Fields averages an area instead.");
        Ui.Separator();
        Ui.SetNextItemWidth(240);
        if (Ui.SliderFloat("Softness", ref _softness, 0f, 3f, _softness < 0.5f ? "sharp" : "%.2f"))
        {
            _softness = Snap(_softness);
            Store();
        }
        Ui.TextDisabled("0 (sharp) turns the distance blur off: far terrain is drawn at full detail. 1 averages the blur's own pixels; higher is blurrier and steadier.");
        Ui.SetNextItemWidth(240);
        if (Ui.SliderInt("Quality", ref _taps, 2, 8))
            Store();
        Ui.TextDisabled("Samples per side for each pixel of the copy (up to 64 in all). Higher is smoother and costs more GPU time in fields.");
        if (Ui.Button("Defaults"))
        {
            (_softness, _taps) = (DefaultSoftness, DefaultTaps);
            Store();
        }
        Ui.Separator();
        if (_error != null)
            Ui.TextColored(Colors.Warn, _error);
        if (!_next)
            Ui.TextColored(Colors.Dim, "Could not turn on: see the ChaosGate log.");
        else if (Live)
            Ui.TextColored(Colors.Dim, "Changes apply at once. Turning the plugin on the first time needs one game restart.");
        else
        {
            Ui.TextColored(Colors.Dim, "Settings apply from the next game start (Core Pack 1.4.0 applies them at once).");
            Ui.TextColored(Colors.Dim, "To turn Smooth Fields off, disable this plugin and restart the game.");
        }
    }
}
