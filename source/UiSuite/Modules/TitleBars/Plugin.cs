using System.Numerics;
using ChaosGate;

namespace TitleBars;

internal sealed class Plugin : IModule
{
    private enum Screen { Title, Menus, World }

    // Text input off this long after the login box had it means the player logged in.
    private const double LoginSettleSeconds = 1.0;
    private const double FadeSeconds = 0.2;
    // No HUD this long, with a text box open, means the game went back to the login box.
    private const double ReturnSeconds = 3.0;

    private static readonly string[] Modes = ["Title screen", "Every menu before the world", "Always", "Never"];
    private static readonly string[] Ratios = ["16:9", "16:10", "4:3"];
    private static readonly float[] RatioValues = [16f / 9f, 16f / 10f, 4f / 3f];

    private ModuleContext _ctx = null!;
    private Config _config = new();
    private ClientLog _log = null!;
    private HudWatch _hud = null!;
    private double _lastHud = -1;
    private bool _textOffInWorld;
    private Screen _screen = Screen.Title;
    private int _logCount;
    private bool _sawTextInput;
    private double _textOffSince = -1;
    private bool? _manual;
    private float _alpha;
    private double _lastTime;
    private bool _preview;
    private double _saveAt = -1;

    public bool HasSettings => true;

    public void Initialize(ModuleContext context)
    {
        _ctx = context;
        _config = context.LoadConfig<Config>();
        _config.Mode = Math.Clamp(_config.Mode, 0, Modes.Length - 1);
        _config.Ratio = Math.Clamp(_config.Ratio, 0, Ratios.Length - 1);
        _config.Opacity = Math.Clamp(_config.Opacity, 0.1f, 1f);
        _log = new ClientLog();
        _hud = new HudWatch(context.Hud.Acquire());
        _lastTime = context.Game.Time;
        // Shown from the first frame (no fade in at start), so the game's first title frames, drawn past the
        // picture by a widescreen patch, are already covered.
        _alpha = Visible() ? 1f : 0f;
        context.Update += OnUpdate;
        UiSuite.ModToolsLink.Publish("UiSuite/Title Bars", () => UiSuite.ModToolsLink.Lines(
            "screen now: " + _screen,
            "HUD reader: " + _hud.Status + (_hud.Live ? ", HUD drawn now" : ""),
            "client log: " + _log.Status,
            "text box open: " + (_ctx.Game.TextInputOpen ? "yes" : "no")));
        context.Log.Info("client log: " + (_log.Path.Length > 0 ? _log.Path : "not found"));
    }

    public void Dispose()
    {
        UiSuite.ModToolsLink.Remove("UiSuite/Title Bars");
        _ctx.Update -= OnUpdate;
        _log.Dispose();
        _ctx.Hud.Release();
        if (_saveAt >= 0)
            _ctx.SaveConfig(_config);
    }

    private void SetScreen(Screen s)
    {
        if (s == _screen)
            return;
        _screen = s;
        _manual = null;
        _sawTextInput = false;
        _textOffSince = -1;
        _textOffInWorld = false;
        _ctx.Log.Info("screen: " + s);
    }

    private void OnUpdate()
    {
        var now = _ctx.Game.Time;
        var dt = Math.Clamp(now - _lastTime, 0, 0.25);
        _lastTime = now;

        if (_hud.Live)
        {
            _lastHud = now;
            SetScreen(Screen.World);
        }

        var count = _log.Count;
        if (count != _logCount)
        {
            _logCount = count;
            SetScreen(_log.Last == ClientLog.Event.World ? Screen.World : Screen.Title);
        }

        var typing = _ctx.Game.TextInputOpen;
        if (_screen == Screen.Title)
        {
            if (typing)
            {
                _sawTextInput = true;
                _textOffSince = -1;
            }
            else if (_sawTextInput)
            {
                if (_textOffSince < 0)
                    _textOffSince = now;
                else if (now - _textOffSince >= LoginSettleSeconds)
                    SetScreen(Screen.Menus);
            }
        }
        else if (_screen == Screen.World)
        {
            // Back at the login box: no HUD for a while and the keyboard went to a text box. Loading screens have no
            // text box, and chat only opens while the HUD is up.
            if (!typing)
                _textOffInWorld = true;
            else if (_textOffInWorld && _hud.Working && _lastHud >= 0 && now - _lastHud >= ReturnSeconds)
                SetScreen(Screen.Title);
        }

        if (_saveAt >= 0 && now >= _saveAt)
        {
            _saveAt = -1;
            _ctx.SaveConfig(_config);
        }

        var target = Visible() ? 1f : 0f;
        if (!_config.Fade)
            _alpha = target;
        else
        {
            var step = (float)(dt / FadeSeconds);
            _alpha = _alpha < target ? Math.Min(target, _alpha + step) : Math.Max(target, _alpha - step);
        }
    }

    private bool AutoVisible() => _config.Mode switch
    {
        0 => _screen == Screen.Title,
        1 => _screen != Screen.World,
        2 => true,
        _ => false,
    };

    private bool Visible() => (_preview && _ctx.Game.OverlayMenuOpen) || (_manual ?? AutoVisible());

    /// <summary>Width of each side bar for this window, 0 when the window is not wider than the chosen ratio.</summary>
    private float BarWidth(Vector2 display)
    {
        if (display.X <= 0 || display.Y <= 0)
            return 0;
        var picture = MathF.Round(display.Y * RatioValues[_config.Ratio]);
        var side = MathF.Floor((display.X - picture) / 2f);
        return side >= 1 ? side : 0;
    }

    public void Draw()
    {
        if (_alpha <= 0)
            return;
        var display = Ui.DisplaySize;
        var side = BarWidth(display);
        if (side <= 0)
            return;
        var color = new Vector4(0, 0, 0, _alpha * _config.Opacity);
        // A window of our own covering the screen (its edge just off screen), drawn behind other windows and letting
        // clicks through. Drawing outside a window would land in ImGui's fallback "Debug" window instead.
        Ui.SetNextWindowPos(new Vector2(-2, -2), Cond.Always);
        Ui.SetNextWindowSize(display + new Vector2(4, 4), Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        if (Ui.Begin("##TitleBars", WindowFlags.NoDecoration | WindowFlags.NoBackground | WindowFlags.NoInputs | WindowFlags.NoMove
                     | WindowFlags.NoSavedSettings | WindowFlags.NoFocusOnAppearing | WindowFlags.NoBringToFrontOnFocus))
        {
            ChaosGate.Draw.RectFilled(new Vector2(-2, -2), new Vector2(side, display.Y + 2), color);
            ChaosGate.Draw.RectFilled(new Vector2(display.X - side, -2), display + new Vector2(2, 2), color);
        }
        Ui.End();
        Ui.PopStyleVar();
    }

    private void Changed() => _saveAt = _ctx.Game.Time + 1.0;

    public void DrawSettings()
    {
        Ui.TextWrapped("Black bars over the sides of a wide screen, so the picture shows at 16:9 and what the game draws past its edges stays hidden.");
        Ui.Separator();

        var mode = _config.Mode;
        Ui.SetNextItemWidth(260);
        if (Ui.Combo("Show bars on", ref mode, Modes))
        {
            _config.Mode = mode;
            _manual = null;
            Changed();
        }
        var ratio = _config.Ratio;
        Ui.SetNextItemWidth(260);
        if (Ui.Combo("Picture shape", ref ratio, Ratios))
        {
            _config.Ratio = ratio;
            Changed();
        }
        var opacity = _config.Opacity;
        Ui.SetNextItemWidth(260);
        if (Ui.SliderFloat("Opacity", ref opacity, 0.1f, 1f, "%.2f"))
        {
            _config.Opacity = opacity;
            Changed();
        }
        var fade = _config.Fade;
        if (Ui.Checkbox("Fade in and out", ref fade))
        {
            _config.Fade = fade;
            Changed();
        }
        var shown = _manual ?? AutoVisible();
        if (Ui.Checkbox("Bars on this screen", ref shown))
            _manual = shown == AutoVisible() ? null : shown;
        Ui.SameLine();
        Ui.TextColored(Colors.Dim, _manual == null ? "(automatic)" : "(your choice until the screen changes)");
        Ui.Checkbox("Preview the bars while this menu is open", ref _preview);

        Ui.Separator();
        var display = Ui.DisplaySize;
        var side = BarWidth(display);
        var shape = display.Y > 0 ? display.X / display.Y * 9f : 0f;
        Ui.TextColored(Colors.Dim, $"Window: {display.X:0} x {display.Y:0} ({shape:0.##}:9)");
        Ui.TextColored(Colors.Dim, side > 0
            ? $"Bars: {side:0} px on each side, picture {display.X - 2 * side:0} x {display.Y:0}"
            : $"No bars: the window is not wider than {Ratios[_config.Ratio]}");
        var where = _screen switch
        {
            Screen.Title => "title screen",
            Screen.Menus => "menus after login",
            _ => "in the world",
        };
        Ui.TextColored(Colors.Dim, "Screen now: " + where);
    }
}
