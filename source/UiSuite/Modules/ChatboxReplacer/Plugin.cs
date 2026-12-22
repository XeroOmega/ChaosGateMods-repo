using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using ChaosGate;

namespace ChatboxReplacer;

internal sealed partial class Plugin : IModule
{
    private const uint WM_KEYDOWN = 0x100, WM_CHAR = 0x102, WM_MOUSEWHEEL = 0x20A;
    private const int VK_LBUTTON = 0x01, VK_BACK = 0x08, VK_RETURN = 0x0D, VK_ESCAPE = 0x1B, VK_END = 0x23, VK_HOME = 0x24,
        VK_LEFT = 0x25, VK_RIGHT = 0x27, VK_DELETE = 0x2E;
    private const string WindowName = "Chat";
    private const string PanelKey = "UiSuite/" + WindowName;
    private const string SelfPlacedKey = "HudEditor.SelfPlaced:" + PanelKey, MoveKey = "HudEditor.Move:" + PanelKey;

    // The game's chat area in its 4096 x 3584 HUD space (tabs to the channel button).
    private const float HudW = 4096f, HudH = 3584f;
    private static readonly Vector4 StockHud = new(8, 2192, 1032, 2912);

    internal static readonly string[] KeyNames = { "None", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" };
    private static readonly int[] KeyCodes = { 0, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x7B };

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    private ModuleContext _ctx = null!;
    private Config _config = new();
    private GameChat _chat = null!;
    private MenuSkinColours _skin = null!;
    private double _saveDue = -1;

    // Window thread to render thread.
    private volatile bool _collapseRequested;
    private volatile bool _inGame;
    private readonly ConcurrentQueue<int> _wheel = new();
    private readonly ConcurrentQueue<(bool Char, int Code)> _keys = new();

    public bool HasSettings => true;

    public void Initialize(ModuleContext context)
    {
        UiSuite.ModToolsLink.Publish("UiSuite/Chat", () => UiSuite.ModToolsLink.Lines(
            $"status: {_chat.Status}, messages {_chat.Messages.Count}, input offset +0x{_chat.InputOffset:X}",
            _chat.FunctionAddress != 0 ? $"chat function +0x{(long)(_chat.FunctionAddress - _ctx.Memory.ImageBase):X}" : "chat function not found",
            $"state 0x{(long)_chat.State:X}  messages +0x{_chat.DequeOffset:X}  input +0x{_chat.InputOffset:X}"));
        _ctx = context;
        _config = context.LoadConfig<Config>();
        Normalize();
        _chat = new GameChat(context) { HideGameChat = _config.HideGameChat };
        _skin = new MenuSkinColours(context.ConfigDirectory);
        _chat.Start(_config.FunctionRva != 0 ? _config.FunctionRva : null, _config.FunctionKey);
        context.WindowMessage += OnWindowMessage;
        context.Update += OnUpdate;
    }

    public void Dispose()
    {
        UiSuite.ModToolsLink.Remove("UiSuite/Chat");
        _ctx.WindowMessage -= OnWindowMessage;
        _ctx.Update -= OnUpdate;
        AppDomain.CurrentDomain.SetData(SelfPlacedKey, null);
        ClearDetachedKeys();
        _ctx.HidesGamePart("chat", null);
        _typer?.Cancel();
        _chat.Dispose();
        if (_saveDue >= 0)
            Save();
    }

    private void Normalize()
    {
        var d = new Config();
        if (_config.Version < 3)
        {
            // 1.0.3 moved the look closer to the game's chat. Colours and opacity still at the old defaults follow.
            static bool Same(float[]? a, float[] b) => a is { Length: 3 } && a.Zip(b).All(p => MathF.Abs(p.First - p.Second) < 0.001f);
            if (Same(_config.AreaColor, new[] { 0.93f, 0.94f, 0.96f })) _config.AreaColor = d.AreaColor;
            if (Same(_config.PartyColor, new[] { 0.47f, 0.74f, 1.00f })) _config.PartyColor = d.PartyColor;
            if (Same(_config.WorldColor, new[] { 1.00f, 0.50f, 0.50f })) _config.WorldColor = d.WorldColor;
            if (Same(_config.TellColor, new[] { 1.00f, 0.86f, 0.42f })) _config.TellColor = d.TellColor;
            if (Same(_config.SystemColor, new[] { 0.62f, 0.86f, 0.78f })) _config.SystemColor = d.SystemColor;
            if (MathF.Abs(_config.Opacity - 0.72f) < 0.001f) _config.Opacity = d.Opacity;
            if (_config.Version == 2)
                _config.Version = 3;
            _saveDue = 0;
        }
        if (_config.Version < 4)
        {
            // UI Suite 1.1: shapes and gradients. The clean style becomes the rounded shape; every look starts with the
            // game's bottom-up gradient.
            _config.Shape = _config.Style == 1 ? 1 : 0;
            _config.Gradient = 1;
            _config.Version = 4;
            _saveDue = 0;
        }
        float F(float v, float def, float lo, float hi) => Math.Clamp(float.IsFinite(v) ? v : def, lo, hi);
        _config.Shape = Math.Clamp(_config.Shape, 0, Shapes.Length - 1);
        _config.Corner = F(_config.Corner, d.Corner, 0f, 60f);
        _config.Gradient = Math.Clamp(_config.Gradient, 0, Gradients.Length - 1);
        _config.GradientStrength = F(_config.GradientStrength, d.GradientStrength, 0f, 1f);
        _config.TitleStrip = Math.Clamp(_config.TitleStrip, 0, 2);
        _config.Border = Math.Clamp(_config.Border, 0, 2);
        _config.BorderOpacity = F(_config.BorderOpacity, d.BorderOpacity, 0f, 1f);
        _config.TextStyle = Math.Clamp(_config.TextStyle, 0, TextStyles.Length - 1);
        _config.TextFont = Math.Clamp(_config.TextFont, 0, FontNames.Length - 1);
        _config.TextOpacity = F(_config.TextOpacity, 1f, 0.2f, 1f);
        _config.BackgroundColor = Rgb(_config.BackgroundColor, d.BackgroundColor);
        _config.TitleColor = Rgb(_config.TitleColor, d.TitleColor);
        _config.BorderColor = Rgb(_config.BorderColor, d.BorderColor);
        _config.AccentColor = Rgb(_config.AccentColor, d.AccentColor);
        _config.LabelColor = Rgb(_config.LabelColor, d.LabelColor);
        var order = (_config.TabOrder ?? Array.Empty<int>()).Where(t => t >= 0 && t < Tabs.Length).Distinct().ToList();
        order.AddRange(Enumerable.Range(0, Tabs.Length).Where(t => !order.Contains(t)));
        _config.TabOrder = order.ToArray();
        _config.Detached = (_config.Detached ?? new()).Where(t => t != null && t.Tab >= 0 && t.Tab < Tabs.Length)
            .GroupBy(t => t.Tab).Select(g => g.First()).ToList();
        foreach (var t in _config.Detached)
        {
            t.X = F(t.X, 0.3f, 0f, 1f);
            t.Y = F(t.Y, 0.3f, 0f, 1f);
            t.Width = F(t.Width, 360f, 160f, 4000f);
            t.Height = F(t.Height, 180f, 80f, 4000f);
        }
        if (_config.Detached.Count >= Tabs.Length)
            _config.Detached.RemoveAt(0);
        if (_config.Detached.Any(t => t.Tab == _config.Tab))
            _config.Tab = DockedTabs().First();
        _config.FontSize = Math.Clamp(float.IsFinite(_config.FontSize) ? _config.FontSize : d.FontSize, 10f, 32f);
        _config.Opacity = Math.Clamp(float.IsFinite(_config.Opacity) ? _config.Opacity : d.Opacity, 0f, 1f);
        _config.SkinOpacity = Math.Clamp(float.IsFinite(_config.SkinOpacity) ? _config.SkinOpacity : d.SkinOpacity, 0f, 1f);
        _config.IdleSeconds = Math.Clamp(_config.IdleSeconds, 3, 600);
        _config.CollapseKey = Math.Clamp(_config.CollapseKey, 0, KeyCodes.Length - 1);
        _config.Tab = Math.Clamp(_config.Tab, 0, Tabs.Length - 1);
        _config.Style = Math.Clamp(_config.Style, 0, 1);
        if (!float.IsFinite(_config.Width) || _config.Width < 0) _config.Width = 0;
        if (!float.IsFinite(_config.Height) || _config.Height < 0) _config.Height = 0;
        if (!float.IsFinite(_config.X) || !float.IsFinite(_config.Y)) _config.X = _config.Y = -1;
        _config.AreaColor = Rgb(_config.AreaColor, d.AreaColor);
        _config.PartyColor = Rgb(_config.PartyColor, d.PartyColor);
        _config.WorldColor = Rgb(_config.WorldColor, d.WorldColor);
        _config.TellColor = Rgb(_config.TellColor, d.TellColor);
        _config.SystemColor = Rgb(_config.SystemColor, d.SystemColor);
        _config.NameColor = Rgb(_config.NameColor, d.NameColor);
    }

    private static float[] Rgb(float[]? v, float[] fallback) =>
        v is { Length: 3 } && v.All(float.IsFinite) ? v.Select(x => Math.Clamp(x, 0f, 1f)).ToArray() : fallback.ToArray();

    private void Changed()
    {
        _saveDue = _ctx.Game.Time + 1.0;
        _chat.HideGameChat = _config.HideGameChat && !_ctx.ShowGamePart("chat");
    }

    private void Save()
    {
        _saveDue = -1;
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) { _ctx.Log.Error(ex, "settings could not be saved"); }
    }

    // ---- Window thread --------------------------------------------------------------------------------------------

    private void OnWindowMessage(WindowMessage m)
    {
        var typing = _ctx.Game.TextInputOpen;
        if (m.Msg == WM_KEYDOWN && (m.LParam & (1L << 30)) == 0 && !typing && _config.CollapseKey > 0
            && (int)(m.WParam & 0xFF) == KeyCodes[_config.CollapseKey] && !_ctx.Game.OverlayMenuOpen
            && !XeroMods.XeroInput.AnyModifierHeld)   // Ctrl+F6 is Virtual Hitboxes', not a chat collapse
        {
            _collapseRequested = true;
            return;
        }
        if (m.Msg == WM_MOUSEWHEEL)
        {
            _wheel.Enqueue((short)((m.WParam >> 16) & 0xFFFF));
            return;
        }
        // Mirror what is typed into the game's chat input (only in a town or field, never at the login box).
        if (!typing || !_inGame)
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

    // ---- Render thread: state ---------------------------------------------------------------------------------------

    private bool _wasTyping;
    private readonly StringBuilder _mirror = new();
    private int _caret;
    private double _lastMessageAt, _lastLearn;
    private int _unread;
    private float[]? _move;
    private Typer? _typer;

    private void OnUpdate()
    {
        _chat.Poll();
        if (_config.FollowMenuColours && _skin.Poll(_ctx.Game.Time))
        {
            _styleStamp++;
            _ctx.Log.Info(_skin.Active ? $"Menu Colours: accent {_skin.Accent}, window {_skin.Plate}, edge {_skin.Edge}" : "Menu Colours: " + _skin.Status);
        }
        _inGame = _chat.Active;
        var now = _ctx.Game.Time;
        if (_chat.FoundFunction is { } f && (f.Rva != _config.FunctionRva || f.Key != _config.FunctionKey))
        {
            _config.FunctionRva = f.Rva;
            _config.FunctionKey = f.Key;
            _saveDue = now + 1.0;
        }
        if (_chat.Added > 0)
        {
            _lastMessageAt = now;
            if (EffectiveCollapsed(now))
                _unread += _chat.Added;
            foreach (var v in _views.Values)
                if (v.Scroll > 0)
                    v.NewBelow += _chat.Added;
        }
        if (_collapseRequested)
        {
            _collapseRequested = false;
            ToggleCollapsed();
        }

        var typing = _ctx.Game.TextInputOpen && _chat.Active;
        if (typing != _wasTyping)
        {
            _wasTyping = typing;
            _mirror.Clear();
            _caret = 0;
            if (typing)
                MainView.Scroll = 0;
        }
        while (_keys.TryDequeue(out var k))
            if (typing)
                Mirror(k.Char, k.Code);
        if (typing && _mirror.Length >= 2 && _chat.InputOffset < 0 && now - _lastLearn > 0.25)
        {
            _lastLearn = now;
            _chat.LearnInput(_mirror.ToString());
        }

        _typer?.Tick(this);
        if (_typer is { Done: true })
            _typer = null;

        // The HUD Layout Editor can ask for the game's own chat back.
        _ctx.HidesGamePart("chat", _config.HideGameChat ? "The game's chat (UI Suite draws its own chat box)" : null);
        _chat.HideGameChat = _config.HideGameChat && !_ctx.ShowGamePart("chat");

        _move = AppDomain.CurrentDomain.GetData(MoveKey) as float[];
        if (_move is not { Length: 4 } || !_move.All(float.IsFinite))
            _move = null;

        if (_saveDue >= 0 && now >= _saveDue)
            Save();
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

    private void ToggleCollapsed()
    {
        _config.Collapsed = !_config.Collapsed;
        if (!_config.Collapsed)
            _unread = 0;
        Changed();
    }

    private bool _hovered;

    private bool EffectiveCollapsed(double now)
    {
        if (_wasTyping)
            return false;
        if (_config.Collapsed)
            return true;
        return _config.CollapseWhenIdle && !_hovered && now - Math.Max(_lastMessageAt, _lastInteraction) > _config.IdleSeconds;
    }

    /// <summary>Opens the game's chat input if needed, then types text into it (a channel command such as "/p ").</summary>
    internal void TypeIntoGame(string text)
    {
        _typer?.Cancel();
        _typer = new Typer(text);
    }

    internal bool GameTyping => _ctx.Game.TextInputOpen && _chat.Active;
    internal void PressEnter()
    {
        _ctx.Game.PostKey(VK_RETURN, true);
        _ctx.Game.PostKey(VK_RETURN, false);
    }
    internal nint GameWindow => _ctx.Game.WindowHandle;
    internal double Now => _ctx.Game.Time;
}
