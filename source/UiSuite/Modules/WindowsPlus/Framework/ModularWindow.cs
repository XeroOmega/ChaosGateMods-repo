using System.Numerics;
using ChaosGate;
using UiMenu;
using VirtualHitboxes;

namespace WindowsPlus;

/// <summary>
/// The shell of a Windows+ window: a header (title, a context line at its right, UI Suite's header glyphs), the modules
/// it hosts laid out under it, an optional footer line; it opens out of its header when the game's window comes, springs
/// to each new size, and rolls up when the game's window goes. Clicks are hit-tested on the slots its modules report
/// and run through their <see cref="IGameAction"/> by its <see cref="ActionRunner"/>, one at a time; Virtual Hitboxes
/// gets display-only boxes for them (key binds, the editor), never the click. (docs/ModularWindow/DESIGN.md)
/// </summary>
internal sealed class ModularWindow
{
    /// <summary>Its own Virtual Hitboxes owner (each owner has one screen; the Main menu part's is "UiSuite", so the two
    /// never take each other's screen). Its windows are still UI Suite's ("UiSuite/..." panels).</summary>
    public const string BoxOwner = "UiSuite.WindowsPlus";
    private const string Owner = "UiSuite";

    /// <summary>Stable id: its ImGui name is "&lt;Title id&gt;##WindowsPlus.&lt;Id&gt;", its HUD Layout Editor panel
    /// "UiSuite/&lt;that name&gt;".</summary>
    public readonly string Id;
    public string Title = "";
    /// <summary>At the header's right (an NPC's name, Money).</summary>
    public string Context = "";
    /// <summary>A line under the modules (a key hint); empty: no footer.</summary>
    public string Footer = "";
    /// <summary>The back arrow at the header's left: one step back in the game (its back key, once), set by the flow
    /// each frame for a step that has one; null: no arrow (the first window, the talk prompt).</summary>
    public IGameAction? Back;
    /// <summary>The back key's name, for the arrow's tooltip ("Esc").</summary>
    public string BackKeyName = "Esc";
    private bool _backHot;
    /// <summary>UI Suite's window look it follows (Windows page: frame, text size, window size).</summary>
    public string LookKey = "windowsplus";
    /// <summary>Virtual Hitboxes' screen for its display-only boxes.</summary>
    public string Screen;
    /// <summary>Where it sits before the HUD Layout Editor moves it: its top left, in screen pixels (the adapter sets
    /// it from the game's window, the harness from the screen).</summary>
    public Vector2 Anchor = new(80, 120);
    /// <summary>Its own scale (on top of the look's and the editor's).</summary>
    public float Scale = 1f;
    /// <summary>The largest it may be, as a share of the screen.</summary>
    public Vector2 MaxShare = new(0.9f, 0.8f);
    public bool PublishBoxes = true;
    /// <summary>Its plate fully opaque (it covers a game window that can't be hidden, the login box's).</summary>
    public bool Opaque;
    /// <summary>The smallest it is (screen pixels before the editor's scale): a window over a game panel covers all of it,
    /// whatever its modules measure.</summary>
    public Vector2 MinSize;
    /// <summary>The template it follows (Windows+' active preset; the editor's sample its edited one).</summary>
    public WindowTemplate Template = WindowTemplate.Default;

    public readonly List<IWindowModule> Modules = new();
    public readonly ActionRunner Runner = new();
    public readonly Lifecycle Life = new();
    public readonly WindowContext Ctx = new();

    private Vector2 _size, _sizeV;
    private bool _sized;
    private LayoutResult? _layout;
    private readonly Dictionary<string, string?> _hot = new();
    private string? _hoverModule;
    private int _wheel;
    private readonly HashSet<string> _published = new();
    private bool _framed, _screenSet;

    public ModularWindow(string id, string title)
    {
        Id = id;
        Title = title;
        Screen = "Windows+ " + title;
        Life.Closed += () =>
        {
            Runner.Cancel();
            _sized = false;
            ClearBoxes();
            AppDomain.CurrentDomain.SetData(SelfPlacedKey, null);
        };
    }

    public string ImGuiName => Title.Replace("#", "") + "##WindowsPlus." + Id;
    public string Panel => Owner + "/" + ImGuiName;
    private string SelfPlacedKey => "HudEditor.SelfPlaced:" + Panel;
    private string MoveKey => "HudEditor.Move:" + Panel;

    /// <summary>For the harness and Mod Tools: the slot under the mouse last frame, and why the last click on a slot
    /// did or didn't run.</summary>
    public string HotSlot { get; private set; } = "";
    public string LastClick { get; private set; } = "none yet";
    /// <summary>For Mod Tools: the last press of the left button (read from the system) over this window, and what the
    /// overlay made of it (a button, the window's background, nothing), so a lost click can be told apart.</summary>
    public string LastPress { get; private set; } = "none yet";
    private bool _leftWas, _pressOpen, _bgClicked, _slotClicked;
    private Vector2 _pressAt;

    /// <summary>The mouse was over it last frame (the plugin takes the wheel then).</summary>
    public bool Hovered { get; private set; }
    /// <summary>Its rectangle last frame (zero size when not drawn).</summary>
    public RectF Rect { get; private set; }
    /// <summary>The region each module got last frame, window-relative (for the harness).</summary>
    public LayoutResult? LastLayout => _layout;

    /// <summary>Mouse wheel notches (positive: up), from the plugin's window message hook.</summary>
    public void AddWheel(int notches) => Interlocked.Add(ref _wheel, notches);

    /// <summary>Once a frame: <paramref name="up"/> is whether the game's window (or the harness's sample) is showing,
    /// <paramref name="clicks"/> whether clicks may run now (the game focused, no editor, no text box).</summary>
    public void Frame(bool up, bool clicks, double now, float dt, MenuColors.Palette pal)
    {
        var t = Template;
        Life.OpenTime = t.OpenTime;
        Life.CloseTime = t.CloseTime;
        Life.Tick(up, now);
        Runner.Step(now);
        if (Life.State == WindowState.Closed)
        {
            Hovered = false;
            Rect = default;
            return;
        }
        var c = Ctx;
        c.Now = now;
        c.Dt = dt;
        c.T = t;
        c.Pal = t.Apply(pal);
        if (Opaque)
            c.Pal = c.Pal with { PlateAlpha = 1f };
        c.Tk = UiSuite.WindowLooks.Text(LookKey);
        c.Closing = Life.State == WindowState.Closing;
        var disp = Ui.DisplaySize;
        var s = Scale * t.Scale * UiSuite.WindowLooks.ScaleOf(LookKey);
        var pos = Anchor;
        var editorScale = 1f;
        if (EditorMove() is { } mv)
        {
            if (mv.Hidden)
            {
                Hovered = false;
                return;
            }
            pos += new Vector2(mv.X, mv.Y);
            s *= mv.Scale;
            editorScale = mv.Scale;
        }
        c.S = s;

        // Layout (while closing, the last one: what is rolled up is what was there).
        var m = t.Metrics(s, Footer.Length > 0);
        var max = new Vector2(disp.X * MaxShare.X, disp.Y * MaxShare.Y);
        if (!c.Closing || _layout == null)
        {
            var offered = max.X - 2 * m.Pad;
            // As the template places them: some hidden, some in another column, each column in its order.
            var parts = t.Arrange(Modules).Select(p => (p.Module.Id, p.Dock, p.Module.Measure(c, offered))).ToList();
            _layout = WindowLayout.Compute(parts, m, max);
        }
        var layout = _layout;
        var want = Vector2.Max(layout.Size, MinSize * editorScale);
        if (!_sized)
        {
            _size = want;
            _sizeV = Vector2.Zero;
            _sized = true;
        }
        else if (t.ResizeTime <= 0)
            _size = want;
        else
            _size = Motion.Damp(_size, want, ref _sizeV, t.ResizeTime, dt);
        AppDomain.CurrentDomain.SetData(SelfPlacedKey, new[] { Anchor.X, Anchor.Y, want.X / editorScale, want.Y / editorScale });

        // Opening and closing: it unrolls out of its header, and fades.
        var open = Life.Openness;
        c.Alpha = t.Fade ? Math.Clamp(open * 1.6f, 0f, 1f) : 1f;
        var shown = t.Unroll ? new Vector2(_size.X, m.Header + (_size.Y - m.Header) * open) : _size;
        // Neither unrolling nor fading: it is there or not (closing ends when its time is up).
        if (!t.Unroll && !t.Fade && c.Closing)
            c.Alpha = 0f;
        pos = Vector2.Clamp(pos, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - _size));
        var wMin = pos;
        var wMax = pos + shown;
        Rect = new RectF(wMin.X, wMin.Y, shown.X, shown.Y);

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.SetNextWindowPos(wMin, Cond.Always);
        Ui.SetNextWindowSize(Vector2.Max(shown, Vector2.One), Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        try
        {
            if (!Ui.Begin(ImGuiName, flags | UiSuite.ModuleContext.Pass(ImGuiName)))
                return;
            try
            {
                XeroMods.XeroInput.Window(Panel, wMin, wMax);
                Hovered = Ui.IsWindowHovered();
                DrawShell(c, wMin, wMax, m, layout);
                // The modules show only once there is room for them (while unrolling, those below the fold wait).
                c.Dimmed = Modules.Any(md => md.Dims);
                var why = !clicks ? "clicks not allowed now (the game in the background or a text box open)"
                    : c.Closing ? "closing" : open < 0.98f ? "still opening"
                    : VirtualHitboxesLink.IsEditorActive ? "Virtual Hitboxes' editor is open" : null;
                RunModules(c, wMin, wMax, m, layout, why);
                DrawFrame(wMin, wMax, c.Alpha);
            }
            finally
            {
                Ui.End();
            }
        }
        finally
        {
            Ui.PopStyleVar(2);
        }
    }

    private void DrawShell(WindowContext c, Vector2 wMin, Vector2 wMax, ShellMetrics m, LayoutResult layout)
    {
        var pal = c.Pal;
        var s = c.S;
        c.Plate(new RectF(wMin.X, wMin.Y, wMax.X - wMin.X, wMax.Y - wMin.Y));
        // The edge, unless a UI Suite window frame was drawn round it last frame (then the frame is the edge).
        if (!_framed)
            c.Edge(new RectF(wMin.X, wMin.Y, wMax.X - wMin.X, wMax.Y - wMin.Y));
        var hMax = new Vector2(wMax.X, wMin.Y + m.Header);
        if (c.T.HeaderBand)
            Draw.Gradient(wMin + new Vector2(3, 3) * s, hMax - new Vector2(3, 0), c.A(pal.Tab), c.A(pal.Edge), c.A(pal.Edge), c.A(pal.Tab));
        var ts = 18f * s * c.Tk;
        var tx = wMin.X + 14 * s;
        if (Back != null)
        {
            DrawBack(c, BackRect(wMin, m, s), _backHot && Back.Available);
            tx = BackRect(wMin, m, s).Max.X + 10 * s;
        }
        var tw = SuiteText.TextSpaced(new Vector2(tx, wMin.Y + MathF.Max(2 * s, (m.Header - ts) * 0.5f)),
            c.A(pal.TrimBright), Title, 2f * s, Font.Display, ts) + (tx - (wMin.X + 14 * s));
        var ctxW = Context.Length > 0 ? c.Measure(Context, c.Fs * 0.9f).X : 0;
        if (Context.Length > 0)
            c.Text(new Vector2(wMax.X - 14 * s - ctxW, wMin.Y + (m.Header - c.Fs * 0.9f) * 0.5f), Context, pal.TextDim, c.Fs * 0.9f);
        Glyphs(wMin.X + 14 * s + tw + 16 * s, wMax.X - 14 * s - ctxW - (ctxW > 0 ? 12 * s : 0), wMin.Y + 3 * s, m.Header - 3 * s, s, pal,
            c.Alpha, Id.GetHashCode());
        Draw.Line(new Vector2(wMin.X + 8 * s, hMax.Y), new Vector2(wMax.X - 8 * s, hMax.Y), c.A(pal.Line), 1.5f * s);
        if (Footer.Length > 0 && wMax.Y - wMin.Y >= layout.Size.Y - 1)
        {
            var fy = wMax.Y - m.Footer;
            Draw.Line(new Vector2(wMin.X + 8 * s, fy), new Vector2(wMax.X - 8 * s, fy), c.A(pal.Line, 0.6f), 1f * s);
            c.Text(new Vector2(wMin.X + 14 * s, fy + (m.Footer - c.Fs * 0.85f) * 0.5f), Footer, pal.TextDim, c.Fs * 0.85f);
        }
    }

    /// <summary>The back arrow's button: a square at the header's left, centred on it.</summary>
    private static RectF BackRect(Vector2 wMin, ShellMetrics m, float s)
    {
        var h = MathF.Max(8 * s, m.Header * 0.62f);
        return new RectF(wMin.X + 10 * s, wMin.Y + (m.Header - h) * 0.5f, h, h);
    }

    /// <summary>A left-pointing arrow in a key cap: lit while the mouse is on it, greyed while it can't run.</summary>
    private void DrawBack(WindowContext c, RectF r, bool hot)
    {
        var pal = c.Pal;
        var s = c.S;
        var on = Back?.Available ?? false;
        Draw.RectFilled(r.Min, r.Max, c.A(hot ? pal.Highlight : pal.Tab, hot ? 0.75f : 0.9f), 4f * s);
        Draw.Rect(r.Min, r.Max, c.A(pal.TrimBright, on ? 0.8f : 0.35f), 4f * s, 1.2f * s);
        var mid = (r.Min + r.Max) * 0.5f;
        var k = r.H * 0.26f;
        Span<Vector2> head = stackalloc Vector2[3];
        head[0] = mid + new Vector2(-k * 1.1f, 0);
        head[1] = mid + new Vector2(k * 0.15f, -k);
        head[2] = mid + new Vector2(k * 0.15f, k);
        var col = on ? pal.TrimBright : pal.TextDim;
        Draw.Polygon(head, c.A(col));
        Draw.Line(mid + new Vector2(0, 0), mid + new Vector2(k * 1.1f, 0), c.A(col), MathF.Max(1.5f, k * 0.55f));
    }

    /// <summary>The back arrow's click, with the same checks as the modules' buttons (the mouse on it last frame too,
    /// the overlay's pointer where the system cursor is, clicks allowed now).</summary>
    private void RunBack(WindowContext c, Vector2 wMin, ShellMetrics m, string? blocked)
    {
        var wasHot = _backHot;
        _backHot = false;
        if (Back == null)
            return;
        var r = BackRect(wMin, m, c.S);
        Ui.CursorScreenPos = r.Min;
        Ui.PushId("#back");
        Ui.Dummy(r.Size);
        var hovered = Ui.IsItemHovered();
        var clicked = Ui.IsItemClicked();
        Ui.PopId();
        if (PublishBoxes)
        {
            VirtualHitboxesLink.Publish(BoxOwner, Screen, "#back", "Back", r.Min, r.Max, Panel, null, 0,
                VirtualHitboxesLink.FlagSelfClick | VirtualHitboxesLink.FlagSelfHover);
            _published.Add("#back");
        }
        if (!hovered)
            return;
        _backHot = true;
        HotSlot = "#back";
        XeroMods.Tips.Set($"Back ({BackKeyName}): one step back, as the game's back key");
        if (!clicked)
            return;
        _slotClicked = true;
        if (!wasHot || !PointerCheck.Agrees())
        {
            LastClick = "#back: ignored (" + (!wasHot ? "the pointer only just came onto it" : PointerCheck.Last) + ")";
            return;
        }
        LastClick = "#back: " + (blocked ?? (!Back.Available ? "not available"
            : Runner.Run(Back, c.Now) ? "started" : "ignored (" + Runner.Running?.Label + " still running)"));
    }

    /// <summary>UI Suite's header glyphs (Text and headers setting), as the Main menu part draws them.</summary>
    private static void Glyphs(float x, float right, float top, float h, float s, MenuColors.Palette pal, float a, int seed)
    {
        if (SuiteStyle.Glyphs == 0 || right - x < 40 * s || h <= 4)
            return;
        Vector4 dim, bright;
        switch (SuiteStyle.Glyphs)
        {
            case 2:
                dim = XeroMods.Kit.WithAlpha(XeroMods.Kit.Mix(XeroMods.Kit.Accent2, XeroMods.Kit.Bg, 0.38f), 0.85f * a);
                bright = XeroMods.Kit.WithAlpha(XeroMods.Kit.Mix(XeroMods.Kit.Accent2, XeroMods.Kit.Text, 0.6f), 0.95f * a);
                break;
            case 3:
                var g = SuiteStyle.GlyphColour;
                dim = new Vector4(g.X, g.Y, g.Z, 0.4f * g.W * a);
                bright = new Vector4(Vector3.Lerp(new Vector3(g.X, g.Y, g.Z), Vector3.One, 0.45f), g.W * a);
                break;
            default:
                dim = pal.Trim with { W = 0.45f * a };
                bright = pal.TrimBright with { W = 0.95f * a };
                break;
        }
        XeroMods.Glyphs.Strip(new Vector2(x, top), right, h, s, seed, dim, bright);
    }

    private void RunModules(WindowContext c, Vector2 wMin, Vector2 wMax, ShellMetrics m, LayoutResult layout, string? blocked)
    {
        HotSlot = "";
        var mouse = Ui.MousePos;
        // A new press over the window starts its record before anything this frame can take it.
        var down = MouseGate.LeftDown();
        var sys = PointerCheck.SystemCursor();
        if (down && !_leftWas && sys is { } sp && sp.X >= wMin.X && sp.X < wMax.X && sp.Y >= wMin.Y && sp.Y < wMax.Y)
        {
            _pressOpen = true;
            _pressAt = sp;
            _bgClicked = _slotClicked = false;
        }
        // The window's background, under the buttons: whether the overlay saw a click on the window at all.
        Ui.CursorScreenPos = wMin;
        Ui.PushId("bg");
        Ui.Dummy(Vector2.Max(wMax - wMin, Vector2.One));
        if (Ui.IsItemClicked())
            _bgClicked = true;
        var bgHovered = Ui.IsItemHovered();
        Ui.PopId();
        RunBack(c, wMin, m, c.Closing ? "closing" : blocked);
        var seenBack = Back != null;
        string? hoverModule = null;
        var seen = new HashSet<string>();
        c.Events.ClearHover();
        foreach (var md in Modules)
        {
            if (!layout.Regions.TryGetValue(md.Id, out var rel))
                continue;
            var region = rel.Offset(wMin);
            // Below the part unrolled so far: not yet.
            if (region.Y >= wMax.Y - 1)
                continue;
            var o = new ModuleOutput();
            _hot.TryGetValue(md.Id, out var hot);
            var dimmedOut = c.Dimmed && !md.Dims;
            if (dimmedOut)
                hot = null;
            md.Render(c, region, o, hot);
            if (dimmedOut)
                Draw.RectFilled(region.Min, region.Max, new Vector4(0, 0, 0, 0.35f * c.Alpha), 4f * c.S);
            string? nowHot = null;
            foreach (var (id, r, action, label) in o.Slots)
            {
                var key = md.Id + "/" + id;
                seen.Add(key);
                if (r.W < 1 || r.H < 1)
                    continue;
                Ui.CursorScreenPos = r.Min;
                Ui.PushId(key);
                Ui.Dummy(r.Size);
                var hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                if (PublishBoxes)
                {
                    VirtualHitboxesLink.Publish(BoxOwner, Screen, key, label, r.Min, r.Max, Panel, null, 0,
                        VirtualHitboxesLink.FlagSelfClick | VirtualHitboxesLink.FlagSelfHover);
                    _published.Add(key);
                }
                if (dimmedOut || !hovered)
                    continue;
                var wasHot = hot == id;
                nowHot = id;
                HotSlot = key;
                if (!clicked)
                    continue;
                _slotClicked = true;
                // Only a click on the button the mouse has been on (last frame too), with the overlay's pointer where the
                // system's cursor is: a stale pointer after a focus change once ran the gate's Warp for Word List.
                if (!wasHot || !PointerCheck.Agrees())
                {
                    LastClick = key + ": ignored (" + (!wasHot ? "the pointer only just came onto it" : PointerCheck.Last) + ")";
                    continue;
                }
                LastClick = key + ": " + (blocked ?? (!action.Available ? "not available"
                    : Runner.Run(action, c.Now) ? "started" : "ignored (" + Runner.Running?.Label + " still running)"));
            }
            _hot[md.Id] = nowHot;
            if (region.Contains(mouse) && (o.TakesWheel || hoverModule == null))
                hoverModule = md.Id;
        }
        if (PublishBoxes)
        {
            VirtualHitboxesLink.SetScreen(BoxOwner, Screen);
            _screenSet = true;
            if (seenBack)
                seen.Add("#back");
            foreach (var k in _published.Where(k => !seen.Contains(k)).ToList())
            {
                VirtualHitboxesLink.Remove(BoxOwner, Screen, k);
                _published.Remove(k);
            }
        }
        _hoverModule = hoverModule;
        TrackPress(down, bgHovered);
        var wheel = Interlocked.Exchange(ref _wheel, 0);
        if (wheel != 0 && _hoverModule != null && !c.Closing)
            Modules.FirstOrDefault(md => md.Id == _hoverModule && !(c.Dimmed && !md.Dims))?.Wheel(wheel);
    }

    /// <summary>A press of the left button seen by the system over the window: what the overlay made of it, a few frames on.</summary>
    private void TrackPress(bool down, bool bgHovered)
    {
        // A click the overlay sees can come a frame after the system's press: the record closes on the release.
        if (_pressOpen && !down)
        {
            _pressOpen = false;
            LastPress = $"at {_pressAt.X:0},{_pressAt.Y:0} (overlay pointer {Ui.MousePos.X:0},{Ui.MousePos.Y:0}): "
                + (_slotClicked ? "a button took it" : _bgClicked ? "the window saw it, on no button (hot: " + (HotSlot.Length > 0 ? HotSlot : "none") + ")"
                    : "the overlay never saw it on this window (hovered " + (bgHovered ? "yes" : "no") + ")");
        }
        _leftWas = down;
    }

    private void DrawFrame(Vector2 wMin, Vector2 wMax, float a)
    {
        bool drawn;
        try { drawn = WindowFrames.Draw(LookKey, wMin, wMax, a); }
        catch (Exception) { drawn = false; }
        _framed = drawn;
        UiSuite.WindowLooks.LookButton(LookKey);
    }

    private (float X, float Y, float Scale, bool Hidden)? EditorMove() =>
        AppDomain.CurrentDomain.GetData(MoveKey) is float[] { Length: 4 } mv && mv.All(float.IsFinite)
            ? (mv[0], mv[1], Math.Clamp(mv[2], 0.25f, 4f), mv[3] != 0)
            : null;

    private void ClearBoxes()
    {
        if (_published.Count > 0)
            VirtualHitboxesLink.ClearScreen(BoxOwner, Screen);
        _published.Clear();
        // Only ours to take back if we set it (the Main menu part sets the same owner's screen for its windows).
        if (_screenSet)
            VirtualHitboxesLink.SetScreen(BoxOwner, null);
        _screenSet = false;
    }

    /// <summary>Takes it off screen at once and lets go of its keys and boxes (the part turned off).</summary>
    public void Dispose()
    {
        Life.Reset();
        ClearBoxes();
        AppDomain.CurrentDomain.SetData(SelfPlacedKey, null);
        XeroMods.XeroInput.RemoveWindow(Panel);
    }
}
