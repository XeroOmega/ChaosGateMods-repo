using System.Numerics;
using System.Text;
using ChaosGate;

namespace ChatboxReplacer;

public sealed partial class Plugin
{
    internal static readonly string[] Tabs = { "All", "Area", "Party", "World", "Tell", "System" };
    private static readonly string[] ChannelTags = { "[A] ", "[P] ", "[W] ", "[T] " };
    private static readonly (string Label, string Command)[] Channels = { ("A", "/a "), ("P", "/p "), ("W", "/w "), ("T", "/t ") };

    private float _scroll;
    private int _newBelow;
    private double _lastInteraction;
    private bool _prevDown, _hoveredPrev;

    private enum DragKind { None, Pending, Move, Resize }
    private DragKind _drag;
    private Vector2 _dragStartMouse, _dragStartValue;
    private bool _dragOnBar;

    // Wrapped lines per message, rebuilt when the width, font size or colours change.
    private readonly Dictionary<ChatMessage, List<Line>> _layout = new();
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
        var now = _ctx.Game.Time;
        var (stockPos, stockSize) = Stock();
        // Tell the HUD Layout Editor where the box is, so it can move and size it (it sends the move back).
        AppDomain.CurrentDomain.SetData(SelfPlacedKey, new[] { stockPos.X, stockPos.Y, stockSize.X, stockSize.Y });

        // Only in a town or field, where the game draws its chat.
        if (!_chat.Active && !_ctx.Game.OverlayMenuOpen)
        {
            _hovered = _hoveredPrev = false;
            _drag = DragKind.None;
            _wheel.Clear();
            return;
        }
        float offX = 0, offY = 0, scale = 1;
        if (_move != null)
        {
            if (_move[3] != 0)
            {
                _hovered = _hoveredPrev = false;
                return;
            }
            (offX, offY, scale) = (_move[0], _move[1], Math.Clamp(_move[2], 0.25f, 4f));
        }
        var pos = stockPos + new Vector2(offX, offY);
        var size = stockSize * scale;
        var font = _config.FontSize * scale;
        var collapsed = EffectiveCollapsed(now);
        var headerH = MathF.Round(font * 1.7f);
        var inputH = MathF.Round(font * 1.85f);
        var height = collapsed ? headerH : Math.Max(size.Y, headerH + inputH + font * 2);
        var winSize = new Vector2(size.X, height);
        // Collapsed, the bar sits where the box's bottom edge was, so it folds down toward the input line.
        if (collapsed && _config.CollapseToBottom)
            pos.Y += Math.Max(size.Y, headerH + inputH + font * 2) - headerH;

        // Mouse, polled: the box draws its own controls.
        var mouse = Ui.MousePos;
        var down = _ctx.Game.IsFocused && GetAsyncKeyState(VK_LBUTTON) < 0;
        var pressed = down && !_prevDown;
        var released = !down && _prevDown;
        _prevDown = down;
        var inside = Inside(mouse, pos, pos + winSize);
        var pressedHere = pressed && inside && _hoveredPrev;
        if (pressedHere || (inside && _hoveredPrev))
            _lastInteraction = now;

        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(winSize, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        const WindowFlags flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
            | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse;
        var hovered = false;
        if (Ui.Begin(WindowName, flags))
        {
            Ui.PushFont(Font.Body, font);
            hovered = Ui.IsWindowHovered();
            DrawFrame(pos, winSize, scale, headerH);
            var headerMax = pos + new Vector2(winSize.X, headerH);
            if (collapsed)
                DrawCollapsedBar(pos, headerMax, font, mouse, pressedHere);
            else
            {
                DrawHeader(pos, headerMax, font, mouse, pressedHere);
                var bodyMin = new Vector2(pos.X, headerMax.Y);
                var bodyMax = new Vector2(pos.X + winSize.X, pos.Y + winSize.Y - inputH);
                hovered |= DrawBody(bodyMin, bodyMax, font, scale, mouse, pressedHere);
                DrawInput(new Vector2(pos.X, bodyMax.Y), pos + winSize, font, mouse, pressedHere, now);
                if (!_config.Locked)
                    DrawGrip(pos + winSize, scale, mouse, pressedHere);
            }
            Ui.PopFont();
        }
        Ui.End();
        Ui.PopStyleVar(2);
        _hovered = hovered || (inside && _drag != DragKind.None);
        _hoveredPrev = hovered;

        // Header drag moves the box, the corner grip sizes it; a click on the collapsed bar opens it.
        if (_drag != DragKind.None)
        {
            var delta = mouse - _dragStartMouse;
            if (_drag == DragKind.Pending && delta.Length() > 4 && !_config.Locked)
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
            if (released || !down)
            {
                if (_drag == DragKind.Pending && _dragOnBar)
                    ToggleCollapsed();
                else if (_drag is DragKind.Move or DragKind.Resize)
                    Changed();
                _drag = DragKind.None;
            }
        }
        while (_wheel.TryDequeue(out _)) { }
    }

    private static bool Inside(Vector2 p, Vector2 min, Vector2 max) => p.X >= min.X && p.Y >= min.Y && p.X < max.X && p.Y < max.Y;

    private bool Original => _config.Style == 0;
    private bool Skinned => _config.FollowMenuColours && _skin.Active;
    // The game's chat uses plain white highlights on black. With Menu Colours on, its accent and background are used.
    private Vector4 Accent => Skinned ? new Vector4(_skin.Accent, 0.95f) : new Vector4(1, 1, 1, 0.9f);
    private Vector4 Backdrop(float a) => Skinned ? new Vector4(_skin.Background, a)
        : Original ? new Vector4(0, 0, 0, a) : new Vector4(0.035f, 0.045f, 0.07f, a);
    private float Round(float r) => Original ? 0 : r;

    private void DrawFrame(Vector2 pos, Vector2 size, float scale, float headerH)
    {
        var a = Skinned ? _config.SkinOpacity : _config.Opacity;
        if (Skinned)
        {
            // Like Menu Colours' menu windows: the skin's dark plate, a lighter title strip, its bevel-coloured edge.
            var plate = _skin.Plate;
            var top = Vector3.Min(plate * 1.35f + new Vector3(0.01f), Vector3.One);
            var max = pos + size;
            ChaosGate.Draw.Gradient(pos, max, new Vector4(top, a), new Vector4(top, a), new Vector4(plate, a), new Vector4(plate, a));
            var hMax = new Vector2(max.X, MathF.Min(pos.Y + headerH, max.Y));
            var ha = MathF.Max(a, 0.75f);
            var hTop = Vector3.Min(plate * 2.4f + new Vector3(0.02f), Vector3.One);
            var hBottom = Vector3.Min(plate * 1.4f + new Vector3(0.01f), Vector3.One);
            ChaosGate.Draw.Gradient(pos, hMax, new Vector4(hTop, ha), new Vector4(hTop, ha), new Vector4(hBottom, ha), new Vector4(hBottom, ha));
            if (hMax.Y < max.Y - 1)
                ChaosGate.Draw.Line(new Vector2(pos.X + 1, hMax.Y), new Vector2(max.X - 1, hMax.Y), new Vector4(_skin.Accent, 0.8f), 1f);
            ChaosGate.Draw.Rect(pos + new Vector2(0.5f), max - new Vector2(0.5f), new Vector4(_skin.Edge, 0.9f), 0, 1.5f);
            return;
        }
        if (Original)
        {
            // Like the game's flat chat window: black at the chosen opacity, square, no border.
            ChaosGate.Draw.RectFilled(pos, pos + size, Backdrop(a));
            return;
        }
        var r = 6f * scale;
        ChaosGate.Draw.RectFilled(pos, pos + size, Backdrop(a), r);
        ChaosGate.Draw.Rect(pos + new Vector2(0.5f), pos + size - new Vector2(0.5f), Accent with { W = 0.28f * MathF.Max(a, 0.4f) }, r, 1f);
    }

    private void DrawText(Vector2 at, Vector4 color, string text)
    {
        if (_config.TextShadow)
            ChaosGate.Draw.Text(at + new Vector2(1, 1), new Vector4(0, 0, 0, 0.75f * color.W), text);
        ChaosGate.Draw.Text(at, color, text);
    }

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

    private void DrawHeader(Vector2 min, Vector2 max, float font, Vector2 mouse, bool pressedHere)
    {
        var h = max.Y - min.Y;
        var used = false;
        if (Original)
            used = DrawOriginalTabs(min, max, font, mouse, pressedHere);
        else
        {
        ChaosGate.Draw.Gradient(min, max, new Vector4(1, 1, 1, 0.06f), new Vector4(1, 1, 1, 0.02f), new Vector4(1, 1, 1, 0.0f), new Vector4(1, 1, 1, 0.0f));
        ChaosGate.Draw.Line(new Vector2(min.X + 6, max.Y - 0.5f), new Vector2(max.X - 6, max.Y - 0.5f), new Vector4(1, 1, 1, 0.08f));
        var x = min.X + font * 0.5f;
        var textY = min.Y + (h - font) * 0.5f - 1;
        for (var i = 0; i < Tabs.Length; i++)
        {
            var w = Ui.CalcTextSize(Tabs[i]).X;
            var cMin = new Vector2(x - font * 0.35f, min.Y + 2);
            var cMax = new Vector2(x + w + font * 0.35f, max.Y - 2);
            if (cMax.X > max.X - h)
                break;
            var active = _config.Tab == i;
            if (Button(cMin, cMax, mouse, pressedHere, out var hover))
            {
                used = true;
                if (!active)
                {
                    _config.Tab = i;
                    _scroll = 0;
                    _newBelow = 0;
                    Changed();
                }
            }
            if (hover && !active)
                ChaosGate.Draw.RectFilled(cMin, cMax, new Vector4(1, 1, 1, 0.06f), 4);
            var color = active ? new Vector4(1, 1, 1, 0.95f) : new Vector4(0.75f, 0.78f, 0.84f, hover ? 0.9f : 0.62f);
            DrawText(new Vector2(x, textY), color, Tabs[i]);
            if (active)
                ChaosGate.Draw.RectFilled(new Vector2(x, max.Y - 3), new Vector2(x + w, max.Y - 1), Accent, 1);
            x = cMax.X + font * 0.35f;
        }
        }
        // Collapse button.
        var bMin = new Vector2(max.X - h, min.Y);
        if (Button(bMin, max, mouse, pressedHere, out var bh))
        {
            used = true;
            ToggleCollapsed();
        }
        if (bh)
            ChaosGate.Draw.RectFilled(bMin + new Vector2(3), max - new Vector2(3), new Vector4(1, 1, 1, 0.08f), Round(4));
        DrawChevron((bMin + max) * 0.5f, font * 0.32f, false, new Vector4(0.85f, 0.88f, 0.94f, bh ? 1f : 0.7f));
        if (!used && pressedHere && Inside(mouse, min, max))
            StartDrag(DragKind.Pending, mouse, Vector2.Zero);
    }

    // The game's tabs: equal boxes in a row, the chosen one lit, text centred.
    private bool DrawOriginalTabs(Vector2 min, Vector2 max, float font, Vector2 mouse, bool pressedHere)
    {
        var h = max.Y - min.Y;
        var used = false;
        var gap = MathF.Max(1, font * 0.12f);
        var right = max.X - h;
        var w = (right - min.X - gap * (Tabs.Length + 1)) / Tabs.Length;
        var textY = min.Y + (h - font) * 0.5f - 1;
        for (var i = 0; i < Tabs.Length; i++)
        {
            var cMin = new Vector2(min.X + gap + i * (w + gap), min.Y + gap);
            var cMax = new Vector2(cMin.X + w, max.Y - gap);
            var active = _config.Tab == i;
            if (Button(cMin, cMax, mouse, pressedHere, out var hover))
            {
                used = true;
                if (!active)
                {
                    _config.Tab = i;
                    _scroll = 0;
                    _newBelow = 0;
                    Changed();
                }
            }
            var tint = Skinned ? _skin.Accent : Vector3.One;
            var fill = active ? new Vector4(tint, Skinned ? 0.38f : 0.22f) : new Vector4(1, 1, 1, hover ? 0.12f : 0.06f);
            ChaosGate.Draw.RectFilled(cMin, cMax, fill);
            if (active)
                ChaosGate.Draw.Rect(cMin, cMax, new Vector4(tint, Skinned ? 0.85f : 0.45f));
            var label = Fit(Tabs[i], w - 4);
            var tw = Ui.CalcTextSize(label).X;
            DrawText(new Vector2((cMin.X + cMax.X - tw) * 0.5f, textY), active ? new Vector4(1, 1, 1, 1) : new Vector4(0.8f, 0.8f, 0.8f, hover ? 0.95f : 0.7f), label);
        }
        return used;
    }

    private void DrawCollapsedBar(Vector2 min, Vector2 max, float font, Vector2 mouse, bool pressedHere)
    {
        var h = max.Y - min.Y;
        var textY = min.Y + (h - font) * 0.5f - 1;
        var x = min.X + font * 0.6f;
        DrawText(new Vector2(x, textY), Accent, "Chat");
        x += Ui.CalcTextSize("Chat").X + font * 0.5f;
        if (_unread > 0)
        {
            var label = _unread > 99 ? "99+" : _unread.ToString();
            var w = Ui.CalcTextSize(label).X;
            var bMin = new Vector2(x, min.Y + h * 0.2f);
            var bMax = new Vector2(x + w + font * 0.7f, max.Y - h * 0.2f);
            ChaosGate.Draw.RectFilled(bMin, bMax, Accent with { W = 0.9f }, Round((bMax.Y - bMin.Y) * 0.5f));
            ChaosGate.Draw.Text(new Vector2(bMin.X + font * 0.35f, textY), new Vector4(0.03f, 0.04f, 0.07f, 1), label);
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
        DrawChevron((bMin2 + max) * 0.5f, font * 0.32f, true, new Vector4(0.85f, 0.88f, 0.94f, hover ? 1f : 0.7f));
        if (pressedHere && Inside(mouse, min, max))
            StartDrag(DragKind.Pending, mouse, Vector2.Zero, onBar: true);
    }

    private static string Fit(string text, float room)
    {
        if (room <= 0)
            return "";
        if (Ui.CalcTextSize(text).X <= room)
            return text;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (Ui.CalcTextSize(text[..mid] + "...").X <= room)
                lo = mid;
            else
                hi = mid - 1;
        }
        return lo == 0 ? "" : text[..lo] + "...";
    }

    // ---- Messages -------------------------------------------------------------------------------------------------

    private bool DrawBody(Vector2 min, Vector2 max, float font, float scale, Vector2 mouse, bool pressedHere)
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
            _layout.Clear();
        }

        // Lines of the visible tab, oldest first.
        var lines = new List<Line>();
        foreach (var m in _chat.Messages)
            if (Filter(_config.Tab, m))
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
            if (hovered || (Inside(mouse, min, max) && _hoveredPrev))
                foreach (var d in _wheel)
                    _scroll += d / 120f * lineH * 3;
            _scroll = Math.Clamp(_scroll, 0, maxScroll);
            if (_scroll <= 0.5f)
                _newBelow = 0;

            if (lines.Count == 0)
            {
                var msg = _chat.Status == "working" ? (_chat.Messages.Count == 0 ? "No messages yet." : "No messages in this tab.") : _chat.Status;
                ChaosGate.Draw.Text(min + pad, new Vector4(0.7f, 0.73f, 0.8f, 0.55f), msg);
            }
            var y = max.Y - pad.Y - lineH + _scroll;
            for (var i = lines.Count - 1; i >= 0 && y > min.Y - lineH; i--, y -= lineH)
            {
                if (y > max.Y)
                    continue;
                foreach (var r in lines[i].Runs)
                    DrawText(new Vector2(min.X + pad.X + r.X, y), r.Color, r.Text);
            }

            // Scrolled up: a bar to jump back to the newest line.
            if (_scroll > 0.5f)
            {
                var label = _newBelow > 0 ? $"{_newBelow} new" : "Latest";
                var w = Ui.CalcTextSize(label).X + font * 1.6f;
                var pMin = new Vector2(max.X - w - font * 0.6f, max.Y - lineH - font * 0.25f);
                var pMax = new Vector2(max.X - font * 0.6f, max.Y - font * 0.25f);
                var ph = Inside(mouse, pMin, pMax);
                ChaosGate.Draw.RectFilled(pMin, pMax, Accent with { W = ph ? 0.95f : 0.8f }, Round((pMax.Y - pMin.Y) * 0.5f));
                DrawChevron(new Vector2(pMin.X + font * 0.6f, (pMin.Y + pMax.Y) * 0.5f), font * 0.22f, false, new Vector4(0.03f, 0.04f, 0.07f, 1));
                ChaosGate.Draw.Text(new Vector2(pMin.X + font * 1.1f, pMin.Y + (pMax.Y - pMin.Y - font) * 0.5f - 1), new Vector4(0.03f, 0.04f, 0.07f, 1), label);
                if (pressedHere && ph)
                {
                    _scroll = 0;
                    _newBelow = 0;
                }
            }
            // Thin scroll position mark.
            if (maxScroll > 0)
            {
                var trackH = size.Y - 8;
                var thumbH = Math.Max(font, trackH * viewH / total);
                var t = 1 - _scroll / maxScroll;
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
        if (_config.Debug)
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
                var w = Ui.CalcTextSize(word).X;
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
                        if (part.Length > 0 && Ui.CalcTextSize(next).X > width)
                        {
                            lines[^1].Runs.Add(new Run(part.ToString(), color, 0));
                            lines.Add(new Line());
                            part.Clear();
                        }
                        part.Append(ch);
                    }
                    var rest = part.ToString();
                    lines[^1].Runs.Add(new Run(rest, color, 0));
                    x = Ui.CalcTextSize(rest).X;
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

    private void DrawInput(Vector2 min, Vector2 max, float font, Vector2 mouse, bool pressedHere, double now)
    {
        var h = max.Y - min.Y;
        var padX = font * 0.45f;
        var chipW = font * 1.45f;
        var fieldMin = new Vector2(min.X + padX, min.Y + h * 0.14f);
        var rightPad = _config.Locked ? padX : font * 1.0f;
        var fieldMax = new Vector2(max.X - rightPad - Channels.Length * (chipW + 3) - font * 0.4f, max.Y - h * 0.2f);
        var typing = _wasTyping;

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
            var caretX = Ui.CalcTextSize(text[..caret]).X;
            var shift = Math.Max(0, caretX - room);
            // Show the part around the caret.
            var shown = text;
            var cut = 0;
            while (shift > 0 && cut < text.Length && Ui.CalcTextSize(text[..cut]).X < shift)
                cut++;
            if (cut > 0)
            {
                shown = text[cut..];
                caretX -= Ui.CalcTextSize(text[..cut]).X;
            }
            DrawText(new Vector2(textX, textY), new Vector4(0.96f, 0.97f, 1f, 1f), Fit(shown, room + font));
            if ((int)(now * 2) % 2 == 0)
                ChaosGate.Draw.Line(new Vector2(textX + caretX + 1, textY + 1), new Vector2(textX + caretX + 1, textY + font + 1), new Vector4(1, 1, 1, 0.85f), 1.5f);
        }
        else
        {
            var hint = _chat.Hooked ? "Press Enter or click here to chat" : "Chat is not connected: " + _chat.Status;
            ChaosGate.Draw.Text(new Vector2(textX, textY), new Vector4(0.75f, 0.78f, 0.85f, 0.42f), Fit(hint, room));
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
            var tw = Ui.CalcTextSize(Channels[i].Label).X;
            ChaosGate.Draw.Text(new Vector2((cMin.X + cMax.X - tw) * 0.5f, textY), color with { W = hover ? 1f : 0.85f }, Channels[i].Label);
            if (hover)
                Ui.SetTooltip(i switch
                {
                    0 => "Area chat (/a)",
                    1 => "Party chat (/p)",
                    2 => "World chat (/w)",
                    _ => "Tell (/t name message; needs Direct Input in the game's Chat options)",
                });
            x = cMax.X + 3;
        }
    }

    private void DrawGrip(Vector2 corner, float scale, Vector2 mouse, bool pressedHere)
    {
        var s = 11f * Math.Max(scale, 0.8f);
        var a = corner - new Vector2(2, 2);
        var hover = Inside(mouse, corner - new Vector2(s + 2), corner) && _hoveredPrev;
        var c = new Vector4(1, 1, 1, hover || _drag == DragKind.Resize ? 0.5f : 0.18f);
        ChaosGate.Draw.Line(a - new Vector2(s, 0), a - new Vector2(0, s), c, 1.2f);
        ChaosGate.Draw.Line(a - new Vector2(s * 0.55f, 0), a - new Vector2(0, s * 0.55f), c, 1.2f);
        if (pressedHere && hover)
        {
            var (_, stockSize) = Stock();
            StartDrag(DragKind.Resize, mouse, stockSize);
        }
    }
}
