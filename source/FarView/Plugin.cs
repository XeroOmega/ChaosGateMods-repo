using System.Globalization;
using ChaosGate;

namespace FarView;

// Sets the client's own display settings through its console handler (Game.SetDisplay): draw_distance, distant_lod
// and shadow_distance. The game forgets them when it closes, so they are sent again at every start, and a few times
// in the first minute in case the game applies its saved options after the plugin loads.
public sealed class Plugin : IChaosPlugin
{
    private const float MinDraw = 250, MaxDraw = 24000, MaxShadow = 24000;
    // The Options menu's Player draw distance values, Min to Max, from the client.
    private static readonly float[] MenuSteps = [600, 2000, 4000, 6000, 8000];
    private static readonly double[] ReapplyAt = [10, 30, 60];

    private PluginContext _ctx = null!;
    private Config _cfg = new();
    private double _startedAt = -1;
    private int _nextReapply;
    private double _saveAt = -1;
    private bool _drawRefused;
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
        _ctx.Update -= OnUpdate;
        if (_saveAt >= 0)
            Save();
        // Turning the plugin off gives the far actors back the game's cadence. The draw and shadow distances stay
        // until the game restarts or the Options menu sets them, since their earlier values can't be read back.
        if (_cfg.FullAnimation)
            _ctx.Game.SetDisplay("distant_lod on");
    }

    public void Draw() { }

    private static Config Sanitize(Config c)
    {
        c.DrawDistance = float.IsFinite(c.DrawDistance) ? Math.Clamp(c.DrawDistance, MinDraw, MaxDraw) : MaxDraw;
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
        _ctx.SaveConfig(_cfg);
    }

    private void Changed()
    {
        _saveAt = _ctx.Game.Time + 1.0;
    }

    private static string Num(float v) => ((int)MathF.Round(v)).ToString(CultureInfo.InvariantCulture);

    private void ApplyAll()
    {
        ApplyAnimation();
        ApplyDraw();
        ApplyShadow();
    }

    private void ApplyAnimation()
    {
        if (_cfg.FullAnimation)
            Send("distant_lod off");
    }

    private void ApplyDraw()
    {
        if (!_cfg.DrawDistanceOn)
            return;
        // Refused by a core that doesn't list draw_distance yet; the settings say so.
        _drawRefused = !_ctx.Game.SetDisplay("draw_distance " + Num(_cfg.DrawDistance));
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

    private static string MenuEquivalent(float v)
    {
        string[] names = ["Min", "Low", "Medium", "High", "Max"];
        for (int i = 0; i < MenuSteps.Length; i++)
            if (MathF.Abs(v - MenuSteps[i]) < 1)
                return $" (the menu's {names[i]})";
        return v > MenuSteps[^1] ? $" ({v / MenuSteps[^1]:0.#}x the menu's Max)" : "";
    }

    public void DrawSettings()
    {
        var state = _ctx.Game.DisplayState;
        Ui.TextColored(state == DisplayState.Ready ? Colors.Good : state == DisplayState.Unavailable ? Colors.Bad : Colors.Dim,
            state switch {
                DisplayState.Ready => "Applied to the game.",
                DisplayState.Unavailable => "The game's display settings can't be reached on this client. Nothing changes.",
                _ => "Waiting for the game. Settings apply once it is found.",
            });
        Ui.Separator();

        bool anim = _cfg.FullAnimation;
        if (Ui.Checkbox("Animate far players and monsters fully", ref anim)) {
            _cfg.FullAnimation = anim;
            Send(anim ? "distant_lod off" : "distant_lod on");
            Changed();
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("The game normally moves far characters at a lower rate to save time. This keeps them as smooth as near ones.");

        Ui.Spacing();
        bool drawOn = _cfg.DrawDistanceOn;
        if (Ui.Checkbox("Draw distance for players and monsters", ref drawOn)) {
            _cfg.DrawDistanceOn = drawOn;
            if (drawOn) ApplyDraw();
            Changed();
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("How far away animated characters are still drawn. Off leaves the game's Player draw distance option in charge.");
        Ui.BeginDisabled(!_cfg.DrawDistanceOn);
        float draw = _cfg.DrawDistance;
        Ui.SetNextItemWidth(260);
        if (Ui.SliderFloat("##draw", ref draw, MinDraw, MaxDraw, "%.0f")) {
            _cfg.DrawDistance = MathF.Round(draw);
            ApplyDraw();
            Changed();
        }
        Ui.SameLine();
        Ui.TextColored(Colors.Dim, MenuEquivalent(_cfg.DrawDistance).Trim(' ', '(', ')'));
        Ui.EndDisabled();
        if (_cfg.DrawDistanceOn && _drawRefused)
            Ui.TextWrapped("Your ChaosGate core files don't allow this setting yet (see the README). Until then, the game's Options, Player draw distance, Max is 8000.");

        Ui.Spacing();
        bool shadowOn = _cfg.ShadowDistanceOn;
        if (Ui.Checkbox("Shadow distance", ref shadowOn)) {
            _cfg.ShadowDistanceOn = shadowOn;
            if (shadowOn) ApplyShadow();
            Changed();
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("How far away characters still cast shadows.");
        Ui.BeginDisabled(!_cfg.ShadowDistanceOn);
        float shadow = _cfg.ShadowDistance;
        Ui.SetNextItemWidth(260);
        if (Ui.SliderFloat("##shadow", ref shadow, 0, MaxShadow, "%.0f")) {
            _cfg.ShadowDistance = MathF.Round(shadow);
            ApplyShadow();
            Changed();
        }
        Ui.EndDisabled();

        Ui.Spacing();
        if (Ui.Button("Apply again"))
            ApplyAll();
        if (Ui.IsItemHovered())
            Ui.SetTooltip("Sends every setting again, for example after changing the game's own Options.");
        if (_last.Length > 0)
            Ui.TextColored(Colors.Dim, _last);
    }
}
