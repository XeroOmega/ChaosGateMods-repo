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

    /// <summary>A clickable part: published, and run here only when Virtual Hitboxes isn't running UI Suite's clicks.
    /// True when it ran here.</summary>
    private bool Clickable(string id, string label, Vector2 min, Vector2 max, string window, bool clickedHere, Action action)
    {
        VirtualHitboxesLink.Publish(Owner, _vhScreen ?? "Menu", id, label, min, max, window, action, 0, VirtualHitboxesLink.FlagSelfHover);
        if (!clickedHere || VirtualHitboxesLink.IsEditorActive || VirtualHitboxesLink.ClickPath)
            return false;
        action();
        return true;
    }

    /// <summary>Inside a window's Begin: tells the other mods where it is, so their clicks don't go through it.</summary>
    private static void RegisterWindow(string panel) => XeroInput.Window(panel, Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);

    private void BeginBoxes() => _vhScreen = null;

    private void EndBoxes()
    {
        PublishVanilla();
        VirtualHitboxesLink.SetScreen(Owner, _vhScreen);
        PublishPalette();
    }

    private void ClearBoxes()
    {
        VirtualHitboxesLink.ClearOwner(Owner);
        XeroInput.RemoveWindows(Owner + "/Main Menu");
        XeroInput.RemoveWindows(Owner + "/Menu ");
        XeroInput.RemoveWindows(Owner + "/Screens");
        XeroInput.RemoveWindows(Owner + "/Pages");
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
        var (pp, ps) = Picture();
        Vector2 Hud(float x, float y) => pp + new Vector2(x / 4096f * ps.X, y / 3584f * ps.Y);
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
        var on = _config.VanillaBoxes;
        if (Ui.Checkbox("Clickable game menu and screens (with Virtual Hitboxes)", ref on))
        {
            _config.VanillaBoxes = on;
            Changed();
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("When the game's own menu or Skills/Items screens show (Replace off), Virtual Hitboxes gets a box over each entry and tab, so a click picks it. Line them up below or in Virtual Hitboxes' editor (Ctrl+F6, Shift+drag moves them all).");
        if (!on || !Ui.TreeNode("Where the game draws them (HUD units)"))
            return;
        bool S(string label, ref float v, float lo, float hi)
        {
            Ui.SetNextItemWidth(220);
            if (!Ui.SliderFloat(label, ref v, lo, hi, "%.0f"))
                return false;
            Changed();
            return true;
        }
        var c = _config;
        float mx = c.VanillaMenuX, my = c.VanillaMenuY, mr = c.VanillaMenuRow, mw = c.VanillaMenuW;
        float lx = c.VanillaListX, ly = c.VanillaListY, lr = c.VanillaListRow, lw = c.VanillaListW, ty = c.VanillaTabY;
        if (S("Menu left", ref mx, 0, 4096)) c.VanillaMenuX = mx;
        if (S("Menu first row", ref my, 0, 3584)) c.VanillaMenuY = my;
        if (S("Menu row height", ref mr, 40, 600)) c.VanillaMenuRow = mr;
        if (S("Menu width", ref mw, 100, 3000)) c.VanillaMenuW = mw;
        if (S("Screen list left", ref lx, 0, 4096)) c.VanillaListX = lx;
        if (S("Screen first row", ref ly, 0, 3584)) c.VanillaListY = ly;
        if (S("Screen row height", ref lr, 40, 600)) c.VanillaListRow = lr;
        if (S("Screen list width", ref lw, 100, 4000)) c.VanillaListW = lw;
        if (S("Screen tabs top", ref ty, 0, 3584)) c.VanillaTabY = ty;
        if (Ui.SmallButton("Defaults##vanilla"))
        {
            var d = new Config();
            (c.VanillaMenuX, c.VanillaMenuY, c.VanillaMenuRow, c.VanillaMenuW) = (d.VanillaMenuX, d.VanillaMenuY, d.VanillaMenuRow, d.VanillaMenuW);
            (c.VanillaListX, c.VanillaListY, c.VanillaListRow, c.VanillaListW, c.VanillaTabY) = (d.VanillaListX, d.VanillaListY, d.VanillaListRow, d.VanillaListW, d.VanillaTabY);
            Changed();
        }
        Ui.TreePop();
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
