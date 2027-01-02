using System.Numerics;
using ChaosGate;
using VirtualHitboxes;
using XeroMods;

namespace UiMenu;

/// <summary>
/// The menu's clickable parts and Virtual Hitboxes. Every row, tab and button is published as a box every frame it is
/// drawn, where it is drawn (after the HUD Layout Editor's move and scale). Its click runs once: through Virtual Hitboxes
/// while it runs UI Suite's clicks, else here on ImGui's click. With the game's own menu or list screens showing, their
/// entries get boxes too (placed from the settings' Vanilla boxes values), so they can be clicked.
/// </summary>
internal sealed partial class Plugin
{
    private const string Owner = "UiSuite";
    private string? _vhScreen;
    private Dictionary<string, float[]>? _publishedPalette;
    private MenuColors.Palette? _paletteFor;

    // A click Virtual Hitboxes should run. If it hasn't run one of ours a moment later (the press didn't reach it, it was
    // turned off mid-click...), it runs here: every click once, and never none.
    private Action? _pendingClick;
    private long _pendingAt;
    private const long PendingMs = 90, FiredBeforeMs = 300;

    /// <summary>A clickable part: published, and run here when Virtual Hitboxes isn't running UI Suite's clicks, or
    /// didn't run this one. True when it ran here right away.</summary>
    private bool Clickable(string id, string label, Vector2 min, Vector2 max, string window, bool clickedHere, Action action)
    {
        // While a confirm is up, only its box takes clicks; the window that asked has none (nor Virtual Hitboxes boxes).
        if (_modalPanel != null && window != _modalPanel)
            return false;
        VirtualHitboxesLink.Publish(Owner, _vhScreen ?? "Menu", id, label, min, max, window, action, 0, VirtualHitboxesLink.FlagSelfHover);
        if (!clickedHere || VirtualHitboxesLink.IsEditorActive)
            return false;
        if (VirtualHitboxesLink.ClickPath)
        {
            _pendingClick = action;
            _pendingAt = Environment.TickCount64;
            return false;
        }
        action();
        return true;
    }

    /// <summary>Every frame: the deferred click runs here if Virtual Hitboxes ran none of ours for that press (its press
    /// may be seen a frame before ImGui's click, hence the look back).</summary>
    private void RunPendingClick()
    {
        if (_pendingClick is not { } action)
            return;
        var now = Environment.TickCount64;
        if (VirtualHitboxesLink.LastFired(Owner) >= _pendingAt - FiredBeforeMs)
        {
            _pendingClick = null;
            return;
        }
        if (now - _pendingAt < PendingMs)
            return;
        _pendingClick = null;
        _ctx.Log.Info("a menu click Virtual Hitboxes didn't run was run by UI Suite");
        action();
    }

    /// <summary>Inside a window's Begin: tells the other mods where it is, so their clicks don't go through it.</summary>
    private static void RegisterWindow(string panel) => XeroInput.Window(panel, Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);

    private void BeginBoxes()
    {
        _vhScreen = null;
        UpdateModal();
    }

    private void EndBoxes()
    {
        RunPendingClick();
        PublishVanilla();
        VirtualHitboxesLink.SetScreen(Owner, _vhScreen);
        PublishPalette();
        PublishGameMenu();
    }

    // ---- For other mods: whether one of the game's menus or screens is up ----------------------------------------
    // XeroMods.GameMenu: long[2] (Environment.TickCount64): [0] the last frame a game menu, screen, shop, talk, question,
    // Options or a title screen was up; [1] the last frame UI Suite looked (so a reader knows the first is kept).
    // Mouse Look 2.0 hands the mouse back while one is up. Published once, then written in place (no allocation).
    private const string GameMenuKey = "XeroMods.GameMenu";
    private long[]? _gameMenu;

    private void PublishGameMenu()
    {
        if (_gameMenu == null || AppDomain.CurrentDomain.GetData(GameMenuKey) != _gameMenu)
        {
            _gameMenu = new long[2];
            AppDomain.CurrentDomain.SetData(GameMenuKey, _gameMenu);
        }
        var now = _ctx.Game.Time;
        var up = _vhScreen != null || _haveMenu || ScreenLive || ShopLive || GruntyLive || MistralLive || ChoicesLive
            || CharsLive || LoginLive || WorldLive || OptionsUp || now - _talkAt < 0.25 || now - _gateAt < 0.25
            || GameChars.Fresh(now) || GameWorld.Fresh(now) || GameLogin.Fresh(now)
            // UI Suite's own windows that take the mouse: the skill bar's shortcut picker.
            || AppDomain.CurrentDomain.GetData("SkillBar.Picker.IsOpen") is Func<bool> picker && picker();
        var t = Environment.TickCount64;
        if (up)
            Volatile.Write(ref _gameMenu[0], t);
        Volatile.Write(ref _gameMenu[1], t);
    }

    private void ClearBoxes()
    {
        _pendingClick = null;
        VirtualHitboxesLink.ClearOwner(Owner);
        XeroInput.RemoveWindows(Owner + "/Main Menu");
        XeroInput.RemoveWindows(Owner + "/Menu ");
        XeroInput.RemoveWindows(Owner + "/Screens");
        XeroInput.RemoveWindows(Owner + "/Pages");
        if (_gameMenu != null && AppDomain.CurrentDomain.GetData(GameMenuKey) == _gameMenu)
            AppDomain.CurrentDomain.SetData(GameMenuKey, null);
        if (AppDomain.CurrentDomain.GetData("UiMenu.Palette") == _publishedPalette)
            AppDomain.CurrentDomain.SetData("UiMenu.Palette", null);
    }

    /// <summary>The menu's colours for Virtual Hitboxes' mouse-over light (only when they change).</summary>
    private void PublishPalette()
    {
        var p = Scheme;
        if (ReferenceEquals(p, _paletteFor))
            return;
        _paletteFor = p;
        static float[] F(Vector4 v) => new[] { v.X, v.Y, v.Z, v.W };
        _publishedPalette = new Dictionary<string, float[]>
        {
            ["Plate"] = F(p.Plate), ["Edge"] = F(p.Edge), ["Highlight"] = F(p.Highlight), ["TrimBright"] = F(p.TrimBright),
            ["Text"] = F(p.Text),
        };
        AppDomain.CurrentDomain.SetData("UiMenu.Palette", _publishedPalette);
    }

    // ---- The game's own menu and list screens ----------------------------------------------------------------------

    private void PublishVanilla()
    {
        if (!_config.VanillaBoxes || !VirtualHitboxesLink.Available || _vhScreen != null)
            return;
        var area = HudSpace.Area(_ctx.Game);
        var side = HudSpace.ParseSide(_config.VanillaMenuSide);
        Vector2 Hud(float x, float y) => HudSpace.ToScreen(area, x, y, side);
        if (_haveMenu && _menu.TopLevel && !_menu.ListPage && _menu.Entries.Count > 0)
        {
            _vhScreen = "Game menu";
            for (var i = 0; i < _menu.Entries.Count; i++)
            {
                var y = _config.VanillaMenuY + i * _config.VanillaMenuRow;
                var index = i;
                VirtualHitboxesLink.Publish(Owner, _vhScreen, $"Row{i}", MenuHook.Label(_menu.Entries[i], _menu.GateFlag),
                    Hud(_config.VanillaMenuX, y), Hud(_config.VanillaMenuX + _config.VanillaMenuW, y + _config.VanillaMenuRow), "",
                    () => Pick(index));
            }
            return;
        }
        if (_haveMenu && _menu.PopupList && _menu.Options.Count > 0)
        {
            _vhScreen = "Game sub-menu";
            var x = _config.VanillaMenuX + _config.VanillaMenuW + 96;
            for (var i = 0; i < _menu.Options.Count && i < 16; i++)
            {
                var y = _config.VanillaMenuY + (_menu.Cursor + i) * _config.VanillaMenuRow;
                var index = i;
                VirtualHitboxesLink.Publish(Owner, _vhScreen, $"Opt{i}", _menu.Options[i], Hud(x, y),
                    Hud(x + _config.VanillaMenuW, y + _config.VanillaMenuRow), "", () => PickOption(index));
            }
            return;
        }
        if (_passiveScreen)
        {
            side = HudSpace.ParseSide(_config.VanillaListSide);
            var id = _scr.Id;
            _vhScreen = "Game " + ScreenHook.Title(id);
            var tabs = ScreenHook.Tabs(id);
            var tw = tabs.Length > 0 ? _config.VanillaListW / tabs.Length : 0;
            for (var t = 0; t < tabs.Length; t++)
            {
                var tab = t;
                var x0 = _config.VanillaListX + t * tw;
                VirtualHitboxesLink.Publish(Owner, _vhScreen, $"Tab{t}", tabs[t], Hud(x0, _config.VanillaTabY),
                    Hud(x0 + tw - 16, _config.VanillaTabY + _config.VanillaListRow), "", () => ClickTab(tab));
            }
            var rows = (int)((3584 - 600 - _config.VanillaListY) / Math.Max(40, _config.VanillaListRow));
            var first = Math.Clamp(_scr.Scroll, 0, Math.Max(0, _scr.Records.Count - 1));
            for (var i = first; i < _scr.Records.Count && i < first + rows; i++)
            {
                var y = _config.VanillaListY + (i - first) * _config.VanillaListRow;
                var index = i;
                VirtualHitboxesLink.Publish(Owner, _vhScreen, $"Row{i - first}", Describe(id, _scr.Records[i]).Name,
                    Hud(_config.VanillaListX, y), Hud(_config.VanillaListX + _config.VanillaListW, y + _config.VanillaListRow), "",
                    () => ClickEntry(index));
            }
        }
    }

    // ---- Settings --------------------------------------------------------------------------------------------------

    private void DrawVanillaBoxSettings()
    {
        var d = Defaults;
        XeroMods.Kit.Card("Clickable game menu and screens");
        var on = _config.VanillaBoxes;
        if (XeroMods.Kit.Toggle("Clickable game menu and screens (with Virtual Hitboxes)", ref on, d.VanillaBoxes,
                "When the game's own menu or Skills/Items screens show (Replace off), Virtual Hitboxes gets a box over each entry and tab, so a click picks it. Line them up below or in Virtual Hitboxes' editor (Ctrl+F6, Shift+drag moves them all)."))
        {
            _config.VanillaBoxes = on;
            Changed();
        }
        XeroMods.Kit.EndCard();
        if (!on)
            return;
        XeroMods.Kit.Card("Where the game draws them (HUD units)");
        bool S(string label, ref float v, float lo, float hi, float def)
        {
            if (!XeroMods.Kit.Slider(label, ref v, lo, hi, "%.0f", def))
                return false;
            Changed();
            return true;
        }
        var c = _config;
        float mx = c.VanillaMenuX, my = c.VanillaMenuY, mr = c.VanillaMenuRow, mw = c.VanillaMenuW;
        float lx = c.VanillaListX, ly = c.VanillaListY, lr = c.VanillaListRow, lw = c.VanillaListW, ty = c.VanillaTabY;
        if (S("Menu left", ref mx, 0, 4096, d.VanillaMenuX)) c.VanillaMenuX = mx;
        if (S("Menu first row", ref my, 0, 3584, d.VanillaMenuY)) c.VanillaMenuY = my;
        if (S("Menu row height", ref mr, 40, 600, d.VanillaMenuRow)) c.VanillaMenuRow = mr;
        if (S("Menu width", ref mw, 100, 3000, d.VanillaMenuW)) c.VanillaMenuW = mw;
        if (S("Screen list left", ref lx, 0, 4096, d.VanillaListX)) c.VanillaListX = lx;
        if (S("Screen first row", ref ly, 0, 3584, d.VanillaListY)) c.VanillaListY = ly;
        if (S("Screen row height", ref lr, 40, 600, d.VanillaListRow)) c.VanillaListRow = lr;
        if (S("Screen list width", ref lw, 100, 4000, d.VanillaListW)) c.VanillaListW = lw;
        if (S("Screen tabs top", ref ty, 0, 3584, d.VanillaTabY)) c.VanillaTabY = ty;
        string[] sides = { "Left", "Centre", "Right" };
        XeroMods.Kit.Note("With Fragment Ultrawide, the edge each keeps:");
        var ms = Math.Clamp(c.VanillaMenuSide + 1, 0, 2);
        if (XeroMods.Kit.Choice("Menu edge", ref ms, sides, d.VanillaMenuSide + 1)) { c.VanillaMenuSide = ms - 1; Changed(); }
        var ls = Math.Clamp(c.VanillaListSide + 1, 0, 2);
        if (XeroMods.Kit.Choice("Screen list edge", ref ls, sides, d.VanillaListSide + 1)) { c.VanillaListSide = ls - 1; Changed(); }
        if (XeroMods.Kit.Action("Where the game draws them", "Defaults"))
        {
            (c.VanillaMenuX, c.VanillaMenuY, c.VanillaMenuRow, c.VanillaMenuW) = (d.VanillaMenuX, d.VanillaMenuY, d.VanillaMenuRow, d.VanillaMenuW);
            (c.VanillaListX, c.VanillaListY, c.VanillaListRow, c.VanillaListW, c.VanillaTabY) = (d.VanillaListX, d.VanillaListY, d.VanillaListRow, d.VanillaListW, d.VanillaTabY);
            (c.VanillaMenuSide, c.VanillaListSide) = (d.VanillaMenuSide, d.VanillaListSide);
            Changed();
        }
        XeroMods.Kit.EndCard();
    }

    // ---- Tabs ------------------------------------------------------------------------------------------------------

    /// <summary>Opens another tab of the open screen: written straight to the game's tab, else walked with the game's
    /// Left and Right keys, one press at a time.</summary>
    private void ClickTab(int tab)
    {
        if (!ScreenLive || _scr.Tab == tab)
            return;
        if (_screens.SelectTab(_scr, tab))
        {
            _screenScroll = 0;
            _lastIndex = -1;
            return;
        }
        var id = _scr.Id;
        StartWalk(new Walk(() => _scr.Tab, () => ScreenLive && _scr.Id == id, d => d > 0 ? VkRight : VkLeft, tab,
            () => { _screenScroll = 0; _lastIndex = -1; }), _ctx.Game.Time);
    }
}
