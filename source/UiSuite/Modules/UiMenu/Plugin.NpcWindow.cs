using System.Numerics;
using ChaosGate;
using VirtualHitboxes;
using XeroMods;

namespace UiMenu;

/// <summary>
/// The NPC window template: one step of an NPC's own menu, drawn as the shop window is (Plugin.Shop), from plain data
/// (an <see cref="NpcPage"/>) so any NPC can use it. See docs/UiSuite/NpcWindows.md.
/// <para>Layout, as the shop: the header (the NPC's name, a Back key cap at its right); the command column on the left
/// (the command picked to get here lit; a click on another goes back and picks it); the list in the middle (name and
/// count columns, the game's cursor as a lit bar); the right column with the game's words about the list. A confirm
/// (Yes / No, OK / Cancel) pops up in the right column: its question over small buttons in the window's bottom right
/// corner, while the command column and the list dim and take no clicks.</para>
/// <para>Motion (all frame-time independent, critically damped springs, so nothing overshoots or jumps): the window's
/// frame eases from the step before (Plugin.Expand, shared with the shop's windows) and unrolls from its header when
/// opened fresh, fading in; the cursor bar slides between rows and the lit text follows it; the confirm rises into place
/// and the dim fades in and out with it; new words in the right column fade in; when the NPC's window goes and nothing
/// takes its place, it rolls back up into its header and fades out (the last page replayed, no clicks).</para>
/// <para>Virtual Hitboxes: every part is a box on the page's own screen (<see cref="NpcPage.Screen"/>), so keys can be
/// bound to each in the editor (Ctrl+F6): Command0.., Row0.. (rows in view), Confirm0.., Back.</para>
/// </summary>
internal sealed partial class Plugin
{
    /// <summary>One step of an NPC window, as data. Rows are the ones in view; Cursor indexes them (-1: none in view).</summary>
    internal sealed class NpcPage
    {
        public string Title = "", Screen = "";
        public readonly List<string> Commands = new();
        public int Command = -1;
        public readonly List<NpcRow> Rows = new();
        public int Cursor = -1;
        /// <summary>The right column: the game's words about the list.</summary>
        public readonly List<string> Side = new();
        /// <summary>A confirm over the page: its options (the game's order and cursor) and its question.</summary>
        public readonly List<string> Options = new();
        public int Option = -1;
        public readonly List<string> Question = new();
        public bool Confirm => Options.Count > 0;

        public void Clear()
        {
            Title = Screen = "";
            Commands.Clear();
            Rows.Clear();
            Side.Clear();
            Options.Clear();
            Question.Clear();
            Command = Cursor = Option = -1;
        }

        public void CopyFrom(NpcPage o)
        {
            if (ReferenceEquals(o, this))
                return;
            Clear();
            (Title, Screen, Command, Cursor, Option) = (o.Title, o.Screen, o.Command, o.Cursor, o.Option);
            Commands.AddRange(o.Commands);
            Rows.AddRange(o.Rows);
            Side.AddRange(o.Side);
            Options.AddRange(o.Options);
            Question.AddRange(o.Question);
        }
    }

    /// <summary>A list row: its name and count ("x23"; "" for none), the game's colour (dimmed ones it can't take), its
    /// index in the game's list, and whether a click may pick it.</summary>
    internal readonly record struct NpcRow(string Name, string Count, uint Colour, int Index, bool Enabled = true);

    /// <summary>What the page's parts do when clicked (null: not clickable). Row gets the row's game index, Command and
    /// Option their place in the page's lists.</summary>
    internal readonly record struct NpcActions(Action<int>? Row = null, Action<int>? Command = null, Action<int>? Option = null,
        Action? Back = null);

    // ---- Motion constants (seconds) ---------------------------------------------------------------------------------
    /// <summary>The cursor bar's slide, the confirm's rise, a new text's fade, the close (roll up and fade).</summary>
    private const float NpcBarTime = 0.06f, NpcConfirmTime = 0.07f, NpcTextFade = 0.14f;
    private static float NpcCloseTime => MathF.Max(1e-3f, BasicStyle.CloseTime);

    // The last page drawn (for the close) and the motion state.
    private readonly NpcPage _npcLast = new();
    private NpcActions _npcLastActs;
    private Vector2 _npcLastGame;
    private double _npcLastAt = -10, _npcSideAt = -10;
    private float _npcBar, _npcBarV, _npcConfirm, _npcConfirmV;
    private string _npcBarFor = "", _npcSideKey = "";
    private readonly List<string> _npcWrapped = new();

    /// <summary>Critically damped spring toward <paramref name="target"/> (no overshoot; <paramref name="time"/> is about
    /// the time to get most of the way); frame-time independent, keeps its speed across frames.</summary>
    internal static float Damp(float cur, float target, ref float vel, float time, float dt)
    {
        if (dt <= 0)
            return cur;
        var omega = 2f / Math.Max(time, 1e-3f);
        var x = omega * dt;
        var exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
        var change = cur - target;
        var temp = (vel + omega * change) * dt;
        vel = (vel - omega * temp) * exp;
        return target + (change + temp) * exp;
    }

    internal static Vector2 Damp(Vector2 cur, Vector2 target, ref Vector2 vel, float time, float dt)
    {
        float vx = vel.X, vy = vel.Y;
        var r = new Vector2(Damp(cur.X, target.X, ref vx, time, dt), Damp(cur.Y, target.Y, ref vy, time, dt));
        vel = new Vector2(vx, vy);
        return r;
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Draws <paramref name="p"/> where the game draws its list (<paramref name="game"/>, the first row's place on
    /// screen); with a command column it opens where the command window was (<paramref name="anchor"/>). Returns the
    /// window's rectangle on screen.</summary>
    /// <para><paramref name="place"/>, when given, places the window itself (its size in, its top-left out; not moved
    /// with the shop), and <paramref name="growFrom"/> is where it grows out of when it opens (another window's row).</para>
    private (Vector2 Min, Vector2 Max) DrawNpcPage(NpcPage p, Vector2 game, Vector2? anchor, NpcActions act,
        Func<Vector2, Vector2>? place = null, (Vector2 Min, Vector2 Max)? growFrom = null, string window = ShopWindow)
    {
        var now = _ctx.Game.Time;
        _npcPrevAt = _npcLastAt;
        _npcLast.CopyFrom(p);
        _npcLastActs = act;
        _npcLastGame = game;
        _npcLastAt = now;
        _npcLastAnchor = anchor;
        (_npcLastPlace, _npcLastGrow, _npcLastWindow) = (place, growFrom, window);
        return NpcPageFrame(p, game, anchor, act, 0f, place, growFrom, window);
    }

    private Vector2? _npcLastAnchor;
    private Func<Vector2, Vector2>? _npcLastPlace;
    private (Vector2 Min, Vector2 Max)? _npcLastGrow;
    private string _npcLastWindow = ShopWindow;
    private double _npcPrevAt = -10;

    /// <summary>End of the frame: the last page rolls back up and fades if its window went and no shop window took its
    /// place this frame.</summary>
    private void NpcLinger()
    {
        var now = _ctx.Game.Time;
        var t = (float)((now - _npcLastAt) / NpcCloseTime);
        if (t <= 0 || t >= 1 || _npcLast.Title.Length == 0 || _expandAt >= now)
            return;
        Look("shop");
        NpcPageFrame(_npcLast, _npcLastGame, _npcLastAnchor, default, t, _npcLastPlace, _npcLastGrow, _npcLastWindow);
    }

    /// <summary>The page laid out and drawn; <paramref name="closing"/> above 0: the close, that far along (no clicks).</summary>
    private (Vector2 Min, Vector2 Max) NpcPageFrame(NpcPage p, Vector2 game, Vector2? anchor, NpcActions act, float closing,
        Func<Vector2, Vector2>? place = null, (Vector2 Min, Vector2 Max)? growFrom = null, string window = ShopWindow)
    {
        // Its own ImGui window when not the shop's (a move made to the shop window in the HUD Layout Editor stays there).
        var panel = "UiSuite/" + window;
        var now = _ctx.Game.Time;
        var live = closing <= 0;
        var (body, s, fs, rowH, inner, headH, _) = CommandSizes();
        var gap = fs * 1.6f;
        var dt = (float)Math.Clamp(now - _npcFrameAt, 0, 0.05);
        if (live)
            _npcFrameAt = now;

        // ---- Sizes ----
        SuiteText.PushFont(Font.Body, fs);
        var nameW = p.Rows.Count > 0 ? p.Rows.Max(r => SuiteText.Calc(r.Name).X) : 0;
        var countW = p.Rows.Count > 0 ? p.Rows.Max(r => SuiteText.Calc(r.Count).X) : 0;
        SuiteText.PopFont();
        var listW = nameW + (countW > 0 ? gap + countW : 0);
        // The right column: the question while a confirm is up, else the words about the list; wrapped to its width.
        var sideText = p.Confirm && p.Question.Count > 0 ? p.Question : p.Side;
        var sideW = sideText.Count == 0 && !p.Confirm ? 0
            : Math.Clamp(sideText.Select(t => SuiteText.Measure(t.Trim(), Font.Body, fs).X).DefaultIfEmpty(0).Max(), body * 11f, body * 19f);
        _npcWrapped.Clear();
        foreach (var t in sideText)
            NpcWrap(t.Trim(), sideW, fs, _npcWrapped);
        // The confirm's buttons: small, one under the other, at the bottom of the right column.
        var bfs = fs * 0.8f;
        var bRowH = bfs * 1.45f;
        var bGap = 3f * s;
        var bW = p.Confirm ? Math.Max(p.Options.Max(o => SuiteText.Measure(o, Font.Body, bfs).X) + 8 * s * 2.5f, bfs * 5f) : 0;
        var buttonsH = p.Confirm ? p.Options.Count * bRowH + (p.Options.Count - 1) * bGap : 0;
        sideW = Math.Max(sideW, bW);
        var sideH = _npcWrapped.Count * rowH + (p.Confirm ? 8 * s + buttonsH : 0);

        var cmdW = 0f;
        if (_config.ShopCommandTabs && p.Commands.Count > 0)
        {
            _cmdShown.Clear();
            _cmdShown.AddRange(p.Commands);
            _cmdPick = Math.Clamp(p.Command, 0, p.Commands.Count - 1);
            cmdW = p.Commands.Max(c => SuiteText.Measure(c, Font.Body, fs).X) + inner * 2.2f;
        }
        var top0 = headH + inner;
        var sideX = inner + (listW > 0 ? listW + gap * 1.5f : 0);
        var size = new Vector2(sideX + sideW + inner - (sideW > 0 ? 0 : gap * 1.5f),
            top0 + Math.Max(p.Rows.Count * rowH, sideH) + inner);
        var backKey = KeyName(_config.BackKey);
        var capW = KeyCapW(fs, s) + SuiteText.Measure("Back", Font.Body, fs * 0.8f).X + 10 * s;
        var titleW = SuiteText.Measure(p.Title, Font.Display, ShopTitle * s * _tk).X + p.Title.Length * 2f * s + 60 * s + capW;
        size.X = Math.Max(size.X, titleW - cmdW);
        if (cmdW > 0)
            size.Y = Math.Max(size.Y, headH + 10 * s + p.Commands.Count * rowH + inner);

        // ---- Place: where the game draws its list, moved as the shop is; with the command column, where the command
        // window was, growing to the right ----
        var disp = Ui.DisplaySize;
        var pos = game - new Vector2(inner, top0);
        pos = Vector2.Clamp(pos, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - size));
        // Self-placed, as the shop window: otherwise the HUD Layout Editor pins its picture to the shop's saved spot,
        // away from the command window it grows out of (and its clicks stay behind).
        if (window == ShopWindow)
            AppDomain.CurrentDomain.SetData(ShopSelfPlaced, new[] { pos.X, pos.Y, size.X, size.Y });
        if (EditorMove(ShopMove) is { } mv)
            pos += new Vector2(mv.X, mv.Y);
        if (cmdW > 0 && anchor is { } an)
            pos = Vector2.Clamp(an + ChoiceOffset + new Vector2(cmdW, 0), new Vector2(cmdW, 0), Vector2.Max(new Vector2(cmdW, 0), disp - size));
        pos.X = Math.Max(pos.X, cmdW);
        if (place != null)
            pos = place(size + new Vector2(cmdW, 0)) + new Vector2(cmdW, 0);
        var wpos = pos - new Vector2(cmdW, 0);
        var max = pos + size;
        // Closing: rolls up into its header, or shrinks back into the row it grew out of.
        var (fMin, fMax) = live ? ExpandFrame(wpos, max, headH, growFrom)
            : growFrom is { } back ? ExpandFrame(back.Min, back.Max, headH) : ExpandFrame(wpos, new Vector2(max.X, wpos.Y + headH), headH);
        if (live && window == ShopWindow)
            (_shopBox, _shopBoxAt) = ((fMin, fMax), now);

        // ---- Motion ----
        var pal = Scheme;
        var a = _config.Opacity * ExpandAlpha() * (live ? 1f : 1f - Smooth(closing));
        var barKey = p.Title + "|" + p.Screen;
        var barTarget = p.Cursor >= 0 && p.Cursor < p.Rows.Count ? p.Cursor * rowH : -1;
        if (live)
        {
            if (barKey != _npcBarFor || now - _npcPrevAt > 0.3 || _npcBar < 0 || barTarget < 0)
                (_npcBar, _npcBarV, _npcBarFor) = (barTarget, 0, barKey);
            else
                _npcBar = Damp(_npcBar, barTarget, ref _npcBarV, NpcBarTime, dt);
            _npcConfirm = Damp(_npcConfirm, p.Confirm ? 1 : 0, ref _npcConfirmV, NpcConfirmTime, dt);
            if (p.Confirm && _npcConfirm < 0.02f && _npcConfirmV < 0)
                _npcConfirmV = 0;
            var key = string.Join("\n", sideText);
            if (key != _npcSideKey)
                (_npcSideKey, _npcSideAt) = (key, now);
        }
        var confirmT = Math.Clamp(_npcConfirm, 0f, 1f);
        var sideA = Smooth((float)((now - _npcSideAt) / NpcTextFade));

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(fMin, Cond.Always);
        Ui.SetNextWindowSize(Vector2.Max(fMax - fMin, Vector2.One), Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        try
        {
            if (!Ui.Begin(window, flags | UiSuite.ModuleContext.Pass(window)))
                return (fMin, fMax);
            RegisterWindow(panel);
            if (live && p.Screen.Length > 0)
                _vhScreen ??= p.Screen;
            var clicks = live && !VirtualHitboxesLink.IsEditorActive;

            // Plate, edge, header (the NPC's name and the Back key cap), the line under it.
            ChaosGate.Draw.RectFilled(fMin, fMax, pal.Plate with { W = _config.ShopCover ? a : pal.PlateAlpha * a }, 6f * s);
            DrawEdge(fMin, fMax, s, pal, a);
            var hMax = new Vector2(fMax.X, fMin.Y + headH);
            BasicStyle.HeaderBand(fMin + new Vector2(3, 3) * s, hMax - new Vector2(3, 0), pal, a);
            HeaderTitle(fMin, fMax, s, pal, a, p.Title, capW + 14 * s, 0x6A5, ShopTitle, ShopHeadH);
            ChaosGate.Draw.Line(new Vector2(fMin.X + 8 * s, hMax.Y), new Vector2(fMax.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);
            NpcBackCap(new Vector2(fMax.X - 10 * s - capW, fMin.Y), capW, headH, fs, s, pal, a, backKey, clicks ? act.Back : null, panel);

            // The command column (the command picked lit; with a confirm up it only shows).
            if (cmdW > 0)
                DrawCommandColumn(wpos, new Vector2(pos.X, max.Y), hMax.Y, fs, rowH, s, pal, a,
                    click: clicks && !p.Confirm ? act.Command : null, panel: panel);

            // The list: rows, the hover light, the sliding cursor bar, the lit text following it.
            var listA = a * (1f - 0.45f * confirmT);
            if (p.Rows.Count > 0 && sideW > 0)
            {
                var vx = pos.X + sideX - gap * 0.75f;
                ChaosGate.Draw.Line(new Vector2(vx, hMax.Y + 8 * s), new Vector2(vx, max.Y - 8 * s), pal.Line with { W = 0.6f * a }, 1f * s);
            }
            var rx0 = pos.X + inner - 6 * s;
            var rx1 = pos.X + inner + listW + 6 * s;
            if (_npcBar >= 0 && p.Rows.Count > 0)
            {
                var b0 = new Vector2(rx0, pos.Y + top0 + _npcBar);
                var b1 = new Vector2(rx1, b0.Y + rowH);
                BasicStyle.LitRow(b0, b1, s, pal, listA, diamond: false);
                ChaosGate.Draw.Rect(b0, b1, pal.TrimBright with { W = listA }, 3f * s, 1.5f * s);
            }
            for (var i = 0; i < p.Rows.Count; i++)
            {
                var row = p.Rows[i];
                var y = pos.Y + top0 + i * rowH;
                var r0 = new Vector2(rx0, y);
                var r1 = new Vector2(rx1, y + rowH);
                if (clicks && !p.Confirm && row.Enabled && act.Row is { } pick)
                {
                    Ui.CursorScreenPos = r0;
                    Ui.PushId("npcrow" + i);
                    Ui.Dummy(r1 - r0);
                    var hovered = Ui.IsItemHovered();
                    var clicked = Ui.IsItemClicked();
                    Ui.PopId();
                    var index = row.Index;
                    Clickable("Row" + i, row.Name, r0, r1, panel, clicked, () => pick(index));
                    if (hovered && i != p.Cursor)
                        BasicStyle.HoverRow(r0, r1, s, pal, listA, rounding: 3f);
                }
                // Lit as the bar passes over it.
                var lit = _npcBar >= 0 ? Math.Clamp(1f - Math.Abs(_npcBar - i * rowH) / rowH, 0f, 1f) : 0f;
                var col = ShopColour(row.Colour, pal);
                if (col == pal.Text)
                    col = Vector4.Lerp(col, pal.TrimBright, lit);
                var ty = y + (rowH - fs) * 0.4f;
                SuiteText.Text(new Vector2(pos.X + inner, ty), col with { W = col.W * listA }, row.Name, Font.Body, fs);
                if (row.Count.Length > 0)
                {
                    var w = SuiteText.Measure(row.Count, Font.Body, fs).X;
                    SuiteText.Text(new Vector2(pos.X + inner + listW - w, ty), col with { W = col.W * listA }, row.Count, Font.Body, fs);
                }
            }
            // The dim over the command column and the list while a confirm is up.
            if (confirmT > 0.01f)
                ChaosGate.Draw.RectFilled(new Vector2(fMin.X + 3 * s, hMax.Y + 2 * s), new Vector2(pos.X + sideX - gap * 0.75f, fMax.Y - 3 * s),
                    new Vector4(0, 0, 0, 0.35f * confirmT * a), 4f * s);

            // The right column: the words (fading in when they change), then the confirm's buttons under them.
            var sy = pos.Y + top0;
            var sx = pos.X + sideX;
            foreach (var line in _npcWrapped)
            {
                SuiteText.Text(new Vector2(sx, sy + (rowH - fs) * 0.4f), pal.Text with { W = pal.Text.W * a * sideA }, line, Font.Body, fs);
                sy += rowH;
            }
            if (p.Confirm)
            {
                var rise = (1f - confirmT) * bRowH;
                var ba = a * confirmT;
                var by = max.Y - inner * 0.5f - buttonsH + rise;
                var bx1 = max.X - inner * 0.5f;
                for (var i = 0; i < p.Options.Count; i++)
                {
                    var h0 = new Vector2(bx1 - bW, by);
                    var h1 = new Vector2(bx1, by + bRowH);
                    var hovered = false;
                    if (clicks && act.Option is { } opt)
                    {
                        Ui.CursorScreenPos = h0;
                        Ui.PushId("npcopt" + i);
                        Ui.Dummy(h1 - h0);
                        hovered = Ui.IsItemHovered();
                        var clicked = Ui.IsItemClicked();
                        Ui.PopId();
                        var idx = i;
                        Clickable("Confirm" + i, p.Options[i], h0, h1, panel, clicked, () => opt(idx));
                    }
                    var on = i == p.Option;
                    ChaosGate.Draw.RectFilled(h0, h1, pal.Plate with { W = ba }, 4f * s);
                    if (on)
                        BasicStyle.LitRow(h0, h1, s, pal, ba, diamond: false, rim: false);
                    else if (hovered)
                        BasicStyle.HoverRow(h0, h1, s, pal, ba, rounding: 4f);
                    ChaosGate.Draw.Rect(h0, h1, (on ? pal.TrimBright : pal.Edge) with { W = ba }, 4f * s, (on ? 1.5f : 1f) * s);
                    var tw = SuiteText.Measure(p.Options[i], Font.Body, bfs).X;
                    SuiteText.Text(new Vector2((h0.X + h1.X - tw) * 0.5f, by + (bRowH - bfs) * 0.5f),
                        (on ? pal.TrimBright : pal.Text) with { W = ba }, p.Options[i], Font.Body, bfs);
                    by += bRowH + bGap;
                }
            }
            DrawWindowFrame();
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar(2);
        }
        return (fMin, fMax);
    }

    private double _npcFrameAt = -10;

    /// <summary>The header's Back key cap (the back key's name, then "Back"); a click backs out with the game's key.</summary>
    private void NpcBackCap(Vector2 at, float w, float headH, float fs, float s, MenuColors.Palette pal, float a, string key, Action? back,
        string panel = ShopPanel)
    {
        var kfs = fs * 0.7f;
        var k0 = new Vector2(at.X, at.Y + headH * 0.22f);
        var k1 = new Vector2(at.X + w, at.Y + headH * 0.78f);
        var hovered = false;
        if (back != null)
        {
            Ui.CursorScreenPos = k0;
            Ui.PushId("npcback");
            Ui.Dummy(k1 - k0);
            hovered = Ui.IsItemHovered();
            var clicked = Ui.IsItemClicked();
            Ui.PopId();
            Clickable("Back", "Back", k0, k1, panel, clicked, back);
        }
        ChaosGate.Draw.RectFilled(k0, k1, (hovered ? pal.Highlight : pal.Tab) with { W = (hovered ? 0.6f : 1f) * a }, 4f * s);
        ChaosGate.Draw.Rect(k0, k1, pal.TrimBright with { W = 0.8f * a }, 4f * s, 1.2f * s);
        var kt = Fit(key, KeyCapW(fs, s) - 10 * s);
        var x = k0.X + 6 * s;
        SuiteText.Text(new Vector2(x, (k0.Y + k1.Y - kfs) * 0.5f), pal.TrimBright with { W = a }, kt, Font.Body, kfs);
        x += SuiteText.Measure(kt, Font.Body, kfs).X + 6 * s;
        SuiteText.Text(new Vector2(x, (k0.Y + k1.Y - fs * 0.8f) * 0.5f), pal.Text with { W = a }, "Back", Font.Body, fs * 0.8f);
    }

    /// <summary>A text broken into lines at spaces to fit <paramref name="width"/>.</summary>
    private static void NpcWrap(string text, float width, float fs, List<string> into)
    {
        if (text.Length == 0)
            return;
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var next = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && SuiteText.Measure(next, Font.Body, fs).X > width)
            {
                into.Add(line);
                line = word;
            }
            else
                line = next;
        }
        if (line.Length > 0)
            into.Add(line);
    }
}
