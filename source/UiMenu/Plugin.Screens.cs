using System.Buffers.Binary;
using System.Numerics;
using ChaosGate;

namespace UiMenu;

/// <summary>UI Menu's own Skills, Items, Key Items and Discard screens. The game's screen stays open underneath and
/// keeps everything: its cursor, tabs, keys, prompts and every action. UI Menu only draws the list the game builds for
/// the open tab, lights the entry the game's cursor is on, and hides the game's drawing of the list and its help line.</summary>
public sealed partial class Plugin
{
    private const string ScreenWindow = "Screens";
    private const string ScreenPanel = "UiMenu/" + ScreenWindow;
    private const string ScreenSelfPlaced = "HudEditor.SelfPlaced:" + ScreenPanel, ScreenMove = "HudEditor.Move:" + ScreenPanel;
    private const string ScreensVanillaLabel = "HudEditor.Vanilla:UiMenu/screens";

    private ScreenHook _screens = null!;
    private Task<Catalog?>? _catalogTask;
    private Catalog? _catalog;
    private string _catalogStatus = "reading";
    private readonly ScreenHook.Screen _scr = new();
    private bool _haveScreen, _screenOpen, _drewScreenLastFrame;
    private uint _lastScrCalls, _lastScrCopy, _lastScrCap;
    private double _lastScrCapAt = -100;
    private double _lastScrCallAt = -100, _lastScrCopyAt = -100, _screenOpenedAt;
    private volatile bool _hoverScreen;
    private int _screenWheel;

    private void InitScreens(PluginContext context)
    {
        _screens = new ScreenHook(context, new GameMemoryAdapter(context.Memory), _hook);
        _catalogTask = Task.Run(() =>
        {
            try
            {
                var rdata = _hook.Sections().FirstOrDefault(s => s.Name == ".rdata");
                return rdata.Size == 0 ? null : Catalog.Parse(_hook.ReadSection(rdata));
            }
            catch (Exception) { return null; }
        });
    }

    private void DisposeScreens()
    {
        _screens.Dispose();
        AppDomain.CurrentDomain.SetData(ScreenSelfPlaced, null);
        AppDomain.CurrentDomain.SetData(ScreensVanillaLabel, null);
    }

    private bool ScreenEnabled(int id) => _config.ReplaceScreens && (_config.ScreenMask & (1 << id)) != 0
        && (id is >= 2 and <= 5 || (id is 6 or 7 && _screens.CanCapture));
    private static bool Captured(int id) => id is 6 or 7;

    private static bool ShowGameScreens() => AppDomain.CurrentDomain.GetData("HudEditor.ShowVanilla:UiMenu/screens") is true;

    private void UpdateScreens(double now)
    {
        _screens.Poll();
        if (_catalogTask is { IsCompleted: true })
        {
            _catalog = _catalogTask.Result;
            _catalogTask = null;
            _catalogStatus = _catalog == null ? "the game's names were not found" : $"{_catalog.SkillCount} skills, {_catalog.ItemCount} items";
        }
        var enabled = _config.ReplaceScreens && _screens.Hooked && !ShowGameScreens();
        _screens.SetScreens(enabled ? _config.ScreenMask & (_screens.CanCapture ? 0xFC : 0x3C) : 0);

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
        var fresh = Captured(id) ? now - _lastScrCapAt < 0.25 : now - _lastScrCopyAt < 0.25;
        _haveScreen = enabled && _screenOpen && fresh && ScreenEnabled(id) && _screens.Read(_scr, now);
        var ours = _haveScreen && !(EditorMove(ScreenMove)?.Hidden ?? false);
        // As with the menu: ready to hide the moment a screen opens, and only while ours is drawn after that.
        var hide = enabled && (!_screenOpen || (ours && (_drewScreenLastFrame || now - _screenOpenedAt < 0.2)));
        _screens.HideFor(hide ? 4 : 0);
        AppDomain.CurrentDomain.SetData(ScreensVanillaLabel,
            _config.ReplaceScreens ? "The game's Skills, Items, Key Items, Discard, Status and Equipment screens, which UI Menu draws its own way" : null);
        StepScreenWheel();
    }

    // ---- Drawing ----------------------------------------------------------------------------------------------------

    private const float TabH = 28f, CellH = 30f, HelpH = 54f;
    private int _screenScroll, _lastIndex = -1;
    private int _clickIndex = -1;
    private double _clickAt;

    private Vector2 ScreenSize() => new Vector2(_config.ScreenWidth, _config.ScreenHeight) * _config.Scale;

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
        var stock = ScreenStock(size);
        AppDomain.CurrentDomain.SetData(ScreenSelfPlaced, new[] { stock.X, stock.Y, size.X, size.Y });
        _drewScreenLastFrame = false;
        _hoverScreen = false;
        var live = _haveScreen;
        var preview = !live && _ctx.Game.OverlayMenuOpen && _screens.Hooked && _config.ReplaceScreens && !_menuVisible;
        if (!live && !preview)
            return;
        var pos = stock;
        var s = _config.Scale;
        if (EditorMove(ScreenMove) is { } mv)
        {
            if (mv.Hidden)
                return;
            pos += new Vector2(mv.X, mv.Y);
            size *= mv.Scale;
            s *= mv.Scale;
        }
        var pal = Scheme;
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        if (Ui.Begin(ScreenWindow + "##UiMenu", flags))
        {
            _drewScreenLastFrame = live;
            if (live && Captured(_scr.Id))
                DrawCapturedBody(pos, size, s, pal);
            else
                DrawScreenBody(pos, size, s, pal, live);
            _hoverScreen = live && Ui.IsWindowHovered();
        }
        Ui.End();
        Ui.PopStyleVar(2);
    }

    private readonly record struct Entry(string Name, string? Help, int Count);

    private Entry Describe(int screen, byte[] r)
    {
        if (screen == 2)
        {
            int id = BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x42));
            var sk = _catalog?.FindSkill(id);
            return new Entry(sk?.Name ?? $"Skill {id}", _catalog?.SkillDescription(id), 0);
        }
        int cat = r[0x99];
        int item = BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x86));
        var count = r[0x84] == 1 ? r[0x85] : 0;
        return new Entry(_catalog?.FindItem(cat, item) ?? $"Item {cat}:{item}", _catalog?.ItemDescription(cat, item), count);
    }

    private static readonly string[] SampleNames = { "Healing Potion", "Mana Potion", "Antidote", "Gate Key", "Smoke Bomb", "Return Scroll" };

    private void DrawScreenBody(Vector2 pos, Vector2 size, float s, MenuColors.Palette pal, bool live)
    {
        var a = _config.Opacity;
        var max = pos + size;
        var id = live ? _scr.Id : 3;
        ChaosGate.Draw.RectFilled(pos, max, pal.Plate with { W = pal.PlateAlpha * a }, 6f * s);
        ChaosGate.Draw.Rect(pos, max, pal.Edge with { W = a }, 6f * s, 2f * s);
        ChaosGate.Draw.Rect(pos + new Vector2(3, 3) * s, max - new Vector2(3, 3) * s, pal.Trim with { W = 0.55f * a }, 4f * s, 1f * s);

        // Header: the screen's name.
        var hMax = pos + new Vector2(size.X, HeaderH * s);
        ChaosGate.Draw.Gradient(pos + new Vector2(3, 3) * s, hMax - new Vector2(3, 0),
            pal.Tab with { W = a }, pal.Edge with { W = a }, pal.Edge with { W = a }, pal.Tab with { W = a });
        ChaosGate.Draw.TextSpaced(pos + new Vector2(14, 7) * s, pal.TrimBright, ScreenHook.Title(id).ToUpperInvariant(), 2f * s, Font.Display, 18f * s);
        var total = live ? _scr.Records.Count : SampleNames.Length;
        var countText = live && _scr.InAll > total ? $"{total}/{_scr.InAll}" : $"{total}";
        ChaosGate.Draw.Text(new Vector2(max.X - 60 * s, pos.Y + 10 * s), pal.TextDim, countText, Font.Body, 13f * s);

        // Tabs, the game's own; the open one lit. A click opens another.
        var tabs = ScreenHook.Tabs(id);
        var tabY = hMax.Y + 4 * s;
        Ui.PushFont(Font.Body, 14f * s);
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
                var ts = Ui.CalcTextSize(label);
                ChaosGate.Draw.Text(new Vector2((tMin.X + tMax.X - ts.X) / 2, (tMin.Y + tMax.Y - ts.Y) / 2), open ? pal.Text : pal.TextDim, label, Font.Body, 14f * s);
                if (clicked && !open && _screens.SelectTab(_scr, t))
                {
                    _screenScroll = 0;
                    _lastIndex = -1;
                }
            }
        }
        Ui.PopFont();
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

        Ui.PushFont(Font.Body, 15f * s);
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
                ChaosGate.Draw.Gradient(cMin, cMax, pal.Highlight with { W = 0.85f * a }, pal.Highlight with { W = 0.15f * a },
                    pal.Highlight with { W = 0.15f * a }, pal.Highlight with { W = 0.85f * a });
                ChaosGate.Draw.Diamond(new Vector2(cMin.X + 8 * s, (cMin.Y + cMax.Y) / 2), 4f * s, pal.TrimBright);
            }
            else if (hovered && live)
                ChaosGate.Draw.RectFilled(cMin, cMax, pal.Highlight with { W = 0.3f * a }, 3f * s);
            var countW = 0f;
            if (e.Count > 0)
            {
                var c = "x" + e.Count;
                var cs = Ui.CalcTextSize(c);
                countW = cs.X + 8 * s;
                ChaosGate.Draw.Text(new Vector2(cMax.X - cs.X - 6 * s, (cMin.Y + cMax.Y - cs.Y) / 2), pal.TextDim, c, Font.Body, 15f * s);
            }
            var label = Fit(e.Name, cMax.X - cMin.X - 24 * s - countW);
            var ts = Ui.CalcTextSize(label);
            ChaosGate.Draw.Text(new Vector2(cMin.X + 18 * s, (cMin.Y + cMax.Y - ts.Y) / 2), current ? pal.Text : Vector4.Lerp(pal.Text, pal.TextDim, 0.3f), label, Font.Body, 15f * s);
            if (hovered && _config.HelpTooltips && e.Help is { } help)
                HelpTip(e.Name, help, pal);
            else if (hovered && label != e.Name)
                Ui.SetTooltip(e.Name);
            if (clicked)
                ClickEntry(i);
        }
        if (total == 0)
            ChaosGate.Draw.Text(new Vector2(pos.X + 22 * s, bodyTop + 10 * s), pal.TextDim, "Nothing here.", Font.Body, 15f * s);
        Ui.PopFont();

        // A scroll bar when there are more rows than fit.
        if (rowCount > rows)
        {
            var top = bodyTop + Pad * s / 2;
            var h = rows * CellH * s;
            var t0 = top + h * _screenScroll / rowCount;
            var t1 = top + h * Math.Min(rowCount, _screenScroll + rows) / rowCount;
            ChaosGate.Draw.RectFilled(new Vector2(max.X - 9 * s, top), new Vector2(max.X - 6 * s, top + h), pal.Track with { W = a }, 2f * s);
            ChaosGate.Draw.RectFilled(new Vector2(max.X - 9 * s, t0), new Vector2(max.X - 6 * s, t1), pal.TrimBright with { W = a }, 2f * s);
        }

        if (_config.SelectedHelp)
        {
            ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, helpTop), new Vector2(max.X - 8 * s, helpTop), pal.Line with { W = a }, 1f * s);
            if (selected is { } sel)
            {
                ChaosGate.Draw.Text(new Vector2(pos.X + 14 * s, helpTop + 5 * s), pal.TrimBright, sel.Name, Font.Body, 15f * s);
                var line = (sel.Help ?? "").Replace('\n', ' ');
                Ui.PushFont(Font.Body, 14f * s);
                line = Fit(line, size.X - 28 * s);
                Ui.PopFont();
                ChaosGate.Draw.Text(new Vector2(pos.X + 14 * s, helpTop + 26 * s), pal.Text, line, Font.Body, 14f * s);
            }
        }

        // Footer: back, and how to use an entry.
        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = a }, 1f * s);
        Ui.PushStyleColor(StyleColor.Button, pal.Tab with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright with { W = a });
        Ui.PushStyleColor(StyleColor.Text, pal.Text);
        Ui.PushFont(Font.Body, 14f * s);
        var bw = 120 * s;
        Ui.CursorScreenPos = new Vector2(max.X - 8 * s - bw, fy + 7 * s);
        Ui.BeginDisabled(!live);
        if (Ui.Button("Back##scr", new Vector2(bw, FooterH * s - 14 * s)))
            Press(_config.BackKey);
        Ui.EndDisabled();
        Ui.PopFont();
        Ui.PopStyleColor(4);
        ChaosGate.Draw.Text(new Vector2(pos.X + 14 * s, fy + 12 * s), pal.TextDim,
            live ? "Click to select, double-click to use. The game's keys work as always." : "Preview (open Skills or Items in game)", Font.Body, 13f * s);
    }

    /// <summary>Status and Equipment: the game's own texts, where the game put them, on UI Menu's plate. The game still
    /// draws its screen (invisible) and handles every key; only its picture is replaced.</summary>
    private void DrawCapturedBody(Vector2 pos, Vector2 size, float s, MenuColors.Palette pal)
    {
        var a = _config.Opacity;
        var max = pos + size;
        ChaosGate.Draw.RectFilled(pos, max, pal.Plate with { W = pal.PlateAlpha * a }, 6f * s);
        ChaosGate.Draw.Rect(pos, max, pal.Edge with { W = a }, 6f * s, 2f * s);
        ChaosGate.Draw.Rect(pos + new Vector2(3, 3) * s, max - new Vector2(3, 3) * s, pal.Trim with { W = 0.55f * a }, 4f * s, 1f * s);
        var hMax = pos + new Vector2(size.X, HeaderH * s);
        ChaosGate.Draw.Gradient(pos + new Vector2(3, 3) * s, hMax - new Vector2(3, 0),
            pal.Tab with { W = a }, pal.Edge with { W = a }, pal.Edge with { W = a }, pal.Tab with { W = a });
        ChaosGate.Draw.TextSpaced(pos + new Vector2(14, 7) * s, pal.TrimBright, ScreenHook.Title(_scr.Id).ToUpperInvariant(), 2f * s, Font.Display, 18f * s);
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
            // Leave room on the right for the texts of the rightmost column.
            var w = size.X - 28 * s - 140 * s;
            var h = fy - top - 26 * s;
            var k = Math.Min(x1 > x0 ? w / (x1 - x0) : 1f, y1 > y0 ? h / (y1 - y0) : 1f);
            foreach (var t in texts)
            {
                var big = median > 0 && t.Scale > median * 1.15f;
                var p = new Vector2(left + (t.X - x0) * k, top + (t.Y - y0) * k);
                ChaosGate.Draw.Text(p, TextColour(t.Colour, pal), t.Value, Font.Body, (big ? 18f : 15f) * s);
            }
        }
        else
            ChaosGate.Draw.Text(new Vector2(left, top), pal.TextDim, "...", Font.Body, 15f * s);

        ChaosGate.Draw.Line(new Vector2(pos.X + 8 * s, fy), new Vector2(max.X - 8 * s, fy), pal.Line with { W = a }, 1f * s);
        Ui.PushStyleColor(StyleColor.Button, pal.Tab with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight with { W = a });
        Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright with { W = a });
        Ui.PushStyleColor(StyleColor.Text, pal.Text);
        Ui.PushFont(Font.Body, 14f * s);
        var bw = 120 * s;
        Ui.CursorScreenPos = new Vector2(max.X - 8 * s - bw, fy + 7 * s);
        if (Ui.Button("Back##cap", new Vector2(bw, FooterH * s - 14 * s)))
            Press(_config.BackKey);
        Ui.PopFont();
        Ui.PopStyleColor(4);
        ChaosGate.Draw.Text(new Vector2(pos.X + 14 * s, fy + 12 * s), pal.TextDim, "The game's keys work as always.", Font.Body, 13f * s);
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
    private void ClickEntry(int index)
    {
        var now = _ctx.Game.Time;
        var twice = _clickIndex == index && now - _clickAt < 0.4;
        _clickIndex = index;
        _clickAt = now;
        if (_scr.Index != index && !_screens.Select(_scr, index))
            return;
        if (!twice || _step != Step.None)
            return;
        _clickIndex = -1;
        _wantCursor = index;
        _cursorReady = () => _haveScreen && _scr.Index == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = now;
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
