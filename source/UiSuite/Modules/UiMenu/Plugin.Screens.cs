using System.Buffers.Binary;
using System.Numerics;
using ChaosGate;

namespace UiMenu;

/// <summary>UI Menu's own Skills, Items, Key Items and Discard screens. The game's screen stays open underneath and
/// keeps everything: its cursor, tabs, keys, prompts and every action. UI Menu only draws the list the game builds for
/// the open tab, lights the entry the game's cursor is on, and hides the game's drawing of the list and its help line.</summary>
internal sealed partial class Plugin
{
    private const string ScreenWindow = "Screens";
    private const string ScreenPanel = "UiSuite/" + ScreenWindow;
    private const string ScreenSelfPlaced = "HudEditor.SelfPlaced:" + ScreenPanel, ScreenMove = "HudEditor.Move:" + ScreenPanel;

    private ScreenHook _screens = null!;
    private Task<Catalog?>? _catalogTask;
    private Catalog? _catalog;
    private MenuIcons _icons = null!;
    private Portraits _portraits = null!;
    /// <summary>Who Status shows (name and class letter), for the face picture and its settings.</summary>
    private string _catalogStatus = "reading";
    private readonly ScreenHook.Screen _scr = new();
    private bool _haveScreen, _screenOpen, _drewScreenLastFrame;
    /// <summary>The game's own list screen is up (not replaced) and its list was read, for Virtual Hitboxes' boxes.</summary>
    private bool _passiveScreen;
    private bool ScreenLive => _haveScreen || _passiveScreen;
    private uint _lastScrCalls, _lastScrCopy, _lastScrCap;
    private double _lastScrCapAt = -100;
    private double _lastScrCallAt = -100, _lastScrCopyAt = -100, _screenOpenedAt;
    private volatile bool _hoverScreen;
    private int _screenWheel;

    private void InitScreens(ModuleContext context)
    {
        _screens = new ScreenHook(context.Host, new GameMemoryAdapter(context.Memory), _hook);
        // Only the sharp-text windows switched on are hooked (each takes one of ChaosGate's shared live patches).
        _screens.SharpWanted = w => SharpWindowOn(w) || (w == ScreenHook.LoginWindow && (ReplaceLogin || PlusLogin)) || (w == ScreenHook.GruntyWindow && ReplaceShops && _config.ShopGrunty)
            || (w == ScreenHook.RankingWindow && RankingOn)
            || (w == ScreenHook.ExchangeWindow && ReplaceShops && _config.ShopMistral && GameShop.Wanted(_ctx.Game.Time));
        _icons = new MenuIcons(context.Host);
        _portraits = new Portraits(context.Host);
        _catalogTask = Task.Run(() =>
        {
            try
            {
                var secs = _hook.Sections();
                return secs.All(s => s.Name != ".rdata") ? null : CatalogReader.Read(secs, _hook.ReadSection);
            }
            catch (Exception) { return null; }
        });
    }

    private void DisposeScreens()
    {
        DisposeWorldWords();
        DisposeTitleArt();
        DisposeCreate();
        DisposeWalk();
        _screens.Dispose();
        _icons.Dispose();
        _portraits.Dispose();
        AppDomain.CurrentDomain.SetData(ScreenSelfPlaced, null);
        _ctx.HidesGamePart("screens", null);
    }

    private bool ScreenEnabled(int id) => ReplaceScreens && (_config.ScreenMask & (1 << id)) != 0
        && (id is >= 2 and <= 5 || (id is 6 or 7 && _screens.CanCapture));
    private static bool Captured(int id) => id is 6 or 7;

    private bool ShowGameScreens() => _ctx.ShowGamePart("screens");

    private void UpdateScreens(double now)
    {
        _screens.Poll();
        _screens.SyncSharp();
        if (_catalogTask is { IsCompleted: true })
        {
            _catalog = _catalogTask.Result;
            _catalogTask = null;
            _catalogStatus = _catalog == null ? "the game's names were not found" : $"{_catalog.SkillCount} skills, {_catalog.ItemCount} items";
        }
        var enabled = ReplaceScreens && _screens.Hooked && !ShowGameScreens();
        // The game's own Skills, Items, Key Items and Discard showing: their lists are still read (not hidden), so
        // Virtual Hitboxes can give their tabs and entries a box. Status and Equipment are left alone.
        var passive = !enabled && _screens.Hooked && _config.VanillaBoxes && VirtualHitboxes.VirtualHitboxesLink.ClickPath;
        _screens.SetScreens(enabled ? _config.ScreenMask & (_screens.CanCapture ? 0xFC : 0x3C) : passive ? 0x3C : 0);

        var calls = _screens.CallCount;
        if (calls != _lastScrCalls)
        {
            _lastScrCalls = calls;
            _lastScrCallAt = now;
        }
        var copy = _screens.CopyCount;
        if (copy != _lastScrCopy)
        {
            _lastScrCopy = copy;
            _lastScrCopyAt = now;
        }
        var cap = _screens.CaptureCount;
        if (cap != _lastScrCap)
        {
            _lastScrCap = cap;
            _lastScrCapAt = now;
        }
        var wasOpen = _screenOpen;
        _screenOpen = _screens.Hooked && now - _lastScrCallAt < 0.25;
        if (_screenOpen && !wasOpen)
        {
            _screenOpenedAt = now;
            _screenScroll = 0;
            _lastIndex = -1;
        }
        // Ours: one of our screens, and the cave copied its list just now (not while a count or target prompt is up).
        var id = _screens.LastScreen;
        _screens.HideShortcutScreen(_config.ShortcutOpensPicker && AppDomain.CurrentDomain.GetData(SkillBarOpen) is Action<bool>);
        SwapShortcutScreen(id, now);
        StepOpenPicker(now);
        var fresh = Captured(id) ? now - _lastScrCapAt < 0.25 : now - _lastScrCopyAt < 0.25;
        _haveScreen = enabled && _screenOpen && fresh && ScreenEnabled(id) && _screens.Read(_scr, now);
        _passiveScreen = passive && _screenOpen && fresh && id is >= 2 and <= 5 && _screens.Read(_scr, now);
        var ours = _haveScreen && !(EditorMove(ScreenMove)?.Hidden ?? false);
        // As with the menu: ready to hide the moment a screen opens, and only while ours is drawn after that.
        var hide = enabled && (!_screenOpen || (ours && (_drewScreenLastFrame || now - _screenOpenedAt < 0.2)));
        _screens.HideFor(hide ? 4 : 0);
        _ctx.HidesGamePart("screens",
            ReplaceScreens ? "The game's Skills, Items, Key Items, Discard, Status and Equipment screens, which UI Suite draws its own way" : null);
        StepScreenWheel();
    }

    // ---- Drawing ----------------------------------------------------------------------------------------------------

    private const float TabH = 28f, CellH = 30f, HelpH = 54f;
    private int _screenScroll, _lastIndex = -1;
    private int _clickIndex = -1;
    private double _clickAt;

    private Vector2 ScreenSize() => new Vector2(_config.ScreenWidth, _config.ScreenHeight) * ScreenScale;

    /// <summary>Status and Equipment: the window fits the game's texts at about their own size, no bigger than the
    /// screens' window (Skills and Items keep the full size, their lists scroll).</summary>
    private Vector2 FitSize(List<ScreenHook.Text> texts, float s, Vector2 full)
    {
        if (texts.Count == 0)
            return full;
        var w = texts.Max(t => t.X) - texts.Min(t => t.X) + 110f;
        var h = texts.Max(t => t.Y) - texts.Min(t => t.Y) + 17f;
        const float k = 1.45f;
        var size = new Vector2(Math.Max(w * k * s + 28 * s, 300 * s), h * k * s + (HeaderH + Pad + 8 + FooterH) * s);
        return Vector2.Min(size, full);
    }

    private Vector2 ScreenStock(Vector2 size)
    {
        var (pp, ps) = Picture();
        var disp = Ui.DisplaySize;
        var p = pp + new Vector2((ps.X - size.X) * 0.5f, ps.Y * 0.14f);
        return Vector2.Clamp(p, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - size));
    }

    // One entry per row, a vertical list that scrolls (the game lays some screens out in a grid).
    private static int Columns(int id) => 1;

    private void DrawScreen()
    {
        var size = ScreenSize();
        if (_haveScreen && Captured(_scr.Id) && _config.FitCaptured)
            size = FitSize(_scr.Texts, ScreenScale, size);
        var stock = ScreenStock(size);
        AppDomain.CurrentDomain.SetData(ScreenSelfPlaced, new[] { stock.X, stock.Y, size.X, size.Y });
        _drewScreenLastFrame = false;
        _hoverScreen = false;
        var live = _haveScreen;
        var preview = !live && _ctx.Game.OverlayMenuOpen && _screens.Hooked && ReplaceScreens && !_menuVisible
            && (_screenWasOpen || UiSuite.WindowLooks.PreviewAll);
        if (!live && !preview)
            return;
        var pos = stock;
        var s = ScreenScale;
        if (EditorMove(ScreenMove) is { } mv)
        {
            if (mv.Hidden)
                return;
            pos += new Vector2(mv.X, mv.Y);
            size *= mv.Scale;
            s *= mv.Scale;
        }
        var pal = Scheme;
        Look("screens");
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        if (Ui.Begin(ScreenWindow, flags | UiSuite.ModuleContext.Pass(ScreenWindow)))
        {
            _drewScreenLastFrame = live;
            RegisterWindow(ScreenPanel);
            if (live)
                _vhScreen = ScreenHook.Title(_scr.Id);
            if (live && Captured(_scr.Id))
                DrawCapturedBody(pos, size, s, pal);
            else
                DrawScreenBody(pos, size, s, pal, live);
            _hoverScreen = live && Ui.IsWindowHovered();
            DrawWindowFrame();
        }
        Ui.End();
        Ui.PopStyleVar(2);
    }

    private readonly record struct Entry(string Name, string? Help, int Count, int IconRow = -1, int IconCol = 0);

    // The game's small icons by equipment category (0-5 weapons, 6-9 armour) and item category (10-14).
    private static readonly (int Row, int Col)[] CategoryIcon =
    {
        (0, 0), (0, 3), (0, 5), (0, 6), (0, 7), (0, 1),    // Twin Blades, Blademaster, Heavy Blade, Heavy Axe, Long Arm, Wavemaster
        (1, 0), (1, 3), (1, 2), (1, 4),                    // head, body, arms, legs
        (1, 5), (1, 6), (1, 7), (1, 7), (1, 8),            // potions, scrolls, treasures, Grunty food, virus cores
    };

    private static readonly string[] Elements = { "Earth", "Water", "Fire", "Wood", "Thunder", "Darkness" };

    /// <summary>A skill's icon from the first line of its description (the game's "Lv. 2 P: R: Fire: Twin"): its
    /// element, else what it is for (recovery, support), else its weapon or a staff for spells.</summary>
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

    private static readonly string[] SampleNames = { "Healing Potion", "Mana Potion", "Antidote", "Gate Key", "Smoke Bomb", "Return Scroll" };

    private void DrawScreenBody(Vector2 pos, Vector2 size, float s, MenuColors.Palette pal, bool live)
    {
        var a = _config.Opacity;
        var max = pos + size;
        var id = live ? _scr.Id : 3;
        BasicStyle.Plate(pos, max, s, pal, a);
        DrawEdge(pos, max, s, pal, a);

        // Header: the screen's name.
        var hMax = pos + new Vector2(size.X, HeaderH * s);
        BasicStyle.HeaderBand(pos + new Vector2(3, 3) * s, hMax - new Vector2(3, 0), pal, a);
        HeaderTitle(pos, max, s, pal, a, ScreenHook.Title(id).ToUpperInvariant(), 74 * s, 0x2C9 + id);
        var total = live ? _scr.Records.Count : SampleNames.Length;
        var countText = live && _scr.InAll > total ? $"{total}/{_scr.InAll}" : $"{total}";
        SuiteText.Text(new Vector2(max.X - 60 * s, pos.Y + 10 * s), pal.TextDim, countText, Font.Body, (13f * s) * _tk);

        // Tabs, the game's own; the open one lit. A click opens another.
        var tabs = ScreenHook.Tabs(id);
        var tabY = hMax.Y + 4 * s;
        SuiteText.PushFont(Font.Body, (14f * s) * _tk);
        if (tabs.Length > 0)
        {
            var tw = (size.X - 16 * s) / tabs.Length;
            for (var t = 0; t < tabs.Length; t++)
            {
                var tMin = new Vector2(pos.X + 8 * s + t * tw, tabY);
                var tMax = tMin + new Vector2(tw - 4 * s, TabH * s);
                Ui.CursorScreenPos = tMin;
                Ui.PushId("t" + t);
                Ui.Dummy(tMax - tMin);
                var hovered = Ui.IsItemHovered();
                var clicked = live && Ui.IsItemClicked();
                Ui.PopId();
                var open = (live ? _scr.Tab : 0) == t;
                ChaosGate.Draw.RectFilled(tMin, tMax, (open ? pal.Highlight : pal.Tab) with { W = (open ? 0.85f : hovered ? 0.6f : 0.35f) * a }, 4f * s);
                if (open)
                    ChaosGate.Draw.Line(new Vector2(tMin.X + 4 * s, tMax.Y), new Vector2(tMax.X - 4 * s, tMax.Y), pal.TrimBright, 2f * s);
                var label = Fit(tabs[t], tMax.X - tMin.X - 8 * s);
                var ts = SuiteText.Calc(label);
                SuiteText.Text(new Vector2((tMin.X + tMax.X - ts.X) / 2, (tMin.Y + tMax.Y - ts.Y) / 2), open ? pal.Text : pal.TextDim, label, Font.Body, (14f * s) * _tk);
                if (live)
                {
                    var tabIdx = t;
                    Clickable($"Tab{t}", tabs[t], tMin, tMax, ScreenPanel, clicked, () => ClickTab(tabIdx));
                }
            }
        }
        SuiteText.PopFont();
        var bodyTop = tabY + (tabs.Length > 0 ? TabH + 6 : 2) * s;
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, bodyTop - 2 * s), new Vector2(max.X - 8 * s, bodyTop - 2 * s), pal.Line with { W = a }, 1.5f * s);

        // The footer and, when asked for, the selected entry's help above it.
        var fy = max.Y - FooterH * s;
        var helpTop = _config.SelectedHelp ? fy - HelpH * s : fy;
        var cols = Columns(id);
        var rows = Math.Max(1, (int)((helpTop - bodyTop - Pad * s) / (CellH * s)));
        var rowCount = (total + cols - 1) / cols;
        var cur = live ? _scr.Index : 0;

        // Keep the game's cursor in view when it moves; otherwise the wheel scrolls.
        if (live && cur != _lastIndex)
        {
            _lastIndex = cur;
            var row = cur / cols;
            if (row < _screenScroll)
                _screenScroll = row;
            if (row >= _screenScroll + rows)
                _screenScroll = row - rows + 1;
        }
        _screenScroll = Math.Clamp(_screenScroll, 0, Math.Max(0, rowCount - rows));

        SuiteText.PushFont(Font.Body, (15f * s) * _tk);
        var cw = (size.X - 16 * s - 10 * s) / cols;
        Entry? selected = null;
        for (var i = _screenScroll * cols; i < total && i < (_screenScroll + rows) * cols; i++)
        {
            var e = live ? Describe(id, _scr.Records[i]) : new Entry(SampleNames[i], null, i < 3 ? 5 - i : 0);
            var rr = i / cols - _screenScroll;
            var cMin = new Vector2(pos.X + 8 * s + (i % cols) * cw, bodyTop + Pad * s / 2 + rr * CellH * s);
            var cMax = cMin + new Vector2(cw - 4 * s, CellH * s - 2 * s);
            Ui.CursorScreenPos = cMin;
            Ui.PushId("c" + i);
            Ui.Dummy(cMax - cMin);
            var hovered = Ui.IsItemHovered();
            var clicked = live && Ui.IsItemClicked();
            Ui.PopId();
            var current = cur == i;
            if (current)
            {
                selected = e;
                BasicStyle.LitRow(cMin, cMax, s, pal, a);
                ChaosGate.Draw.Rect(cMin, cMax, pal.TrimBright with { W = a }, 3f * s, 1.5f * s);
            }
            else if (hovered && live)
                BasicStyle.HoverRow(cMin, cMax, s, pal, a, rounding: 3f);
            var countW = 0f;
            if (e.Count > 0)
            {
                var c = "x" + e.Count;
                var cs = SuiteText.Calc(c);
                countW = cs.X + 8 * s;
                SuiteText.Text(new Vector2(cMax.X - cs.X - 6 * s, (cMin.Y + cMax.Y - cs.Y) / 2), pal.TextDim, c, Font.Body, (15f * s) * _tk);
            }
            // The game's icon for the entry, between the cursor mark and the name.
            var iconW = 0f;
            if (e.IconRow >= 0 && _icons.Texture is { } tex)
            {
                var ih = cMax.Y - cMin.Y - 4 * s;
                var iw = ih * MenuIcons.CellW / MenuIcons.CellH;
                var (uv0, uv1) = _icons.Uv(e.IconRow, e.IconCol);
                var i0 = new Vector2(cMin.X + 16 * s, (cMin.Y + cMax.Y - ih) / 2);
                ChaosGate.Draw.Image(tex, i0, i0 + new Vector2(iw, ih), uv0, uv1, new Vector4(1, 1, 1, a));
                iconW = iw + 5 * s;
            }
            var label = Fit(e.Name, cMax.X - cMin.X - 24 * s - countW - iconW);
            var ts = SuiteText.Calc(label);
            SuiteText.Text(new Vector2(cMin.X + 18 * s + iconW, (cMin.Y + cMax.Y - ts.Y) / 2), current ? pal.Text : Vector4.Lerp(pal.Text, pal.TextDim, 0.3f), label, Font.Body, (15f * s) * _tk);
            if (hovered && _config.HelpTooltips && e.Help is { } help)
                HelpTip(e.Name, help, pal);
            else if (hovered && label != e.Name)
                XeroMods.Tips.Set(e.Name);
            if (live)
            {
                var cellIdx = i;
                Clickable($"Cell{i - _screenScroll * cols}", e.Name, cMin, cMax, ScreenPanel, clicked, () => ClickEntry(cellIdx));
            }
        }
        if (total == 0)
            SuiteText.Text(new Vector2(pos.X + 22 * s, bodyTop + 10 * s), pal.TextDim, "Nothing here.", Font.Body, (15f * s) * _tk);
        SuiteText.PopFont();

        // A scroll bar when there are more rows than fit.
        if (rowCount > rows)
        {
            var top = bodyTop + Pad * s / 2;
            var h = rows * CellH * s;
            // Its arrows move the view only, like the wheel (never the game's cursor).
            if (BasicStyle.ScrollBar(max.X - 11 * s, top, top + h, _screenScroll, rows, rowCount, s, pal, a) is { } ar)
            {
                if (ViewArrow("scrUp", ar.Up0, ar.Up1))
                    _screenScroll = Math.Max(0, _screenScroll - 1);
                if (ViewArrow("scrDown", ar.Down0, ar.Down1))
                    _screenScroll = Math.Min(rowCount - rows, _screenScroll + 1);
            }
        }

        if (_config.SelectedHelp)
        {
            ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, helpTop), new Vector2(max.X - 8 * s, helpTop), pal.Line with { W = a }, 1f * s);
            if (selected is { } sel)
            {
                SuiteText.Text(new Vector2(pos.X + 14 * s, helpTop + 5 * s), pal.TrimBright, sel.Name, Font.Body, (15f * s) * _tk);
                var line = (sel.Help ?? "").Replace('\n', ' ');
                SuiteText.PushFont(Font.Body, (14f * s) * _tk);
                line = Fit(line, size.X - 28 * s);
                SuiteText.PopFont();
                SuiteText.Text(new Vector2(pos.X + 14 * s, helpTop + 26 * s), pal.Text, line, Font.Body, (14f * s) * _tk);
            }
        }

        // Footer: back, and how to use an entry.
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = a }, 1f * s);
        Ui.PushStyleColor(StyleColor.Button, pal.Tab with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright with { W = a });
        Ui.PushStyleColor(StyleColor.Text, pal.Text);
        SuiteText.PushFont(Font.Body, (14f * s) * _tk);
        var bw = 120 * s;
        Ui.CursorScreenPos = new Vector2(max.X - 8 * s - bw, fy + 7 * s);
        Ui.BeginDisabled(!live);
        var scrBackMin = Ui.CursorScreenPos;
        var scrBackClicked = Ui.Button("Back##scr", new Vector2(bw, FooterH * s - 14 * s));
        if (live)
            Clickable("Back", "Back", scrBackMin, scrBackMin + new Vector2(bw, FooterH * s - 14 * s), ScreenPanel, scrBackClicked,
                () => Press(_config.BackKey));
        Ui.EndDisabled();
        SuiteText.PopFont();
        Ui.PopStyleColor(4);
        FooterText(pos, max, fy, s, pal,
            live ? WithHint("Back", "Click to select, double-click to use.") : "Preview (open Skills or Items in game)", 128 * s);
    }

    /// <summary>Status and Equipment: the game's own texts, where the game put them, on UI Menu's plate. The game still
    /// draws its screen (invisible) and handles every key; only its picture is replaced.</summary>
    private const uint HeadingColour = 0x00805030;

    /// <summary>Equipment's entries as the game's cursor counts them: 0 the equipped item (under the first orange
    /// heading on the left), then the list under the second heading, scrolled by +0x4F18.</summary>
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

    /// <summary>The game's own Parameters and Added Effects texts (with its higher and lower colours while the cursor
    /// is on an item), for the mouse-over box.</summary>
    private List<ScreenHook.Text> PreviewTexts(List<ScreenHook.Text> texts)
    {
        var heads = texts.Where(t => t.Colour == HeadingColour).ToList();
        var param = heads.FirstOrDefault(t => t.Value.StartsWith("Parameters"));
        var effects = heads.FirstOrDefault(t => t.Value.Contains("Effect"));
        return texts.Where(t => (param.Value != null && t.Y >= param.Y - 1)
            || (effects.Value != null && t.X >= effects.X - 1 && t.Y >= effects.Y - 1 && (param.Value == null || t.Y < param.Y - 1))).ToList();
    }

    private void PreviewTip(List<ScreenHook.Text> preview, MenuColors.Palette pal, float s)
    {
        if (preview.Count == 0)
            return;
        float x0 = preview.Min(t => t.X), y0 = preview.Min(t => t.Y);
        float w = preview.Max(t => t.X) - x0 + 60, h = preview.Max(t => t.Y) - y0 + 18;
        var m = Ui.MousePos + new Vector2(18, 18) * s;
        var max = m + new Vector2(w, h) * s + new Vector2(16, 16) * s;
        ChaosGate.Draw.RectFilled(m, max, pal.Plate with { W = 0.96f }, 5f * s);
        ChaosGate.Draw.Rect(m, max, pal.TrimBright, 5f * s, 1.5f * s);
        foreach (var t in preview)
            SuiteText.Text(m + new Vector2(8 + t.X - x0, 8 + t.Y - y0) * s, TextColour(t.Colour, pal), t.Value, Font.Body, (14f * s) * _tk);
    }

    /// <summary>The face picture the game's own Status screen shows: built from the character's look bytes the
    /// way the game builds it, so it is always the player's own face, colour and class.</summary>
    private string? PortraitName()
    {
        Span<byte> look = stackalloc byte[4];
        return _screens.ReadLook(look) ? Portraits.FromLook(look) : null;
    }

    private int _equipHover = -1;
    private double _equipHoverSince;

    private void DrawCapturedBody(Vector2 pos, Vector2 size, float s, MenuColors.Palette pal)
    {
        var a = _config.Opacity;
        var max = pos + size;
        BasicStyle.Plate(pos, max, s, pal, a);
        DrawEdge(pos, max, s, pal, a);
        var hMax = pos + new Vector2(size.X, HeaderH * s);
        BasicStyle.HeaderBand(pos + new Vector2(3, 3) * s, hMax - new Vector2(3, 0), pal, a);
        HeaderTitle(pos, max, s, pal, a, ScreenHook.Title(_scr.Id).ToUpperInvariant(), 44 * s, 0x2C9 + _scr.Id);
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, hMax.Y), new Vector2(max.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);

        var texts = _scr.Texts;
        var fy = max.Y - FooterH * s;
        var top = hMax.Y + Pad * s;
        var left = pos.X + 14 * s;
        if (texts.Count > 0)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            var scales = new List<float>();
            foreach (var t in texts)
            {
                x0 = Math.Min(x0, t.X);
                y0 = Math.Min(y0, t.Y);
                x1 = Math.Max(x1, t.X);
                y1 = Math.Max(y1, t.Y);
                scales.Add(t.Scale);
            }
            scales.Sort();
            var median = scales[scales.Count / 2];
            // One scale for places and letters alike, so the layout keeps the game's proportions and no text runs into
            // another: the game's texts are about 14 of its pixels high on rows 17 apart, and the rightmost column
            // needs about 110 more for its texts.
            var w = size.X - 28 * s;
            var h = fy - top - 8 * s;
            var k = Math.Min(w / (x1 - x0 + 110f), h / (y1 - y0 + 17f));
            var fs = Math.Clamp(14f * k, 9f * s, 26f * s);
            // Status: the character's face picture, the same one the game's own Status screen shows, left of the name.
            if (_scr.Id == 6)
            {
                if (_config.ShowPortrait && PortraitName() is { } face && _portraits.Get(face) is { } ptex)
                {
                    // The face sits in a circle in the upper left of the 128 x 128 picture.
                    var psize = 66f * k;
                    var p0 = new Vector2(left + (150 - x0) * k, top + (20 - y0) * k);
                    ChaosGate.Draw.Image(ptex, p0, p0 + new Vector2(psize, psize), new Vector2(0, 0), new Vector2(0.68f, 0.68f), new Vector4(1, 1, 1, a));
                    ChaosGate.Draw.Rect(p0, p0 + new Vector2(psize, psize), pal.TrimBright with { W = a }, psize / 2, 1.5f * s);
                }
            }
            // Equipment: the game's cursor (+0x4F10) is 0 on the equipped item and 1.. on the list under the second
            // heading. The row it's on is lit; the mouse over a row moves the game's cursor there (so the game shows
            // its comparison) and shows the game's Parameters in a box; a double-click equips.
            var rowTexts = new HashSet<string>();
            if (_scr.Id == 7)
            {
                var hoverNow = -1;
                foreach (var (index, t) in EquipmentRows(texts))
                {
                    var p0 = new Vector2(left + (t.X - x0) * k - 6 * s, top + (t.Y - y0) * k - 3 * s);
                    var p1 = new Vector2(left + (220 - x0) * k, p0.Y + fs + 6 * s);
                    Ui.CursorScreenPos = p0;
                    Ui.PushId("eq" + index);
                    Ui.Dummy(p1 - p0);
                    var hovered = Ui.IsItemHovered();
                    var clicked = Ui.IsItemClicked();
                    Ui.PopId();
                    if (index == _scr.Index)
                    {
                        BasicStyle.LitRow(p0, p1, s, pal, a, diamond: false);
                        ChaosGate.Draw.Rect(p0, p1, pal.TrimBright with { W = a }, 3f * s, 1.5f * s);
                    }
                    else if (hovered)
                        BasicStyle.HoverRow(p0, p1, s, pal, a, rounding: 3f);
                    if (hovered)
                        hoverNow = index;
                    rowTexts.Add(t.Value);
                    var eqIdx = index;
                    Clickable($"Equip{index}", t.Value, p0, p1, ScreenPanel, clicked, () => ClickEntry(eqIdx));
                }
                var now = _ctx.Game.Time;
                if (hoverNow != _equipHover)
                {
                    _equipHover = hoverNow;
                    _equipHoverSince = now;
                }
                else if (hoverNow >= 0 && hoverNow != _scr.Index && now - _equipHoverSince > 0.3 && _walk == null && _step == Step.None)
                {
                    var target = hoverNow;
                    StartWalk(new Walk(() => _scr.Index, () => _haveScreen && _scr.Id == 7, d => d > 0 ? VkDown : VkUp, target, null), now);
                    _equipHoverSince = now + 1;
                }
                if (hoverNow >= 0 && hoverNow == _scr.Index)
                    PreviewTip(PreviewTexts(texts), pal, s);
            }
            var spots = new List<(int Help, Vector2 Min, Vector2 Max)>();
            DrawElementIcons(texts, left, top, x0, y0, k, fs, s, a, spots);
            ParameterSpots(texts, left, top, x0, y0, k, fs, spots);
            ParameterTip(spots, pal);
            var mouse = Ui.MousePos;
            var overWindow = _config.HelpTooltips && Ui.IsWindowHovered();
            (string Name, string Help)? describe = null;
            foreach (var t in texts)
            {
                var big = median > 0 && t.Scale > median * 1.15f;
                var p = new Vector2(left + (t.X - x0) * k, top + (t.Y - y0) * k);
                // A skill, item or piece of equipment the screen names: its description on mouse-over (Equipment's own
                // rows show the game's comparison instead).
                if (overWindow && describe == null && t.Colour != HeadingColour && !rowTexts.Contains(t.Value)
                    && mouse.Y >= p.Y - 2 * s && mouse.Y <= p.Y + fs + 2 * s && mouse.X >= p.X - 4 * s
                    && mouse.X <= p.X + SuiteText.Measure(t.Value, Font.Body, fs * _tk).X + 4 * s
                    && _catalog?.DescriptionOf(t.Value) is { Length: > 0 } help)
                    describe = (t.Value.Trim(), help);
                // An item or piece of equipment the game names here gets its icon just left of the name.
                if (t.Colour != HeadingColour && _catalog?.CategoryOf(t.Value) is >= 0 and var cat && cat < CategoryIcon.Length && _icons.Texture is { } tex)
                {
                    var ih = fs;
                    var iw = ih * MenuIcons.CellW / MenuIcons.CellH;
                    var (uv0, uv1) = _icons.Uv(CategoryIcon[cat].Row, CategoryIcon[cat].Col);
                    var i0 = new Vector2(p.X - iw - 2 * s, p.Y);
                    ChaosGate.Draw.Image(tex, i0, i0 + new Vector2(iw, ih), uv0, uv1, new Vector4(1, 1, 1, a));
                }
                SuiteText.Text(p, TextColour(t.Colour, pal), t.Value, Font.Body, (big ? fs * 1.2f : fs) * _tk);
            }
            if (describe is { } dd)
                HelpTip(dd.Name, dd.Help, pal);
        }
        else
            SuiteText.Text(new Vector2(left, top), pal.TextDim, "...", Font.Body, (15f * s) * _tk);

        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = a }, 1f * s);
        Ui.PushStyleColor(StyleColor.Button, pal.Tab with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright with { W = a });
        Ui.PushStyleColor(StyleColor.Text, pal.Text);
        SuiteText.PushFont(Font.Body, (14f * s) * _tk);
        var bw = 120 * s;
        Ui.CursorScreenPos = new Vector2(max.X - 8 * s - bw, fy + 7 * s);
        var capBack = Ui.CursorScreenPos;
        var capSize = new Vector2(bw, FooterH * s - 14 * s);
        Clickable("Back", "Back", capBack, capBack + capSize, ScreenPanel, Ui.Button("Back##cap", capSize), () => Press(_config.BackKey));
        SuiteText.PopFont();
        Ui.PopStyleColor(4);
        SuiteText.Text(new Vector2(pos.X + 14 * s, fy + 12 * s), pal.TextDim, "The game's keys work as always.", Font.Body, (13f * s) * _tk);
    }

    /// <summary>The game's element icons in the Parameters block (Status and Equipment): the two number columns right of
    /// P. Atk and M. Atk, four rows each, are earth, water, fire, wood and thunder, darkness, recovery, support. The game
    /// draws these icons itself (not as text), so they are placed left of its numbers, as on its own screen.</summary>
    private void DrawElementIcons(List<ScreenHook.Text> texts, float left, float top, float x0, float y0, float k, float fs, float s, float a,
        List<(int Help, Vector2 Min, Vector2 Max)> spots)
    {
        if (_icons.Texture is not { } tex)
            return;
        var param = texts.FirstOrDefault(t => t.Colour == HeadingColour && t.Value.StartsWith("Parameters"));
        if (param.Value == null)
            return;
        static bool Number(string v) => v.Length > 0 && v.TrimStart('-', '+').Length > 0 && v.TrimStart('-', '+').All(char.IsAsciiDigit);
        // Number columns below the heading, by where they start (numbers are right-aligned, so allow some spread).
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
                var i0 = new Vector2(left + (cx - x0) * k - iw - 0.9f * fs, top + (col[r].Y - y0) * k - 0.08f * fs);
                ChaosGate.Draw.Image(tex, i0, i0 + new Vector2(iw, ih), uv0, uv1, new Vector4(1, 1, 1, a));
                // The icon and its number: the game's help for that element (its third and fourth columns).
                spots.Add((8 + c * 4 + r, i0, new Vector2(left + (cx - x0) * k + 2.2f * fs, i0.Y + ih)));
            }
        }
    }

    private static readonly string[] ParameterNames = { "Atk", "Def", "Acc", "Eva" };

    /// <summary>Where the Parameters block's labels are (Atk, Def, Acc, Eva under P. and again under M.), with their
    /// number: the game's help for each (its first two columns).</summary>
    private static void ParameterSpots(List<ScreenHook.Text> texts, float left, float top, float x0, float y0, float k, float fs,
        List<(int Help, Vector2 Min, Vector2 Max)> spots)
    {
        var param = texts.FirstOrDefault(t => t.Colour == HeadingColour && t.Value.StartsWith("Parameters"));
        if (param.Value == null)
            return;
        var labels = texts.Where(t => t.Y > param.Y + 1 && Array.IndexOf(ParameterNames, t.Value.Trim()) >= 0).OrderBy(t => t.X).ToList();
        if (labels.Count == 0)
            return;
        // Two columns of labels: P. on the left, M. on the right.
        var split = (labels.Min(t => t.X) + labels.Max(t => t.X)) / 2;
        foreach (var t in labels)
        {
            var col = labels.Max(l => l.X) - labels.Min(l => l.X) > 20 && t.X > split ? 1 : 0;
            var row = Array.IndexOf(ParameterNames, t.Value.Trim());
            var p = new Vector2(left + (t.X - x0) * k, top + (t.Y - y0) * k);
            spots.Add((col * 4 + row, p - new Vector2(0.3f * fs, 0.1f * fs), p + new Vector2(6.5f * fs, 1.1f * fs)));
        }
    }

    /// <summary>The game's help for the parameter or element under the mouse, in UI Suite's box (the game's own help box
    /// is hidden while UI Suite draws the screen).</summary>
    private void ParameterTip(List<(int Help, Vector2 Min, Vector2 Max)> spots, MenuColors.Palette pal)
    {
        if (!_config.HelpTooltips || _screens.ParameterHelp is not { Length: 16 } help || !Ui.IsWindowHovered())
            return;
        var m = Ui.MousePos;
        foreach (var (i, min, max) in spots)
        {
            if (m.X < min.X || m.Y < min.Y || m.X > max.X || m.Y > max.Y)
                continue;
            HelpTip(i < 8 ? (i < 4 ? "P. " : "M. ") + ParameterNames[i % 4] : "", help[i], pal);
            return;
        }
    }

    /// <summary>The menu's text colour for the game's white and grey texts; the game's own colour for coloured ones
    /// (its highlights and warnings).</summary>
    private static Vector4 TextColour(uint rgba, MenuColors.Palette pal)
    {
        float r = (rgba & 0xFF) / 255f, g = ((rgba >> 8) & 0xFF) / 255f, b = ((rgba >> 16) & 0xFF) / 255f;
        var hi = Math.Max(r, Math.Max(g, b));
        var lo = Math.Min(r, Math.Min(g, b));
        if (hi - lo < 0.12f)
            return hi > 0.7f ? pal.Text : pal.TextDim;
        return new Vector4(r, g, b, 1f);
    }

    /// <summary>A click selects the entry (the game's own cursor moves there); a second click on it soon after presses
    /// the game's confirm key, as if you had pressed it on that entry.</summary>
    // ---- Shortcut: the game's screen gives way to UI Suite's Shortcut Picker -----------------------------------------

    private double _shortcutSwapAt = -10;
    private bool _closeMenuAfterSwap;
    /// <summary>When the Shortcut Picker is due to open (the game's menu is closing first); negative for none.</summary>
    private double _openPickerAt = -1;

    /// <summary>Opens the picker once the game's menu and screens are closed (or after 2 seconds at most).</summary>
    private void StepOpenPicker(double now)
    {
        if (_openPickerAt < 0 || _closeMenuAfterSwap || _step != Step.None)
            return;
        var closed = !_screenOpen && !(_haveMenu && _menuVisible);
        if (!closed && now - _openPickerAt < 2)
            return;
        _openPickerAt = -1;
        (AppDomain.CurrentDomain.GetData(SkillBarOpen) as Action<bool>)?.Invoke(true);
    }

    /// <summary>When the game opens its shortcut screen (Shortcut chosen with the keyboard or controller), UI Menu opens
    /// the Shortcut Picker and backs out of the game's screen, then closes the menu, as a click on Shortcut does.</summary>
    private void SwapShortcutScreen(int id, double now)
    {
        if (_closeMenuAfterSwap)
        {
            if (now - _shortcutSwapAt > 2)
                _closeMenuAfterSwap = false;
            else if (!_screenOpen && _haveMenu && _menu.TopLevel && _step == Step.None && now - _shortcutSwapAt > 0.2)
            {
                _closeMenuAfterSwap = false;
                Press(_config.BackKey);
            }
            return;
        }
        if (!_config.ShortcutOpensPicker || !_screenOpen || id != ShortcutId || _step != Step.None || now - _shortcutSwapAt < 1
            || AppDomain.CurrentDomain.GetData(SkillBarOpen) is not Action<bool>)
            return;
        _shortcutSwapAt = now;
        _closeMenuAfterSwap = true;
        _openPickerAt = now;
        Press(_config.BackKey);
    }

    private void ClickEntry(int index)
    {
        var now = _ctx.Game.Time;
        var twice = _clickIndex == index && now - _clickAt < 0.4;
        _clickIndex = index;
        _clickAt = now;
        if (_scr.Index != index)
        {
            var moved = _screens.Select(_scr, index);
            // Check a moment later that the game kept it; if not (or the write was refused), walk there with the
            // game's own arrow keys, one press at a time, as the player would.
            var (id, tab) = (_scr.Id, _scr.Tab);
            // Down and Up move one entry on every list screen; Left and Right change the tab, so they're never used.
            Func<int, int> key = d => d > 0 ? VkDown : VkUp;
            StartWalk(new Walk(() => _scr.Index, () => ScreenLive && _scr.Id == id && _scr.Tab == tab, key, index,
                twice ? () => Confirm(index, _ctx.Game.Time) : null), now + (moved ? MovedSettle : 0));
            if (!moved)
                _ctx.Log.Info($"click: cursor not written (index {_scr.Index}, packed 0x{_scr.Packed:X}); walking with arrow keys");
            return;
        }
        if (twice)
            Confirm(index, now);
    }

    private void Confirm(int index, double now)
    {
        if (_step != Step.None)
            return;
        _clickIndex = -1;
        _wantCursor = index;
        _cursorReady = () => ScreenLive && _scr.Index == index;
        _key = _config.ConfirmKey;
        _real = false;
        _confirmAfterMouseUp = true;
        _step = Step.Cursor;
        _stepAt = now;
    }

    // ---- Walking the game's cursor to a clicked entry with the arrow keys ----------------------------------------------

    /// <summary>A click the game's cursor didn't follow: the arrow key presses that take it there, one at a time, each
    /// after the last one landed. Current reads the cursor, Valid says the same list is still open, KeyFor picks the
    /// arrow key for the distance left, and Done runs when the cursor is there.</summary>
    private sealed record Walk(Func<int> Current, Func<bool> Valid, Func<int, int> KeyFor, int Target, Action? Done)
    {
        public double NextAt;
        public int LastIndex = -1, Presses;
    }

    private Walk? _walk;
    private const int VkLeft = 0x25, VkUp = 0x26, VkRight = 0x27, VkDown = 0x28;

    private void StartWalk(Walk w, double at)
    {
        w.NextAt = at;
        _walk = w;
    }

    private void StepWalk(double now)
    {
        var w = _walk;
        if (w == null || now < w.NextAt || _step != Step.None)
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
        // Wait for the last press to land (or give up waiting after a short while).
        if (w.Presses > 0 && cur == w.LastIndex && now - w.NextAt < 0.25)
            return;
        w.LastIndex = cur;
        w.Presses++;
        w.NextAt = now;
        Press(w.KeyFor(w.Target - cur));
    }

    private void StepScreenWheel()
    {
        var w = Interlocked.Exchange(ref _screenWheel, 0);
        var notches = -w / 120;
        if (notches == 0)
        {
            Interlocked.Add(ref _screenWheel, w);
            return;
        }
        if (_haveScreen)
            _screenScroll = Math.Max(0, _screenScroll + notches);
    }
}
