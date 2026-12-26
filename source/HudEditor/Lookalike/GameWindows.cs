using System.Buffers.Binary;
using System.Numerics;
using ChaosGate;
using UiMenu;
using XeroMods;

namespace HudEditor.Lookalike;

/// <summary>
/// Game-look copies of the game's menu windows: the Personal menu with its Social, Card and Party pages, its popups
/// (SELECT, an entry's options), the Skills, Items, Key Items and Discard lists, and Status and Equipment. The game's
/// own window is hidden (the game still runs it and takes every key) and the copy is drawn in its place, the same size,
/// so nothing seems to change until it is moved here in the editor. Virtual Hitboxes' boxes follow the copies
/// (HudEditor.Lookalike:&lt;window&gt;), so clicks land on what is shown.
///
/// The game's menu is read with UI Suite's readers (MenuHook, ScreenHook, compiled in from its source). Only one plugin
/// hooks it at a time: UI Suite first (its own menu replaces the game's; the copies wait while it runs), then this
/// editor, then Virtual Hitboxes, which reads along from the shared block.
///
/// Measured on the game at 1440 lines (ref pixels, see Kit), all centred like the game's:
///   Menu and pages: rows 533 wide at x 484 from y 358, 64.4 apart, 56 high; the frame 20 left, 27 right, 48 above
///   the first row and 33 below the last; the title tab 22 left of the frame from y 283, 46 high.
///   A popup: centred, rows 235 + 22.1 a letter wide from y 671.
///   Skills, Items, Key Items, Discard: frame 470..1410 x 312..912; the header plate 515..1255 x 247..327 with the
///   tab's name; the count above it at y 178; LB 464..584 and RB 1289..1414 at y 178..234; 8 rows 485..1350 from y
///   361, 64.5 apart, 54 high; the scroll bar 1365..1385 x 336..861.
///   Status, Equipment: frame 472..2090 x 70..1187; the game's texts at its own places (its 512 x 448 grid, one step
///   8 HUD units: 5 ref pixels across, 1440 / 448 down).
///   The help panel under them: 472..2090 x 1135..1420, its text from 576, 1172.
/// </summary>
internal sealed class GameWindows : IDisposable
{
    public const string WindowSuffix = "##HudEditorLook";
    public const string MenuName = "Game menu" + WindowSuffix, SubName = "Game sub-menu" + WindowSuffix,
        ScreenName = "Game screens" + WindowSuffix, HelpName = "Game help" + WindowSuffix;
    private const string Owner = "HudEditor", SelfPlacedPrefix = "HudEditor.SelfPlaced:", LookPrefix = "HudEditor.Lookalike:";
    public static string KeyOf(string window) => Owner + "/" + window;

    private const float RowPitch = 64.4f, RowH = 56f, ListPitch = 64.5f, ListH = 54f;
    private const int ListRows = 8;
    private const uint HeadingColour = 0x00805030;
    private static readonly int[] SampleEntries = { 0, 1, 2, 3, 4, 6, 7, 8, 26 };
    private static readonly string[] SampleNames = { "Healing Potion", "Mana Potion", "Antidote", "Gate Key", "Smoke Bomb", "Return Scroll" };

    private readonly PluginContext _ctx;
    private readonly Func<string, (Vector2 Offset, float Scale, bool Hidden)> _move;
    private readonly MenuHook _menu;
    private readonly ScreenHook _screens;
    private readonly MenuIcons _icons;
    private readonly Portraits _portraits;
    private readonly MenuColors _colours;
    private readonly Func<bool> _useSkin;
    private Task<Catalog?>? _catalogTask;
    private Catalog? _catalog;
    private readonly MenuHook.MenuState _st = new();
    private readonly ScreenHook.Screen _scr = new();

    private uint _lastSeq, _lastCalls, _lastCopy, _lastCap;
    private double _seqAt = -100, _callAt = -100, _copyAt = -100, _capAt = -100, _menuOpenedAt, _screenOpenedAt;
    private bool _menuVisible, _screenOpen, _haveMenu, _haveScreen, _drewMenu, _drewScreen;
    private int _scroll, _lastIndex = -1;

    public GameWindows(PluginContext ctx, Func<string, (Vector2 Offset, float Scale, bool Hidden)> move, Func<bool> useSkin)
    {
        _ctx = ctx;
        _move = move;
        _useSkin = useSkin;
        _colours = new MenuColors(ctx.ConfigDirectory);
        _menu = new MenuHook(ctx, yields: true);
        _screens = new ScreenHook(ctx, new GameMemoryAdapter(ctx.Memory), _menu);
        // The copies don't draw the sharp-text windows: none hooked, so they take none of ChaosGate's shared live patches.
        _screens.SharpWanted = _ => false;
        _icons = new MenuIcons(ctx);
        _portraits = new Portraits(ctx);
        _menu.Start(null, "");
    }

    public string Status
    {
        get
        {
            if (_menu.Hooked)
                return _screens.Hooked ? "drawing the game's menu and screens" : "drawing the game's menu (screens: " + _screens.Status + ")";
            return MenuHook.Holder is { } h && h != Owner
                ? (h == "UiSuite" ? "UI Suite's main menu part draws the game's menu now; turn it off there to use these" : $"waiting for {h} to let go of the game's menu")
                : _menu.Status;
        }
    }

    public void Dispose()
    {
        foreach (var w in new[] { MenuName, SubName, ScreenName, HelpName })
            AppDomain.CurrentDomain.SetData(SelfPlacedPrefix + KeyOf(w), null);
        foreach (var w in new[] { "menu", "submenu", "screens" })
            AppDomain.CurrentDomain.SetData(LookPrefix + w, null);
        _screens.Dispose();
        _menu.Dispose();
        _icons.Dispose();
        _portraits.Dispose();
    }

    // ---- Every frame: read the game's menu, hide its windows while the copies are drawn ----------------------------

    /// <summary>"vanilla" or "Menu Colours: navy" and so on, for the settings.</summary>
    public string ColourStatus => _useSkin() ? _colours.Status : "vanilla";

    public void Update(double now)
    {
        if (_useSkin())
        {
            _colours.Poll(now);
            Kit.Use(_colours.Current == MenuColors.Vanilla ? null : _colours.Current);
        }
        else
            Kit.Use(null);
        _menu.Poll();
        _screens.Poll();
        if (_catalogTask == null && _catalog == null && _menu.Found != null)
            _catalogTask = Task.Run(() =>
            {
                try
                {
                    var secs = _menu.Sections();
                    return secs.All(s => s.Name != ".rdata") ? null : CatalogReader.Read(secs, _menu.ReadSection);
                }
                catch (Exception) { return null; }
            });
        if (_catalogTask is { IsCompleted: true })
        {
            _catalog = _catalogTask.Result;
            _catalogTask = null;
        }
        var holding = _menu.Hooked;

        var seq = _menu.Sequence;
        if (seq != _lastSeq)
            (_lastSeq, _seqAt) = (seq, now);
        var wasVisible = _menuVisible;
        _menuVisible = holding && now - _seqAt < 0.25;
        if (_menuVisible && !wasVisible)
            _menuOpenedAt = now;
        _haveMenu = _menuVisible && _menu.Read(_st);
        var oursMenu = _haveMenu && (_st.TopLevel || _st.PopupList) && _st.Entries.Count > 0 && !_move(KeyOf(MenuName)).Hidden;
        var hideMenu = holding && (!_menuVisible || (oursMenu && (_drewMenu || now - _menuOpenedAt < 0.2)));
        if (holding)
            _menu.HideFor(hideMenu ? 4 : 0);

        var screens = _screens.Hooked;
        if (screens)
            _screens.SetScreens(_screens.CanCapture ? 0xFC : 0x3C);
        var calls = _screens.CallCount;
        if (calls != _lastCalls)
            (_lastCalls, _callAt) = (calls, now);
        var copy = _screens.CopyCount;
        if (copy != _lastCopy)
            (_lastCopy, _copyAt) = (copy, now);
        var cap = _screens.CaptureCount;
        if (cap != _lastCap)
            (_lastCap, _capAt) = (cap, now);
        var wasOpen = _screenOpen;
        _screenOpen = screens && now - _callAt < 0.25;
        if (_screenOpen && !wasOpen)
        {
            _screenOpenedAt = now;
            _scroll = 0;
            _lastIndex = -1;
        }
        var id = _screens.LastScreen;
        var captured = id is 6 or 7;
        var fresh = captured ? now - _capAt < 0.25 : now - _copyAt < 0.25;
        _haveScreen = _screenOpen && fresh && (id is >= 2 and <= 5 || captured && _screens.CanCapture) && _screens.Read(_scr, now);
        var oursScreen = _haveScreen && !_move(KeyOf(ScreenName)).Hidden;
        var hideScreen = screens && (!_screenOpen || (oursScreen && (_drewScreen || now - _screenOpenedAt < 0.2)));
        if (screens)
            _screens.HideFor(hideScreen ? 4 : 0);
    }

    // ---- Placing: each copy where the game draws its window, moved and sized in the editor ------------------------

    /// <summary>Ref pixels onto the screen for one window: its top-left ref point at Origin, K pixels a ref pixel.</summary>
    private readonly record struct Space(Vector2 Origin, Vector2 RefMin, Vector2 K, Vector2 Stock, Vector2 Offset, float Scale)
    {
        public Vector2 P(float x, float y) => Origin + (new Vector2(x, y) - RefMin) * K;
        public Vector2 P(Vector2 r) => P(r.X, r.Y);
        public float S => K.Y;
    }

    private Space? Place(Vector2 refMin, Vector2 refMax, string window, string? lookKey)
    {
        var (pos, size, k) = Kit.Stock(_ctx.Game, refMin, refMax, HudSpace.Side.Centre);
        AppDomain.CurrentDomain.SetData(SelfPlacedPrefix + KeyOf(window), new[] { pos.X, pos.Y, size.X, size.Y });
        var (off, scale, hidden) = _move(KeyOf(window));
        if (hidden)
        {
            if (lookKey != null)
                AppDomain.CurrentDomain.SetData(LookPrefix + lookKey, null);
            return null;
        }
        if (lookKey != null)
            AppDomain.CurrentDomain.SetData(LookPrefix + lookKey, new[] { pos.X, pos.Y, off.X, off.Y, scale });
        return new Space(pos + off, refMin, k * scale, pos, off, scale);
    }

    private static void NotShown(string lookKey) => AppDomain.CurrentDomain.SetData(LookPrefix + lookKey, null);

    // ---- Drawing ----------------------------------------------------------------------------------------------------

    private bool _wasPreview, _keepMenu, _keepScreen;

    /// <param name="preview">The editor is open: the windows that were up when it opened stay, with sample entries
    /// once the game closes them, so they can be placed. Windows that were closed then don't show.</param>
    public void Draw(bool preview)
    {
        _drewMenu = _drewScreen = false;
        var menuLive = _haveMenu && (_st.TopLevel || _st.PopupList) && _st.Entries.Count > 0;
        if (preview && !_wasPreview)
            (_keepMenu, _keepScreen) = (menuLive, _haveScreen);
        _wasPreview = preview;
        if (menuLive || preview && _keepMenu && _menu.Hooked)
            DrawMenu(menuLive);
        else
        {
            NotShown("menu");
            NotShown("submenu");
        }
        if (_haveScreen || preview && _keepScreen && _screens.Hooked)
            DrawScreen(_haveScreen);
        else
            NotShown("screens");
        string? help = null;
        // A screen's help panel (an entry's name and text, Equipment's hint) is drawn by the game outside the hooked
        // functions, so it keeps showing; only the menu's help line is the copy's.
        if (_haveScreen)
            help = null;
        else if (menuLive && !_st.PopupList && _st.Cursor >= 0 && _st.Cursor < _st.Entries.Count)
            help = MenuHook.Description(_st.Entries[_st.Cursor], _st.GateFlag);
        else if (preview && _keepMenu && _menu.Hooked)
            help = "The game's help for what the cursor is on.";
        DrawHelp(help);
    }

    private static string PageTitle(int page) => page switch
    {
        0x62 => "Social",
        9 => "Card",
        0x0C => "Party",
        _ => "Personal",
    };

    // ---- The menu, its pages and its popup ----

    private void DrawMenu(bool live)
    {
        var entries = live ? _st.Entries : (IReadOnlyList<int>)SampleEntries;
        var n = Math.Max(1, entries.Count);
        const float x0 = 484, w = 533, top = 358;
        var frameMin = new Vector2(x0 - 20, top - 48);
        var frameMax = new Vector2(x0 + w + 27, top + n * RowPitch + 33);
        var title = live && _st.ListPage ? PageTitle(_st.Page) : "Personal";
        var tabW = Kit.TabWidth(title);
        // The window takes in the tab and the feather (left of the rows).
        var refMin = new Vector2(frameMin.X - 80, 285);
        var refMax = new Vector2(Math.Max(frameMax.X, frameMin.X - 22 + tabW), frameMax.Y);
        if (Place(refMin, refMax, MenuName, "menu") is not { } g)
        {
            NotShown("submenu");
            return;
        }
        var s = g.S;
        if (Kit.Begin(MenuName, g.P(refMin), g.P(refMax)))
        {
            _drewMenu = live;
            Kit.Panel(g.P(frameMin), g.P(frameMax), s);
            Kit.Tab(g.P(frameMin.X - 9, 285), tabW * g.K.X, 50 * s, title, s);
            var fs = 44f * s;
            var cursor = live ? _st.Cursor : 0;
            for (var i = 0; i < entries.Count; i++)
            {
                var rMin = g.P(x0, top + i * RowPitch);
                var rMax = g.P(x0 + w, top + i * RowPitch + RowH);
                var current = cursor == i;
                if (current)
                    Kit.Bar(g.P(x0 + 6, top + i * RowPitch - 1), g.P(x0 + w - 4, top + i * RowPitch + 61), s);
                var label = MenuHook.Label(entries[i], live && _st.GateFlag);
                Kit.Write(new Vector2(g.P(x0 + 38, 0).X, rMin.Y), rMax.Y - rMin.Y, label, current ? Kit.Text : Vector4.Lerp(Kit.Text, Kit.TextDim, 0.15f), fs, s);
            }
            if (!(live && _st.PopupList) && entries.Count > 0)
                Kit.FeatherAt(g.P(x0 - 6, top + Math.Clamp(cursor, 0, entries.Count - 1) * RowPitch + 8), s);
        }
        Kit.End();
        if (live && _st.PopupList)
            DrawPopup(g);
        else
            NotShown("submenu");
    }

    /// <summary>The game's popup: centred on the screen, as wide as its longest option. It moves and sizes with the
    /// menu (it is part of the menu window in the editor).</summary>
    private void DrawPopup(Space menu)
    {
        var opts = _st.Options;
        if (opts.Count == 0)
        {
            NotShown("submenu");
            return;
        }
        var rows = Math.Min(opts.Count, 12);
        var w = 235f + 22.1f * opts.Max(o => o.Length);
        var x0 = 1280f - w / 2;
        const float top = 671;
        var frameMin = new Vector2(x0 - 24, top - 51);
        var frameMax = new Vector2(x0 + w + 20, top + rows * RowPitch + 32);
        const string title = "Select";
        var tabW = Kit.TabWidth(title);
        var refMin = new Vector2(frameMin.X - 80, 598);
        var refMax = new Vector2(Math.Max(frameMax.X, frameMin.X - 22 + tabW), frameMax.Y);
        // Its stock place, moved and sized as the menu is.
        var (stock, _, k0) = Kit.Stock(_ctx.Game, refMin, refMax, HudSpace.Side.Centre);
        var g = new Space(stock + menu.Offset, refMin, k0 * menu.Scale, stock, menu.Offset, menu.Scale);
        AppDomain.CurrentDomain.SetData(LookPrefix + "submenu", new[] { stock.X, stock.Y, menu.Offset.X, menu.Offset.Y, menu.Scale });
        var s = g.S;
        if (Kit.Begin(SubName, g.P(refMin), g.P(refMax)))
        {
            Kit.Panel(g.P(frameMin), g.P(frameMax), s);
            Kit.Tab(g.P(frameMin.X - 9, 600), tabW * g.K.X, 50 * s, title, s);
            var fs = 44f * s;
            var cur = Math.Clamp(_st.PopupCursor, 0, opts.Count - 1);
            var first = Math.Clamp(cur - rows + 1, 0, Math.Max(0, opts.Count - rows));
            for (var i = first; i < opts.Count && i < first + rows; i++)
            {
                var r = i - first;
                var rMin = g.P(x0, top + r * RowPitch);
                var rMax = g.P(x0 + w, top + r * RowPitch + RowH);
                if (cur == i)
                    Kit.Bar(g.P(x0 + 6, top + r * RowPitch - 1), g.P(x0 + w - 4, top + r * RowPitch + 61), s);
                Kit.Write(new Vector2(g.P(x0 + 26, 0).X, rMin.Y), rMax.Y - rMin.Y, opts[i], Kit.Text, fs, s);
            }
            Kit.FeatherAt(g.P(x0 - 6, top + (cur - first) * RowPitch + 8), s);
        }
        Kit.End();
    }

    /// <summary>The help panel under the windows, with the game's help for what the cursor is on. Its own window in
    /// the editor.</summary>
    private void DrawHelp(string? text)
    {
        var refMin = new Vector2(472, 1135);
        var refMax = new Vector2(2090, 1420);
        if (string.IsNullOrWhiteSpace(text))
        {
            // Still placed, so the editor keeps its box while it is hidden there.
            var (pos, size, _) = Kit.Stock(_ctx.Game, refMin, refMax, HudSpace.Side.Centre);
            AppDomain.CurrentDomain.SetData(SelfPlacedPrefix + KeyOf(HelpName), new[] { pos.X, pos.Y, size.X, size.Y });
            return;
        }
        if (Place(refMin, refMax, HelpName, null) is not { } g)
            return;
        if (Kit.Begin(HelpName, g.P(refMin), g.P(refMax)))
        {
            Kit.Panel(g.P(refMin), g.P(refMax), g.S);
            var lines = text.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < lines.Length && i < 3; i++)
                Kit.Write(g.P(576, 1172 + i * 52), 52 * g.S, lines[i].Trim(), Kit.Text, 46f * g.S, g.S);
        }
        Kit.End();
    }

    // ---- Skills, Items, Key Items, Discard; Status and Equipment ----

    private string? _screenHelp;

    private void DrawScreen(bool live)
    {
        var captured = live && _scr.Id is 6 or 7;
        var refMin = captured ? new Vector2(472, 70) : new Vector2(464, 170);
        var refMax = captured ? new Vector2(2090, 1187) : new Vector2(1416, 914);
        _screenHelp = null;
        if (Place(refMin, refMax, ScreenName, "screens") is not { } g)
            return;
        if (Kit.Begin(ScreenName, g.P(refMin), g.P(refMax)))
        {
            _drewScreen = live;
            if (captured)
                DrawCaptured(g);
            else
                _screenHelp = DrawList(g, live);
        }
        Kit.End();
    }

    private readonly record struct Entry(string Name, string? Help, int Count, int IconRow = -1, int IconCol = 0);

    // The game's small icons by equipment category (0-5 weapons, 6-9 armour) and item category (10-14).
    private static readonly (int Row, int Col)[] CategoryIcon =
    {
        (0, 0), (0, 3), (0, 5), (0, 6), (0, 7), (0, 1),
        (1, 0), (1, 3), (1, 2), (1, 4),
        (1, 5), (1, 6), (1, 7), (1, 7), (1, 8),
    };

    private static readonly string[] Elements = { "Earth", "Water", "Fire", "Wood", "Thunder", "Darkness" };

    /// <summary>A skill's icon from the first line of its description (as UI Menu picks it).</summary>
    private static (int Row, int Col) SkillIcon(string? description, int tab)
    {
        var parts = (description ?? "").Split('\n')[0].Split(':').Select(p => p.Trim()).ToArray();
        if (parts.Length >= 4)
        {
            var e = Array.FindIndex(Elements, x => parts[2].Equals(x, StringComparison.OrdinalIgnoreCase));
            if (e >= 0)
                return (2, e);
        }
        if (tab == 2)
            return (2, 6);
        if (tab is 3 or 4)
            return (2, 7);
        var weapon = parts.Length >= 4 ? parts[^1] : "";
        return weapon switch
        {
            _ when weapon.Contains("Twin") => (0, 0),
            _ when weapon.Contains("Axe") => (0, 6),
            _ when weapon.Contains("Spear") => (0, 7),
            _ when weapon.Contains("2H") => (0, 5),
            _ when weapon.Contains("Sword") || weapon.Contains("Blade") => (0, 3),
            _ when parts.Length > 0 && parts[0].EndsWith(" M") => (0, 1),
            _ => (0, 8),
        };
    }

    private Entry Describe(int screen, byte[] r)
    {
        if (screen == 2)
        {
            int id = BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x42));
            var sk = _catalog?.FindSkill(id);
            var desc = _catalog?.SkillDescription(id);
            var (sr, sc) = SkillIcon(desc, _scr.Tab);
            return new Entry(sk?.Name ?? $"Skill {id}", desc, 0, sr, sc);
        }
        int cat = r[0x99];
        int item = BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x86));
        var count = r[0x84] == 1 ? r[0x85] : 0;
        var (ir, ic) = cat >= 0 && cat < CategoryIcon.Length ? CategoryIcon[cat] : (0, 8);
        return new Entry(_catalog?.FindItem(cat, item) ?? $"Item {cat}:{item}", _catalog?.ItemDescription(cat, item), count, ir, ic);
    }

    /// <summary>Skills, Items, Key Items, Discard as the game draws them. Returns the selected entry's help.</summary>
    private string? DrawList(Space g, bool live)
    {
        var s = g.S;
        var id = live ? _scr.Id : 3;
        Kit.Panel(g.P(470, 312), g.P(1410, 912), s);

        // The header plate with the open tab's name and a mark per tab, LB and RB, the count above.
        var tabs = ScreenHook.Tabs(id);
        var tab = live ? _scr.Tab : 0;
        Span<Vector2> hp = stackalloc Vector2[6];
        hp[0] = g.P(540, 247); hp[1] = g.P(1230, 247); hp[2] = g.P(1255, 272); hp[3] = g.P(1255, 327);
        hp[4] = g.P(515, 327); hp[5] = g.P(515, 272);
        ChaosGate.Draw.Polygon(hp, Kit.L.Fill with { W = 0.92f });
        ChaosGate.Draw.Polyline(hp, Kit.L.Edge, 2f * s, closed: true);
        ChaosGate.Draw.Line(g.P(545, 262), g.P(1225, 262), Kit.L.PipeHi with { W = 0.8f }, 3f * s);
        if (tabs.Length > 0)
        {
            var name = tabs[Math.Clamp(tab, 0, tabs.Length - 1)];
            var fs = 46f * s;
            var tw = Kit.Measure(name, fs).X;
            Kit.Write(new Vector2((g.P(515, 0).X + g.P(1255, 0).X - tw) / 2, g.P(0, 268).Y), 56 * s, name, Kit.Text, fs, s);
            var mw = (1180f - 590f) / tabs.Length;
            for (var t = 0; t < tabs.Length; t++)
                ChaosGate.Draw.RectFilled(g.P(590 + t * mw + 8, 252), g.P(590 + (t + 1) * mw - 8, 257),
                    t == tab ? Kit.L.PipeHi : Kit.L.Pipe with { W = 0.6f });
            Kit.Shield(g.P(464, 178), g.P(584, 234), "LB", s);
            Kit.Shield(g.P(1289, 178), g.P(1414, 234), "RB", s);
        }
        var total = live ? _scr.Records.Count : SampleNames.Length;
        var counts = live && _scr.InAll > total ? $"{total}/{_scr.InAll}" : $"{total}";
        var cf = 60f * s;
        Kit.Write(new Vector2(g.P(895, 0).X - Kit.Measure(counts, cf).X / 2, g.P(0, 178).Y), 58 * s, counts, Kit.Rgb(206, 204, 200), cf, s);

        // The rows, scrolled to keep the game's cursor in view as the game does.
        var cur = live ? _scr.Index : 0;
        if (live && cur != _lastIndex)
        {
            _lastIndex = cur;
            if (cur < _scroll)
                _scroll = cur;
            if (cur >= _scroll + ListRows)
                _scroll = cur - ListRows + 1;
        }
        if (live && _scr.Scroll >= 0 && _scr.Scroll <= Math.Max(0, total - 1))
            _scroll = _scr.Scroll;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, total - ListRows));
        var efs = 44f * s;
        string? help = null;
        for (var i = _scroll; i < total && i < _scroll + ListRows; i++)
        {
            var r = i - _scroll;
            var e = live ? Describe(id, _scr.Records[i]) : new Entry(SampleNames[i], null, i < 3 ? 5 - i : 0, 1, 5);
            var rMin = g.P(485, 361 + r * ListPitch);
            var rMax = g.P(1350, 361 + r * ListPitch + ListH);
            var current = cur == i;
            if (current)
            {
                help = e.Help;
                Kit.Bar(g.P(480, 361 + r * ListPitch - 3), g.P(1352, 361 + r * ListPitch + ListH + 3), s);
            }
            var textX = g.P(530, 0).X;
            if (e.IconRow >= 0 && _icons.Texture is { } tex)
            {
                var ih = 44f * s;
                var iw = ih * MenuIcons.CellW / MenuIcons.CellH;
                var (uv0, uv1) = _icons.Uv(e.IconRow, e.IconCol);
                var i0 = new Vector2(g.P(522, 0).X, (rMin.Y + rMax.Y - ih) / 2);
                ChaosGate.Draw.Image(tex, i0, i0 + new Vector2(iw, ih), uv0, uv1, Vector4.One);
                textX = i0.X + iw + 8 * s;
            }
            var colour = current ? Kit.Text : Vector4.Lerp(Kit.Text, Kit.TextDim, 0.25f);
            var countW = 0f;
            if (e.Count > 0)
            {
                var c = e.Count.ToString();
                countW = Kit.Measure(c, efs).X;
                Kit.Write(new Vector2(g.P(1330, 0).X - countW, rMin.Y), rMax.Y - rMin.Y, c, colour, efs, s);
            }
            Kit.Write(new Vector2(textX, rMin.Y), rMax.Y - rMin.Y, Kit.Fit(e.Name, g.P(1310, 0).X - countW - textX, efs), colour, efs, s);
            if (current)
                Kit.FeatherAt(g.P(480, 361 + r * ListPitch + 8), s);
        }
        if (total == 0)
            Kit.Write(g.P(530, 361), ListH * s, "Nothing here.", Kit.TextDim, efs, s);

        // The scroll bar: a lit cylinder in a dark track.
        var t0 = g.P(1365, 336);
        var t1 = g.P(1385, 861);
        ChaosGate.Draw.RectFilled(t0, t1, Kit.L.Track, 6f * s);
        ChaosGate.Draw.Rect(t0, t1, Kit.EdgeDim, 6f * s, 1.5f * s);
        if (total > ListRows)
        {
            var h = t1.Y - t0.Y;
            var y0 = t0.Y + h * _scroll / total;
            var y1 = t0.Y + h * Math.Min(total, _scroll + ListRows) / total;
            var mid = (t0.X + t1.X) / 2;
            ChaosGate.Draw.Gradient(new Vector2(t0.X + 2 * s, y0), new Vector2(mid, y1), Kit.ThumbEdge, Kit.Thumb, Kit.Thumb, Kit.ThumbEdge);
            ChaosGate.Draw.Gradient(new Vector2(mid, y0), new Vector2(t1.X - 2 * s, y1), Kit.Thumb, Kit.ThumbEdge, Kit.ThumbEdge, Kit.Thumb);
        }
        return help;
    }

    /// <summary>Status and Equipment: the game's own texts at the game's own places on the game's plate, with the
    /// face picture, the item and element icons and the equipment rows drawn as UI Menu draws them. One step of the
    /// game's text grid is 5 ref pixels across and 1440 / 448 down.</summary>
    private void DrawCaptured(Space g)
    {
        var s = g.S;
        Kit.Panel(g.P(472, 70), g.P(2090, 1187), s);
        // The game's dividers: down the middle, and over the parameters.
        ChaosGate.Draw.Line(g.P(1150, 140), g.P(1150, 860), Kit.EdgeDim, 2f * s);
        ChaosGate.Draw.Line(g.P(500, 880), g.P(2065, 880), Kit.EdgeDim, 2f * s);
        // LB and RB outside the plate, each with its arrow.
        Kit.Shield(g.P(350, 615), g.P(470, 672), "LB", s);
        Kit.Shield(g.P(2090, 615), g.P(2210, 672), "RB", s);
        Span<Vector2> tri = stackalloc Vector2[3];
        tri[0] = g.P(382, 717); tri[1] = g.P(440, 690); tri[2] = g.P(440, 744);
        ChaosGate.Draw.Polygon(tri, Kit.L.PipeHi);
        tri[0] = g.P(2178, 717); tri[1] = g.P(2120, 690); tri[2] = g.P(2120, 744);
        ChaosGate.Draw.Polygon(tri, Kit.L.PipeHi);
        var texts = _scr.Texts;
        if (texts.Count == 0)
            return;
        // The game's 512 x 448 text grid: 5 ref pixels a step across, 1440 / 448 down. With Fragment Ultrawide the
        // game squeezes these texts towards the centre by its factor (measured: 3.72 ref pixels a step at 0.744).
        var squeeze = HudSpace.Area(_ctx.Game).K;
        var origin = g.P(0, 0);
        var kx = 5f * squeeze * g.K.X;
        var cx = 1280f * (1f - squeeze) * g.K.X;
        var ky = 1440f / 448f * g.K.Y;
        Vector2 At(float x, float y) => origin + new Vector2(cx + x * kx, y * ky);
        var median = texts.Select(t => t.Scale).OrderBy(x => x).ElementAt(texts.Count / 2);
        var fs = 13f * ky;

        // Status: the character's face, built from its look the way the game builds it.
        if (_scr.Id == 6 && PortraitName() is { } face && _portraits.Get(face) is { } ptex)
        {
            var psize = 66f * ky;
            var p0 = At(150, 20);
            ChaosGate.Draw.Image(ptex, p0, p0 + new Vector2(psize, psize), new Vector2(0, 0), new Vector2(0.68f, 0.68f), Vector4.One);
            ChaosGate.Draw.Rect(p0, p0 + new Vector2(psize, psize), Kit.Edge, psize / 2, 1.5f * s);
        }
        // Equipment: the row the game's cursor is on, lit.
        if (_scr.Id == 7)
            foreach (var (index, t) in EquipmentRows(texts))
                if (index == _scr.Index)
                {
                    var p0 = At(t.X, t.Y) - new Vector2(34, 6) * s;
                    Kit.Bar(p0, new Vector2(At(217, 0).X, p0.Y + fs + 14 * s), s);
                    Kit.FeatherAt(p0 + new Vector2(-4, 12) * s, s);
                }
        DrawElementIcons(texts, At, fs);
        foreach (var t in texts)
        {
            var big = median > 0 && t.Scale > median * 1.15f;
            var p = At(t.X, t.Y);
            if (t.Colour != HeadingColour && _catalog?.CategoryOf(t.Value) is >= 0 and var cat && cat < CategoryIcon.Length && _icons.Texture is { } tex)
            {
                var ih = fs;
                var iw = ih * MenuIcons.CellW / MenuIcons.CellH;
                var (uv0, uv1) = _icons.Uv(CategoryIcon[cat].Row, CategoryIcon[cat].Col);
                var i0 = new Vector2(p.X - iw - 2 * s, p.Y);
                ChaosGate.Draw.Image(tex, i0, i0 + new Vector2(iw, ih), uv0, uv1, Vector4.One);
            }
            var colour = t.Colour == HeadingColour ? Kit.Heading : TextColour(t.Colour);
            Kit.WriteAt(p, t.Value, colour, big ? fs * 1.2f : fs, s);
        }
    }

    /// <summary>The game's text colour; its greys become the copy's text colours.</summary>
    private static Vector4 TextColour(uint rgba)
    {
        float r = (rgba & 0xFF) / 255f, g = ((rgba >> 8) & 0xFF) / 255f, b = ((rgba >> 16) & 0xFF) / 255f;
        var hi = Math.Max(r, Math.Max(g, b));
        var lo = Math.Min(r, Math.Min(g, b));
        if (hi - lo < 0.12f)
            return hi > 0.7f ? Kit.Text : Kit.TextDim;
        return new Vector4(r, g, b, 1f);
    }

    /// <summary>Equipment's entries as the game's cursor counts them: 0 the equipped item (under the first orange
    /// heading on the left), then the list under the second heading.</summary>
    private List<(int Index, ScreenHook.Text T)> EquipmentRows(List<ScreenHook.Text> texts)
    {
        var rows = new List<(int, ScreenHook.Text)>();
        var heads = texts.Where(t => t.Colour == HeadingColour && t.X < 200).OrderBy(t => t.Y).ToList();
        if (heads.Count < 2)
            return rows;
        var (equipped, list) = (heads[0], heads[1]);
        var end = heads.Count > 2 ? heads[2].Y : float.MaxValue;
        var first = texts.Where(t => t.Colour != HeadingColour && t.X > equipped.X && t.X < 200 && t.Y > equipped.Y && t.Y < list.Y)
            .OrderBy(t => t.Y).ToList();
        if (first.Count > 0)
            rows.Add((0, first[0]));
        var i = 1 + _scr.Scroll;
        foreach (var t in texts.Where(t => t.Colour != HeadingColour && t.X > list.X && t.X < 200 && t.Y > list.Y && t.Y < end).OrderBy(t => t.Y))
            rows.Add((i++, t));
        return rows;
    }

    /// <summary>The element icons left of the two number columns beside P. Atk and M. Atk (the game draws them as
    /// pictures, not text): earth, water, fire, wood; thunder, darkness, recovery, support.</summary>
    private void DrawElementIcons(List<ScreenHook.Text> texts, Func<float, float, Vector2> at, float fs)
    {
        if (_icons.Texture is not { } tex)
            return;
        var param = texts.FirstOrDefault(t => t.Colour == HeadingColour && t.Value.StartsWith("Parameters"));
        if (param.Value == null)
            return;
        static bool Number(string v) => v.Length > 0 && v.TrimStart('-', '+').Length > 0 && v.TrimStart('-', '+').All(char.IsAsciiDigit);
        var cols = new List<List<ScreenHook.Text>>();
        foreach (var t in texts.Where(t => t.Y > param.Y + 1 && Number(t.Value)).OrderBy(t => t.X))
        {
            if (cols.Count > 0 && t.X - cols[^1].Min(c => c.X) < 40)
                cols[^1].Add(t);
            else
                cols.Add(new List<ScreenHook.Text> { t });
        }
        if (cols.Count < 4)
            return;
        var ih = fs * 1.15f;
        var iw = ih * MenuIcons.CellW / MenuIcons.CellH;
        for (var c = 0; c < 2; c++)
        {
            var col = cols[cols.Count - 2 + c].OrderBy(t => t.Y).Take(4).ToList();
            var cx = col.Min(t => t.X);
            for (var r = 0; r < col.Count; r++)
            {
                var (uv0, uv1) = _icons.Uv(2, c * 4 + r);
                var p = at(cx, col[r].Y) - new Vector2(iw + 0.9f * fs, 0.08f * fs);
                ChaosGate.Draw.Image(tex, p, p + new Vector2(iw, ih), uv0, uv1, Vector4.One);
            }
        }
    }

    private string? PortraitName()
    {
        Span<byte> look = stackalloc byte[4];
        return _screens.ReadLook(look) ? Portraits.FromLook(look) : null;
    }
}
