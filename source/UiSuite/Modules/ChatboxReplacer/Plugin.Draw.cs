using System.Numerics;
using System.Text;
using ChaosGate;

namespace ChatboxReplacer;

internal sealed partial class Plugin
{
    internal static readonly string[] Tabs = { "All", "Area", "Party", "World", "Tell", "System" };
    private static readonly string[] ChannelTags = { "[A] ", "[P] ", "[W] ", "[T] " };
    private static readonly (string Label, string Command)[] Channels = { ("A", "/a "), ("P", "/p "), ("W", "/w "), ("T", "/t ") };

    private double _lastInteraction;
    private bool _prevDown, _hoveredPrev;

    private enum DragKind { None, Pending, Move, Resize }
    private DragKind _drag;
    private Vector2 _dragStartMouse, _dragStartValue;
    private bool _dragOnBar;

    // Wrapped lines per message, rebuilt when the width, font size or colours change.
    private Dictionary<ChatMessage, List<Line>> _layout = new();
    /// <summary>Each width and font's wrapped lines (the main box and pulled-out tabs differ), so drawing one doesn't
    /// throw away the other's every frame.</summary>
    private readonly Dictionary<(float, float, int), Dictionary<ChatMessage, List<Line>>> _layouts = new();
    // Channel numbers on each line: switched on from Mod Tools.
    private bool _channelNumbers;
    private (float Width, float Font, int Stamp) _layoutKey;
    private int _styleStamp;

    private readonly record struct Run(string Text, Vector4 Color, float X);
    private sealed class Line { public readonly List<Run> Runs = new(); }

    private static bool Filter(int tab, ChatMessage m) => tab switch
    {
        1 => !m.IsSystem && m.Channel == 0,
        2 => !m.IsSystem && m.Channel == 1,
        3 => !m.IsSystem && m.Channel == 2,
        4 => !m.IsSystem && m.Channel == 3,
        5 => m.IsSystem,
        _ => true,
    };

    private static Vector4 V(float[] c, float a = 1f) => new(c[0], c[1], c[2], a);

    private Vector4 ChannelColor(ChatMessage m) => m.IsSystem ? V(_config.SystemColor) : m.Channel switch
    {
        1 => V(_config.PartyColor),
        2 => V(_config.WorldColor),
        3 => V(_config.TellColor),
        _ => V(_config.AreaColor),
    };

    private (Vector2 Pos, Vector2 Size) Picture()
    {
        var crt = _ctx.Game.Crt;
        if (crt.Available && crt.PictureSize.X > 0 && crt.PictureSize.Y > 0)
            return (crt.PicturePos, crt.PictureSize);
        return (Vector2.Zero, Ui.DisplaySize);
    }

    // Where the box sits before any HUD Layout Editor move.
    private (Vector2 Pos, Vector2 Size) Stock()
    {
        var (pp, ps) = Picture();
        var defPos = pp + new Vector2(StockHud.X / HudW * ps.X, StockHud.Y / HudH * ps.Y);
        var defSize = new Vector2((StockHud.Z - StockHud.X) / HudW * ps.X, (StockHud.W - StockHud.Y) / HudH * ps.Y);
        defSize = Vector2.Max(defSize, new Vector2(300, 150));
        var disp = Ui.DisplaySize;
        if (_config.Version < 2)
        {
            // 1.0.0 kept the place as a fraction of the game's picture; it is now a fraction of the whole window,
            // so the box can go into the bars beside a 16:9 picture on a wider screen.
            if (_config.X >= 0 && _config.Y >= 0 && disp.X > 0 && disp.Y > 0)
            {
                var old = pp + new Vector2(_config.X * ps.X, _config.Y * ps.Y);
                _config.X = old.X / disp.X;
                _config.Y = old.Y / disp.Y;
            }
            _config.Version = 3;
            Changed();
        }
        var pos = _config.X >= 0 && _config.Y >= 0 && disp.X > 0 && disp.Y > 0 ? new Vector2(_config.X * disp.X, _config.Y * disp.Y) : defPos;
        var size = new Vector2(_config.Width > 0 ? _config.Width : defSize.X, _config.Height > 0 ? _config.Height : defSize.Y);
        size = Vector2.Max(size, new Vector2(160, 80));
        // Keep it reachable when the window shrinks.
        if (disp.X > 0 && disp.Y > 0)
            pos = Vector2.Clamp(pos, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - new Vector2(60, 30)));
        return (pos, size);
    }

    public void Draw()
    {
        // Mod Tools' chat channel numbers switch: an older key, not in the "<plugin>/<name>" form, so read as it is.
        var numbers = AppDomain.CurrentDomain.GetData("ModTools.Flag:UiSuite.ChatChannelNumbers") is true;
        if (numbers != _channelNumbers)
        {
            _channelNumbers = numbers;
            _layout.Clear();
            _layouts.Clear();
            _layoutKey = default;
        }
        // Window Control picked the game's own chat (or another mod's): no box, no place for the editor.
        if (!_may)
        {
            AppDomain.CurrentDomain.SetData(SelfPlacedKey, null);
            AppDomain.CurrentDomain.SetData(ShapeKey, null);
            return;
        }
        var now = _ctx.Game.Time;
        var (stockPos, stockSize) = Stock();
        // Tell the HUD Layout Editor where the box is, so it can move and size it (it sends the move back).
        AppDomain.CurrentDomain.SetData(SelfPlacedKey, new[] { stockPos.X, stockPos.Y, stockSize.X, stockSize.Y });
        PublishDetached();

        // Only in a town or field, where the game draws its chat.
        if (!_chat.Active && !_ctx.Game.OverlayMenuOpen)
        {
            AppDomain.CurrentDomain.SetData(ShapeKey, null);
            _hovered = _hoveredPrev = false;
            _drag = DragKind.None;
            _tabDrag = -1;
            foreach (var st in _detState.Values)
                (st.HoveredPrev, st.Drag) = (false, DragKind.None);
            _wheel.Clear();
            return;
        }

        // Mouse, polled: the boxes draw their own controls.
        _mouse = Ui.MousePos;
        _down = _ctx.Game.IsFocused && GetAsyncKeyState(VK_LBUTTON) < 0;
        _pressed = _down && !_prevDown;
        _released = !_down && _prevDown;
        _prevDown = _down;

        DrawMain(now, stockPos, stockSize);
        foreach (var d in _config.Detached.ToList())
            DrawDetached(d);
        FinishTabDrag();
        while (_wheel.TryDequeue(out _)) { }
    }

    private void DrawMain(double now, Vector2 stockPos, Vector2 stockSize)
    {
        _mainVisible = false;
        float offX = 0, offY = 0, scale = 1;
        if (_move != null)
        {
            if (_move[3] != 0)
            {
                AppDomain.CurrentDomain.SetData(ShapeKey, null);
                _hovered = _hoveredPrev = false;
                return;
            }
            (offX, offY, scale) = (_move[0], _move[1], Math.Clamp(_move[2], 0.25f, 4f));
        }
        var basePos = stockPos + new Vector2(offX, offY);
        var editorScale = scale;
        var pos = basePos;
        // A new line (with Grow on new messages): bigger for a moment, text and all, from its bottom left corner.
        var grow = _drag == DragKind.None ? GrowAmount(now) : 0;
        if (grow > 0)
        {
            var g = 1 + (GrowScale - 1) * grow;
            pos.Y -= stockSize.Y * scale * (g - 1);
            scale *= g;
        }
        var size = stockSize * scale;
        var font = _config.FontSize * scale * UiSuite.WindowLooks.Text("chat");
        var collapsed = EffectiveCollapsed(now);
        var compact = !collapsed && EffectiveCompact(now);
        var rowH = MathF.Round(font * 1.7f);
        // The tabs' rows: one, or more when the box is too narrow for them (they wrap instead of running out).
        var cornerIn = CornerInset(size, scale, rowH);
        var tabRoom = size.X - SideInset(size, scale) * 2 - cornerIn * 2 - rowH;
        var (tabRows, tabK) = collapsed ? (1, 1f) : TabLayout(tabRoom, font);
        var headerH = rowH * tabRows;
        var inputH = MathF.Round(font * 1.85f);
        var fullH = Math.Max(size.Y, headerH + inputH + font * 2);
        // Three lines: the body as tall as three of its lines (DrawBody's line height and padding).
        var compactH = headerH + MathF.Round(font * 1.28f) * 3 + font * 0.6f + inputH;
        var height = collapsed ? headerH : compact ? Math.Min(compactH, fullH) : fullH;
        var winSize = new Vector2(size.X, height);
        // Collapsed (or at three lines), it sits where the box's bottom edge was, so it folds down toward the input line.
        if ((collapsed || compact) && _config.CollapseToBottom)
            pos.Y += fullH - height;
        if (grow > 0)
            pos = Vector2.Clamp(pos, Vector2.Zero, Vector2.Max(Vector2.Zero, Ui.DisplaySize - winSize));

        var mouse = _mouse;
        var inside = Inside(mouse, pos, pos + winSize);
        var pressedHere = _pressed && inside && _hoveredPrev && !VirtualHitboxes.VirtualHitboxesLink.IsEditorActive;
        if (pressedHere || (inside && _hoveredPrev))
            _lastInteraction = now;
        var inset = SideInset(winSize, scale);
        // The part of the box shown now, for the HUD Layout Editor's box (in the stock rect's pixels, before its scale).
        AppDomain.CurrentDomain.SetData(ShapeKey, new[]
        {
            (pos.X - basePos.X) / editorScale, (pos.Y - basePos.Y) / editorScale, winSize.X / editorScale, winSize.Y / editorScale,
        });
        _mainVisible = true;
        _mainMin = pos;
        _mainMax = pos + winSize;
        _headerMin = pos;
        _headerMax = pos + new Vector2(winSize.X, headerH);

        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(winSize, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        var hovered = false;
        _lookKey = "chat";
        if (Ui.Begin(WindowName, Flags | UiSuite.ModuleContext.Pass(WindowName)))
        {
            XeroMods.XeroInput.Window("UiSuite/" + WindowName, Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);
            SuiteText.PushFont(TextFace, font);
            hovered = Ui.IsWindowHovered();
            DrawFrame(pos, winSize, scale, headerH);
            // Shapes that lean in keep their tabs and text inside the edge.
            var headerMin = pos + new Vector2(inset + cornerIn, 0);
            var headerMax = pos + new Vector2(winSize.X - inset - cornerIn, headerH);
            if (collapsed)
                DrawCollapsedBar(headerMin, headerMax, font, mouse, pressedHere);
            else
            {
                DrawHeader(headerMin, headerMax, font, mouse, pressedHere, tabRows, tabK);
                var bodyMin = new Vector2(pos.X + inset * 0.5f, pos.Y + headerH);
                var bodyMax = new Vector2(pos.X + winSize.X - inset * 0.5f, pos.Y + winSize.Y - inputH);
                hovered |= DrawBody(MainView, _config.Tab, bodyMin, bodyMax, font, mouse, pressedHere, _hoveredPrev);
                DrawInput(new Vector2(pos.X + inset * 0.25f, bodyMax.Y), pos + winSize - new Vector2(SlantAtBottom(winSize, scale), 0), font, mouse, pressedHere, now);
                if (!MainLocked && !compact)
                    DrawGrip(pos + winSize - new Vector2(SlantAtBottom(winSize, scale), 0), scale, mouse, pressedHere, _hoveredPrev,
                        _drag == DragKind.Resize, () => StartDrag(DragKind.Resize, mouse, Stock().Size));
            }
            WindowFrames.Draw("chat", pos, pos + winSize);
            WindowLooks.LookButton("chat");
            SuiteText.PopFont();
        }
        Ui.End();
        Ui.PopStyleVar(2);
        _hovered = hovered || (inside && _drag != DragKind.None);
        _hoveredPrev = hovered;

        // Header drag moves the box, the corner grip sizes it; a click on the collapsed bar opens it.
        if (_drag != DragKind.None)
        {
            var delta = mouse - _dragStartMouse;
            if (_drag == DragKind.Pending && delta.Length() > 4 && !MainLocked)
            {
                _drag = DragKind.Move;
                _dragStartValue = stockPos;
            }
            if (_drag == DragKind.Move)
            {
                // Anywhere in the game window, black bars included, as long as the box stays on screen.
                var disp = Ui.DisplaySize;
                var p = Vector2.Clamp(_dragStartValue + delta, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - stockSize));
                _config.X = p.X / Math.Max(1f, disp.X);
                _config.Y = p.Y / Math.Max(1f, disp.Y);
            }
            else if (_drag == DragKind.Resize)
            {
                var s = Vector2.Max(_dragStartValue + delta / scale, new Vector2(200, 110));
                _config.Width = s.X;
                _config.Height = s.Y;
            }
            if (_released || !_down)
            {
                if (_drag == DragKind.Pending && _dragOnBar)
                    ToggleCollapsed();
                else if (_drag is DragKind.Move or DragKind.Resize)
                    Changed();
                _drag = DragKind.None;
            }
        }
    }

    private bool MainLocked => _config.Locked || ModuleContext.LockedInEditor(PanelKey);
    private bool DetachedLocked(int tab) => _config.Locked || ModuleContext.LockedInEditor(DetachedKey(tab));

    /// <summary>The window being drawn, for its own frame (UI Suite's window looks).</summary>
    private string _lookKey = "chat";

    private const WindowFlags Flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
        | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse;

    /// <summary>A slanted window's bottom-right corner sits this far left of the rectangle's.</summary>
    private float SlantAtBottom(Vector2 size, float scale) => _config.Shape == ShapeSlanted ? SideInset(size, scale) : 0f;

    // ---- Tabs: order, pulling out and putting back ----------------------------------------------------------------

    /// <summary>Tabs in the chat box (not pulled out), in their order.</summary>
    private IEnumerable<int> DockedTabs() => _config.TabOrder.Where(t => !_config.Detached.Any(d => d.Tab == t));

    private sealed class View { public float Scroll; public int NewBelow; }
    private readonly Dictionary<int, View> _views = new();
    private View ViewOf(int key) => _views.TryGetValue(key, out var v) ? v : _views[key] = new View();
    /// <summary>The chat box's own view (its tabs share one scroll); pulled-out tabs have their own, keyed by tab.</summary>
    private View MainView => ViewOf(-1);

    private Vector2 _mouse;
    private bool _down, _pressed, _released;
    private bool _mainVisible;
    private Vector2 _mainMin, _mainMax, _headerMin, _headerMax;
    // Where each docked tab was drawn this frame, for dropping a tab between two others.
    private readonly List<(int Tab, float MinX, float MaxX, float MinY, float MaxY)> _tabSlots = new();
    private int _tabDrag = -1;
    private bool _tabDragging;
    private Vector2 _tabDragStart;

    private void SelectTab(int tab)
    {
        if (_config.Tab == tab)
            return;
        _config.Tab = tab;
        MainView.Scroll = 0;
        MainView.NewBelow = 0;
        Changed();
    }

    /// <summary>A tab was pressed in the chat box: select it, and drag it out or along if the mouse moves on.</summary>
    private void PressTab(int tab, Vector2 mouse)
    {
        SelectTab(tab);
        _tabDrag = tab;
        _tabDragging = false;
        _tabDragStart = mouse;
    }

    private void FinishTabDrag()
    {
        if (_tabDrag < 0)
            return;
        if (!_tabDragging && (_mouse - _tabDragStart).Length() > 8)
            _tabDragging = true;
        if (_tabDragging)
        {
            // The tab follows the mouse until it is dropped.
            var label = Tabs[_tabDrag];
            var font = _config.FontSize;
            var tw = SuiteText.Calc(label).X;
            var min = _mouse + new Vector2(-tw * 0.5f - font * 0.6f, -font * 0.9f);
            var max = min + new Vector2(tw + font * 1.2f, font * 1.6f);
            var overHeader = _mainVisible && Inside(_mouse, _headerMin, _headerMax);
            ChaosGate.Draw.RectFilled(min, max, new Vector4(Colours.Back * 1.2f, 0.85f), Round(4), foreground: true);
            ChaosGate.Draw.Rect(min, max, Accent, Round(4), 1.5f, foreground: true);
            SuiteText.Plain(min + new Vector2(font * 0.6f, font * 0.3f), new Vector4(Label, 1), label, TextFace, font, foreground: true);
            var hint = overHeader ? "Drop to move the tab here" : _mainVisible && Inside(_mouse, _mainMin, _mainMax) ? "" : "Drop to pull the tab out";
            if (hint.Length > 0)
                SuiteText.Plain(new Vector2(min.X, max.Y + 2), new Vector4(Label, 0.75f), hint, TextFace, font * 0.8f, foreground: true);
        }
        if (_released || !_down)
        {
            if (_tabDragging)
            {
                if (_mainVisible && Inside(_mouse, _headerMin, _headerMax))
                    Dock(_tabDrag, _mouse);
                else if (!_mainVisible || !Inside(_mouse, _mainMin, _mainMax))
                    PullOut(_tabDrag, _mouse);
            }
            _tabDrag = -1;
            _tabDragging = false;
        }
    }

    /// <summary>Puts a tab in the chat box (or moves it there), in front of the tab it was dropped on.</summary>
    private void Dock(int tab, Vector2 drop)
    {
        _config.Detached.RemoveAll(d => d.Tab == tab);
        // The first tab (in reading order, row by row) the drop lands before.
        var before = _tabSlots.Where(s => s.Tab != tab && (drop.Y < s.MinY || (drop.Y < s.MaxY && drop.X < (s.MinX + s.MaxX) * 0.5f)))
            .Select(s => s.Tab).DefaultIfEmpty(-1).First();
        var order = _config.TabOrder.Where(t => t != tab).ToList();
        var at = before >= 0 ? order.IndexOf(before) : -1;
        if (at < 0)
        {
            // After the last docked tab.
            var last = _tabSlots.Where(s => s.Tab != tab).Select(s => s.Tab).DefaultIfEmpty(-1).Last();
            at = last >= 0 ? order.IndexOf(last) + 1 : order.Count;
        }
        order.Insert(Math.Clamp(at, 0, order.Count), tab);
        _config.TabOrder = order.ToArray();
        SelectTab(tab);
        Restyle();
    }

    /// <summary>Pulls a tab out of the chat box into a window of its own at the mouse.</summary>
    internal void PullOut(int tab, Vector2 at)
    {
        if (_config.Detached.Any(d => d.Tab == tab) || DockedTabs().Count() <= 1)
            return;
        var disp = Vector2.Max(Ui.DisplaySize, Vector2.One);
        var (_, size) = Stock();
        var w = MathF.Max(260f, size.X * 0.8f);
        var h = MathF.Max(140f, size.Y * 0.6f);
        var p = Vector2.Clamp(at - new Vector2(w * 0.3f, _config.FontSize * 0.8f), Vector2.Zero, Vector2.Max(Vector2.Zero, disp - new Vector2(w, h)));
        _config.Detached.Add(new DetachedTab { Tab = tab, X = p.X / disp.X, Y = p.Y / disp.Y, Width = w, Height = h });
        if (_config.Tab == tab)
            SelectTab(DockedTabs().First());
        ViewOf(tab).Scroll = 0;
        Restyle();
    }

    internal void PutBack(int tab)
    {
        _config.Detached.RemoveAll(d => d.Tab == tab);
        Restyle();
    }

    // ---- Pulled-out tabs ------------------------------------------------------------------------------------------

    private sealed class DetState
    {
        public bool HoveredPrev;
        public DragKind Drag;
        public Vector2 DragStartMouse, DragStartValue;
        public float[]? Move;
    }
    private readonly Dictionary<int, DetState> _detState = new();
    private DetState StateOf(int tab) => _detState.TryGetValue(tab, out var s) ? s : _detState[tab] = new DetState();

    private static string DetachedWindow(int tab) => WindowName + ": " + Tabs[tab];
    private static string DetachedKey(int tab) => PanelKey + ": " + Tabs[tab];

    private (Vector2 Pos, Vector2 Size) DetachedStock(DetachedTab d)
    {
        var disp = Vector2.Max(Ui.DisplaySize, Vector2.One);
        var size = new Vector2(d.Width, d.Height);
        var pos = Vector2.Clamp(new Vector2(d.X * disp.X, d.Y * disp.Y), Vector2.Zero, Vector2.Max(Vector2.Zero, disp - new Vector2(60, 30)));
        return (pos, size);
    }

    // Pulled-out tabs place themselves like the chat box, so the HUD Layout Editor moves them and their clicks follow.
    private readonly HashSet<int> _publishedDetached = new();
    private void PublishDetached()
    {
        foreach (var tab in _publishedDetached.ToList())
            if (!_config.Detached.Any(d => d.Tab == tab))
            {
                AppDomain.CurrentDomain.SetData("HudEditor.SelfPlaced:" + DetachedKey(tab), null);
                _publishedDetached.Remove(tab);
            }
        foreach (var d in _config.Detached)
        {
            var (p, s) = DetachedStock(d);
            AppDomain.CurrentDomain.SetData("HudEditor.SelfPlaced:" + DetachedKey(d.Tab), new[] { p.X, p.Y, s.X, s.Y });
            _publishedDetached.Add(d.Tab);
            var mv = AppDomain.CurrentDomain.GetData("HudEditor.Move:" + DetachedKey(d.Tab)) as float[];
            StateOf(d.Tab).Move = mv is { Length: 4 } && mv.All(float.IsFinite) ? mv : null;
        }
    }

    private void ClearDetachedKeys()
    {
        foreach (var tab in _publishedDetached)
            AppDomain.CurrentDomain.SetData("HudEditor.SelfPlaced:" + DetachedKey(tab), null);
        _publishedDetached.Clear();
    }

    private void DrawDetached(DetachedTab d)
    {
        var st = StateOf(d.Tab);
        var (stockPos, stockSize) = DetachedStock(d);
        float offX = 0, offY = 0, scale = 1;
        if (st.Move != null)
        {
            if (st.Move[3] != 0)
            {
                st.HoveredPrev = false;
                return;
            }
            (offX, offY, scale) = (st.Move[0], st.Move[1], Math.Clamp(st.Move[2], 0.25f, 4f));
        }
        var pos = stockPos + new Vector2(offX, offY);
        var size = stockSize * scale;
        var font = _config.FontSize * scale * UiSuite.WindowLooks.Text("chat-tab");
        var headerH = MathF.Round(font * 1.6f);
        size.Y = MathF.Max(size.Y, headerH + font * 2);
        var mouse = _mouse;
        var inside = Inside(mouse, pos, pos + size);
        var pressedHere = _pressed && inside && st.HoveredPrev;
        var inset = SideInset(size, scale);

        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        var hovered = false;
        _lookKey = "chat-tab";
        if (Ui.Begin(DetachedWindow(d.Tab), Flags | UiSuite.ModuleContext.Pass(DetachedWindow(d.Tab))))
        {
            SuiteText.PushFont(TextFace, font);
            hovered = Ui.IsWindowHovered();
            DrawFrame(pos, size, scale, headerH);
            var hMin = pos + new Vector2(inset, 0);
            var hMax = pos + new Vector2(size.X - inset, headerH);
            var textY = hMin.Y + (headerH - font) * 0.5f - 1;
            DrawText(new Vector2(hMin.X + font * 0.6f, textY), new Vector4(Label, 1f), Tabs[d.Tab]);
            var tw = SuiteText.Calc(Tabs[d.Tab]).X;
            ChaosGate.Draw.RectFilled(new Vector2(hMin.X + font * 0.6f, hMax.Y - 3), new Vector2(hMin.X + font * 0.6f + tw, hMax.Y - 1), Accent, 1);
            // Put back: the button at the right of the title.
            var bMin = new Vector2(hMax.X - headerH, hMin.Y);
            var bHover = Inside(mouse, bMin, hMax) && st.HoveredPrev && st.Drag == DragKind.None;
            if (bHover)
            {
                ChaosGate.Draw.RectFilled(bMin + new Vector2(3), hMax - new Vector2(3), new Vector4(1, 1, 1, 0.08f), Round(4));
                XeroMods.Tips.Set("Put this tab back in the chat box (or drag its title onto the chat box's tabs)");
            }
            var c = (bMin + hMax) * 0.5f;
            var r = font * 0.28f;
            ChaosGate.Draw.Rect(c - new Vector2(r), c + new Vector2(r), new Vector4(Label, bHover ? 1f : 0.7f), 0, 1.5f);
            ChaosGate.Draw.Line(c - new Vector2(r, r * 0.2f), c + new Vector2(r, -r * 0.2f), new Vector4(Label, bHover ? 1f : 0.7f), 1.5f);
            if (pressedHere && Inside(mouse, bMin, hMax))
                PutBack(d.Tab);
            else if (pressedHere && Inside(mouse, hMin, hMax) && !DetachedLocked(d.Tab))
                (st.Drag, st.DragStartMouse, st.DragStartValue) = (DragKind.Move, mouse, stockPos);
            var bodyMin = new Vector2(pos.X + inset * 0.5f, pos.Y + headerH);
            var bodyMax = pos + size - new Vector2(inset * 0.5f, font * 0.3f);
            hovered |= DrawBody(ViewOf(d.Tab), d.Tab, bodyMin, bodyMax, font, mouse, pressedHere, st.HoveredPrev);
            if (!DetachedLocked(d.Tab))
                DrawGrip(pos + size - new Vector2(SlantAtBottom(size, scale), 0), scale, mouse, pressedHere, st.HoveredPrev,
                    st.Drag == DragKind.Resize, () => (st.Drag, st.DragStartMouse, st.DragStartValue) = (DragKind.Resize, mouse, stockSize));
            WindowFrames.Draw("chat-tab", pos, pos + size);
            WindowLooks.LookButton("chat-tab");
            SuiteText.PopFont();
        }
        Ui.End();
        Ui.PopStyleVar(2);
        st.HoveredPrev = hovered;

        if (st.Drag == DragKind.None)
            return;
        var delta = mouse - st.DragStartMouse;
        var disp = Vector2.Max(Ui.DisplaySize, Vector2.One);
        if (st.Drag == DragKind.Move)
        {
            var p = Vector2.Clamp(st.DragStartValue + delta, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - stockSize));
            d.X = p.X / disp.X;
            d.Y = p.Y / disp.Y;
        }
        else if (st.Drag == DragKind.Resize)
        {
            var s = Vector2.Max(st.DragStartValue + delta / scale, new Vector2(160, 80));
            d.Width = s.X;
            d.Height = s.Y;
        }
        if (_released || !_down)
        {
            // Dropped on the chat box's tabs: back in, where it was dropped.
            if (st.Drag == DragKind.Move && _mainVisible && Inside(mouse, _headerMin, _headerMax))
                Dock(d.Tab, mouse);
            else
                Changed();
            st.Drag = DragKind.None;
        }
    }

    private static bool Inside(Vector2 p, Vector2 min, Vector2 max) => p.X >= min.X && p.Y >= min.Y && p.X < max.X && p.Y < max.Y;

    /// <summary>Tabs drawn as the game's row of boxes (else as clean text tabs).</summary>
    private bool Original => _config.Style == 0;
    /// <summary>Automatic: the menu's colours, as UI Suite's other windows (Menu Colours' while it is on, else the
    /// game's menu teal).</summary>
    private bool Skinned => _config.ColourSource == 0;
    // The game's chat uses plain white highlights on black. With Menu Colours on, its accent; or your own colour.
    private Vector4 Accent => new(Colours.Accent, Skinned || _config.ColourSource == 2 ? 0.95f : 0.9f);
    private Vector3 Label => Colours.Label;
    private float Round(float r) => _config.Shape is ShapeRounded or ShapeBubbly ? r : 0;
    private void Txt(Vector2 at, Vector4 color, string text) => SuiteText.Plain(at, color with { W = color.W * _config.TextOpacity }, text, TextFace);

    private void DrawChevron(Vector2 center, float s, bool up, Vector4 color)
    {
        var h = s * 0.5f;
        if (up)
            ChaosGate.Draw.Triangle(center + new Vector2(-s, h * 0.6f), center + new Vector2(s, h * 0.6f), center + new Vector2(0, -h), color);
        else
            ChaosGate.Draw.Triangle(center + new Vector2(-s, -h * 0.6f), center + new Vector2(0, h), center + new Vector2(s, -h * 0.6f), color);
    }

    private bool Button(Vector2 min, Vector2 max, Vector2 mouse, bool pressedHere, out bool hover)
    {
        hover = Inside(mouse, min, max) && _hoveredPrev && _drag == DragKind.None;
        return pressedHere && Inside(mouse, min, max);
    }

    private void StartDrag(DragKind kind, Vector2 mouse, Vector2 value, bool onBar = false)
    {
        _drag = kind;
        _dragStartMouse = mouse;
        _dragStartValue = value;
        _dragOnBar = onBar;
    }

    // ---- Header ---------------------------------------------------------------------------------------------------

    /// <summary>The smallest the tabs' text gets before the tabs wrap onto another row.</summary>
    private const float TabShrink = 0.8f;
    private const int MaxTabRows = 3;

    /// <summary>How many rows the docked tabs take in <paramref name="room"/> (the header's width less its button),
    /// and how much their text is shrunk: down to <see cref="TabShrink"/> on one row, then wrapped.</summary>
    private (int Rows, float K) TabLayout(float room, float font)
    {
        var docked = DockedTabs().ToList();
        if (docked.Count == 0 || room <= 1)
            return (1, 1f);
        SuiteText.PushFont(TextFace, font);
        var widths = docked.Select(i => SuiteText.Calc(Tabs[i]).X).ToList();
        SuiteText.PopFont();
        if (Original)
        {
            // Equal boxes: as many rows as it takes for the widest label to fit its box.
            var widest = widths.Max();
            var gap = MathF.Max(1, font * 0.12f);
            for (var rows = 1; rows <= MaxTabRows; rows++)
            {
                var perRow = (docked.Count + rows - 1) / rows;
                var w = (room - gap * (perRow + 1)) / perRow;
                var k = Math.Clamp((w - 6) / Math.Max(1f, widest), 0.55f, 1f);
                if (k >= TabShrink || rows == MaxTabRows || perRow == 1)
                    return (rows, k);
            }
            return (1, 1f);
        }
        var need = widths.Sum(w => w + font * 0.7f) + font * 0.5f;
        var one = room / Math.Max(1f, need);
        if (one >= TabShrink)
            return (1, Math.Min(1f, one));
        // Wrapped at the smaller size: rows filled left to right.
        var kk = TabShrink;
        var rowsUsed = 1;
        var x = font * kk * 0.5f;
        foreach (var w in widths)
        {
            var item = (w + font * 0.7f) * kk;
            if (x + item > room && x > font * kk * 0.5f)
            {
                rowsUsed++;
                x = font * kk * 0.5f;
            }
            x += item;
        }
        if (rowsUsed > MaxTabRows)
            return (MaxTabRows, Math.Max(0.55f, kk * MaxTabRows / rowsUsed));
        return (rowsUsed, kk);
    }

    /// <summary>How far rounded corners push the tabs in, so their text stays inside the curve.</summary>
    private float CornerInset(Vector2 size, float scale, float rowH)
    {
        if (_config.Shape is not (ShapeRounded or ShapeBubbly))
            return 0f;
        var c = MathF.Max(0f, _config.Corner * scale);
        var r = _config.Shape == ShapeBubbly ? MathF.Max(c * 2.2f, MathF.Min(size.X, size.Y) * 0.22f) : c;
        r = MathF.Min(r, MathF.Min(size.X, size.Y) * 0.5f);
        // Where the curve is at the text's top (a quarter of a row down), less the padding the tabs already have.
        var dy = MathF.Max(0f, r - rowH * 0.25f);
        var edge = r - MathF.Sqrt(MathF.Max(0f, r * r - dy * dy));
        return MathF.Max(0f, edge - rowH * 0.2f);
    }

    private void DrawHeader(Vector2 min, Vector2 max, float font, Vector2 mouse, bool pressedHere, int rows, float k)
    {
        var rowH = (max.Y - min.Y) / Math.Max(1, rows);
        var used = false;
        if (Original)
            used = DrawOriginalTabs(min, max, font, mouse, pressedHere, rows, k);
        else
        {
        ChaosGate.Draw.Line(new Vector2(min.X + 6, max.Y - 0.5f), new Vector2(max.X - 6, max.Y - 0.5f), new Vector4(1, 1, 1, 0.08f));
        // The tabs' text follows the box: smaller as it narrows (to 80%), then onto more rows (TabLayout).
        var right = max.X - rowH;
        var fullFont = font;
        font *= k;
        SuiteText.PushFont(TextFace, font);
        var left = min.X + font * 0.5f;
        var x = left;
        var row = 0;
        _tabSlots.Clear();
        foreach (var i in DockedTabs())
        {
            var w = SuiteText.Calc(Tabs[i]).X;
            if (x + w + font * 0.35f > right && x > left && row < rows - 1)
            {
                row++;
                x = left;
            }
            var top = min.Y + row * rowH;
            var cMin = new Vector2(x - font * 0.35f, top + 2);
            var cMax = new Vector2(x + w + font * 0.35f, top + rowH - 2);
            if (cMax.X > right)
                break;
            _tabSlots.Add((i, cMin.X, cMax.X, cMin.Y, cMax.Y));
            ChatBox($"Tab{i}", $"Chat: {Tabs[i]}", cMin, cMax);
            var active = _config.Tab == i;
            if (Button(cMin, cMax, mouse, pressedHere, out var hover))
            {
                used = true;
                PressTab(i, mouse);
            }
            if (hover && !active)
                ChaosGate.Draw.RectFilled(cMin, cMax, new Vector4(1, 1, 1, 0.06f), 4);
            var color = active ? new Vector4(Label, 0.95f) : new Vector4(Label * 0.82f, hover ? 0.9f : 0.62f);
            DrawText(new Vector2(x, top + (rowH - font) * 0.5f - 1), color, Tabs[i]);
            if (active)
                ChaosGate.Draw.RectFilled(new Vector2(x, top + rowH - 3), new Vector2(x + w, top + rowH - 1), Accent, 1);
            x = cMax.X + font * 0.35f;
        }
        SuiteText.PopFont();
        font = fullFont;
        }
        // Collapse button, on the first row.
        var bMin = new Vector2(max.X - rowH, min.Y);
        var bMax = new Vector2(max.X, min.Y + rowH);
        ChatBox("Collapse", "Chat: Collapse", bMin, bMax);
        if (Button(bMin, bMax, mouse, pressedHere, out var bh))
        {
            used = true;
            ToggleCollapsed();
        }
        if (bh)
            ChaosGate.Draw.RectFilled(bMin + new Vector2(3), bMax - new Vector2(3), new Vector4(1, 1, 1, 0.08f), Round(4));
        DrawChevron((bMin + bMax) * 0.5f, font * 0.32f, false, new Vector4(Label, bh ? 1f : 0.7f));
        if (!used && pressedHere && Inside(mouse, min, max))
            StartDrag(DragKind.Pending, mouse, Vector2.Zero);
    }

    // The game's tabs: equal boxes in rows, the chosen one lit, text centred.
    private bool DrawOriginalTabs(Vector2 min, Vector2 max, float font, Vector2 mouse, bool pressedHere, int rows, float k)
    {
        var rowH = (max.Y - min.Y) / Math.Max(1, rows);
        var used = false;
        var gap = MathF.Max(1, font * 0.12f);
        var right = max.X - rowH;
        var docked = DockedTabs().ToList();
        var perRow = Math.Max(1, (docked.Count + rows - 1) / Math.Max(1, rows));
        var w = (right - min.X - gap * (perRow + 1)) / perRow;
        // The labels follow the box: smaller as the tabs narrow, then onto more rows (TabLayout), then cut.
        font *= k;
        SuiteText.PushFont(TextFace, font);
        _tabSlots.Clear();
        for (var n = 0; n < docked.Count; n++)
        {
            var i = docked[n];
            var row = n / perRow;
            var col = n % perRow;
            var top = min.Y + row * rowH;
            var cMin = new Vector2(min.X + gap + col * (w + gap), top + gap);
            var cMax = new Vector2(cMin.X + w, top + rowH - gap);
            _tabSlots.Add((i, cMin.X, cMax.X, cMin.Y, cMax.Y));
            var active = _config.Tab == i;
            if (Button(cMin, cMax, mouse, pressedHere, out var hover))
            {
                used = true;
                PressTab(i, mouse);
            }
            var tint = Colours.Accent;
            var fill = active ? new Vector4(tint, Skinned ? 0.38f : 0.22f) : new Vector4(1, 1, 1, hover ? 0.12f : 0.06f);
            ChaosGate.Draw.RectFilled(cMin, cMax, fill);
            if (active)
                ChaosGate.Draw.Rect(cMin, cMax, new Vector4(tint, Skinned ? 0.85f : 0.45f));
            var label = Fit(Tabs[i], w - 4);
            var tw = SuiteText.Calc(label).X;
            DrawText(new Vector2((cMin.X + cMax.X - tw) * 0.5f, top + (rowH - font) * 0.5f - 1), active ? new Vector4(Label, 1) : new Vector4(Label * 0.85f, hover ? 0.95f : 0.7f), label);
        }
        SuiteText.PopFont();
        return used;
    }

    private void DrawCollapsedBar(Vector2 min, Vector2 max, float font, Vector2 mouse, bool pressedHere)
    {
        var h = max.Y - min.Y;
        var textY = min.Y + (h - font) * 0.5f - 1;
        var x = min.X + font * 0.6f;
        DrawText(new Vector2(x, textY), Accent, "Chat");
        x += SuiteText.Calc("Chat").X + font * 0.5f;
        if (_unread > 0)
        {
            var label = _unread > 99 ? "99+" : _unread.ToString();
            var w = SuiteText.Calc(label).X;
            var bMin = new Vector2(x, min.Y + h * 0.2f);
            var bMax = new Vector2(x + w + font * 0.7f, max.Y - h * 0.2f);
            ChaosGate.Draw.RectFilled(bMin, bMax, Accent with { W = 0.9f }, Round((bMax.Y - bMin.Y) * 0.5f));
            Txt(new Vector2(bMin.X + font * 0.35f, textY), new Vector4(0.03f, 0.04f, 0.07f, 1), label);
            x = bMax.X + font * 0.5f;
        }
        // The newest line, shortened to fit.
        var msgs = _chat.Messages;
        if (msgs.Count > 0)
        {
            var m = msgs[^1];
            var text = m.IsSystem || m.Name.Length == 0 ? StripCodes(m.Text) : $"{m.Name}: {m.Text}";
            var room = max.X - h - x - font * 0.3f;
            DrawText(new Vector2(x, textY), ChannelColor(m) with { W = 0.7f }, Fit(text, room));
        }
        var bMin2 = new Vector2(max.X - h, min.Y);
        var hover = Inside(mouse, min, max) && _hoveredPrev;
        DrawChevron((bMin2 + max) * 0.5f, font * 0.32f, true, new Vector4(Label, hover ? 1f : 0.7f));
        if (pressedHere && Inside(mouse, min, max))
            StartDrag(DragKind.Pending, mouse, Vector2.Zero, onBar: true);
    }

    private static string Fit(string text, float room)
    {
        if (room <= 0)
            return "";
        if (SuiteText.Calc(text).X <= room)
            return text;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (SuiteText.Calc(text[..mid] + "...").X <= room)
                lo = mid;
            else
                hi = mid - 1;
        }
        return lo == 0 ? "" : text[..lo] + "...";
    }

    // ---- Messages -------------------------------------------------------------------------------------------------

    private bool DrawBody(View view, int tab, Vector2 min, Vector2 max, float font, Vector2 mouse, bool pressedHere, bool hoveredPrev)
    {
        var size = max - min;
        if (size.X <= 4 || size.Y <= 4)
            return false;
        var pad = new Vector2(font * 0.55f, font * 0.3f);
        var width = size.X - pad.X * 2 - font * 0.4f;
        var lineH = MathF.Round(font * 1.28f);
        var key = (MathF.Round(width), font, _styleStamp);
        if (key != _layoutKey)
        {
            _layoutKey = key;
            if (!_layouts.TryGetValue(key, out var cached))
            {
                if (_layouts.Count >= 6)
                    _layouts.Clear();
                _layouts[key] = cached = new Dictionary<ChatMessage, List<Line>>();
            }
            _layout = cached;
        }

        // Lines of the visible tab, oldest first.
        var lines = new List<Line>();
        foreach (var m in _chat.Messages)
            if (Filter(tab, m))
                lines.AddRange(LayoutOf(m, width));
        if (_layout.Count > 4096)
            _layout.Clear();

        var total = lines.Count * lineH;
        var viewH = size.Y - pad.Y * 2;
        var maxScroll = Math.Max(0, total - viewH);
        var hovered = false;
        Ui.CursorScreenPos = min;
        if (Ui.BeginChild("lines", size, ChildFlags.None, WindowFlags.NoScrollbar | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoNav))
        {
            hovered = Ui.IsWindowHovered();
            if (hovered || (Inside(mouse, min, max) && hoveredPrev))
                foreach (var d in _wheel)
                    view.Scroll += d / 120f * lineH * 3;
            view.Scroll = Math.Clamp(view.Scroll, 0, maxScroll);
            if (view.Scroll <= 0.5f)
                view.NewBelow = 0;

            if (lines.Count == 0)
            {
                var msg = _chat.Status == "working" ? (_chat.Messages.Count == 0 ? "No messages yet." : "No messages in this tab.") : _chat.Status;
                Txt(min + pad, new Vector4(0.7f, 0.73f, 0.8f, 0.55f), msg);
            }
            var y = max.Y - pad.Y - lineH + view.Scroll;
            for (var i = lines.Count - 1; i >= 0 && y > min.Y - lineH; i--, y -= lineH)
            {
                if (y > max.Y)
                    continue;
                foreach (var r in lines[i].Runs)
                    DrawText(new Vector2(min.X + pad.X + r.X, y), r.Color, r.Text);
            }

            // Scrolled up: a bar to jump back to the newest line.
            if (view.Scroll > 0.5f)
            {
                var label = view.NewBelow > 0 ? $"{view.NewBelow} new" : "Latest";
                var w = SuiteText.Calc(label).X + font * 1.6f;
                var pMin = new Vector2(max.X - w - font * 0.6f, max.Y - lineH - font * 0.25f);
                var pMax = new Vector2(max.X - font * 0.6f, max.Y - font * 0.25f);
                var ph = Inside(mouse, pMin, pMax);
                ChaosGate.Draw.RectFilled(pMin, pMax, Accent with { W = ph ? 0.95f : 0.8f }, Round((pMax.Y - pMin.Y) * 0.5f));
                DrawChevron(new Vector2(pMin.X + font * 0.6f, (pMin.Y + pMax.Y) * 0.5f), font * 0.22f, false, new Vector4(0.03f, 0.04f, 0.07f, 1));
                Txt(new Vector2(pMin.X + font * 1.1f, pMin.Y + (pMax.Y - pMin.Y - font) * 0.5f - 1), new Vector4(0.03f, 0.04f, 0.07f, 1), label);
                if (pressedHere && ph)
                {
                    view.Scroll = 0;
                    view.NewBelow = 0;
                }
            }
            // Thin scroll position mark.
            if (maxScroll > 0)
            {
                var trackH = size.Y - 8;
                var thumbH = Math.Max(font, trackH * viewH / total);
                var t = 1 - view.Scroll / maxScroll;
                var ty = min.Y + 4 + (trackH - thumbH) * t;
                ChaosGate.Draw.RectFilled(new Vector2(max.X - 4, ty), new Vector2(max.X - 2, ty + thumbH), new Vector4(1, 1, 1, 0.18f), 1);
            }
        }
        Ui.EndChild();
        return hovered;
    }

    private List<Line> LayoutOf(ChatMessage m, float width)
    {
        if (_layout.TryGetValue(m, out var l))
            return l;
        var runs = new List<(string, Vector4)>();
        var color = ChannelColor(m);
        if (_config.Timestamps && m.HasTime)
            runs.Add(($"{m.Hour:00}:{m.Minute:00} ", Original ? new Vector4(1f, 1f, 0f, 1f) : new Vector4(0.95f, 0.85f, 0.45f, 0.75f)));
        if (_channelNumbers)
            runs.Add(($"<{m.Channel},{m.Kind}> ", new Vector4(0.6f, 0.6f, 0.6f, 1)));
        if (m.IsSystem)
            runs.AddRange(ColorCodes(m.Text, color));
        else
        {
            if (_config.ShowChannelTag && m.Channel < ChannelTags.Length && m.Channel != 0)
                runs.Add((ChannelTags[m.Channel], color with { W = 0.7f }));
            if (m.Name.Length > 0)
                runs.Add((m.Name + ": ", _config.NamesInChannelColor ? (Original ? color : Brighter(color)) : V(_config.NameColor)));
            runs.Add((m.Text, color));
        }
        l = Wrap(runs, width);
        _layout[m] = l;
        return l;
    }

    private static Vector4 Brighter(Vector4 c) => new(c.X + (1 - c.X) * 0.35f, c.Y + (1 - c.Y) * 0.35f, c.Z + (1 - c.Z) * 0.35f, c.W);

    // The game marks colours in its own texts with #Y (yellow), #R, #G, #B, #W (back to normal) and so on.
    private static readonly Dictionary<char, Vector4> Codes = new()
    {
        ['Y'] = new(1f, 0.86f, 0.35f, 1), ['R'] = new(1f, 0.45f, 0.45f, 1), ['G'] = new(0.5f, 0.95f, 0.55f, 1),
        ['B'] = new(0.5f, 0.7f, 1f, 1), ['C'] = new(0.5f, 0.95f, 0.95f, 1), ['P'] = new(1f, 0.6f, 0.9f, 1),
        ['O'] = new(1f, 0.7f, 0.35f, 1),
    };

    private static IEnumerable<(string, Vector4)> ColorCodes(string text, Vector4 normal)
    {
        var sb = new StringBuilder();
        var color = normal;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '#' && i + 1 < text.Length && (text[i + 1] == 'W' || Codes.ContainsKey(text[i + 1])))
            {
                if (sb.Length > 0)
                    yield return (sb.ToString(), color);
                sb.Clear();
                color = text[i + 1] == 'W' ? normal : Codes[text[i + 1]];
                i++;
                continue;
            }
            sb.Append(text[i]);
        }
        if (sb.Length > 0)
            yield return (sb.ToString(), color);
    }

    private static string StripCodes(string text) => string.Concat(ColorCodes(text, default).Select(r => r.Item1));

    private static List<Line> Wrap(List<(string Text, Vector4 Color)> runs, float width)
    {
        var lines = new List<Line> { new() };
        float x = 0;
        foreach (var (text, color) in runs)
        {
            foreach (var word in Words(text))
            {
                var w = SuiteText.Calc(word).X;
                if (x > 0 && x + w > width && word.Trim().Length > 0)
                {
                    lines.Add(new Line());
                    x = 0;
                }
                if (x == 0 && w > width)
                {
                    // A word longer than the line: break it by characters.
                    var part = new StringBuilder();
                    foreach (var ch in word)
                    {
                        var next = part.ToString() + ch;
                        if (part.Length > 0 && SuiteText.Calc(next).X > width)
                        {
                            lines[^1].Runs.Add(new Run(part.ToString(), color, 0));
                            lines.Add(new Line());
                            part.Clear();
                        }
                        part.Append(ch);
                    }
                    var rest = part.ToString();
                    lines[^1].Runs.Add(new Run(rest, color, 0));
                    x = SuiteText.Calc(rest).X;
                    continue;
                }
                if (x == 0 && word.Trim().Length == 0)
                    continue;
                lines[^1].Runs.Add(new Run(word, color, x));
                x += w;
            }
        }
        return lines;
    }

    // Words with their trailing spaces.
    private static IEnumerable<string> Words(string text)
    {
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ' && (i + 1 == text.Length || text[i + 1] != ' '))
            {
                yield return text[start..(i + 1)];
                start = i + 1;
            }
        }
        if (start < text.Length)
            yield return text[start..];
    }

    // ---- Input line -----------------------------------------------------------------------------------------------

    /// <summary>Chat runs its own clicks (tabs drag, the field takes the caret): Virtual Hitboxes only shows its boxes.</summary>
    private static void ChatBox(string id, string label, Vector2 min, Vector2 max) =>
        VirtualHitboxes.VirtualHitboxesLink.Publish("UiSuite", "Chat", id, label, min, max, "UiSuite/" + WindowName, null, 0,
            VirtualHitboxes.VirtualHitboxesLink.FlagSelfClick | VirtualHitboxes.VirtualHitboxesLink.FlagSelfHover);

    private void DrawInput(Vector2 min, Vector2 max, float font, Vector2 mouse, bool pressedHere, double now)
    {
        var h = max.Y - min.Y;
        var padX = font * 0.45f;
        var chipW = font * 1.45f;
        var fieldMin = new Vector2(min.X + padX, min.Y + h * 0.14f);
        var rightPad = MainLocked ? padX : font * 1.0f;
        var fieldMax = new Vector2(max.X - rightPad - Channels.Length * (chipW + 3) - font * 0.4f, max.Y - h * 0.2f);
        var typing = _wasTyping;

        ChatBox("Input", "Chat: Input", fieldMin, fieldMax);
        var fieldHover = Inside(mouse, fieldMin, fieldMax) && _hoveredPrev;
        ChaosGate.Draw.RectFilled(fieldMin, fieldMax, new Vector4(0, 0, 0, typing ? 0.45f : fieldHover ? 0.32f : 0.25f), Round(4));
        if (typing)
            ChaosGate.Draw.Rect(fieldMin, fieldMax, Accent with { W = 0.6f }, Round(4));
        var textX = fieldMin.X + font * 0.45f;
        var textY = fieldMin.Y + (fieldMax.Y - fieldMin.Y - font) * 0.5f - 1;
        var room = fieldMax.X - textX - font * 0.4f;
        if (typing)
        {
            var mirror = _mirror.ToString();
            var text = _chat.ReadInput() ?? mirror;
            var caret = text == mirror ? Math.Clamp(_caret, 0, text.Length) : text.Length;
            var caretX = SuiteText.Calc(text[..caret]).X;
            var shift = Math.Max(0, caretX - room);
            // Show the part around the caret.
            var shown = text;
            var cut = 0;
            while (shift > 0 && cut < text.Length && SuiteText.Calc(text[..cut]).X < shift)
                cut++;
            if (cut > 0)
            {
                shown = text[cut..];
                caretX -= SuiteText.Calc(text[..cut]).X;
            }
            DrawText(new Vector2(textX, textY), new Vector4(0.96f, 0.97f, 1f, 1f), Fit(shown, room + font));
            if ((int)(now * 2) % 2 == 0)
                ChaosGate.Draw.Line(new Vector2(textX + caretX + 1, textY + 1), new Vector2(textX + caretX + 1, textY + font + 1), new Vector4(1, 1, 1, 0.85f), 1.5f);
        }
        else
        {
            var hint = _chat.Hooked ? "Press Enter or click here to chat" : "Chat is not connected: " + _chat.Status;
            Txt(new Vector2(textX, textY), new Vector4(0.75f, 0.78f, 0.85f, 0.42f), Fit(hint, room));
            if (pressedHere && Inside(mouse, fieldMin, fieldMax) && _chat.Hooked)
                PressEnter();
        }

        // Channel buttons: type the game's channel command (/a, /p, /w, /t) into the input.
        var x = fieldMax.X + font * 0.4f;
        for (var i = 0; i < Channels.Length; i++)
        {
            var cMin = new Vector2(x, fieldMin.Y);
            var cMax = new Vector2(x + chipW, fieldMax.Y);
            var ch = new ChatMessage("", "", (byte)i, 0, false, 0, 0, 0);
            var color = ChannelColor(ch);
            if (Button(cMin, cMax, mouse, pressedHere, out var hover) && _chat.Hooked)
                TypeIntoGame(Channels[i].Command);
            ChaosGate.Draw.RectFilled(cMin, cMax, color with { W = hover ? 0.3f : 0.14f }, Round(4));
            var tw = SuiteText.Calc(Channels[i].Label).X;
            Txt(new Vector2((cMin.X + cMax.X - tw) * 0.5f, textY), color with { W = hover ? 1f : 0.85f }, Channels[i].Label);
            if (hover)
                XeroMods.Tips.Set(i switch
                {
                    0 => "Area chat (/a)",
                    1 => "Party chat (/p)",
                    2 => "World chat (/w)",
                    _ => "Tell (/t name message; needs Direct Input in the game's Chat options)",
                });
            x = cMax.X + 3;
        }
    }

    private void DrawGrip(Vector2 corner, float scale, Vector2 mouse, bool pressedHere, bool hoveredPrev, bool active, Action start)
    {
        var sz = 11f * Math.Max(scale, 0.8f);
        var a = corner - new Vector2(2, 2);
        var hover = Inside(mouse, corner - new Vector2(sz + 2), corner) && hoveredPrev;
        var c = new Vector4(Label, hover || active ? 0.5f : 0.18f);
        ChaosGate.Draw.Line(a - new Vector2(sz, 0), a - new Vector2(0, sz), c, 1.2f);
        ChaosGate.Draw.Line(a - new Vector2(sz * 0.55f, 0), a - new Vector2(0, sz * 0.55f), c, 1.2f);
        if (pressedHere && hover)
            start();
    }
}
