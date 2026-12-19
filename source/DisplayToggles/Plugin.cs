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

    public void Dispose() { }

    private void Send(string command)
    {
        var ok = _ctx.Game.SetDisplay(command);
        _last = (ok ? "Sent: " : "Refused: ") + command;
    }

    public void DrawSettings()
    {
        Ui.TextWrapped("Switch one setting at a time and look whether the problem goes away. The game's own values come back when it restarts; the toggles here start from guesses, not from the game's current values.");
        Ui.TextColored(Colors.Dim, "Display console: " + _ctx.Game.DisplayState);
        Ui.Separator();
        if (Ui.Checkbox("Distant LOD", ref _distantLod))
            Send("distant_lod " + (_distantLod ? "on" : "off"));
        if (Ui.Checkbox("Deflicker", ref _deflicker))
            Send("deflicker " + (_deflicker ? "on" : "off"));
        if (Ui.Checkbox("HDR", ref _hdr))
            Send("hdr " + (_hdr ? "on" : "off"));
        if (Ui.Checkbox("Nearest presentation filter", ref _nearest))
            Send("presentation_filter " + (_nearest ? "nearest" : "linear"));
        if (Ui.Checkbox("SSAO", ref _ssao))
            Send("ssao " + (_ssao ? "1" : "0"));
        Ui.SetNextItemWidth(220);
        if (Ui.SliderFloat("Shadow distance", ref _shadow, 0, 24000, "%.0f"))
            Send("shadow_distance " + ((int)_shadow).ToString(System.Globalization.CultureInfo.InvariantCulture));
        Ui.SetNextItemWidth(220);
        if (Ui.SliderFloat("Exposure", ref _exposure, 0.5f, 2f, "%.2f"))
            Send("exposure " + _exposure.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        if (_last.Length > 0)
            Ui.TextColored(Colors.Dim, _last);
    }
}
