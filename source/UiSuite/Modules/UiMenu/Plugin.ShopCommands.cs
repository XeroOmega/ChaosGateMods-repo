using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>
/// The shop's command list (Talk / Buy / Sell, Deposit / Withdraw) as the shop window's first column. While the game
/// shows the list on its own, it is drawn as that window with only its first column (the header with the shop's name,
/// the commands as tabs, the cursor's lit), sized to its text, where the game puts the list (Plugin.Choices). When the
/// shop window opens right after, it opens there, the column on its left with the picked command lit, the list, price
/// and description (or for Talk, the NPC's words) growing out to its right. It goes when the shop window closes.
/// </summary>
internal sealed partial class Plugin
{
    private readonly List<string> _cmdSeen = new(), _cmdShown = new();
    private int _cmdSeenPick = -1, _cmdPick = -1;
    private double _cmdSeenAt = -10, _shopDrawnAt = -10, _cmdTakenAt = -10, _cmdBoxAt = -10;
    /// <summary>The shop's name (from its talk box; "SHOP" until known), the command window's top left when last drawn,
    /// and where the shop window opens with the column (that place, when the list was up just before).</summary>
    private string _shopName = "SHOP";
    private Vector2 _cmdBoxMin;
    private Vector2? _cmdAnchor;

    /// <summary>From DrawChoices: a command list on its own (not an OK / Cancel, no shop window up), its cursor.</summary>
    private void SeeCommands(List<ScreenHook.Text> rows, int cursor)
    {
        if (rows.Count < 2 || cursor < 0 || cursor >= rows.Count)
            return;
        _cmdSeen.Clear();
        _cmdSeen.AddRange(rows.Select(r => r.Value.Trim()));
        _cmdSeenPick = cursor;
        _cmdSeenAt = _ctx.Game.Time;
    }

    /// <summary>From DrawShop: the column's width this frame (0 without one). A shop window opening within a moment of a
    /// command list takes that list and its pick for as long as it stays up.</summary>
    private float CommandColumn(double now, float fs, float inner)
    {
        // A new shop window, or the command list was back since (Escape, then another command).
        if (now - _shopDrawnAt > 0.5 || _cmdSeenAt > _cmdTakenAt)
        {
            _cmdTakenAt = now;
            _cmdShown.Clear();
            _cmdPick = -1;
            _cmdAnchor = null;
            if (_config.ShopCommandTabs && now - _cmdSeenAt < 1.5)
            {
                _cmdShown.AddRange(_cmdSeen);
                _cmdPick = _cmdSeenPick;
                if (now - _cmdBoxAt < 1.5)
                    _cmdAnchor = _cmdBoxMin;
            }
        }
        _shopDrawnAt = now;
        if (_cmdShown.Count == 0)
            return 0;
        return _cmdShown.Max(c => SuiteText.Measure(c, Font.Body, fs).X) + inner * 2.2f;
    }

    /// <summary>The column: from <paramref name="min"/> to the content's left edge, under the header.</summary>
    private void DrawCommandColumn(Vector2 min, Vector2 max, float top, float fs, float rowH, float s, MenuColors.Palette pal, float a,
        bool divider = true, string? key = null, Action<int>? click = null, string panel = "")
    {
        var x0 = min.X + 6 * s;
        var x1 = max.X - 4 * s;
        var y = top + 10 * s;
        for (var i = 0; i < _cmdShown.Count; i++)
        {
            var h0 = new Vector2(x0, y);
            var h1 = new Vector2(x1, y + rowH);
            var picked = i == _cmdPick;
            // On the shop window: a click on another command goes there (Back, then that command; SwitchCommand).
            if (click != null)
            {
                Ui.CursorScreenPos = h0;
                Ui.PushId("cmdtab" + i);
                Ui.Dummy(h1 - h0);
                var hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                var idx = i;
                if (!picked)
                    Clickable("Command" + i, _cmdShown[i], h0, h1, panel, clicked, () => click(idx));
                if (hovered && !picked)
                    BasicStyle.HoverRow(h0, h1, s, pal, a, rounding: 3f);
            }
            if (picked)
            {
                // The open tab: lit, its right side open into the window's contents.
                BasicStyle.LitRow(h0, h1 + new Vector2(4 * s, 0), s, pal, a, diamond: false);
                ChaosGate.Draw.Line(h0, new Vector2(h1.X + 4 * s, h0.Y), pal.TrimBright with { W = a }, 1.5f * s);
                ChaosGate.Draw.Line(new Vector2(h0.X, h1.Y), h1 + new Vector2(4 * s, 0), pal.TrimBright with { W = a }, 1.5f * s);
                ChaosGate.Draw.Line(h0, new Vector2(h0.X, h1.Y), pal.TrimBright with { W = a }, 1.5f * s);
            }
            var col = picked ? pal.TrimBright : pal.Text with { W = 0.55f };
            var tx = x0 + 8 * s;
            // The key that does it (the talk prompt), as a key cap before the text.
            if (key != null && i == 0)
            {
                var kw = KeyCapW(fs, s) - 6 * s;
                var k0 = new Vector2(tx, y + rowH * 0.16f);
                var k1 = new Vector2(tx + kw, y + rowH * 0.84f);
                ChaosGate.Draw.RectFilled(k0, k1, pal.Tab with { W = a }, 4f * s);
                ChaosGate.Draw.Rect(k0, k1, pal.TrimBright with { W = a }, 4f * s, 1.2f * s);
                var kfs = fs * 0.7f;
                var kt = Fit(key, kw - 4 * s);
                var ktw = SuiteText.Measure(kt, Font.Body, kfs).X;
                SuiteText.Text(new Vector2((k0.X + k1.X - ktw) * 0.5f, y + (rowH - kfs) * 0.5f), pal.TrimBright with { W = a }, kt, Font.Body, kfs);
                tx += kw + 6 * s;
            }
            SuiteText.Text(new Vector2(tx, y + (rowH - fs) * 0.5f), col with { W = col.W * a }, _cmdShown[i], Font.Body, fs);
            y += rowH;
        }
        if (!divider)
            return;
        // The line between the column and the contents, broken at the open tab.
        var lx = max.X;
        var tabTop = top + 10 * s + Math.Max(0, _cmdPick) * rowH;
        if (_cmdPick >= 0)
        {
            ChaosGate.Draw.Line(new Vector2(lx, top + 8 * s), new Vector2(lx, tabTop), pal.Line with { W = 0.6f * a }, 1f * s);
            ChaosGate.Draw.Line(new Vector2(lx, tabTop + rowH), new Vector2(lx, max.Y - 8 * s), pal.Line with { W = 0.6f * a }, 1f * s);
        }
        else
            ChaosGate.Draw.Line(new Vector2(lx, top + 8 * s), new Vector2(lx, max.Y - 8 * s), pal.Line with { W = 0.6f * a }, 1f * s);
    }

    private const string CmdSlot = "Shop commands";
    private float _cmdTextOpen;
    private double _cmdTextAt = -10;
    private bool _menuTalk;
    private double _promptAt = -10;
    private static readonly string[] DefaultCommands = { "Talk", "Buy", "Sell" };

    /// <summary>The command window's sizes, the same for the talk prompt and the command list (so one turns into the
    /// other without changing shape): the shop's text size, and the column's width (the widest command, or Talk with
    /// its key).</summary>
    private (float Body, float S, float Fs, float RowH, float Inner, float HeadH, float W) CommandSizes()
    {
        var area = HudSpace.Area(_ctx.Game);
        var unit = area.Size.Y > 0 ? area.Size.Y / (HudSpace.Height / ShopUnit) : 1f;
        var grow = LookScale("shop") * (EditorMove(ShopMove) is { } mv0 ? mv0.Scale : 1f);
        var body = Math.Clamp(_config.ShopTextSize * unit * grow, 8f, 120f);
        var s = body / 14f;
        var fs = body * _tk;
        var inner = 14f * s;
        var texts = _cmdSeen.Count > 0 ? _cmdSeen : (IEnumerable<string>)DefaultCommands;
        var w = Math.Max(texts.Max(c => SuiteText.Measure(c, Font.Body, fs).X),
            KeyCapW(fs, s) + SuiteText.Measure("Talk", Font.Body, fs).X) + inner * 2.2f;
        var title = _shopName;
        var titleW = SuiteText.Measure(title, Font.Display, ShopTitle * s * _tk).X + title.Length * 2f * s + 60 * s;
        return (body, s, fs, fs * 1.5f, inner, ShopHeadH * s, Math.Max(w, titleW));
    }

    private static float KeyCapW(float fs, float s) => fs * 2.6f + 6 * s;

    /// <summary>Step one: the talk prompt the game shows at the counter ("[key icon] : Talk") as the command window
    /// with only Talk, the key that talks before it (the game's icon isn't drawn). Where the command list opens.</summary>
    private void DrawTalkPrompt(Vector2 gamePlace)
    {
        _promptAt = _ctx.Game.Time;
        var z = CommandSizes();
        var at = _cmdBoxAt > 0 ? _cmdBoxMin : gamePlace - new Vector2(z.Inner, z.HeadH);
        DrawCommandWindow(new[] { "Talk" }, 0, at, 1f, live: false, key: Plugin.KeyName(_config.TalkKey));
    }

    /// <summary>From DrawChoices when the list isn't up: Talk picked from it hides the list while the NPC talks; the
    /// window stays (Talk lit) for its words, until the talk ends.</summary>
    private void DrawMenuTalk()
    {
        var now = _ctx.Game.Time;
        // Hungry Grunty's Talk / Feed is up (drawn as this window by Plugin.Grunty): Talk is picked only once it goes.
        if (GruntyDrawing || MistralDrawing)
        {
            _menuTalk = false;
            return;
        }
        if (!(_config.ShopCommandTabs || PlusShop) || _cmdSeen.Count == 0 || _cmdSeenPick < 0 || now - _shopBoxAt < 0.3 || now - _promptAt < 0.3)
        {
            _menuTalk = false;
            return;
        }
        if (!_menuTalk && _cmdSeen[_cmdSeenPick].Equals("Talk", StringComparison.OrdinalIgnoreCase) && now - _cmdSeenAt < 0.6)
            _menuTalk = true;
        if (_menuTalk && now - _dialogAt > PageGap && now - _cmdSeenAt > PageGap)
            _menuTalk = false;
        if (_menuTalk && PlusShop)
            PlusCommands(_cmdSeen, _cmdSeenPick, _cmdBoxMin, live: false);
        else if (_menuTalk)
            DrawCommandWindow(_cmdSeen, _cmdSeenPick, _cmdBoxMin, 1f, live: false);
    }

    /// <summary>The command window: the shop window with only its first column (the commands as tabs, the cursor's lit;
    /// a click picks one with the game's keys when <paramref name="live"/>), and when the game's text box has words (the
    /// greeting, Talk) a text column growing out of its right side with them, every page (its text slot).</summary>
    private void DrawCommandWindow(IReadOnlyList<string> cmds, int cursor, Vector2 at, float fade, bool live, string? key = null,
        Action<int>? pick = null)
    {
        var z = CommandSizes();
        var (body, s, fs, rowH, inner, headH, w0) = z;
        var now = _ctx.Game.Time;
        var h0 = headH + 10 * s + Math.Max(cmds.Count, 1) * rowH + inner;
        // The text column: opens while the slot has words.
        var dt = (float)Math.Clamp(now - _cmdTextAt, 0, 0.1);
        _cmdTextAt = now;
        var want = _config.ShopTextSlot && ReplaceHelpBox && SlotHasText(CmdSlot);
        _cmdTextOpen = Math.Clamp(_cmdTextOpen + (want ? 1 : -1) * dt / 0.15f, 0f, 1f);
        var e = 1 - (1 - _cmdTextOpen) * (1 - _cmdTextOpen);
        var colX = w0 + inner * 0.25f;
        var colW = body * 20f;
        var hc = Math.Max(h0, headH + inner * 1.5f + rowH * 5);
        var size = new Vector2(w0 + (colW + inner * 0.75f) * e, h0 + (hc - h0) * e);
        var pos = Vector2.Clamp(at, Vector2.Zero, Vector2.Max(Vector2.Zero, Ui.DisplaySize - size));
        // _cmdBoxMin keeps its place before the HUD Layout Editor's move (it comes back here as `at`); the window, its
        // clicks and boxes are drawn moved (the shop and NPC windows opening out of it add the move too).
        if (live)
            (_cmdBoxMin, _cmdBoxAt) = (pos, now);
        AppDomain.CurrentDomain.SetData(ChoiceSelfPlaced, new[] { pos.X, pos.Y, size.X, size.Y });
        if (ChoiceHidden)
            return;
        pos += ChoiceOffset;
        var max = pos + size;
        // What is on screen: easing toward this (Plugin.Expand); the contents stay laid out at full size.
        var (fMin, fMax) = ExpandFrame(pos, max, headH);
        var pal = Scheme;
        var a = _config.Opacity * fade;
        if (_config.ShopTextSlot && ReplaceHelpBox)
            OfferTextSlot(CmdSlot, ChoiceWindow, pos + new Vector2(colX, headH + inner * 0.5f), pos + new Vector2(colX + colW, hc - inner * 0.5f),
                body, s, pages: true, inline: true,
                // While the NPC talks (Talk lit, not the list or the talk prompt): a click on its words is the next page.
                advance: !live && key == null ? () => Press(_config.ConfirmKey) : null, panel: ChoicePanel);

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(fMin, Cond.Always);
        Ui.SetNextWindowSize(Vector2.Max(fMax - fMin, Vector2.One), Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        try
        {
            if (!Ui.Begin(ChoiceWindow, flags | UiSuite.ModuleContext.Pass(ChoiceWindow)))
                return;
            RegisterWindow(ChoicePanel);
            _vhScreen ??= "Shop";
            ChaosGate.Draw.RectFilled(fMin, fMax, pal.Plate with { W = _config.ShopCover ? a : pal.PlateAlpha * a }, 6f * s);
            DrawEdge(fMin, fMax, s, pal, a);
            var hMax = new Vector2(fMax.X, fMin.Y + headH);
            BasicStyle.HeaderBand(fMin + new Vector2(3, 3) * s, hMax - new Vector2(3, 0), pal, a);
            HeaderTitle(fMin, fMax, s, pal, a, _shopName, 44 * s, 0x6A1, ShopTitle, ShopHeadH);
            ChaosGate.Draw.Line(new Vector2(fMin.X + 8 * s, hMax.Y), new Vector2(fMax.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);

            _cmdShown.Clear();
            _cmdShown.AddRange(cmds);
            _cmdPick = cursor;
            if (live)
            {
                // Each tab is a button: a click walks the game's cursor there and picks it.
                var y = hMax.Y + 10 * s;
                for (var i = 0; i < cmds.Count; i++)
                {
                    var b0 = new Vector2(pos.X + 6 * s, y);
                    var b1 = new Vector2(pos.X + w0 - 6 * s, y + rowH);
                    Ui.CursorScreenPos = b0;
                    Ui.PushId("cmd" + i);
                    Ui.Dummy(b1 - b0);
                    var hovered = Ui.IsItemHovered();
                    var clicked = Ui.IsItemClicked();
                    Ui.PopId();
                    var idx = i;
                    Clickable("Choice" + i, cmds[i], b0, b1, ChoicePanel, clicked, () => (pick ?? PickChoice)(idx));
                    if (hovered && i != cursor)
                        BasicStyle.HoverRow(b0, b1, s, pal, a, rounding: 3f);
                    y += rowH;
                }
            }
            DrawCommandColumn(pos, new Vector2(pos.X + w0 - 2 * s, max.Y), hMax.Y, fs, rowH, s, pal, a, divider: e > 0.01f, key: key);
            if (e > 0.01f)
                DrawSlotInline(CmdSlot);
            DrawWindowFrame();
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar(2);
        }
    }

    // ---- Switching command from the shop window's column -------------------------------------------------------------

    private int _cmdSwitchTo = -1, _cmdSwitchBacks;
    private double _cmdSwitchAt = -10, _cmdBackAt = -10;
    private readonly List<string> _cmdSwitchList = new();

    /// <summary>A click on another command in the shop window's column: Back to the command list, then that command,
    /// with the game's own keys (StepCommandSwitch).</summary>
    private void SwitchCommand(int index)
    {
        if (_step != Step.None || _walk != null || _cmdSwitchTo >= 0 || _popParent != 0 || index == _cmdPick)
            return;
        _cmdSwitchTo = index;
        _cmdSwitchList.Clear();
        _cmdSwitchList.AddRange(_cmdShown);
        _cmdSwitchAt = _cmdBackAt = _ctx.Game.Time;
        _cmdSwitchBacks = 1;
        Press(_config.BackKey);
    }

    /// <summary>Each frame, after the choices: once the same command list is up again, pick the command (the cursor
    /// walked there, then confirm); Back again if it isn't up a moment after (a screen inside the list), at most three
    /// times; given up after three seconds.</summary>
    private void StepCommandSwitch()
    {
        if (_cmdSwitchTo < 0 || _step != Step.None || _walk != null)
            return;
        var now = _ctx.Game.Time;
        if (now - _cmdSwitchAt > 3.0)
        {
            _cmdSwitchTo = -1;
            return;
        }
        var up = ChoicesLive && now - _confirmSeenAt > 0.3
            && _choicesHeld.Select(c => c.Value.Trim()).SequenceEqual(_cmdSwitchList);
        if (up)
        {
            var to = _cmdSwitchTo;
            _cmdSwitchTo = -1;
            PickChoice(to);
            return;
        }
        if (now - _cmdBackAt > 0.5 && _cmdSwitchBacks < 3 && now - _shopBoxAt < 0.3)
        {
            _cmdSwitchBacks++;
            _cmdBackAt = now;
            Press(_config.BackKey);
        }
    }
}
