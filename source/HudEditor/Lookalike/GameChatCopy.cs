using System.Collections.Concurrent;
using System.Numerics;
using System.Text;
using ChaosGate;
using ChatboxReplacer;
using XeroMods;

namespace HudEditor.Lookalike;

/// <summary>
/// A game-look copy of the game's chat: the game's chat window is hidden (UI Suite's chat reader, compiled in from its
/// source) and this one is drawn in its place, the way the game draws it: the dark row of tabs (All, World, Area,
/// Party, and Tell; the lit one glows), the dark see-through log with its cyan top and bottom glow, the game's square letters in
/// the channel colours, and the line being typed. It moves and sizes in the editor like any window; its tabs take a
/// click and the log scrolls with the mouse wheel.
///
/// Measured on the game's gradient chat window at 1440 lines (ref pixels, see Kit; it stays in the centre with
/// Fragment Ultrawide): tabs 7..660 x 800..850 in four cells (7..168, 170..332, 335..498, 500..660); the log 7..1053 x 852..1222,
/// its lines 40.4 apart, the newest at y 1183, from x 17.
/// While UI Suite's own chat box runs, it reads the chat; this copy stands down.
/// </summary>
internal sealed class GameChatCopy : IDisposable
{
    public const string WindowName = "Game chat" + GameWindows.WindowSuffix;
    private const string SelfPlacedPrefix = "HudEditor.SelfPlaced:";
    private const uint WM_KEYDOWN = 0x100, WM_CHAR = 0x102, WM_MOUSEWHEEL = 0x20A;
    private const int VK_BACK = 0x08, VK_RETURN = 0x0D, VK_ESCAPE = 0x1B, VK_END = 0x23, VK_HOME = 0x24, VK_LEFT = 0x25,
        VK_RIGHT = 0x27, VK_DELETE = 0x2E;

    /// <summary>The chat's tabs (ChatTab and the filter count them in this order). The gradient chat window draws four
    /// cells (the first four names); Tell is the copy's fifth. On screen they follow UI Suite's chat box's order
    /// (<see cref="ChatTabOrder"/>).</summary>
    public static readonly string[] Tabs = { "All", "World", "Area", "Party", "Tell" };
    private readonly ChatTabOrder _tabOrder;
    private static readonly float[] TabCells = { 7, 168, 170, 332, 335, 498, 500, 660, 663, 825 };
    private const int GameCells = 4;
    private const float LinePitch = 40.4f, NewestTop = 1183f, TextX = 17f;
    private static readonly Vector2 WinMin = new(7, 800), WinMax = new(1053, 1270);

    private readonly PluginContext _ctx;
    private readonly Func<string, (Vector2 Offset, float Scale, bool Hidden)> _move;
    private readonly GameChat _chat;
    // Read through each time: Undo replaces the editor's Config object.
    private readonly Func<Config> _getConfig;
    private Config _config => _getConfig();
    private readonly Action _changed;
    private readonly ConcurrentQueue<int> _wheel = new();
    private readonly ConcurrentQueue<(bool Char, int Code)> _keys = new();
    private volatile bool _typingNow;
    private bool _wasTyping;
    private readonly StringBuilder _mirror = new();
    private int _caret;
    private double _lastLearn;
    private float _scroll;

    private readonly Func<bool> _copy;

    /// <param name="copy">True: the copy is drawn in place of the game's chat. False: the game's chat stays and only
    /// its blank tabs get their names written on them.</param>
    public GameChatCopy(PluginContext ctx, Func<Config> config, Func<string, (Vector2, float, bool)> move, Action changed, Func<bool> copy)
    {
        _copy = copy;
        _ctx = ctx;
        _getConfig = config;
        _move = move;
        _changed = changed;
        _tabOrder = new ChatTabOrder(ctx.ConfigDirectory);
        _chat = new GameChat(new ModuleContext(ctx));
        _chat.Start(_config.ChatRva != 0 ? _config.ChatRva : null, _config.ChatKey);
    }

    public string Status => _chat.Hooked ? _chat.Active ? _copy() ? "drawing the game's chat" : "reading the game's chat" : "ready (the chat shows in a town or field)" : _chat.Status;

    // ---- The game's settings: the gradient chat window draws its tabs without names -----------------------------
    private double _nextSettings;
    private bool _gradient;

    /// <summary>settings.xml next to the game (Settings\Public, beside its Data folder): chat_log_gradient_window.</summary>
    public bool GradientWindow
    {
        get
        {
            var now = _ctx.Game.Time;
            if (now < _nextSettings)
                return _gradient;
            _nextSettings = now + 3;
            try
            {
                var exe = Environment.ProcessPath;
                var data = exe == null ? null : Path.GetDirectoryName(exe);
                var file = data == null ? null : Path.Combine(data, "..", "Settings", "Public", "settings.xml");
                if (file != null && File.Exists(file))
                {
                    var xml = File.ReadAllText(file);
                    var i = xml.IndexOf("<chat_log_gradient_window>", StringComparison.Ordinal);
                    _gradient = i >= 0 && xml.AsSpan(i + 26).TrimStart().StartsWith("true", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // keep the last value
            }
            return _gradient;
        }
    }

    public void Dispose()
    {
        AppDomain.CurrentDomain.SetData(SelfPlacedPrefix + GameWindows.KeyOf(WindowName), null);
        XeroInput.RemoveWindow(GameWindows.KeyOf(WindowName));
        _chat.Dispose();
    }

    // ---- Window thread ----------------------------------------------------------------------------------------------

    public void OnWindowMessage(WindowMessage m)
    {
        if (m.Msg == WM_MOUSEWHEEL)
        {
            _wheel.Enqueue((short)((m.WParam >> 16) & 0xFFFF));
            return;
        }
        // What is typed into the game's chat input, mirrored until the game's own buffer is found.
        if (!_ctx.Game.TextInputOpen || !_typingNow)
            return;
        if (m.Msg == WM_CHAR)
        {
            var c = (int)(m.WParam & 0xFFFF);
            if (c >= 0x20 || c == VK_BACK)
                _keys.Enqueue((true, c));
        }
        else if (m.Msg == WM_KEYDOWN)
        {
            var vk = (int)(m.WParam & 0xFF);
            if (vk is VK_LEFT or VK_RIGHT or VK_HOME or VK_END or VK_DELETE or VK_RETURN or VK_ESCAPE)
                _keys.Enqueue((false, vk));
        }
    }

    // ---- Render thread ----------------------------------------------------------------------------------------------

    public void Update(double now)
    {
        _chat.Poll();
        if (_chat.FoundFunction is { } f && (f.Rva != _config.ChatRva || f.Key != _config.ChatKey))
        {
            (_config.ChatRva, _config.ChatKey) = (f.Rva, f.Key);
            _changed();
        }
        if (_chat.Added > 0 && _scroll > 0)
            _scroll += _chat.Added * LinePitch;
        var typing = _ctx.Game.TextInputOpen && _chat.Active;
        _typingNow = _chat.Active;
        if (typing != _wasTyping)
        {
            _wasTyping = typing;
            _mirror.Clear();
            _caret = 0;
            if (typing)
                _scroll = 0;
        }
        while (_keys.TryDequeue(out var k))
            if (typing)
                Mirror(k.Char, k.Code);
        if (typing && _mirror.Length >= 2 && _chat.InputOffset < 0 && now - _lastLearn > 0.25)
        {
            _lastLearn = now;
            _chat.LearnInput(_mirror.ToString());
        }
        // Hidden in the editor: the game's own chat shows again.
        _chat.HideGameChat = _copy() && !_move(GameWindows.KeyOf(WindowName)).Hidden;
    }

    private void Mirror(bool isChar, int code)
    {
        _caret = Math.Clamp(_caret, 0, _mirror.Length);
        if (isChar)
        {
            if (code == VK_BACK)
            {
                if (_caret > 0)
                    _mirror.Remove(--_caret, 1);
            }
            else if (_mirror.Length < 256)
                _mirror.Insert(_caret++, (char)code);
            return;
        }
        switch (code)
        {
            case VK_LEFT: _caret = Math.Max(0, _caret - 1); break;
            case VK_RIGHT: _caret = Math.Min(_mirror.Length, _caret + 1); break;
            case VK_HOME: _caret = 0; break;
            case VK_END: _caret = _mirror.Length; break;
            case VK_DELETE: if (_caret < _mirror.Length) _mirror.Remove(_caret, 1); break;
            case VK_RETURN or VK_ESCAPE: _mirror.Clear(); _caret = 0; break;
        }
    }

    // Channels: 0 Area, 1 Party, 2 World, 3 Tell.
    private static bool Filter(int tab, ChatMessage m) => tab switch
    {
        1 => !m.IsSystem && m.Channel == 2,
        2 => !m.IsSystem && m.Channel == 0,
        3 => !m.IsSystem && m.Channel == 1,
        4 => !m.IsSystem && m.Channel == 3,
        _ => true,
    };

    public const string LabelsName = "Game chat tabs" + GameWindows.WindowSuffix;

    /// <summary>The game's own tab cells, left to right: All, Area, Party, World (indexes into <see cref="Tabs"/>).</summary>
    private static readonly int[] GameTabOrder = { 0, 2, 3, 1 };

    /// <summary>The client writes the names on its gradient chat window's tabs itself from 0.1.825 (Re-Fragment
    /// v0.1.825a); before, it left them blank.</summary>
    private bool? _clientNamesTabs;

    public bool ClientNamesTabs => _clientNamesTabs ??= System.Version.TryParse(_ctx.Game.ClientVersion, out var v)
        && v >= new System.Version(0, 1, 825);

    /// <summary>The names on the game's own tab cells, for clients whose gradient chat window leaves them blank.</summary>
    private void DrawLabels()
    {
        if (!_chat.Active || !GradientWindow || ClientNamesTabs)
            return;
        var (stock, _, k) = Kit.Stock(_ctx.Game, new Vector2(7, 800), new Vector2(660, 850), HudSpace.Side.Centre);
        Vector2 P(float x, float y) => stock + (new Vector2(x, y) - new Vector2(7, 800)) * k;
        // The game's cells are always its own order (each cell filters its own channel), whatever order UI Suite's chat
        // box shows its tabs in.
        var order = GameTabOrder;
        if (Kit.Begin(LabelsName, P(7, 800), P(660, 850)))
        {
            var fs = 30f * k.Y;
            for (var cell = 0; cell < GameCells && cell < order.Length; cell++)
            {
                var c0 = P(TabCells[cell * 2], 800);
                var c1 = P(TabCells[cell * 2 + 1], 850);
                var name = Tabs[order[cell]];
                var w = Kit.Measure(name, fs).X;
                Kit.Write(new Vector2((c0.X + c1.X - w) / 2, c0.Y), c1.Y - c0.Y, name, Kit.Rgb(236, 236, 236), fs, k.Y);
            }
        }
        Kit.End();
    }

    // The game's channel colours, sampled at 1440 lines.
    private static Vector4 Colour(ChatMessage m) => m.IsSystem ? Kit.Rgb(236, 236, 236) : m.Channel switch
    {
        1 => Kit.Rgb(115, 185, 255),
        2 => Kit.Rgb(240, 100, 100),
        3 => Kit.Rgb(255, 235, 100),
        _ => Kit.Rgb(236, 236, 236),
    };

    // The game marks colours in its own texts with #Y, #R, #G, #B, #W (back to normal) and so on.
    private static readonly Dictionary<char, Vector4> Codes = new()
    {
        ['Y'] = new(1f, 0.86f, 0.35f, 1), ['R'] = new(1f, 0.45f, 0.45f, 1), ['G'] = new(0.5f, 0.95f, 0.55f, 1),
        ['B'] = new(0.5f, 0.7f, 1f, 1), ['C'] = new(0.5f, 0.95f, 0.95f, 1), ['P'] = new(1f, 0.6f, 0.9f, 1),
        ['O'] = new(1f, 0.7f, 0.35f, 1),
    };

    private static IEnumerable<(string Text, Vector4 Colour)> Runs(ChatMessage m)
    {
        var normal = Colour(m);
        if (!m.IsSystem && m.Name.Length > 0)
            yield return (m.Name + ":", normal);
        var text = m.Text;
        var sb = new StringBuilder();
        var colour = normal;
        for (var i = 0; i < text.Length; i++)
        {
            if (m.IsSystem && text[i] == '#' && i + 1 < text.Length && (text[i + 1] == 'W' || Codes.ContainsKey(text[i + 1])))
            {
                if (sb.Length > 0)
                    yield return (sb.ToString(), colour);
                sb.Clear();
                colour = text[i + 1] == 'W' ? normal : Codes[text[i + 1]];
                i++;
                continue;
            }
            sb.Append(text[i]);
        }
        if (sb.Length > 0)
            yield return (sb.ToString(), colour);
    }

    private readonly record struct Piece(string Text, Vector4 Colour, float X);

    /// <summary>A message broken into lines that fit the width (by characters: the game's font is square).</summary>
    private static List<List<Piece>> Wrap(ChatMessage m, float width, float size)
    {
        var lines = new List<List<Piece>> { new() };
        var x = 0f;
        Ui.PushFont(Font.Mono, size);
        foreach (var (text, colour) in Runs(m))
        {
            var part = new StringBuilder();
            var partX = x;
            foreach (var ch in text)
            {
                var w = Ui.CalcTextSize(ch.ToString()).X;
                if (x + w > width && x > 0)
                {
                    if (part.Length > 0)
                        lines[^1].Add(new Piece(part.ToString(), colour, partX));
                    part.Clear();
                    lines.Add(new List<Piece>());
                    x = partX = 0;
                }
                part.Append(ch);
                x += w;
            }
            if (part.Length > 0)
                lines[^1].Add(new Piece(part.ToString(), colour, partX));
        }
        Ui.PopFont();
        return lines;
    }

    private readonly Dictionary<ChatMessage, List<List<Piece>>> _wrapped = new();
    private (float Width, float Size) _wrapKey;

    private bool _wasPreview, _keepChat;

    public void Draw(bool preview)
    {
        // In the editor only when the chat was up when it opened (as the menu copies).
        if (preview && !_wasPreview)
            _keepChat = _chat.Active;
        _wasPreview = preview;
        var key = GameWindows.KeyOf(WindowName);
        if (!_copy())
        {
            AppDomain.CurrentDomain.SetData(SelfPlacedPrefix + key, null);
            DrawLabels();
            return;
        }
        // Where the game's chat is: the gradient window stays in the centre with Fragment Ultrawide.
        var (stock, size, k) = Kit.Stock(_ctx.Game, WinMin, WinMax, HudSpace.Side.Centre);
        AppDomain.CurrentDomain.SetData(SelfPlacedPrefix + key, new[] { stock.X, stock.Y, size.X, size.Y });
        var (off, scale, hidden) = _move(key);
        if (hidden || !(_chat.Active || preview && _keepChat && _chat.Hooked))
        {
            _wheel.Clear();
            return;
        }
        var origin = stock + off;
        k *= scale;
        Vector2 P(float x, float y) => origin + (new Vector2(x, y) - WinMin) * k;
        var s = k.Y;
        var typing = _wasTyping;
        var bottom = typing ? WinMax.Y : 1224f;

        if (Kit.Begin(WindowName, P(WinMin.X, WinMin.Y), P(WinMax.X, bottom), inputs: true))
        {
            XeroInput.Window(key, Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);
            var mouse = Ui.MousePos;
            var hovered = Ui.IsWindowHovered() || mouse.X >= Ui.WindowPos.X && mouse.Y >= Ui.WindowPos.Y
                && mouse.X < Ui.WindowPos.X + Ui.WindowSize.X && mouse.Y < Ui.WindowPos.Y + Ui.WindowSize.Y;

            // The tabs: a dark row, the lit one glowing cyan from its top.
            // Its tabs in UI Suite's chat box's order, each with its name (cell n shows tab order[n]).
            ChaosGate.Draw.RectFilled(P(7, 800), P(660, 850), Kit.Rgb(4, 10, 16, 0.5f));
            var order = _tabOrder.Get(_ctx.Game.Time);
            var tabFont = 30f * s;
            for (var cell = 0; cell < Tabs.Length && cell < order.Length; cell++)
            {
                var t = order[cell];
                var c0 = P(TabCells[cell * 2], 800);
                var c1 = P(TabCells[cell * 2 + 1], 850);
                Ui.CursorScreenPos = c0;
                Ui.PushId("chattab" + t);
                Ui.Dummy(c1 - c0);
                var over = Ui.IsItemHovered();
                if (Ui.IsItemClicked() && !preview)
                {
                    _config.ChatTab = t;
                    _scroll = 0;
                    _changed();
                }
                Ui.PopId();
                if (over)
                    XeroMods.Tips.Set(Tabs[t]);
                var lit = _config.ChatTab == t;
                if (lit)
                {
                    var mid = new Vector2(c1.X, c0.Y + (c1.Y - c0.Y) * 0.25f);
                    ChaosGate.Draw.Gradient(c0, mid, Kit.Rgb(40, 90, 112, 0.55f), Kit.Rgb(40, 90, 112, 0.55f), Kit.Rgb(50, 110, 135, 0.8f), Kit.Rgb(50, 110, 135, 0.8f));
                    ChaosGate.Draw.Gradient(new Vector2(c0.X, mid.Y), c1, Kit.Rgb(50, 110, 135, 0.8f), Kit.Rgb(50, 110, 135, 0.8f), Kit.Rgb(20, 45, 60, 0.45f), Kit.Rgb(20, 45, 60, 0.45f));
                }
                else if (over)
                    ChaosGate.Draw.RectFilled(c0, c1, Kit.Rgb(40, 90, 112, 0.25f));
                var tw = Kit.Measure(Tabs[t], tabFont).X;
                Kit.Write(new Vector2((c0.X + c1.X - tw) / 2, c0.Y), c1.Y - c0.Y, Tabs[t],
                    lit || over ? Kit.Rgb(236, 236, 236) : Kit.Rgb(190, 205, 212), tabFont, s);
            }

            // The log: dark and see-through, a cyan glow along its top and bottom.
            var b0 = P(7, 852);
            var b1 = P(1053, 1222);
            ChaosGate.Draw.RectFilled(b0, b1, Kit.Rgb(6, 16, 26, 0.55f));
            var glowTop = P(0, 892).Y;
            var glowBottom = P(0, 1188).Y;
            ChaosGate.Draw.Gradient(b0, new Vector2(b1.X, glowTop), Kit.Rgb(45, 110, 135, 0.75f), Kit.Rgb(45, 110, 135, 0.75f), Kit.Rgb(20, 50, 70, 0), Kit.Rgb(20, 50, 70, 0));
            ChaosGate.Draw.Gradient(new Vector2(b0.X, glowBottom), b1, Kit.Rgb(20, 50, 70, 0), Kit.Rgb(20, 50, 70, 0), Kit.Rgb(45, 105, 125, 0.8f), Kit.Rgb(45, 105, 125, 0.8f));
            ChaosGate.Draw.Line(new Vector2(b0.X, b1.Y - 1.5f * s), new Vector2(b1.X, b1.Y - 1.5f * s), Kit.Rgb(70, 150, 175, 0.9f), 2f * s);

            var fs = 31f * s;
            var width = P(1040, 0).X - P(TextX, 0).X;
            if ((width, fs) != _wrapKey)
            {
                _wrapKey = (width, fs);
                _wrapped.Clear();
            }
            var lines = new List<List<Piece>>();
            foreach (var m in _chat.Messages)
                if (Filter(_config.ChatTab, m))
                {
                    if (!_wrapped.TryGetValue(m, out var w))
                        _wrapped[m] = w = Wrap(m, width, fs);
                    lines.AddRange(w);
                }
            if (_wrapped.Count > 4096)
                _wrapped.Clear();
            var pitch = LinePitch * s;
            var shown = (int)((1222 - 852) / LinePitch);
            var maxScroll = Math.Max(0, (lines.Count - shown) * pitch);
            if (hovered)
                while (_wheel.TryDequeue(out var d))
                    _scroll += d / 120f * pitch * 3;
            _wheel.Clear();
            _scroll = Math.Clamp(_scroll, 0, maxScroll);
            Ui.CursorScreenPos = b0;
            var clipped = Ui.BeginChild("log", b1 - b0, ChildFlags.None,
                WindowFlags.NoScrollbar | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoNav | WindowFlags.NoInputs);
            var y = P(0, NewestTop).Y + _scroll;
            for (var i = lines.Count - 1; i >= 0 && y > b0.Y - pitch; i--, y -= pitch)
            {
                if (y > b1.Y)
                    continue;
                foreach (var piece in lines[i])
                    Kit.WriteAt(new Vector2(P(TextX, 0).X + piece.X, y), piece.Text, piece.Colour, fs, s);
            }
            if (lines.Count == 0 && preview)
                Kit.WriteAt(new Vector2(P(TextX, 0).X, P(0, 860).Y), "The game's chat", Kit.Rgb(236, 236, 236, 0.6f), fs, s);
            Ui.EndChild();
            _ = clipped;
            if (maxScroll > 0)
            {
                var trackH = b1.Y - b0.Y - 8 * s;
                var thumbH = Math.Max(fs, trackH * shown / Math.Max(1, lines.Count));
                var t = 1 - _scroll / maxScroll;
                var ty = b0.Y + 4 * s + (trackH - thumbH) * t;
                ChaosGate.Draw.RectFilled(new Vector2(b1.X - 6 * s, ty), new Vector2(b1.X - 3 * s, ty + thumbH), Kit.Rgb(140, 200, 220, 0.4f), 1);
            }

            // The line being typed.
            if (typing)
            {
                var i0 = P(7, 1226);
                var i1 = P(1053, 1268);
                ChaosGate.Draw.RectFilled(i0, i1, Kit.Rgb(6, 16, 26, 0.7f));
                ChaosGate.Draw.Rect(i0, i1, Kit.Rgb(70, 150, 175, 0.9f), 0, 1.5f * s);
                var mirror = _mirror.ToString();
                var text = _chat.ReadInput() ?? mirror;
                var caret = text == mirror ? Math.Clamp(_caret, 0, text.Length) : text.Length;
                var room = i1.X - i0.X - 20 * s;
                var cut = 0;
                while (cut < caret && Kit.Measure(text[cut..caret], fs).X > room)
                    cut++;
                var tx = i0.X + 10 * s;
                Kit.Write(new Vector2(tx, i0.Y), i1.Y - i0.Y, Kit.Fit(text[cut..], room, fs), Kit.Rgb(236, 236, 236), fs, s);
                if ((int)(_ctx.Game.Time * 2) % 2 == 0)
                {
                    var cx = tx + Kit.Measure(text[cut..caret], fs).X + 1;
                    ChaosGate.Draw.Line(new Vector2(cx, i0.Y + 6 * s), new Vector2(cx, i1.Y - 6 * s), Kit.Rgb(236, 236, 236, 0.85f), 1.5f * s);
                }
            }
        }
        Kit.End();
    }
}
