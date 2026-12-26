using System.Globalization;
using ChaosGate;

namespace FarView;

// Sets the client's own display settings through its console handler (Game.SetDisplay): distant_lod and
// shadow_distance. It does not change how far characters are drawn: that stays the game's own Options setting
// (Player draw distance, at most 8000), so nobody sees farther than the game allows. The game forgets these settings
// when it closes, so they are sent again at every start, and a few times in the first minute in case the game applies
// its saved options after the plugin loads.
public sealed class Plugin : IChaosPlugin
{
    private const float MaxShadow = 24000;
    private static readonly double[] ReapplyAt = [10, 30, 60];

    private PluginContext _ctx = null!;
    private Config _cfg = new();
    private double _startedAt = -1;
    private int _nextReapply;
    private double _saveAt = -1;
    private string _last = "";

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _cfg = Sanitize(context.LoadConfig<Config>() ?? new Config());
        _ctx.Update += OnUpdate;
        ApplyAll();
    }

    public void Dispose()
    {
        _window?.Dispose();
        _ctx.Update -= OnUpdate;
        if (_saveAt >= 0)
            Save();
        // Turning the plugin off gives the far actors back the game's cadence. The shadow distance stays until the
        // game restarts or the Options menu sets it, since its earlier value can't be read back.
        if (_cfg.FullAnimation)
            _ctx.Game.SetDisplay("distant_lod on");
    }

    public void Draw() => Window.Draw(_ctx.Game.OverlayMenuOpen, DrawPage);

    private static Config Sanitize(Config c)
    {
        c.ShadowDistance = float.IsFinite(c.ShadowDistance) ? Math.Clamp(c.ShadowDistance, 0, MaxShadow) : MaxShadow;
        return c;
    }

    private void OnUpdate()
    {
        var now = _ctx.Game.Time;
        if (_startedAt < 0)
            _startedAt = now;
        if (_nextReapply < ReapplyAt.Length && now - _startedAt >= ReapplyAt[_nextReapply]) {
            _nextReapply++;
            ApplyAll();
        }
        if (_saveAt >= 0 && now >= _saveAt)
            Save();
    }

    private void Save()
    {
        _saveAt = -1;
        // A file error (locked by a sync tool or antivirus) is logged, not thrown: it would stop the plugin, or in
        // Dispose keep the far animation from being given back.
        try { _ctx.SaveConfig(_cfg); }
        catch (Exception ex) { _ctx.Log.Error(ex, "saving the settings"); }
    }

    private void Changed()
    {
        _saveAt = _ctx.Game.Time + 1.0;
    }

    private static string Num(float v) => ((int)MathF.Round(v)).ToString(CultureInfo.InvariantCulture);

    private void ApplyAll()
    {
        ApplyAnimation();
        ApplyShadow();
    }

    private void ApplyAnimation()
    {
        if (_cfg.FullAnimation)
            Send("distant_lod off");
    }

    private void ApplyShadow()
    {
        if (_cfg.ShadowDistanceOn)
            Send("shadow_distance " + Num(_cfg.ShadowDistance));
    }

    private void Send(string command)
    {
        if (!_ctx.Game.SetDisplay(command)) {
            _last = "Refused: " + command;
            _ctx.Log.Error("refused: " + command);
        }
    }

    private XeroMods.SettingsWindow? _window;

    private XeroMods.SettingsWindow Window => _window ??= new XeroMods.SettingsWindow("Far View", "v" + _ctx.Manifest.Version, "FarView",
        ("Far View", "The game's own far-animation and shadow-distance settings, sent at every start.")) { About = new[]
        {
            ("What it is", "Keeps far-away players and monsters fully animated, instead of moving stiffly in the distance, and draws shadows farther out."),
            ("How", "Uses the game's own hidden display settings and applies them at every start. How far characters are drawn is still the game's own Options setting."),
        },
        ConfigDirectory = _ctx.ConfigDirectory };

    private void StateStatus()
    {
        var state = _ctx.Game.DisplayState;
        XeroMods.Kit.Status(state switch {
                DisplayState.Ready => "Applied to the game.",
                DisplayState.Unavailable => "The game's display settings can't be reached on this client. Nothing changes.",
                _ => "Waiting for the game. Settings apply once it is found.",
            },
            state == DisplayState.Ready ? Colors.Good : state == DisplayState.Unavailable ? Colors.Bad : Colors.Dim);
    }

    /// <summary>ChaosGate's own settings window for the plugin: opens the wide one, with a short summary.</summary>
    public void DrawSettings() => Window.DrawLauncher(StateStatus);

    private void DrawPage(int page)
    {
        var defaults = new Config();
        XeroMods.Kit.Card("Now");
        StateStatus();
        if (_last.Length > 0)
            XeroMods.Kit.Note(_last);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Far characters", "How far players and monsters are drawn stays the game's own setting: Options, Player draw distance (Max is 8000).");
        bool anim = _cfg.FullAnimation;
        if (XeroMods.Kit.Toggle("Animate far players and monsters fully", ref anim, defaults.FullAnimation,
                "The game normally moves far characters at a lower rate to save time. This keeps them as smooth as near ones.")) {
            _cfg.FullAnimation = anim;
            Send(anim ? "distant_lod off" : "distant_lod on");
            Changed();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Shadows");
        bool shadowOn = _cfg.ShadowDistanceOn;
        if (XeroMods.Kit.Toggle("Shadow distance", ref shadowOn, defaults.ShadowDistanceOn, "How far away characters still cast shadows.")) {
            _cfg.ShadowDistanceOn = shadowOn;
            if (shadowOn) ApplyShadow();
            Changed();
        }
        Ui.BeginDisabled(!_cfg.ShadowDistanceOn);
        float shadow = _cfg.ShadowDistance;
        if (XeroMods.Kit.Slider("Distance", ref shadow, 0, MaxShadow, "%.0f", defaults.ShadowDistance,
                "How far away characters still cast shadows (used while Shadow distance is on).")) {
            _cfg.ShadowDistance = MathF.Round(shadow);
            ApplyShadow();
            Changed();
        }
        Ui.EndDisabled();
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Apply");
        if (XeroMods.Kit.Action("Every setting", "Apply again", "Sends every setting again, for example after changing the game's own Options."))
            ApplyAll();
        XeroMods.Kit.EndCard();
    }
}
