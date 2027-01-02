using System.Numerics;
using ChaosGate;

namespace TitleBars;

internal sealed partial class Plugin : IModule
{
    /// <summary>Its readout on Mod Tools' Linked mods page (and the page Mod Tools has for it).</summary>
    private ModToolsLink? _diag;

    private enum Screen { Title, Menus, World }

    // Text input off this long after the login box had it means the player logged in.
    private const double LoginSettleSeconds = 1.0;
    private const double FadeSeconds = 0.2;
    // No HUD this long, with a text box open, means the game went back to the login box.
    private const double ReturnSeconds = 3.0;

    private static readonly string[] Modes = ["Title screen", "Every menu before the world", "Always", "Never"];
    private static readonly string[] Ratios = ["16:9", "16:10", "4:3"];
    private static readonly float[] RatioValues = [16f / 9f, 16f / 10f, 4f / 3f];
    private static readonly string[] Styles = ["Rune frame", "Black bars"];
    private static readonly string[] Tints = ["Gold", "Teal", "Silver"];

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
        // Settings from before 2.5.0: "title screen" was the default, which left the title menu after login and character
        // select without edges. They show on every menu before the world now.
        if (_config.Version < 1)
        {
            if (_config.Mode == 0)
                _config.Mode = 1;
            _config.Version = 1;
            _saveAt = 0;
        }
        _config.Mode = Math.Clamp(_config.Mode, 0, Modes.Length - 1);
        _config.Ratio = Math.Clamp(_config.Ratio, 0, Ratios.Length - 1);
        _config.Opacity = Math.Clamp(_config.Opacity, 0.1f, 1f);
        _config.Style = Math.Clamp(_config.Style, 0, Styles.Length - 1);
        _config.Tint = Math.Clamp(_config.Tint, 0, Tints.Length - 1);
        _config.PictureHeight = Math.Clamp(_config.PictureHeight, 0.4f, 1f);
        _config.PictureWidth = Math.Clamp(_config.PictureWidth, 0.5f, 1.5f);
        TitlePicture.Height = _config.PictureHeight;
        TitlePicture.Width = _config.PictureWidth;
        _log = new ClientLog();
        _hud = new HudWatch(context.Hud.Acquire());
        _lastTime = context.Game.Time;
        // Shown from the first frame (no fade in at start), so the game's first title frames, drawn past the
        // picture by a widescreen patch, are already covered.
        _alpha = Visible() ? 1f : 0f;
        context.Update += OnUpdate;
        _diag = new ModToolsLink("UiSuite", "UI Suite");
        _diag.Probe("Title Bars", "Title bars", () => new[] {
            "screen now: " + _screen,
            "HUD reader: " + _hud.Status + (_hud.Live ? ", HUD drawn now" : ""),
            "client log: " + _log.Status,
            "text box open: " + (_ctx.Game.TextInputOpen ? "yes" : "no"),
            "background: " + BackgroundStatus()});
        context.Log.Info("client log: " + (_log.Path.Length > 0 ? _log.Path : "not found"));
    }

    public void Dispose()
    {
        _diag?.Dispose();
        _ctx.Update -= OnUpdate;
        DropBackground();
        _log.Dispose();
        _ctx.Hud.Release();
        if (_saveAt >= 0)
            Save();
    }

    /// <summary>A file error (locked by a sync tool or antivirus) is logged and retried, not thrown: it would stop Title
    /// Bars.</summary>
    private void Save()
    {
        _saveAt = -1;
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) { _ctx.Log.Error(ex, "saving the settings"); }
    }

    private void SetScreen(Screen s)
    {
        if (s == _screen)
            return;
        // Into the world from a menu with the edges showing: they stay until the character is in (the HUD drawn), then
        // fade out from the centre.
        if (s == Screen.World && _alpha > 0 && _config.Fade && (_manual ?? AutoVisible()) && _config.Mode != 2)
            (_outroWait, _worldAt, _outroAt) = (true, _ctx.Game.Time, -1);
        else
            (_outroWait, _outroAt) = (false, -1);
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
            // Character select or the World screen is up (UI Suite reads them): back from the world without a login box.
            // Client 0.1.825a_1 writes no client log, so its "disconnect transition" line no longer comes.
            if (!_hud.Live && (UiMenu.GameChars.Fresh(now) || UiMenu.GameWorld.Fresh(now)))
                SetScreen(Screen.Menus);
            // Back at the login box: no HUD for a while and the keyboard went to a text box. Loading screens have no
            // text box, and chat only opens while the HUD is up.
            if (!typing)
                _textOffInWorld = true;
            else if (_textOffInWorld && _hud.Working && _lastHud >= 0 && now - _lastHud >= ReturnSeconds)
                SetScreen(Screen.Title);
        }

        if (_saveAt >= 0 && now >= _saveAt)
            Save();
        SyncBackground();

        // The fade into the world: started a moment after the HUD shows (the character has loaded), or after a while
        // when the HUD can't be read.
        if (_outroWait && (_hud.Live || !_hud.Working && now - _worldAt > OutroNoHud))
            (_outroWait, _outroAt) = (false, now + OutroDelay);
        if (_outroAt >= 0 && now >= _outroAt + OutroSeconds)
        {
            _outroAt = -1;
            _alpha = 0;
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

    private bool Visible() => (_preview && _ctx.Game.OverlayMenuOpen) || _outroWait || _outroAt >= 0 || (_manual ?? AutoVisible());

    // ---- Into the world: a fade from the centre out -------------------------------------------------------------------

    private const double OutroDelay = 0.75, OutroSeconds = 0.9, OutroNoHud = 4.0;
    private bool _outroWait;
    private double _worldAt = -1, _outroAt = -1;

    /// <summary>How far the fade into the world is: 0 not started, 1 done.</summary>
    private float OutroProgress => _outroAt < 0 ? 0f : (float)Math.Clamp((_ctx.Game.Time - _outroAt) / OutroSeconds, 0, 1);

    /// <summary>What is left of the edges at <paramref name="p"/> during the fade: it starts at the centre of the
    /// screen and moves out, so the border round the picture goes first and the outer edges last.</summary>
    private float Mask(Vector2 p, Vector2 display)
    {
        var f = OutroProgress;
        if (f <= 0)
            return 1f;
        const float band = 0.25f;
        var c = display / 2;
        var dn = MathF.Max(MathF.Abs(p.X - c.X) / MathF.Max(1, c.X), MathF.Abs(p.Y - c.Y) / MathF.Max(1, c.Y));
        var e = f * (1 + band) - band;
        return Math.Clamp((dn - e) / band, 0f, 1f);
    }

    /// <summary>A side of the screen from x0 to x1 in strips (so the fade can take it from the inside out), its colour
    /// going from <paramref name="c0"/> at x0 to <paramref name="c1"/> at x1.</summary>
    private void SideStrips(float x0, float x1, Vector2 display, Vector4 c0, Vector4 c1)
    {
        if (OutroProgress <= 0)
        {
            ChaosGate.Draw.Gradient(new Vector2(x0, -2), new Vector2(x1, display.Y + 2), c0, c1, c1, c0);
            return;
        }
        const int n = 24;
        for (var i = 0; i < n; i++)
        {
            float a = x0 + (x1 - x0) * i / n, b = x0 + (x1 - x0) * (i + 1) / n;
            var ca = Vector4.Lerp(c0, c1, (float)i / n);
            var cb = Vector4.Lerp(c0, c1, (float)(i + 1) / n);
            var m = Mask(new Vector2((a + b) / 2, display.Y / 2), display);
            if (m <= 0)
                continue;
            ca.W *= m;
            cb.W *= m;
            ChaosGate.Draw.Gradient(new Vector2(a, -2), new Vector2(b, display.Y + 2), ca, cb, cb, ca);
        }
    }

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
        if (_config.Style == 0)
        {
            DrawFrame();
            return;
        }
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
            SideStrips(-2, side, display, color, color);
            SideStrips(display.X - side, display.X + 2, display, color, color);
            UiMenu.TitleArtHost.DrawHere(_ctx.Game.Time);
        }
        Ui.End();
        Ui.PopStyleVar();
    }

    private void Changed() => _saveAt = _ctx.Game.Time + 1.0;

    /// <summary>The settings' defaults, for each row's Reset.</summary>
    private static readonly Config Defaults = new();

    public void DrawSettings()
    {
        var d = Defaults;
        XeroMods.Kit.Card("Title screen edges", "Art round the game's picture on the title, login and character screens (a rune frame in the edges the game leaves black), or plain black bars over the sides of a wide screen. Either way what the game draws past the picture at the sides stays hidden. Going into the world they stay until your character is in, then fade out from the centre (with Fade in and out on).");
        var style = _config.Style;
        if (XeroMods.Kit.Choice("Edges", ref style, Styles, d.Style))
        {
            _config.Style = style;
            Changed();
        }
        var mode = _config.Mode;
        if (XeroMods.Kit.Choice("Show edges on", ref mode, Modes, d.Mode))
        {
            _config.Mode = mode;
            _manual = null;
            Changed();
        }
        if (_config.Style == 0)
        {
            var tint = _config.Tint;
            if (XeroMods.Kit.Choice("Frame colour", ref tint, Tints, d.Tint))
            {
                _config.Tint = tint;
                Changed();
            }
            var runes = _config.Runes;
            if (XeroMods.Kit.Toggle("Drifting runes", ref runes, d.Runes))
            {
                _config.Runes = runes;
                Changed();
            }
            var ph = _config.PictureHeight;
            if (XeroMods.Kit.Slider("Picture height", ref ph, 0.4f, 1f, "%.3f", d.PictureHeight))
            {
                _config.PictureHeight = ph;
                Changed();
            }
            var pw = _config.PictureWidth;
            if (XeroMods.Kit.Slider("Picture width", ref pw, 0.5f, 1.5f, "%.3f", d.PictureWidth))
            {
                _config.PictureWidth = pw;
                Changed();
            }
            XeroMods.Kit.Note("If the frame doesn't sit on the picture's edge, turn on the preview below and set its height and width.");
        }
        else
        {
            var ratio = _config.Ratio;
            if (XeroMods.Kit.Choice("Picture shape", ref ratio, Ratios, d.Ratio))
            {
                _config.Ratio = ratio;
                Changed();
            }
        }
        var opacity = _config.Opacity;
        if (XeroMods.Kit.Slider("Opacity", ref opacity, 0.1f, 1f, "%.2f", d.Opacity))
        {
            _config.Opacity = opacity;
            Changed();
        }
        var fade = _config.Fade;
        if (XeroMods.Kit.Toggle("Fade in and out", ref fade, d.Fade))
        {
            _config.Fade = fade;
            Changed();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Background", "The title screens' background (the parchment behind the login box and the World screen, the World screen's landscape, band and yellow strip, and character select's grey parchment) hidden: the game draws nothing there, at any window size. The sword, THE WORLD logo and the menus stay.");
        var hide = _config.HideBackground;
        if (XeroMods.Kit.Toggle("Hide the background", ref hide, d.HideBackground))
        {
            _config.HideBackground = hide;
            Changed();
        }
        XeroMods.Kit.Status(BackgroundStatus(), _backgroundWhy.Length > 0 ? XeroMods.Kit.Warn : Colors.Text);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("This screen");
        var shown = _manual ?? AutoVisible();
        if (XeroMods.Kit.Toggle("Edges on this screen", ref shown))
            _manual = shown == AutoVisible() ? null : shown;
        XeroMods.Kit.Note(_manual == null ? "(automatic)" : "(your choice until the screen changes)");
        XeroMods.Kit.Toggle("Preview the edges while this menu is open", ref _preview);
        var display = Ui.DisplaySize;
        var side = BarWidth(display);
        var shape = display.Y > 0 ? display.X / display.Y * 9f : 0f;
        XeroMods.Kit.Note($"Window: {display.X:0} x {display.Y:0} ({shape:0.##}:9)");
        var (pa, pb) = Picture(display);
        if (_config.Style == 0)
            XeroMods.Kit.Note($"Picture: {pb.X - pa.X:0} x {pb.Y - pa.Y:0} from ({pa.X:0}, {pa.Y:0})");
        else
            XeroMods.Kit.Note(side > 0
            ? $"Bars: {side:0} px on each side, picture {display.X - 2 * side:0} x {display.Y:0}"
            : $"No bars: the window is not wider than {Ratios[_config.Ratio]}");
        var where = _screen switch
        {
            Screen.Title => "title screen",
            Screen.Menus => "menus after login",
            _ => "in the world",
        };
        XeroMods.Kit.Note("Screen now: " + where);
        XeroMods.Kit.EndCard();
    }
}
