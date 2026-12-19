using System.Runtime.InteropServices;
using ChaosGate;

namespace UiSuite;

public sealed partial class Plugin : IChaosPlugin
{
    private const string MenuWindow = "Menu";
    private const string MenuPanel = "UiSuite/" + MenuWindow;
    private const string MenuSelfPlaced = "HudEditor.SelfPlaced:" + MenuPanel, MenuMove = "HudEditor.Move:" + MenuPanel;
    private const string ButtonWindow = "Menu Button";
    private const string ButtonPanel = "UiSuite/" + ButtonWindow;
    private const string ButtonSelfPlaced = "HudEditor.SelfPlaced:" + ButtonPanel, ButtonMove = "HudEditor.Move:" + ButtonPanel;

    // Shared with other plugins: whether the game's menu (ours or its own) is up, for HUD pieces that hide with menus.
    internal const string ApiMenuOpen = "UiSuite.MenuOpen";
    // Skill Bar's API.
    private const string SkillBarToggle = "SkillBar.Picker.Toggle", SkillBarIsOpen = "SkillBar.Picker.IsOpen";

    private PluginContext _ctx = null!;
    private Config _config = new();
    private MenuHook _hook = null!;
    private MenuColors _colours = null!;
    private double _saveDue = -1;

    public bool HasSettings => true;

    internal MenuColors.Palette Scheme => _config.ColourStyle == 1 ? MenuColors.Vanilla : _colours.Current;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _config = context.LoadConfig<Config>();
        Normalize();
        _colours = new MenuColors(context.ConfigDirectory);
        _hook = new MenuHook(context);
        _hook.Start(FromArray(_config.Sites), _config.SitesKey);
        AppDomain.CurrentDomain.SetData(ApiMenuOpen, new Func<bool>(() => _menuVisible));
        context.Update += OnUpdate;
        context.WindowMessage += OnWindowMessage;
    }

    public void Dispose()
    {
        _ctx.Update -= OnUpdate;
        _ctx.WindowMessage -= OnWindowMessage;
        ReleaseKey();
        AppDomain.CurrentDomain.SetData(MenuSelfPlaced, null);
        AppDomain.CurrentDomain.SetData(ButtonSelfPlaced, null);
        AppDomain.CurrentDomain.SetData(ApiMenuOpen, null);
        _hook.Dispose();
        if (_saveDue >= 0)
            Save();
    }

    private static MenuSites? FromArray(int[]? a)
    {
        if (a is not { Length: > 9 })
            return null;
        var n = a[1];
        if (n is < 1 or > 4 || a.Length != 2 + n + 12)
            return null;
        var r = a.AsSpan(2 + n);
        return new MenuSites(a[0], a[2..(2 + n)], r[0], r[1], r[2], r[3], r[4], r[5], r[6], r[7], r[8], r[9], r[10], r[11]);
    }

    private static int[] ToArray(MenuSites s) =>
        new[] { s.Draw, s.Calls.Length }.Concat(s.Calls)
            .Concat(new[] { s.Popup, s.Cursor, s.Page, s.GateFlag, s.EntriesPtr, s.EntriesLen, s.LogoutA, s.LogoutB,
                s.TopCursor, s.Builder, s.HeapGet, s.HeapFree }).ToArray();

    private void Normalize()
    {
        var d = new Config();
        float F(float v, float def, float lo, float hi) => Math.Clamp(float.IsFinite(v) ? v : def, lo, hi);
        _config.Scale = F(_config.Scale, d.Scale, 0.5f, 3f);
        _config.Opacity = F(_config.Opacity, d.Opacity, 0.2f, 1f);
        _config.Width = F(_config.Width, d.Width, 160f, 600f);
        if (!float.IsFinite(_config.X) || !float.IsFinite(_config.Y) || _config.X > 1 || _config.Y > 1)
            _config.X = _config.Y = -1;
        if (!float.IsFinite(_config.ButtonX) || !float.IsFinite(_config.ButtonY) || Math.Abs(_config.ButtonX) > 1 || Math.Abs(_config.ButtonY) > 1)
        {
            _config.ButtonMoved = false;
            _config.ButtonX = _config.ButtonY = 0;
        }
        _config.ColourStyle = Math.Clamp(_config.ColourStyle, 0, 1);
        _config.ClickMode = Math.Clamp(_config.ClickMode, 0, 1);
        int K(int v, int def) => v is > 0 and < 256 ? v : def;
        _config.ConfirmKey = K(_config.ConfirmKey, d.ConfirmKey);
        _config.BackKey = K(_config.BackKey, d.BackKey);
        _config.MenuKey = K(_config.MenuKey, d.MenuKey);
    }

    private void Changed() => _saveDue = _ctx.Game.Time + 1.0;

    private void Save()
    {
        _saveDue = -1;
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) { _ctx.Log.Error(ex, "settings could not be saved"); }
    }

    // ---- Every frame ----------------------------------------------------------------------------------------------

    private readonly MenuHook.MenuState _menu = new();
    private bool _haveMenu;
    private uint _lastSeq;
    private double _lastSeqChange = -100;
    private bool _menuVisible;
    private bool _drewMenuLastFrame;
    private double _menuOpenedAt;

    /// <summary>True while the game is drawing its M menu (whether we hide it or not).</summary>
    internal bool MenuVisible => _menuVisible;

    private void OnUpdate()
    {
        _hook.Poll();
        var now = _ctx.Game.Time;
        _colours.Poll(now);
        if (_hook.Found is { } f)
        {
            var arr = ToArray(f);
            if (_config.Sites == null || !_config.Sites.SequenceEqual(arr))
            {
                _config.Sites = arr;
                _config.SitesKey = _hook.ImageKey();
                _saveDue = now + 1.0;
            }
        }

        var seq = _hook.Sequence;
        if (seq != _lastSeq)
        {
            _lastSeq = seq;
            _lastSeqChange = now;
        }
        var wasVisible = _menuVisible;
        _menuVisible = _hook.Hooked && now - _lastSeqChange < 0.25;
        if (_menuVisible && !wasVisible)
            _menuOpenedAt = now;
        _haveMenu = _menuVisible && _hook.Read(_menu);

        // Keep the game's top-level menu hidden while ours is up, and ready to hide the moment the menu opens. If our
        // window isn't drawn (hidden in the HUD Layout Editor, the overlay not drawing), the game's menu shows again:
        // the budget runs out by itself within a few frames.
        var ours = _haveMenu && (_menu.TopLevel || _menu.PopupList) && _menu.Entries.Count > 0 && !(EditorMove(MenuMove)?.Hidden ?? false);
        var hide = _config.ReplaceMenu && _hook.Hooked
            && (!_menuVisible || (ours && (_drewMenuLastFrame || now - _menuOpenedAt < 0.2)));
        _hook.HideFor(hide ? 4 : 0);

        StepWheel();
        StepInput(now);
        if (_saveDue >= 0 && now >= _saveDue)
            Save();
    }

    // ---- Pressing the game's keys for a click ---------------------------------------------------------------------

    private enum Step { None, Cursor, Down, Up }
    private Step _step;
    private int _wantCursor = -1, _key;
    private double _stepAt;

    private bool _wantPopup;

    /// <summary>Picks a top-level entry for the player: moves the game's cursor there, then presses confirm.</summary>
    private void Pick(int index)
    {
        if (_step != Step.None || !_haveMenu || !_menu.TopLevel)
            return;
        if (_menu.Cursor != index && !_hook.SetTopCursor(_menu.Page, _menu.Cursor, index))
            return;
        if (_config.ClickMode == 1)
            return;
        _wantPopup = false;
        _wantCursor = index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }

    /// <summary>Picks a sub-menu option the same way, with the popup's own cursor.</summary>
    private void PickOption(int index)
    {
        if (_step != Step.None || !_haveMenu || !_menu.PopupList)
            return;
        if (_menu.PopupCursor != index && !_hook.SetPopupCursor(_menu.PopupCursor, index))
            return;
        if (_config.ClickMode == 1)
            return;
        _wantPopup = true;
        _wantCursor = index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }

    // ---- The mouse wheel over the menu: moves the game's cursor, one entry a notch ----------------------------------

    private volatile bool _hoverMenu;
    private int _wheel;

    private void OnWindowMessage(WindowMessage m)
    {
        const uint WmMouseWheel = 0x020A;
        if (m.Msg != WmMouseWheel || !_hoverMenu || !_drewMenuLastFrame)
            return;
        Interlocked.Add(ref _wheel, (short)((m.WParam >> 16) & 0xFFFF));
        m.Handled = true;   // the game doesn't zoom the camera while the wheel is over the menu
    }

    private void StepWheel()
    {
        var w = Interlocked.Exchange(ref _wheel, 0);
        var notches = -w / 120;
        if (notches == 0 || !_haveMenu || _step != Step.None)
        {
            if (notches == 0)
                Interlocked.Add(ref _wheel, w);   // keep a part notch (touchpads)
            return;
        }
        if (_menu.PopupList && _menu.Options.Count > 0)
        {
            var to = Math.Clamp(_menu.PopupCursor + notches, 0, _menu.Options.Count - 1);
            if (to != _menu.PopupCursor)
                _hook.SetPopupCursor(_menu.PopupCursor, to);
        }
        else if (_menu.TopLevel && _menu.Entries.Count > 0 && _menu.Cursor >= 0)
        {
            var to = Math.Clamp(_menu.Cursor + notches, 0, _menu.Entries.Count - 1);
            if (to != _menu.Cursor)
                _hook.SetTopCursor(_menu.Page, _menu.Cursor, to);
        }
    }

    /// <summary>One press of one of the game's keys (back, or the key that opens the menu).</summary>
    private void Press(int vk)
    {
        if (_step != Step.None)
            return;
        _wantCursor = -1;
        _key = vk;
        _step = Step.Down;
        _stepAt = _ctx.Game.Time;
    }

    private void StepInput(double now)
    {
        if (_step == Step.None)
            return;
        if (_ctx.Game.TextInputOpen)
        {
            ReleaseKey();
            return;
        }
        switch (_step)
        {
            case Step.Cursor:
                // Wait for the game to have drawn with the new cursor, so the confirm goes to the right entry.
                if (_haveMenu && (_wantPopup ? _menu.PopupCursor : _menu.Cursor) == _wantCursor && now - _stepAt > 0.03)
                {
                    _step = Step.Down;
                    _stepAt = now;
                }
                else if (now - _stepAt > 0.5)
                    _step = Step.None;
                break;
            case Step.Down:
                _ctx.Game.PostKey(_key, true);
                _step = Step.Up;
                _stepAt = now;
                break;
            case Step.Up:
                if (now - _stepAt > 0.05)
                    ReleaseKey();
                break;
        }
    }

    private void ReleaseKey()
    {
        if (_step == Step.Up && _key != 0)
            _ctx.Game.PostKey(_key, false);
        _step = Step.None;
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);
}
