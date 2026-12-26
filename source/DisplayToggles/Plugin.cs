using ChaosGate;

namespace DisplayToggles;

// Uses the game's own console handler through Game.SetDisplay. Nothing is saved: the game's values come back on restart.
public sealed class Plugin : IChaosPlugin
{
    private PluginContext _ctx = null!;
    private bool _distantLod = true, _ssao = true, _deflicker = true, _hdr, _nearest;
    private float _shadow = 24000, _exposure = 1;
    private string _last = "";

    public bool HasSettings => true;

    public void Initialize(PluginContext context) => _ctx = context;

    public void Dispose() => _window?.Dispose();

    private void Send(string command)
    {
        var ok = _ctx.Game.SetDisplay(command);
        _last = (ok ? "Sent: " : "Refused: ") + command;
    }

    private XeroMods.SettingsWindow? _window;

    private XeroMods.SettingsWindow Window => _window ??= new XeroMods.SettingsWindow("Display Toggles", "v" + _ctx.Manifest.Version, "DisplayToggles",
        ("Display Toggles", "The game's own display settings, one at a time, to find what causes a problem.")) { About = new[]
        {
            ("What it is", "A troubleshooting tool. It turns the game's hidden display settings on and off while you play (far detail, shadow distance, SSAO, deflicker, HDR, exposure, picture filter)."),
            ("Use it to", "Find which setting causes a graphics problem: switch one at a time and watch what changes. Nothing is saved; the game goes back to normal when it restarts."),
        },
        ConfigDirectory = _ctx.ConfigDirectory };

    /// <summary>ChaosGate's own settings window for the plugin: opens the wide one, with a short summary.</summary>
    public void DrawSettings() => Window.DrawLauncher(() =>
    {
        XeroMods.Kit.Status("Display console: " + _ctx.Game.DisplayState, _ctx.Game.DisplayState == DisplayState.Ready ? Colors.Good : Colors.Dim);
        if (_last.Length > 0)
            XeroMods.Kit.Status(_last, Colors.Dim);
    });

    public void Draw() => Window.Draw(_ctx.Game.OverlayMenuOpen, DrawPage);

    private void DrawPage(int page)
    {
        XeroMods.Kit.Card("Now");
        XeroMods.Kit.Note("Switch one setting at a time and look whether the problem goes away. The game's own values come back when it restarts; the toggles here start from guesses, not from the game's current values.");
        XeroMods.Kit.Status("Display console: " + _ctx.Game.DisplayState, _ctx.Game.DisplayState == DisplayState.Ready ? Colors.Good : Colors.Dim);
        if (_last.Length > 0)
            XeroMods.Kit.Status(_last, _last.StartsWith("Refused", StringComparison.Ordinal) ? Colors.Warn : Colors.Dim);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Toggles");
        if (XeroMods.Kit.Toggle("Distant LOD", ref _distantLod, true, "distant_lod on/off"))
            Send("distant_lod " + (_distantLod ? "on" : "off"));
        if (XeroMods.Kit.Toggle("Deflicker", ref _deflicker, true, "deflicker on/off"))
            Send("deflicker " + (_deflicker ? "on" : "off"));
        if (XeroMods.Kit.Toggle("HDR", ref _hdr, false, "hdr on/off"))
            Send("hdr " + (_hdr ? "on" : "off"));
        if (XeroMods.Kit.Toggle("Nearest presentation filter", ref _nearest, false, "presentation_filter nearest/linear"))
            Send("presentation_filter " + (_nearest ? "nearest" : "linear"));
        if (XeroMods.Kit.Toggle("SSAO", ref _ssao, true, "ssao 1/0"))
            Send("ssao " + (_ssao ? "1" : "0"));
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Values");
        if (XeroMods.Kit.Slider("Shadow distance", ref _shadow, 0, 24000, "%.0f", 24000, "shadow_distance"))
            Send("shadow_distance " + ((int)_shadow).ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (XeroMods.Kit.Slider("Exposure", ref _exposure, 0.5f, 2f, "%.2f", 1, "exposure"))
            Send("exposure " + _exposure.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        XeroMods.Kit.EndCard();
    }
}
