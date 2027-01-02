using System.Runtime.InteropServices;
using ChaosGate;

namespace UiMenu;

internal sealed partial class Plugin : IModule
{
    // UI Suite draws these windows, so the HUD Layout Editor knows them as UiSuite/<window>. "Main Menu", not "Menu":
    // the editor moves a saved "UiSuite/Menu" place to UI Menu's old "UiMenu/Menu".
    private const string MenuWindow = "Main Menu##UiMenu";
    private const string MenuPanel = "UiSuite/" + MenuWindow;
    private const string MenuSelfPlaced = "HudEditor.SelfPlaced:" + MenuPanel, MenuMove = "HudEditor.Move:" + MenuPanel;
    private const string ButtonWindow = "Main Menu Button##UiMenu";
    private const string ButtonPanel = "UiSuite/" + ButtonWindow;
    private const string ButtonSelfPlaced = "HudEditor.SelfPlaced:" + ButtonPanel, ButtonMove = "HudEditor.Move:" + ButtonPanel;

    // Shared with other plugins: whether the game's menu (ours or its own) is up, for HUD pieces that hide with menus.
    internal const string ApiMenuOpen = "UiMenu.MenuOpen";
    // Skill Bar's API.
    private const string SkillBarToggle = "SkillBar.Picker.Toggle", SkillBarIsOpen = "SkillBar.Picker.IsOpen", SkillBarOpen = "SkillBar.Picker.Open";
    private const int ShortcutId = 8;

    private ModuleContext _ctx = null!;
    private Config _config = new();
    private MenuHook _hook = null!;
    private MenuColors _colours = null!;
    private double _saveDue = -1;

    public bool HasSettings => true;

    /// <summary>The colours every Windows Basic window paints in: Menu Colours (or the vanilla menus), with the active
    /// template's own colours over them.</summary>
    internal MenuColors.Palette Scheme => BasicStyle.T.Apply(_config.ColourStyle == 1 ? MenuColors.Vanilla : _colours.Current);

    public void Initialize(ModuleContext context)
    {
        _ctx = context;
        _config = LoadOrMigrate(context);
        Templates.Load();
        Normalize();
        _colours = new MenuColors(context.ConfigDirectory);
        _hook = new MenuHook(context.Host);
        _hook.Start(FromArray(_config.Sites), _config.SitesKey);
        InitScreens(context);
        AppDomain.CurrentDomain.SetData(ApiMenuOpen, new Func<bool>(() => _menuVisible));
        // Its main probe has an older key, not in ModToolsLink's "<plugin>/<name>" form (Mod Tools reads "UiMenu"),
        // so it is set as it is; the rest go through ModToolsLink.
        AppDomain.CurrentDomain.SetData(ProbeKey, new Func<Dictionary<string, object>>(Probe));
        // Windows that stay where the game's are: marked for the HUD Layout Editor from the start, so a move saved for
        // one before (a drag that caught the character card) is never applied, even before it's first drawn.
        foreach (var w in CharWindows.Concat(WorldWindows).Concat(LoginWindows))
            AppDomain.CurrentDomain.SetData("HudEditor.Fixed:UiSuite/" + w, true);
        _diag = new ModToolsLink("UiMenu", "UI Suite: menus, shops and screens");
        _diag.Probe("Vanilla", "Game screens and popups", VanillaProbe);
        _diag.Probe("Session", "For the session recorder: counters, cursors, shop timing", SessionProbe);
        context.Update += OnUpdate;
        context.WindowMessage += OnWindowMessage;
    }

    /// <summary>The menu's settings: the separate UI Menu plugin's (data\pluginConfigs\UiMenu\config.json) the first
    /// time, else, for a player who never had UI Menu, the menu settings UI Suite 0.3.0 kept in its config.json.</summary>
    private static Config LoadOrMigrate(ModuleContext context)
    {
        var own = Path.Combine(context.ConfigDirectory, "ui-menu.json");
        var separate = Path.GetFullPath(Path.Combine(context.ConfigDirectory, "..", "UiMenu", "config.json"));
        var old = Path.Combine(context.ConfigDirectory, "config.json");
        if (!File.Exists(own) && !File.Exists(separate) && File.Exists(old))
        {
            try
            {
                File.Copy(old, own);
                context.Log.Info("menu settings copied from UI Suite 0.3.0");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                context.Log.Error(ex, "UI Suite 0.3.0's menu settings could not be copied");
            }
        }
        var c = context.LoadConfig<Config>();
        // 2.5.0: the screens before login (character select, sharp text on login, keyboard, character creation, BBS,
        // RANKING) start off for new players. Players from before keep what they had: a setting not yet in their file
        // was on for them.
        if (c.Version < 5 && File.Exists(own))
        {
            try
            {
                var raw = File.ReadAllText(own);
                if (!raw.Contains("\"ReplaceCharSelect\""))
                    c.ReplaceCharSelect = true;
                if (!raw.Contains("\"SharpOffMask\""))
                    c.SharpOffMask = 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                context.Log.Error(ex, "menu settings could not be read again");
            }
        }
        // 2.3.0's guessed place for the game's menu (saved with the rest): the measured one replaces it.
        var d = new Config();
        if (c.VanillaMenuX is 2760f or 578f && c.VanillaMenuY is 760f or 647f)
        {
            (c.VanillaMenuX, c.VanillaMenuY, c.VanillaMenuRow, c.VanillaMenuW) = (d.VanillaMenuX, d.VanillaMenuY, d.VanillaMenuRow, d.VanillaMenuW);
            c.VanillaMenuSide = d.VanillaMenuSide;
        }
        if (c.VanillaListX == 320f && c.VanillaListY == 900f && c.VanillaListRow == 136f && c.VanillaListW == 1500f)
        {
            (c.VanillaListX, c.VanillaListY, c.VanillaListRow, c.VanillaListW, c.VanillaTabY) = (d.VanillaListX, d.VanillaListY, d.VanillaListRow, d.VanillaListW, d.VanillaTabY);
            c.VanillaListSide = d.VanillaListSide;
        }
        return c;
    }

    // HUD Layout Editor 1.4: list the game part we hide so the editor can offer to show it again, and honour its locks.
    private bool _published;

    private void PublishGamePart()
    {
        if (ReplaceMenu == _published)
            return;
        _published = ReplaceMenu;
        _ctx.HidesGamePart("menu", _published ? "The game's main menu (M), which UI Suite draws its own way" : null);
    }

    private bool ShowGameMenu() => _ctx.ShowGamePart("menu");

    private static bool Locked(string panel) => AppDomain.CurrentDomain.GetData("HudEditor.Locked:" + panel) is true;

    public void Dispose()
    {
        _templates?.Dispose();
        BasicStyle.T = WindowsPlus.WindowTemplate.Default;
        _ctx.Update -= OnUpdate;
        _ctx.WindowMessage -= OnWindowMessage;
        ReleaseKey();
        AppDomain.CurrentDomain.SetData(MenuSelfPlaced, null);
        AppDomain.CurrentDomain.SetData(ButtonSelfPlaced, null);
        AppDomain.CurrentDomain.SetData(ChoiceSelfPlaced, null);
        AppDomain.CurrentDomain.SetData(PartySelfPlaced, null);
        _party.Dispose();
        AppDomain.CurrentDomain.SetData(ShopSelfPlaced, null);
        AppDomain.CurrentDomain.SetData(ApiMenuOpen, null);
        AppDomain.CurrentDomain.SetData(ProbeKey, null);
        _diag?.Dispose();
        _ctx.HidesGamePart("menu", null);
        ClearBoxes();
        DisposeScreens();
        _hook.Dispose();
        if (_saveDue >= 0)
            Save();
    }

    private static MenuSites? FromArray(int[]? a)
    {
        if (a is not { Length: > 9 })
            return null;
        var n = a[1];
        if (n is < 1 or > 4 || a.Length != 2 + n + 15)
            return null;
        var r = a.AsSpan(2 + n);
        return new MenuSites(a[0], a[2..(2 + n)], r[0], r[1], r[2], r[3], r[4], r[5], r[6], r[7], r[8], r[9], r[10], r[11], r[12], r[13], r[14]);
    }

    private static int[] ToArray(MenuSites s) =>
        new[] { s.Draw, s.Calls.Length }.Concat(s.Calls)
            .Concat(new[] { s.Popup, s.Cursor, s.Page, s.GateFlag, s.EntriesPtr, s.EntriesLen, s.LogoutA, s.LogoutB,
                s.TopCursor, s.Builder, s.HeapGet, s.HeapFree, s.Desc, s.DescState, s.DescAux }).ToArray();

    private void Normalize()
    {
        var d = new Config();
        float F(float v, float def, float lo, float hi) => Math.Clamp(float.IsFinite(v) ? v : def, lo, hi);
        _config.Scale = F(_config.Scale, d.Scale, 0.5f, 3f);
        _config.Opacity = F(_config.Opacity, d.Opacity, 0.2f, 1f);
        _config.Width = F(_config.Width, d.Width, 160f, 600f);
        _config.ScreenWidth = F(_config.ScreenWidth, d.ScreenWidth, 360f, 1000f);
        _config.ScreenHeight = F(_config.ScreenHeight, d.ScreenHeight, 260f, 800f);
        // Text sizes and nudges (a NaN or huge value in the file would reach the font and positions).
        _config.GateTextSize = F(_config.GateTextSize, d.GateTextSize, 6f, 40f);
        _config.GateTextNudge = F(_config.GateTextNudge, d.GateTextNudge, -20f, 20f);
        _config.SharpTextSize = F(_config.SharpTextSize, d.SharpTextSize, 6f, 40f);
        _config.SharpTextNudge = F(_config.SharpTextNudge, d.SharpTextNudge, -20f, 20f);
        _config.CharTextSize = F(_config.CharTextSize, d.CharTextSize, 6f, 40f);
        _config.ShopTextSize = F(_config.ShopTextSize, d.ShopTextSize, 6f, 40f);
        _config.ShopMargin = F(_config.ShopMargin, d.ShopMargin, 0f, 40f);
        // Settings from 0.4.x: Status and Equipment (new in 0.5.0) start on.
        if (_config.Version < 2)
        {
            _config.ScreenMask |= 0xC0;
            _config.Version = 2;
        }
        // 2.3.2 test builds: the shop redraw (texts only, the game's panels show around them) is off until it covers them.
        if (_config.Version < 3)
        {
            _config.ReplaceShops = false;
            _config.Version = 3;
        }
        // 2.3.2: the game's shop panels, bars and icons are hidden while UI Suite draws the shop, so it starts on again.
        if (_config.Version < 4)
        {
            _config.ReplaceShops = true;
            _config.Version = 4;
        }
        // 2.5.0: the screens before login are grouped as testing (see LoadOrMigrate).
        if (_config.Version < 5)
            _config.Version = 5;
        _config.ScreenMask &= 0xFC;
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
    /// <summary>Whether the menu and screens were already open when the Insert overlay appeared, so the preview
    /// only shows for windows the user had open, not for pressing Insert alone.</summary>
    private bool _menuWasOpen, _screenWasOpen;
    private bool _overlayWasOpen;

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

        // Snapshot whether the menu and screens were open when the Insert overlay first appears,
        // so the preview only shows for windows the user already had open.
        if (_ctx.Game.OverlayMenuOpen && !_overlayWasOpen)
        {
            _menuWasOpen = _menuVisible;
            _screenWasOpen = _screenOpen;
        }
        _overlayWasOpen = _ctx.Game.OverlayMenuOpen;

        // Keep the game's top-level menu hidden while ours is up, and ready to hide the moment the menu opens. If our
        // window isn't drawn (hidden in the HUD Layout Editor, the overlay not drawing), the game's menu shows again:
        // the budget runs out by itself within a few frames.
        var ours = CaptureOurs || _haveMenu && (_menu.TopLevel || _menu.PopupList || ConfirmOurs) && _menu.Entries.Count > 0 && (!_menu.ListPage || _config.ReplaceSocial) && !(EditorMove(MenuMove)?.Hidden ?? false);
        PublishGamePart();
        var hide = ReplaceMenu && _hook.Hooked && !ShowGameMenu()
            && (!_menuVisible || (ours && (_drewMenuLastFrame || now - _menuOpenedAt < 0.2)));
        _hook.HideFor(hide ? 4 : 0);
        _hook.HideConfirm(ReplaceConfirm && hide);
        UpdateScreens(now);

        StepWheel();
        StepInput(now);
        StepWalk(now);
        if (_saveDue >= 0 && now >= _saveDue)
            Save();
    }

    // ---- Pressing the game's keys for a click ---------------------------------------------------------------------

    private enum Step { None, Cursor, Down, Up }

    // A click's timing. After the cursor was set directly, a short wait for the game to draw it before the walk checks
    // it (the game draws at 60 fps); the confirm after the mouse is let go waits a few frames so the game doesn't lose it.
    private const double MovedSettle = 0.05, ConfirmAfterUp = 0.06;
    private Step _step;
    private int _wantCursor = -1, _key;
    private double _stepAt;

    /// <summary>True once the game has the cursor where a click put it, so the confirm goes to the right entry.</summary>
    private Func<bool>? _cursorReady;

    /// <summary>Picks a top-level entry for the player: moves the game's cursor there, then presses confirm.</summary>
    private void Pick(int index)
    {
        if (_step != Step.None || !_haveMenu || !_menu.TopLevel)
            return;
        // Shortcut opens UI Suite's Shortcut Picker in place of the game's shortcut screen: the menu closes, the
        // picker opens.
        if (_config.ShortcutOpensPicker && index >= 0 && index < _menu.Entries.Count && _menu.Entries[index] == ShortcutId
            && AppDomain.CurrentDomain.GetData(SkillBarOpen) is Action<bool>)
        {
            // The picker opens once the menu has closed: while it is open the game gets no key presses, so the Back
            // press that closes the menu goes first.
            Press(_config.BackKey);
            _openPickerAt = _ctx.Game.Time;
            return;
        }
        if (_menu.Cursor != index)
        {
            var moved = _hook.SetTopCursor(_menu.Page, _menu.Cursor, index);
            var page = _menu.Page;
            StartWalk(new Walk(() => _menu.Cursor, () => _haveMenu && _menu.TopLevel && _menu.Page == page,
                d => d > 0 ? VkDown : VkUp, index, _config.ClickMode == 1 ? null : () => Pick(index)), _ctx.Game.Time + (moved ? MovedSettle : 0));
            return;
        }
        // Cursor is already here: confirm. In ClickMode == 1 the first click moves the cursor,
        // the second click on the now-highlighted entry confirms it.
        _wantCursor = index;
        _confirmAfterMouseUp = true;
        _cursorReady = () => _haveMenu && _menu.Cursor == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }

    /// <summary>Picks a sub-menu option the same way, with the popup's own cursor.</summary>
    private void PickOption(int index)
    {
        if (_step != Step.None || !_haveMenu || !_menu.PopupList)
            return;
        if (_menu.PopupCursor != index)
        {
            var moved = _hook.SetPopupCursor(_menu.PopupCursor, index);
            StartWalk(new Walk(() => _menu.PopupCursor, () => _haveMenu && _menu.PopupList,
                d => d > 0 ? VkDown : VkUp, index, _config.ClickMode == 1 ? null : () => PickOption(index)), _ctx.Game.Time + (moved ? MovedSettle : 0));
            return;
        }
        // Cursor is already here: confirm. In ClickMode == 1 the first click moves the cursor,
        // the second click on the now-highlighted entry confirms it.
        _wantCursor = index;
        _confirmAfterMouseUp = true;
        _cursorReady = () => _haveMenu && _menu.PopupCursor == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }

    // ---- The mouse wheel over the menu: moves the game's cursor, one entry a notch ----------------------------------

    private volatile bool _hoverMenu;
    private int _wheel;

    private void OnWindowMessage(WindowMessage m)
    {
        const uint WmMouseWheel = 0x020A, WmKeyDown = 0x100, WmKeyUp = 0x101, WmChar = 0x102;
        if (m.Msg is (WmKeyDown or WmKeyUp or WmChar) && CardGuard)
        {
            var vk = (int)(m.WParam & 0xFFFF);
            if (vk is not (0x1B or 0x0D) && !XeroMods.XeroInput.IsEditorHotkey(vk))
                m.Handled = true;
            return;
        }
        // Character select: Back by the keyboard (GameChars.BackLit). Down / Up / Enter while it is lit never reach the
        // game (its cursor stays on its list's last entry; Enter there would pick that entry).
        if (m.Msg is (WmKeyDown or WmChar) && (GameChars.BackLit || GameChars.BackArmed))
        {
            var key = (int)(m.WParam & 0xFFFF);
            if (m.Msg == WmKeyDown)
            {
                if (!GameChars.BackLit && key == 0x28 && GameChars.BackArmed)
                {
                    GameChars.BackLit = true;
                    m.Handled = true;
                    return;
                }
                if (GameChars.BackLit && GameChars.BackKeep)
                {
                    if (key == 0x26)
                        GameChars.BackLit = false;
                    else if (key == 0x0D)
                        GameChars.BackPress = true;
                    if (key is 0x26 or 0x28 or 0x0D)
                    {
                        m.Handled = true;
                        return;
                    }
                }
            }
            else if (GameChars.BackLit && key == 0x0D)
            {
                m.Handled = true;
                return;
            }
        }
        // Character Edit 1 and 2: A and D turn the model (TurnModel), so the game doesn't take them as Left / Right too.
        // Their key-up always reaches the game: one held from the step before (D is Right on CLASS) is let go there.
        if (m.Msg is (WmKeyDown or WmChar) && _turnKeys)
        {
            var key = (int)(m.WParam & 0xFFFF);
            if (m.Msg == WmChar ? key is 'a' or 'A' or 'd' or 'D' : key is 0x41 or 0x44)
            {
                m.Handled = true;
                return;
            }
        }
        // Character select's card: W / A / S / D walk the character (WalkChars); key-ups still reach the game.
        if (m.Msg is (WmKeyDown or WmChar) && _walkKeys)
        {
            var key = (int)(m.WParam & 0xFFFF);
            if (m.Msg == WmChar ? "wWaAsSdD".Contains((char)key) : key is 0x41 or 0x44 or 0x53 or 0x57)
            {
                m.Handled = true;
                return;
            }
        }
        if (m.Msg != WmMouseWheel)
            return;
        if (TemplateWheel((short)((m.WParam >> 16) & 0xFFFF)))
        {
            m.Handled = true;
            return;
        }
        if (_hoverScreen && _drewScreenLastFrame)
        {
            Interlocked.Add(ref _screenWheel, (short)((m.WParam >> 16) & 0xFFFF));
            m.Handled = true;
            return;
        }
        if (!_hoverMenu || !_drewMenuLastFrame)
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
    /// <summary>How long the next key press is held (character creation's CLASS reads its keys only when held longer).</summary>
    private double _holdFor = 0.05;

    private void Press(int vk, double hold = 0.05)
    {
        if (_step != Step.None)
            return;
        _holdFor = hold;
        _wantCursor = -1;
        _real = false;
        _key = vk;
        _step = Step.Down;
        _stepAt = _ctx.Game.Time;
    }

    private void StepInput(double now)
    {
        if (_step == Step.None)
            return;
        if (_ctx.Game.TextInputOpen && !_keyInText)
        {
            ReleaseKey();
            return;
        }
        switch (_step)
        {
            case Step.Cursor:
                // Wait for the game to have drawn with the new cursor, so the confirm goes to the right entry.
                // A screen entry's double-click: wait until the mouse button is up and a moment more, as the cursor walk
                // does; a confirm key pressed while the button is still held after the second click is lost.
                var mouseHeld = _confirmAfterMouseUp && (GetAsyncKeyState(0x01) & 0x8000) != 0;
                if (mouseHeld)
                    _stepAt = Math.Max(_stepAt, now - 0.03);
                if (!mouseHeld && _cursorReady?.Invoke() == true && now - _stepAt > (_confirmAfterMouseUp ? ConfirmAfterUp : 0.03))
                {
                    _confirmAfterMouseUp = false;
                    _step = Step.Down;
                    _stepAt = now;
                }
                else if (now - _stepAt > 0.5)
                {
                    _confirmAfterMouseUp = false;
                    _step = Step.None;
                }
                break;
            case Step.Down:
                // A real key press while the game has focus: the game reads some keys from the keyboard itself.
                _real = _ctx.Game.IsFocused;
                KeyDown();
                _step = Step.Up;
                _stepAt = now;
                break;
            case Step.Up:
                if (now - _stepAt > _holdFor)
                    ReleaseKey();
                break;
        }
    }

    /// <summary>The key being pressed is Enter or Escape for the game's text box (Edit Card): it goes through while the
    /// text box is open.</summary>
    private bool _keyInText;

    private void ReleaseKey()
    {
        if (_step == Step.Up && _key != 0)
            KeyUp();
        _keyInText = false;
        _real = false;
        _step = Step.None;
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    // ---- The menu button's key press --------------------------------------------------------------------------------

    /// <summary>Opens the game's menu for a click on the menu button. A posted key message reaches the game's menu
    /// navigation, but the key that opens the menu is read from the keyboard itself, so while the game window has
    /// focus (it does right after the click) the key is sent as a real key press, once, down and up.</summary>
    private void OpenMenu()
    {
        if (_ctx.Game.TextInputOpen)
            return;
        Press(_config.MenuKey);
        _real = _ctx.Game.IsFocused;
    }

    /// <summary>The key being pressed goes in as a real key press (SendInput), not a posted message.</summary>
    private bool _real;

    /// <summary>The pending confirm comes from a double-click on a screen entry: press it only once the mouse is up.</summary>
    private bool _confirmAfterMouseUp;

    private static bool SendKey(int vk, bool down)
    {
        var scan = (ushort)MapVirtualKeyW((uint)vk, 0);
        if (scan == 0)
            return false;
        // KEYEVENTF_SCANCODE, plus KEYEVENTF_KEYUP for the release. The arrows, Home/End, Page Up/Down, Insert and
        // Delete share their scan codes with the number pad: without KEYEVENTF_EXTENDEDKEY the game gets numpad keys.
        var extended = vk is >= 0x21 and <= 0x28 or 0x2D or 0x2E ? 0x0001u : 0u;
        var inputs = new[] { new Input { Type = 1, Ki = new KeyboardInput { Vk = (ushort)vk, Scan = scan, Flags = (down ? 0x0008u : 0x000Au) | extended } } };
        return SendInput(1, inputs, System.Runtime.InteropServices.Marshal.SizeOf<Input>()) == 1;
    }

    private void KeyDown()
    {
        if (!(_real && _ctx.Game.IsFocused && SendKey(_key, true)))
        {
            _real = false;
            _ctx.Game.PostKey(_key, true);
        }
    }

    private void KeyUp()
    {
        if (!(_real && SendKey(_key, false)))
            _ctx.Game.PostKey(_key, false);
        _real = false;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Vk, Scan;
        public uint Flags, Time;
        public nint Extra;
    }

    // INPUT is a type plus a union whose largest member is MOUSEINPUT (32 bytes on x64); pad to that size.
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [System.Runtime.InteropServices.FieldOffset(0)] public uint Type;
        [System.Runtime.InteropServices.FieldOffset(8)] public KeyboardInput Ki;
    }

    [LibraryImport("user32.dll")]
    private static partial uint SendInput(uint count, [System.Runtime.InteropServices.In] Input[] inputs, int size);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyW(uint code, uint mapType);
}
