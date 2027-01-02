using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>The game's shops and storage (Buy / Sell lists, Store / Withdraw, junk) and the NPC's talk box: the game
/// still runs them every frame and keeps every key, cursor and action; their texts are captured instead of drawn and
/// their panels, cursor bar and icons are skipped, and UI Suite draws them in one window of its own (header, sections,
/// columns sized to their texts, the menu's colours and frame), where the game puts them. The entry the game's cursor is
/// on is lit; a click on an entry walks the game's cursor there and confirms.</summary>
internal sealed partial class Plugin
{
    private const string ShopWindow = "Shop##UiMenu", ShopPanel = "UiSuite/" + ShopWindow;
    private const string ShopSelfPlaced = "HudEditor.SelfPlaced:" + ShopPanel, ShopMove = "HudEditor.Move:" + ShopPanel;
    private readonly List<ScreenHook.Text> _shopTexts = new();
    private ushort _shopSeen, _talkSeen;
    private double _shopAt = -10, _talkAt = -10;

    /// <summary>The game's units for its menus' texts: its HUD (4096 x 3584) at an eighth.</summary>
    private const float ShopUnit = 8f;

    /// <summary>Where the game's right-hand panels start (price and count, Possess, Sell junk items), in its units: its
    /// list's prices end at 283, those panels start at 289 and beyond.</summary>
    private const float ShopRightX = 285f;

    /// <summary>The shop's header: its bar and title a little smaller than the menu's (in the window's units).</summary>
    private const float ShopTitle = 12.5f, ShopHeadH = 26f;

    private float ShopScale => _config.Scale * LookScale("shop");
    private bool ShopLive => _ctx.Game.Time - _shopAt < 0.25;

    /// <summary>One text of the shop as UI Suite lays it out: the game draws numbers a digit at a time (12 units apart,
    /// "GP" after), so those are joined into one ("1600 GP").</summary>
    private readonly record struct Cell(float X, float End, float Y, string Value, uint Colour, bool Number);

    private static bool Digits(string v) => v.Length > 0 && v.All(c => char.IsAsciiDigit(c) || c == ',');

    private static List<List<Cell>> ShopRows(List<ScreenHook.Text> texts)
    {
        var rows = new List<List<Cell>>();
        foreach (var line in texts.Where(t => !string.IsNullOrWhiteSpace(t.Value) && float.IsFinite(t.X) && float.IsFinite(t.Y))
                     .OrderBy(t => t.Y).Aggregate(new List<List<ScreenHook.Text>>(), (acc, t) =>
                     {
                         if (acc.Count > 0 && Math.Abs(t.Y - acc[^1][0].Y) < 4)
                             acc[^1].Add(t);
                         else
                             acc.Add(new List<ScreenHook.Text> { t });
                         return acc;
                     }))
        {
            var row = new List<Cell>();
            Cell? cur = null;
            foreach (var t in line.OrderBy(t => t.X))
            {
                var v = t.Value.Trim();
                var digit = Digits(v);
                var gp = v == "GP";
                if (cur is { Number: true } c && !c.Value.EndsWith("GP") && t.X - c.End <= 4 && (digit || gp))
                {
                    cur = c with { Value = c.Value + (gp ? " GP" : v), End = t.X + 12 * (gp ? 2 : v.Length) };
                    continue;
                }
                if (cur is { } done)
                    row.Add(done);
                cur = new Cell(t.X, t.X + (digit ? 12 : 9) * v.Length, t.Y, v, t.Colour, digit);
            }
            if (cur is { } last)
                row.Add(last);
            rows.Add(row);
        }
        return rows;
    }

    /// <summary>A block of rows the game draws as one panel, with its columns.</summary>
    private sealed class ShopSection
    {
        public readonly List<List<Cell>> Rows = new();
        public float GameY;
        public int Columns;
        public float[] Width = Array.Empty<float>();
        public bool[] Right = Array.Empty<bool>();
        public bool Icons;
        public float W, H;
        public Vector2 At;

        public int Col(Cell c, List<float> keys) => Math.Max(0, keys.FindLastIndex(k => (c.Number ? c.End : c.X) >= k - 12));
    }

    /// <summary>For Mod Tools' session recorder: what the shop window did this frame and why not (a string set per frame).</summary>
    private string _shopWhy = "", _choiceWhy = "";

    private void DrawShop()
    {
        _shopConfirm = false;
        _shopWhy = "";
        if (!ReplaceShops || !_screens.CanCapture || !(_screens.ShopHooked || _screens.TalkHooked))
        {
            _shopWhy = !ReplaceShops ? "off" : !_screens.CanCapture ? "can't capture" : "not hooked";
            return;
        }
        // In the game's frames: 8 (about 130 ms) rides out a stall of ours, so the game's own window doesn't flash.
        _screens.CaptureShopFor(8);
        var now = _ctx.Game.Time;
        var sc = _screens.ShopCaptures;
        var tc = _screens.TalkCaptures;
        if (sc != _shopSeen)
        {
            _shopSeen = sc;
            _shopAt = now;
        }
        if (tc != _talkSeen)
        {
            _talkSeen = tc;
            _talkAt = now;
        }
        var shop = now - _shopAt < 0.2;
        var talk = now - _talkAt < 0.2;
        // An OK / Cancel the shop asked (a purchase): the game switches to a screen of its own (it may keep its shop
        // routine running, drawing nothing). For the whole confirm the window stays as it was just before, from a
        // snapshot of its texts and cursor, dimmed and not clickable, with the question over it on its tab and the OK /
        // Cancel opening out of that tab (Plugin.Choices, Plugin.ShopConfirm).
        var frozen = _shopSnap.Count > 0 && now - _confirmSeenAt < 0.25 && _confirmStartAt - _shopSnapAt < 1.0;
        _shopConfirm = frozen;
        // A moment with no shop texts (the game between its screens) keeps the last ones, so the window doesn't blink.
        // Not when the command list is back (Escape to it): the command window takes over at once.
        var bridging = !frozen && _shopSnap.Count > 0 && now - _shopSnapAt < ShopBridge
            && !(_config.ShopCommandTabs && now - _choiceAt < BoxLive && _cmdSeen.Count > 0
                 && _choicesHeld.Select(c => c.Value.Trim()).SequenceEqual(_cmdSeen));
        if (!shop && !talk && !frozen && !bridging)
        {
            _shopWhy = "idle (no shop or talk captures lately)";
            return;
        }
        var fromSnap = frozen;
        if (!frozen)
        {
            if (shop || talk)
            {
                _screens.ReadCaptured(_shopTexts);
                // Storage's extra items start with the game's Δ (Shift-JIS), "??" when read as UTF-8.
                ShiftJisMarks.DecodeAll(_shopTexts);
            }
            else
                _shopTexts.Clear();
            if (_shopTexts.Count > 0)
            {
                // The talk prompt isn't kept (it isn't the shop window, and nothing bridges to it).
                if (shop)
                {
                    _shopSnap.Clear();
                    _shopSnap.AddRange(_shopTexts);
                    _shopSnapAt = now;
                }
            }
            else if (bridging)
                fromSnap = true;
            else
            {
                _shopWhy = $"no texts read ({(shop ? "shop" : "talk")} captures counting)";
                return;
            }
        }
        if (fromSnap)
        {
            _shopTexts.Clear();
            _shopTexts.AddRange(_shopSnap);
        }
        if (_shopTexts.Count == 0)
        {
            _shopWhy = "snapshot empty";
            return;
        }
        if (EditorMove(ShopMove) is { Hidden: true })
        {
            _shopWhy = "hidden in the HUD Layout Editor";
            return;
        }

        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
        {
            _shopWhy = "no HUD area";
            return;
        }
        Vector2 At(float x, float y) => HudSpace.ToScreen(area, x * ShopUnit, y * ShopUnit, HudSpace.Side.Centre);

        var rows = ShopRows(_shopTexts);
        if (rows.Count == 0)
        {
            _shopWhy = "texts but no rows";
            return;
        }
        _shopWhy = $"drawing ({(talk && !shop && !frozen ? "talk prompt" : shop ? "shop" : frozen ? "confirm" : "bridge")})";
        var gameMin = new Vector2(rows.SelectMany(r => r).Min(c => c.X), rows[0][0].Y);

        // The title: the top row when it is one text on the left ("30/40 - Buy", the shop's name on the talk box).
        var title = "SHOP";
        if (rows[0].Count == 1 && !rows[0][0].Number && rows[0][0].X < ShopRightX)
        {
            title = rows[0][0].Value.ToUpperInvariant();
            rows.RemoveAt(0);
        }
        // The talk prompt (the shop's name and "[key icon] : Talk", up while you stand at the counter): the first step of
        // the shop window, its command column with only Talk and the key that talks (Plugin.ShopCommands).
        if (talk && !shop && !frozen)
        {
            // A frame without the name's row (the talk box coming back) keeps the name the counter had.
            if (title != "SHOP" || _shopName.Length == 0)
                _shopName = title;
            // Not over the game's Options window (F1), as the gate's prompt.
            if (OptionsUp)
                return;
            if (PlusShop)
                PlusPrompt(At(gameMin.X, gameMin.Y));
            else
                DrawTalkPrompt(At(gameMin.X, gameMin.Y));
            return;
        }
        var talkOnly = false;
        ShopSymbols(rows);

        // The game's two columns of panels, each in sections where its rows are more than a row and a half apart.
        List<ShopSection> Sections(Func<Cell, bool> side)
        {
            var list = new List<ShopSection>();
            foreach (var r in rows)
            {
                var part = r.Where(side).ToList();
                if (part.Count == 0)
                    continue;
                if (list.Count == 0 || part[0].Y - list[^1].Rows[^1][0].Y > 30)
                    list.Add(new ShopSection { GameY = part[0].Y });
                list[^1].Rows.Add(part);
            }
            return list;
        }
        var left = Sections(c => c.X < ShopRightX);
        var right = Sections(c => c.X >= ShopRightX);

        // Sized as the game's own shop (and the Talk / Buy / Sell list): its text size in the game's units, so it grows
        // with the screen; the rest of the window (header, edges, gaps) follows the text.
        Look("shop");
        var unit = area.Size.Y / (HudSpace.Height / ShopUnit);
        var grow = LookScale("shop") * (EditorMove(ShopMove) is { } mv0 ? mv0.Scale : 1f);
        var body = Math.Clamp(_config.ShopTextSize * unit * grow, 8f, 120f);
        var s = body / 14f;
        var fs = body * _tk;
        var rowH = fs * 1.5f;
        var gap = fs * 1.6f;
        var inner = 14f * s;
        var secGap = Pad * s * 1.6f;
        var iconW = fs * MenuIcons.CellW / MenuIcons.CellH + 4 * s;
        SuiteText.PushFont(Font.Body, fs);
        _shopWidth.Clear();
        float Width(string t)
        {
            if (!_shopWidth.TryGetValue(t, out var w))
                _shopWidth[t] = w = IsSymbol(t) ? SymbolTextW(t, fs, s) : SuiteText.Calc(t).X;
            return w;
        }

        // Columns: texts start together (numbers end together, the game right-aligns them), 24 units apart or more.
        void Measure(ShopSection sec)
        {
            var keys = new List<float>();
            foreach (var k in sec.Rows.SelectMany(r => r).Select(c => c.Number ? c.End : c.X).OrderBy(k => k))
                if (keys.Count == 0 || k - keys[^1] > 24)
                    keys.Add(k);
            // Columns in order of where their texts start (a number column is keyed by its end).
            sec.Columns = Math.Max(1, keys.Count);
            sec.Width = new float[sec.Columns];
            var numbers = new int[sec.Columns];
            var all = new int[sec.Columns];
            foreach (var r in sec.Rows)
                foreach (var c in r)
                {
                    var i = sec.Col(c, keys);
                    // A one-text row over a table (its tab: "Equipment", "Items") spans it, it doesn't widen a column.
                    if (r.Count == 1 && sec.Rows.Any(o => o.Count > 1))
                        continue;
                    sec.Width[i] = Math.Max(sec.Width[i], Width(c.Value));
                    all[i]++;
                    if (c.Number)
                        numbers[i]++;
                }
            sec.Right = Enumerable.Range(0, sec.Columns).Select(i => all[i] > 0 && numbers[i] * 2 >= all[i]).ToArray();
            sec.Icons = sec.Rows.Any(r => r.Count > 0 && !r[0].Number && _catalog?.CategoryOf(r[0].Value) >= 0);
            sec.W = (sec.Icons ? iconW : 0) + sec.Width.Sum() + gap * (sec.Columns - 1);
            foreach (var r in sec.Rows.Where(r => r.Count == 1))
                sec.W = Math.Max(sec.W, Width(r[0].Value) + 8 * s);
            sec.H = sec.Rows.Count * rowH;
            sec.Rows.ForEach(r => r.Sort((a, b) => sec.Col(a, keys).CompareTo(sec.Col(b, keys))));
            _sectionKeys[sec] = keys;
        }
        _sectionKeys.Clear();
        left.ForEach(Measure);
        right.ForEach(Measure);
        foreach (var c in rows.SelectMany(r => r))
            Width(c.Value);
        var titleW = SuiteText.Measure(title, Font.Display, ShopTitle * s * _tk).X + title.Length * 2f * s + 60 * s;
        SuiteText.PopFont();

        // Stacked down each side; a right-hand panel stays beside the row the game puts it by (its price beside the
        // entry the cursor is on) when there is room.
        var headH = ShopHeadH * s;
        var top = headH + inner;
        float Stack(List<ShopSection> list, float x, float firstGameY)
        {
            var y = top;
            foreach (var sec in list)
            {
                var want = top + (sec.GameY - firstGameY) / 20f * rowH;
                y = Math.Max(y, want);
                sec.At = new Vector2(x, y);
                y += sec.H + secGap;
            }
            return list.Count > 0 ? y - secGap : top;
        }
        var leftW = left.Count > 0 ? left.Max(x => x.W) : 0;
        var firstY = left.Count > 0 ? left[0].GameY : right.Count > 0 ? right[0].GameY : 0;
        var leftBottom = Stack(left, inner, firstY);
        var rightX = inner + leftW + (leftW > 0 ? gap * 1.5f : 0);
        // The right column from the top (the price with the count and what you have, side by side), leaving room below
        // for the question an OK / Cancel asks (Plugin.ShopConfirm).
        var rightBottom = Stack(right, rightX, right.Count > 0 ? right[0].GameY : firstY);
        var rightW = right.Count > 0 ? right.Max(x => x.W) : 0;
        // The command picked to get here (Talk / Buy / Sell, Deposit / Withdraw): the window's first column, on its
        // left, the picked one lit (Plugin.ShopCommands).
        var cmdW = CommandColumn(now, fs, inner);
        var size = new Vector2(Math.Max(rightX + rightW + inner - (right.Count == 0 ? rightX - inner - leftW : 0), titleW - cmdW),
            Math.Max(leftBottom, rightBottom) + inner);
        if (talkOnly)
            size.X = Math.Max(titleW - cmdW, inner * 0.5f);
        if (cmdW > 0)
            size.Y = Math.Max(size.Y, headH + 10 * s + _cmdShown.Count * rowH + inner);

        // No right column, but the game's description box is up (an item's help while browsing), or the NPC's words
        // (Talk): a column pops out of the window's right side for it (its text slot, Plugin.TextSlot), and folds back
        // when the box closes.
        var descWant = _config.ShopTextSlot && ReplaceHelpBox && right.Count == 0 && !frozen
            && (talkOnly ? now - _dialogAt < PageGap || now - _helpAt < BoxLive : left.Count > 0 && now - _helpAt < BoxLive);
        var descDt = (float)Math.Clamp(now - _descAt, 0, 0.1);
        _descAt = now;
        _descOpen = Math.Clamp(_descOpen + (descWant ? 1 : -1) * descDt / 0.15f, 0f, 1f);
        var descX = talkOnly ? inner * 0.5f : size.X - inner * 0.5f;
        var descW = talkOnly ? body * 20f : Math.Max(leftW, body * 13f);
        var descBottom = talkOnly ? Math.Max(size.Y, headH + inner * 1.5f + rowH * 5) : size.Y;
        if (_descOpen > 0)
        {
            var e = 1 - (1 - _descOpen) * (1 - _descOpen);
            if (talkOnly)
            {
                size.X = Math.Max(size.X, (descX + descW + inner * 0.5f) * e);
                size.Y = Math.Max(size.Y, size.Y + (descBottom - size.Y) * e);
            }
            else
                size.X += (descW + inner * 0.5f) * e;
        }

        // Where the game draws its shop (its first text, less our header), on screen; moved by the HUD editor.
        var disp = Ui.DisplaySize;
        var stock = At(gameMin.X, gameMin.Y) - new Vector2(inner + (left.Any(x => x.Icons) ? iconW : 0), headH);
        stock = Vector2.Clamp(stock, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - size));
        AppDomain.CurrentDomain.SetData(ShopSelfPlaced, new[] { stock.X, stock.Y, size.X, size.Y });
        var pos = stock;
        if (EditorMove(ShopMove) is { } mv)
            pos += new Vector2(mv.X, mv.Y);

        // With the command column: the window opens where the command list was, growing to the right (else the rest
        // stays where the game put it, the column on its left).
        if (cmdW > 0 && _cmdAnchor is { } anchor)
            pos = Vector2.Clamp(anchor + ChoiceOffset + new Vector2(cmdW, 0), new Vector2(cmdW, 0), Vector2.Max(new Vector2(cmdW, 0), disp - size));
        pos.X = Math.Max(pos.X, cmdW);
        var wpos = pos - new Vector2(cmdW, 0);

        // The entry the game's cursor is on (Buy / Sell lists, storage): its item's name among the texts.
        string? cursorName = null;
        long cursor = -1, count = 0;
        nint list = 0;
        int cursorCat = -1, cursorId = -1;
        if (fromSnap)
            (cursorName, cursorCat, cursorId) = _shopSnapCursor;
        else
        {
            if (shop && _screens.ReadShop(out cursor, out count, out list) && cursor >= 0 && cursor < count
                && _screens.ReadShopItem(list, cursor, out cursorCat, out cursorId))
                cursorName = _catalog?.FindItem(cursorCat, cursorId);
            _shopSnapCursor = (cursorName, cursorCat, cursorId);
        }
        // Windows+ draws the shops: what is read goes to it (Plugin.Plus), nothing is drawn here.
        if (PlusShop)
        {
            PlusList(title, left, right, cursorName, cursor, count, stock, size, frozen);
            return;
        }

        var pal = Scheme;
        var a = _config.Opacity;
        var max = pos + size;
        // An OK / Cancel asked from the shop pops out of this window's bottom-right corner (Plugin.Choices), with its
        // question in the right column, under what is there.
        // What is on screen: easing toward the full window (Plugin.Expand), so it grows out of the command window.
        var (fMin, fMax) = ExpandFrame(wpos, max, headH);
        (_shopBox, _shopBoxAt) = ((fMin, fMax), now);
        (_shopBody, _shopS) = (body, s);
        _shopQuestionArea = right.Count > 0
            ? (pos + new Vector2(rightX - 6 * s, rightBottom + secGap * 0.6f), pos + size - new Vector2(inner * 0.5f, inner * 0.5f))
            : null;
        // The popped-out column at its full size (the window, still growing, clips it, so it slides out).
        (Vector2, Vector2)? descArea = _descOpen > 0
            ? (pos + new Vector2(descX, headH + inner * 0.5f), pos + new Vector2(descX + descW, (talkOnly ? descBottom : size.Y) - inner * 0.5f))
            : null;
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(fMin, Cond.Always);
        Ui.SetNextWindowSize(Vector2.Max(fMax - fMin, Vector2.One), Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        int hoverIndex = -1;
        string? hoverName = null;
        var disabled = false;
        try
        {
            if (Ui.Begin(ShopWindow, flags | UiSuite.ModuleContext.Pass(ShopWindow)))
            {
                RegisterWindow(ShopPanel);
                if (_popParent == 2)
                {
                    Ui.BeginDisabled();
                    disabled = true;
                }
                _vhScreen ??= "Shop";
                ChaosGate.Draw.RectFilled(fMin, fMax, pal.Plate with { W = _config.ShopCover ? 1f : pal.PlateAlpha * a }, BasicStyle.T.Rounding * s);
                DrawEdge(fMin, fMax, s, pal, a);
                var hMax = new Vector2(fMax.X, pos.Y + headH);
                BasicStyle.HeaderBand(fMin + new Vector2(3, 3) * s, hMax - new Vector2(3, 0), pal, a);
                HeaderTitle(fMin, fMax, s, pal, a, title, 44 * s, 0x6A1, ShopTitle, ShopHeadH);
                ChaosGate.Draw.Line(new Vector2(fMin.X + 8 * s, hMax.Y), new Vector2(fMax.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);
                if (cmdW > 0)
                    DrawCommandColumn(wpos, new Vector2(pos.X, max.Y), hMax.Y, fs, rowH, s, pal, a,
                        click: frozen ? null : SwitchCommand, panel: ShopPanel);
                if (left.Count > 0 && right.Count > 0)
                {
                    var vx = pos.X + rightX - gap * 0.75f;
                    ChaosGate.Draw.Line(new Vector2(vx, hMax.Y + 8 * s), new Vector2(vx, max.Y - 8 * s), pal.Line with { W = 0.6f * a }, 1f * s);
                }

                // The list the cursor is in: the section with the cursor's item; its rows are the game's entries in view.
                var listSec = cursorName == null ? null
                    : left.Concat(right).FirstOrDefault(x => x.Rows.Any(r => r.Count > 0 && r[0].Value == cursorName));
                var cursorRow = listSec?.Rows.FindIndex(r => r.Count > 0 && r[0].Value == cursorName) ?? -1;

                // The list's scroll bar: where the game's view is in all of its entries (the view follows the game's
                // cursor, so a bar only), at the list's right when there is room.
                if (listSec != null && cursorRow >= 0)
                {
                    var lo = pos + listSec.At;
                    var tabbed = listSec.Rows.Any(r => r.Count > 1);
                    var first = listSec.Rows.FindIndex(r => !(tabbed && r.Count == 1));
                    var shown = listSec.Rows.Count(r => !(tabbed && r.Count == 1));
                    var bx = lo.X + listSec.W + 11 * s;
                    if (first >= 0 && (int)count > shown && bx < fMax.X - 5 * s)
                        BasicStyle.ScrollBar(bx, lo.Y + first * rowH, lo.Y + listSec.Rows.Count * rowH,
                            Math.Max(0, (int)cursor - cursorRow + first), shown, (int)count, s, pal, a, arrows: false);
                }

                foreach (var sec in left.Concat(right))
                {
                    var o = pos + sec.At;
                    var keys = _sectionKeys[sec];
                    // Sections under the first on a side are set apart by a line (the game's separate panels).
                    if (sec != left.FirstOrDefault() && sec != right.FirstOrDefault())
                        ChaosGate.Draw.Line(new Vector2(o.X, o.Y - secGap * 0.5f), new Vector2(o.X + sec.W, o.Y - secGap * 0.5f),
                            pal.Line with { W = 0.5f * a }, 1f * s);
                    var table = sec.Rows.Any(r => r.Count > 1);
                    for (var ri = 0; ri < sec.Rows.Count; ri++)
                    {
                        var r = sec.Rows[ri];
                        var y = o.Y + ri * rowH;
                        var r0 = new Vector2(o.X - 6 * s, y);
                        var r1 = new Vector2(o.X + sec.W + 6 * s, y + rowH);
                        // A one-text row over a table: its tab ("Equipment", "Items").
                        if (table && r.Count == 1)
                        {
                            ChaosGate.Draw.Gradient(r0, r1 - new Vector2(0, rowH * 0.1f), pal.Tab with { W = 0.9f * a }, pal.Tab with { W = 0.1f * a },
                                pal.Tab with { W = 0.1f * a }, pal.Tab with { W = 0.9f * a });
                            SuiteText.Text(new Vector2(o.X, y + (rowH - fs) * 0.4f), pal.TrimBright, r[0].Value, Font.Body, fs);
                            continue;
                        }
                        if (sec == listSec && cursorRow >= 0)
                        {
                            var index = (int)cursor + (ri - cursorRow);
                            Ui.CursorScreenPos = r0;
                            Ui.PushId("shoprow" + ri);
                            Ui.Dummy(r1 - r0);
                            var hovered = Ui.IsItemHovered();
                            var clicked = Ui.IsItemClicked();
                            Ui.PopId();
                            if (index >= 0 && index < count)
                            {
                                Clickable("Row" + ri, r[0].Value, r0, r1, ShopPanel, clicked, () => PickShopRow(index));
                                if (hovered)
                                {
                                    hoverIndex = index;
                                    hoverName = r[0].Value;
                                    if (ri != cursorRow)
                                        BasicStyle.HoverRow(r0, r1, s, pal, a, rounding: 3f);
                                }
                            }
                            if (ri == cursorRow)
                            {
                                BasicStyle.LitRow(r0, r1, s, pal, a, diamond: false, rim: false);
                                ChaosGate.Draw.Rect(r0, r1, pal.TrimBright with { W = a }, 3f * s, 1.5f * s);
                            }
                        }
                        var x = o.X;
                        var ty = y + (rowH - fs) * 0.4f;
                        if (sec.Icons)
                        {
                            if (r.Count > 0 && !r[0].Number && _catalog?.CategoryOf(r[0].Value) is >= 0 and var cat && cat < CategoryIcon.Length
                                && _icons.Texture is { } tex)
                            {
                                var (uv0, uv1) = _icons.Uv(CategoryIcon[cat].Row, CategoryIcon[cat].Col);
                                var i0 = new Vector2(x, ty);
                                ChaosGate.Draw.Image(tex, i0, i0 + new Vector2(iconW - 4 * s, fs), uv0, uv1, new Vector4(1, 1, 1, a));
                            }
                            x += iconW;
                        }
                        var lit = sec == listSec && ri == cursorRow;
                        foreach (var c in r)
                        {
                            var i = sec.Col(c, keys);
                            var cx = x + sec.Width.Take(i).Sum() + gap * i;
                            if (sec.Right[i])
                                cx += sec.Width[i] - (_shopWidth.TryGetValue(c.Value, out var cw) ? cw : 0);
                            var col = lit ? pal.TrimBright : ShopColour(c.Colour, pal);
                            ShopCellText(new Vector2(cx, ty), col, c.Value, fs, s);
                        }
                    }
                }
                // An OK / Cancel opened out of this window's tab: it dims until an option is picked.
                if (disabled)
                {
                    Ui.EndDisabled();
                    disabled = false;
                }

                DrawWindowFrame();
            }
        }
        finally
        {
            if (disabled)
                Ui.EndDisabled();
            Ui.End();
            Ui.PopStyleVar(2);
        }
        // Under an OK / Cancel: dimmed, with the question in its text slot, on top of everything (Plugin.ShopConfirm).
        // Else the right column, when it's up, takes the help box's text ("How many will you buy?"; Plugin.TextSlot).
        if (frozen)
            DrawShopQuestion(fMin, fMax, s, body);
        else if (_config.ShopTextSlot && _shopQuestionArea is { } slot
                 && slot.Max.Y - slot.Min.Y >= body * 2.5f && slot.Max.X - slot.Min.X >= body * 5)
            OfferTextSlot("Shop", ShopWindow, slot.Min, slot.Max, body, s);
        else if (descArea is { } desc && descWant)
            OfferTextSlot("Shop", ShopWindow, desc.Item1, desc.Item2, body, s, dialogs: talkOnly, pages: talkOnly,
                advance: talkOnly ? () => Press(_config.ConfirmKey) : null, panel: ShopPanel);

        // The help of the entry under the mouse (else the cursor's) while the mouse is on the window.
        if (_config.HelpTooltips && _popParent != 2 && Ui.MousePos is var m && m.X >= pos.X && m.Y >= pos.Y && m.X <= max.X && m.Y <= max.Y)
        {
            int hc = cursorCat, hi = cursorId;
            var name = cursorName;
            if (hoverIndex >= 0 && _screens.ReadShopItem(list, hoverIndex, out var c2, out var i2))
            {
                (hc, hi) = (c2, i2);
                name = _catalog?.FindItem(c2, i2) ?? hoverName;
            }
            if (name != null && _catalog?.ItemDescription(hc, hi) is { Length: > 0 } help)
                HelpTip(name, help, pal);
        }
    }

    private readonly Dictionary<ShopSection, List<float>> _sectionKeys = new();
    private readonly Dictionary<string, float> _shopWidth = new();
    private (Vector2 Min, Vector2 Max) _shopBox;
    private double _shopBoxAt = -10;
    private (Vector2 Min, Vector2 Max) _helpBoxRect;
    /// <summary>The shop's texts the last time the game drew it, kept for an OK / Cancel it asks (see DrawShop).</summary>
    private readonly List<ScreenHook.Text> _shopSnap = new();
    private double _shopSnapAt = -10;
    /// <summary>Where the question of an OK / Cancel goes: the shop window's right column under its panels.</summary>
    private (Vector2 Min, Vector2 Max)? _shopQuestionArea;
    /// <summary>The description column popped out of the shop window: how far open (0..1), and its last frame.</summary>
    private float _descOpen;
    private double _descAt = -10;
    /// <summary>Seconds the shop window keeps its last texts while the game draws none (between its screens).</summary>
    private const double ShopBridge = 0.3;
    private (string? Name, int Cat, int Id) _shopSnapCursor;
    /// <summary>This frame the shop window is the snapshot under an OK / Cancel it asked.</summary>
    private bool _shopConfirm;
    private double _helpBoxAt = -10;

    /// <summary>A click on a shop entry: the game's cursor is walked there with its up / down keys (the list scrolls as
    /// the game's own does), then confirm is pressed once the mouse is up (the menu's own click rules).</summary>
    private void PickShopRow(int index)
    {
        if (_step != Step.None || !ShopLive)
            return;
        int Current() => _screens.ReadShop(out var c, out _, out _) ? (int)c : -1;
        if (Current() != index)
        {
            StartWalk(new Walk(Current, () => ShopLive, d => d > 0 ? VkDown : VkUp, index,
                _config.ClickMode == 1 ? null : () => PickShopRow(index)), _ctx.Game.Time);
            return;
        }
        _wantCursor = index;
        _confirmAfterMouseUp = true;
        _cursorReady = () => ShopLive && Current() == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }

    /// <summary>The shop's colours are the PS2's (0x80 is full): its grey-white texts take the menu's text colour, its
    /// coloured ones (prices you can't pay, warnings) their own colour at full strength. The alpha byte is its fade-in,
    /// left out.</summary>
    private static Vector4 ShopColour(uint rgba, MenuColors.Palette pal)
    {
        float C(int shift) => Math.Min(1f, ((rgba >> shift) & 0xFF) / 128f);
        float r = C(0), g = C(8), b = C(16);
        var hi = Math.Max(r, Math.Max(g, b));
        var lo = Math.Min(r, Math.Min(g, b));
        if (hi - lo < 0.12f)
            return hi > 0.6f ? pal.Text : pal.TextDim;
        return new Vector4(r, g, b, 1f);
    }
}
