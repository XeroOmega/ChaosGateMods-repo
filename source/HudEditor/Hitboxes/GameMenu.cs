using System.Numerics;
using System.Runtime.InteropServices;
using ChaosGate;
using UiMenu;
using XeroMods;

namespace VirtualHitboxes;

/// <summary>
/// The game's own menu (Personal) and list screens (Skills, Items, Key Items, Discard) when no plugin replaces them:
/// read with UI Suite's menu and screen readers (compiled in from UI Suite's source), and a box over each entry, option
/// and tab that picks it the way the player would (cursor moved, then the game's confirm key). Only one plugin hooks the
/// game's menu at a time: while UI Suite's main menu part runs, it reads the menu (and gives the game's menu its boxes
/// itself), and this part waits.
/// </summary>
internal sealed partial class GameMenu : IDisposable
{
    private const string Owner = Plugin.Name;
    private const int VkReturn = 0x0D, VkUp = 0x26, VkDown = 0x28, VkLeft = 0x25, VkRight = 0x27;
    private readonly PluginContext _ctx;
    private readonly Func<GameMenuPlace> _place;
    private readonly MenuHook _menu;
    private readonly ScreenHook _screens;
    private readonly MenuHook.MenuState _st = new();
    private readonly ScreenHook.Screen _scr = new();
    private uint _lastSeq, _lastCalls, _lastCopy;
    private double _seqAt = -100, _callAt = -100, _copyAt = -100;
    private bool _haveMenu, _haveScreen;

    /// <summary>The screen whose boxes are published now ("Game menu", "Game Skills"...), or null.</summary>
    public string? Screen { get; private set; }

    public GameMenu(PluginContext ctx, Func<GameMenuPlace> place)
    {
        _ctx = ctx;
        _place = place;
        _menu = new MenuHook(ctx, yields: true);
        _screens = new ScreenHook(ctx, new GameMemoryAdapter(ctx.Memory), _menu);
        // Its boxes don't use the sharp-text windows: none hooked, so it takes none of ChaosGate's shared live patches.
        _screens.SharpWanted = _ => false;
        _menu.Start(null, "");
    }

    public string Status => _menu.Hooked
        ? "reading the game's menu" + (_screens.Hooked ? " and screens" : "")
        : Passive ? "reading the game's menu with the HUD Layout Editor (the boxes follow its game-look windows)"
        : MenuHook.Holder is { } h && h != Owner ? $"{h} reads the game's menu (it gives it boxes)" : _menu.Status;

    /// <summary>The HUD Layout Editor holds the game's menu (for its game-look windows): the menu and screens are read
    /// from the block it shares, nothing is set here, and the boxes go where it draws the windows.</summary>
    private bool Passive => !_menu.Hooked && MenuHook.Holder == HudEditorName && _menu.Found != null;
    private const string HudEditorName = "HudEditor", LookPrefix = "HudEditor.Lookalike:";

    public void Dispose()
    {
        ReleaseKey();
        VirtualHitboxesLink.ClearOwner(Owner);
        _screens.Dispose();
        _menu.Dispose();
    }

    /// <summary>Render thread, every frame (Virtual Hitboxes' Update, before it gathers the boxes).</summary>
    public void Update(double now)
    {
        _menu.Poll();
        _screens.Poll();
        StepKeys(now);
        StepWalk(now);
        Screen = null;
        var passive = Passive;
        if (!_menu.Hooked && !passive)
        {
            _haveMenu = _haveScreen = false;
            VirtualHitboxesLink.SetScreen(Owner, null);
            return;
        }
        // Passive, as UI Suite with Replace off: the lists of Skills, Items, Key Items and Discard are copied, nothing is
        // hidden.
        if (_screens.Hooked)
            _screens.SetScreens(0x3C);
        var seq = _menu.Sequence;
        if (seq != _lastSeq)
            (_lastSeq, _seqAt) = (seq, now);
        _haveMenu = now - _seqAt < 0.25 && _menu.Read(_st);
        var calls = _screens.CallCount;
        if (calls != _lastCalls)
            (_lastCalls, _callAt) = (calls, now);
        var copy = _screens.CopyCount;
        if (copy != _lastCopy)
            (_lastCopy, _copyAt) = (copy, now);
        var id = _screens.LastScreen;
        var drawn = (_screens.Hooked || passive && _screens.Found != null) && now - _callAt < 0.25;
        _haveScreen = drawn && now - _copyAt < 0.25 && id is >= 2 and <= 5 && _screens.Read(_scr, now);
        // Status, Equipment and the shortcut screen: no list is copied; drawn is enough (their boxes take a key).
        _otherScreen = drawn && !_haveScreen && id is 6 or 7 or 8 ? id : 0;
        Publish();
        VirtualHitboxesLink.SetScreen(Owner, Screen);
    }

    private int _otherScreen;

    // ---- Boxes -----------------------------------------------------------------------------------------------------
    //
    // Where the game draws its windows, in its own HUD units (4096 x 3584; with Fragment Ultrawide the HUD is squeezed
    // into a 16:9 strip, these keep its centre). Measured on a 3440 x 1440 window with Fragment Ultrawide: in a 16:9
    // strip at 1440 lines, x units = (pixels from the strip's left) * 1.6, y units = pixels * 2.489. The game keeps
    // these windows the same shape at every resolution, so the boxes follow them through HudSpace.
    //
    // Personal menu, Social / Card / Party pages: rows 64 px apart from y 358, x 924..1457.
    // Skills / Items / Key Items / Discard: 8 rows 64.5 px apart from y 361, x 925..1790; the tab header (its name)
    // 985..1670 at y 251..326; LB 904..1024 and RB 1729..1854 at y 178..234.
    // A popup (the shortcut's SELECT, an entry's options): centred on the screen, rows from y 671, as wide as its
    // longest option (about 235 + 22 px a letter).
    // Status: equipment rows 938..1525 from y 599, 55 px apart; LB at 800..900 and RB at 2540..2640, y 615..670.
    // Equipment: the equipped weapon 938..1525 at y 181..233; the available ones from y 361, 55 px apart.
    // Shortcut: four panels (LB, RB above; LT, RT below) of four rows (A, Y, X, B); rows 938..1621 and 1802..2485,
    // tops 304, 372, 437, 501 and 789, 856, 920, 985, 56 px high.

    private const float RowRound = 8f, Pill = 999f;
    private const int ListRows = 8;
    private static readonly string[] ShortcutSets = { "LB", "RB", "LT", "RT" };
    private static readonly string[] ShortcutButtons = { "A", "Y", "X", "B" };
    private static readonly float[] ShortcutTops = { 757, 926, 1088, 1247, 1964, 2130, 2290, 2452 };

    private readonly Dictionary<string, float> _round = new();
    /// <summary>Where the game menu's boxes went (only while Mod Tools asks).</summary>
    public string Placement { get; private set; } = "";

    /// <summary>The corner rounding (pixels) of one of this part's boxes, by box key; -1 when it isn't one.</summary>
    public float RoundingOf(string key) => _round.TryGetValue(key, out var r) ? r : -1f;

    private void Publish()
    {
        var area = HudSpace.Area(_ctx.Game);
        var (pp, ps, k) = area;
        if (ps.X <= 0 || ps.Y <= 0)
            return;
        var g = _place();
        var side = HudSpace.ParseSide(g.MenuSide);
        Vector2 Hud(float x, float y) => HudSpace.ToScreen(area, x, y, side);
        // The HUD Layout Editor's game-look window this screen is drawn in, moved and sized there:
        // float[5] stock x, y (window pixels), offset x, y, scale.
        float[]? look = null;
        void Box(string id, string label, float l, float t, float r, float b, Action? click, float round = RowRound)
        {
            var min = Hud(l, t);
            var max = Hud(r, b);
            if (look != null)
            {
                var o = new Vector2(look[0], look[1]);
                var off = new Vector2(look[2], look[3]);
                min = o + off + (min - o) * look[4];
                max = o + off + (max - o) * look[4];
                round *= Math.Min(look[4], 4f);
            }
            VirtualHitboxesLink.Publish(Owner, Screen!, id, label, min, max, "", click);
            _round[$"{Owner}:{Screen}/{id}"] = round;
        }

        float[]? Look(string window) => MenuHook.Holder == HudEditorName
            && AppDomain.CurrentDomain.GetData(LookPrefix + window) is float[] { Length: 5 } f && f.All(float.IsFinite) && f[4] > 0 ? f : null;

        // A screen draws over the menu: its boxes win.
        if (_haveScreen)
        {
            look = Look("screens");
            side = HudSpace.ParseSide(g.ListSide);
            // Everything on the screen moves with the list's place.
            var (dx, dy) = (g.ListX - GameMenuPlace.ListX0, g.ListY - GameMenuPlace.ListY0);
            var id = _scr.Id;
            Screen = "Game " + ScreenHook.Title(id);
            var tabs = ScreenHook.Tabs(id);
            if (tabs.Length > 0)
            {
                // The header shows the open tab's name; each part of it opens one tab, LB and RB the one before and after.
                var (h0, h1) = (872f + dx, 1968f + dx);
                var tw = (h1 - h0) / tabs.Length;
                for (var t = 0; t < tabs.Length; t++)
                {
                    var tab = t;
                    Box($"Tab{t}", tabs[t], h0 + t * tw, g.TabY, h0 + (t + 1) * tw - 8, g.TabY + 186, () => ClickTab(tab));
                }
                var n = tabs.Length;
                Box("LB", "LB: tab before", 742 + dx, g.TabY - 182, 934 + dx, g.TabY - 43, () => ClickTab((_scr.Tab + n - 1) % n), Pill);
                Box("RB", "RB: tab after", 2062 + dx, g.TabY - 182, 2262 + dx, g.TabY - 43, () => ClickTab((_scr.Tab + 1) % n), Pill);
            }
            var first = Math.Clamp(_scr.Scroll, 0, Math.Max(0, _scr.Records.Count - 1));
            for (var i = first; i < _scr.Records.Count && i < first + ListRows; i++)
            {
                var y = g.ListY + (i - first) * g.ListRow;
                var index = i;
                Box($"Row{i - first}", $"Entry {i + 1}", g.ListX, y, g.ListX + g.ListW, y + g.ListH, () => ClickEntry(index));
            }
            return;
        }
        if (_otherScreen != 0)
        {
            side = HudSpace.Side.Centre;
            look = _otherScreen is 6 or 7 ? Look("screens") : null;
            Screen = "Game " + (_otherScreen == 8 ? "Shortcut" : ScreenHook.Title(_otherScreen));
            if (_otherScreen == 8)
            {
                for (var set = 0; set < 4; set++)
                for (var b = 0; b < 4; b++)
                {
                    var (x0, x1) = set % 2 == 0 ? (797f, 1890f) : (2179f, 3272f);
                    var top = ShortcutTops[(set / 2) * 4 + b];
                    Box($"{ShortcutSets[set]}{ShortcutButtons[b]}", $"{ShortcutSets[set]} + {ShortcutButtons[b]}", x0, top, x1, top + 139, null);
                }
                return;
            }
            // Status and Equipment: their keys are the player's to give (Insert, Virtual Hitboxes, editor: Key).
            Box("LB", "LB", 576, 1531, 736, 1668, null, Pill);
            Box("RB", "RB", 3360, 1531, 3520, 1668, null, Pill);
            if (_otherScreen == 6)
                for (var i = 0; i < 5; i++)
                    Box($"Equip{i}", $"Equipment {i + 1}", 797, 1491 + i * 136.4f, 1736, 1491 + i * 136.4f + 129, null);
            else
            {
                Box("Equipped", "Equipped", 797, 450, 1736, 580, null);
                for (var i = 0; i < 6; i++)
                    Box($"Avail{i}", $"Available {i + 1}", 797, 898 + i * 136.4f, 1736, 898 + i * 136.4f + 129, null);
            }
            return;
        }
        if (!_haveMenu)
            return;
        if (_st.TopLevel && _st.Entries.Count > 0)
        {
            look = Look("menu");
            Screen = _st.ListPage ? "Game " + PageTitle(_st.Page) : "Game menu";
            if (Plugin.ModToolsTap)
            {
                // Dormant tap for Mod Tools (read through the "VirtualHitboxes/Debug" probe).
                var f0 = Hud(g.MenuX, g.MenuY);
                var f1 = Hud(g.MenuX + g.MenuW, g.MenuY + g.MenuH);
                Placement = $"HUD area {pp.X:0},{pp.Y:0} {ps.X:0}x{ps.Y:0} squeeze {k:0.000}; first row at " +
                            $"{f0.X:0},{f0.Y:0}, {(f1 - f0).X:0}x{(f1 - f0).Y:0} px, {_st.Entries.Count} rows";
            }
            for (var i = 0; i < _st.Entries.Count; i++)
            {
                var y = g.MenuY + i * g.MenuRow;
                var index = i;
                Box($"Row{i}", MenuHook.Label(_st.Entries[i], _st.GateFlag), g.MenuX, y, g.MenuX + g.MenuW, y + g.MenuH, () => Pick(index));
            }
        }
        else if (_st.PopupList && _st.Options.Count > 0)
        {
            Screen = "Game sub-menu";
            side = HudSpace.Side.Centre;
            look = Look("submenu");
            var longest = _st.Options.Max(o => o.Length);
            var w = 376 + 35.4f * longest;
            var x = 2048 - w / 2;
            for (var i = 0; i < _st.Options.Count && i < 16; i++)
            {
                var y = 1670 + i * g.MenuRow;
                var index = i;
                Box($"Opt{i}", _st.Options[i], x, y, x + w, y + g.MenuH, () => PickOption(index));
            }
        }
    }

    private static string PageTitle(int page) => page switch
    {
        0x62 => "Social",
        9 => "Card",
        0x0C => "Party",
        _ => "Page " + page,
    };

    // ---- Clicks: the game's cursor moved there, then its confirm key (as UI Suite does) ----------------------------

    private void Pick(int index)
    {
        if (_key != 0 || !_haveMenu || !_st.TopLevel || index >= _st.Entries.Count)
            return;
        if (_st.Cursor != index)
        {
            var moved = _menu.SetTopCursor(_st.Page, _st.Cursor, index);
            var page = _st.Page;
            StartWalk(new Walk(() => _st.Cursor, () => _haveMenu && _st.TopLevel && _st.Page == page, index,
                () => Pick(index)), _ctx.Game.Time + (moved ? MovedSettle : 0));
            return;
        }
        Confirm(() => _haveMenu && _st.TopLevel && _st.Cursor == index);
    }

    private void PickOption(int index)
    {
        if (_key != 0 || !_haveMenu || !_st.PopupList || index >= _st.Options.Count)
            return;
        if (_st.PopupCursor != index)
        {
            var moved = _menu.SetPopupCursor(_st.PopupCursor, index);
            StartWalk(new Walk(() => _st.PopupCursor, () => _haveMenu && _st.PopupList, index, () => PickOption(index)),
                _ctx.Game.Time + (moved ? MovedSettle : 0));
            return;
        }
        Confirm(() => _haveMenu && _st.PopupList && _st.PopupCursor == index);
    }

    private int _clickIndex = -1;
    private double _clickAt;

    /// <summary>A list entry: one click selects it, a second within 0.4 s uses it (as UI Suite's screens).</summary>
    private void ClickEntry(int index)
    {
        if (!_haveScreen)
            return;
        var now = _ctx.Game.Time;
        var twice = _clickIndex == index && now - _clickAt < 0.4;
        (_clickIndex, _clickAt) = (index, now);
        var (id, tab) = (_scr.Id, _scr.Tab);
        Func<bool> same = () => _haveScreen && _scr.Id == id && _scr.Tab == tab;
        if (_scr.Index != index)
        {
            var moved = _screens.Select(_scr, index);
            StartWalk(new Walk(() => _scr.Index, same, index, twice ? () => Confirm(() => same() && _scr.Index == index) : null),
                now + (moved ? MovedSettle : 0));
            return;
        }
        if (twice)
        {
            _clickIndex = -1;
            Confirm(() => same() && _scr.Index == index);
        }
    }

    private void ClickTab(int tab)
    {
        if (!_haveScreen || _scr.Tab == tab || _screens.SelectTab(_scr, tab))
            return;
        var id = _scr.Id;
        StartWalk(new Walk(() => _scr.Tab, () => _haveScreen && _scr.Id == id, tab, null, Tabs: true), _ctx.Game.Time);
    }

    // ---- The game's keys -------------------------------------------------------------------------------------------

    private sealed record Walk(Func<int> Current, Func<bool> Valid, int Target, Action? Done, bool Tabs = false)
    {
        public double NextAt;
        public int LastIndex = -1, Presses, Stalls;
    }

    private Walk? _walk;
    private int _key;
    private bool _keyDown, _real;
    private double _keyAt;
    private Func<bool>? _confirmReady;

    private void StartWalk(Walk w, double at)
    {
        w.NextAt = at;
        _walk = w;
    }

    /// <summary>One arrow key press at a time until the game's cursor is on the target (Left/Right for tabs).</summary>
    private void StepWalk(double now)
    {
        var w = _walk;
        if (w == null || now < w.NextAt || _key != 0)
            return;
        if (!w.Valid() || w.Presses > 80 || _ctx.Game.TextInputOpen)
        {
            _walk = null;
            return;
        }
        var cur = w.Current();
        if (cur == w.Target)
        {
            _walk = null;
            w.Done?.Invoke();
            return;
        }
        if (w.Presses > 0 && cur == w.LastIndex)
        {
            if (now - w.NextAt < 0.25)
                return;
            // The game's cursor didn't follow the last press: this screen moves another way; stop rather than press on.
            if (++w.Stalls >= 3)
            {
                _walk = null;
                return;
            }
        }
        w.LastIndex = cur;
        w.Presses++;
        w.NextAt = now;
        var down = w.Target > cur;
        Press(w.Tabs ? down ? VkRight : VkLeft : down ? VkDown : VkUp, now);
    }

    /// <summary>The confirm key, once the game shows the cursor where the click put it and the mouse button is up (a
    /// key pressed while the button is still held after a click is lost).</summary>
    private void Confirm(Func<bool> ready)
    {
        if (_key != 0)
            return;
        _confirmReady = ready;
        _keyAt = _ctx.Game.Time;
    }

    private void Press(int vk, double now)
    {
        _key = vk;
        _keyDown = false;
        _keyAt = now;
    }

    private void StepKeys(double now)
    {
        if (_confirmReady is { } ready)
        {
            var held = (GetAsyncKeyState(0x01) & 0x8000) != 0;
            if (held)
                _keyAt = Math.Max(_keyAt, now - 0.03);
            else if (ready() && now - _keyAt > ConfirmAfterUp)
            {
                _confirmReady = null;
                Press(VkReturn, now);
            }
            else if (now - _keyAt > 0.6)
                _confirmReady = null;
        }
        if (_key == 0)
            return;
        if (!_keyDown)
        {
            // A real key press while the game has focus: the game reads some keys from the keyboard itself.
            _real = _ctx.Game.IsFocused && SendKey(_key, true);
            if (!_real)
                _ctx.Game.PostKey(_key, true);
            _keyDown = true;
            _keyAt = now;
            return;
        }
        if (now - _keyAt > 0.05)
            ReleaseKey();
    }

    private void ReleaseKey()
    {
        // A real release goes to the window in front: if the game lost focus while the key was down, post the release
        // to the game as well, so the key isn't left held there.
        if (_key != 0 && _keyDown && !(_real && SendKey(_key, false) && _ctx.Game.IsFocused))
            _ctx.Game.PostKey(_key, false);
        (_key, _keyDown, _real) = (0, false, false);
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    // A click's timing, as UI Suite's: a short wait after the cursor was set directly, and a few frames after the mouse
    // is let go before the confirm.
    private const double MovedSettle = 0.05, ConfirmAfterUp = 0.06;

    private static bool SendKey(int vk, bool down)
    {
        var scan = (ushort)MapVirtualKeyW((uint)vk, 0);
        if (scan == 0)
            return false;
        // Scan code input; the arrows share their scan codes with the number pad, so they are marked extended.
        var extended = vk is >= 0x21 and <= 0x28 or 0x2D or 0x2E ? 0x0001u : 0u;
        var inputs = new[] { new Input { Type = 1, Ki = new KeyboardInput { Vk = (ushort)vk, Scan = scan, Flags = (down ? 0x0008u : 0x000Au) | extended } } };
        return SendInput(1, inputs, Marshal.SizeOf<Input>()) == 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Vk, Scan;
        public uint Flags, Time;
        public nint Extra;
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public KeyboardInput Ki;
    }

    [LibraryImport("user32.dll")]
    private static partial uint SendInput(uint count, [In] Input[] inputs, int size);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyW(uint code, uint mapType);
}
