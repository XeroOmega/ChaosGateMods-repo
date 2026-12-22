using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using ChaosGate;
using XeroMods;

namespace VirtualHitboxes;

/// <summary>
/// Virtual Hitboxes: one place for the clickable boxes over UI Suite's windows, other plugins' buttons, the game's HUD and
/// the player's own boxes. Plugins publish their boxes (VirtualHitboxesLink); Virtual Hitboxes runs their clicks, lights
/// them, and lets the player move, resize, rebind and add boxes in its editor (Ctrl+F6).
/// </summary>
public sealed partial class Plugin : IChaosPlugin
{
    internal const string Name = "VirtualHitboxes";
    private const uint WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
    private const int VK_F6 = 0x75, VK_LBUTTON = 0x01;
    private const string WantsHudKey = "VirtualHitboxes.WantsHud";

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    private PluginContext _ctx = null!;
    private Config _config = new();
    private readonly MenuColorsReader _colors = new();
    private CompanionCommands _commands = null!;
    private double _saveDue = -1;

    private bool _editorActive;
    private volatile bool _editorToggleRequested;

    // The boxes of this frame: the game's HUD first, then the player's own, then published ones, so the last under the
    // mouse is the one on top.
    private readonly List<HitboxData> _boxes = new();
    private string _screen = "";
    private HitboxData? _hovered;
    private bool _lmbWasDown = true;
    private double _suppressClickUntil;
    private string? _lastClickKey;
    private double _lastClickTime;
    // A posted key is released a moment later, so the game sees a press.
    private int _releaseVk;
    private double _releaseAt;

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _config = context.LoadConfig<Config>();
        Migrate();
        _commands = new CompanionCommands(context.ConfigDirectory);
        context.WindowMessage += OnWindowMessage;
        context.Update += OnUpdate;
        AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.ProbeKey, new Func<Dictionary<string, object>>(() => new()
        {
            ["Version"] = _ctx.Manifest.Version,
            ["EditorActive"] = _editorActive,
            ["Screen"] = _screen,
            ["Boxes"] = _boxes.Count,
        }));
        AppDomain.CurrentDomain.SetData("VirtualHitboxes.Trigger", new Func<string, bool>(Trigger));
        PublishClickPath();
    }

    public void Dispose()
    {
        _ctx.WindowMessage -= OnWindowMessage;
        _ctx.Update -= OnUpdate;
        if (_releaseVk != 0)
            _ctx.Game.PostKey(_releaseVk, false);
        SetEditor(false);
        AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.ProbeKey, null);
        AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.ClickPathKey, null);
        AppDomain.CurrentDomain.SetData("VirtualHitboxes.Trigger", null);
        AppDomain.CurrentDomain.SetData(WantsHudKey, null);
        XeroInput.RemoveWindows(Name + "/");
        if (_saveDue >= 0)
            Save();
    }

    private void PublishClickPath() => AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.ClickPathKey, _config.ClickPath);

    private void Migrate()
    {
        _config.Custom ??= new();
        _config.Overrides ??= new();
        if (_config.Hitboxes is { Count: > 0 } old)
        {
            foreach (var (screen, list) in old)
                foreach (var e in list ?? new())
                    if (e.Rect is { Length: 4 })
                        _config.Custom.Add(new CustomBox
                        {
                            Id = NewId(), Screen = string.IsNullOrEmpty(screen) || screen == "Default" ? "*" : screen,
                            Label = e.Label, Rect = e.Rect, VkCode = e.VkCode, TriggerMode = e.TriggerMode, Locked = e.Locked,
                        });
            _saveDue = 0;
        }
        _config.Hitboxes = null;
        _config.Version = 2;
        foreach (var c in _config.Custom)
        {
            if (string.IsNullOrEmpty(c.Id))
                c.Id = NewId();
            if (c.Rect is not { Length: 4 } || !c.Rect.All(float.IsFinite))
                c.Rect = new float[] { 100, 100, 160, 40 };
        }
        _config.HoverAlpha = Math.Clamp(float.IsFinite(_config.HoverAlpha) ? _config.HoverAlpha : 0.3f, 0.05f, 0.9f);
        _config.EditorBorderThickness = Math.Clamp(float.IsFinite(_config.EditorBorderThickness) ? _config.EditorBorderThickness : 2f, 1f, 6f);
    }

    private static string NewId() => Guid.NewGuid().ToString("N")[..8];

    // ---- Window thread ---------------------------------------------------------------------------------------------

    private volatile bool _capturingKey;
    private volatile int _capturedKey;

    private void OnWindowMessage(WindowMessage m)
    {
        if (m.Msg is not (WM_KEYDOWN or WM_SYSKEYDOWN))
            return;
        var vk = (int)(m.WParam & 0xFF);
        if (_capturingKey && m.Msg == WM_KEYDOWN && vk is not (0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5))
        {
            _capturedKey = vk;
            _capturingKey = false;
            m.Handled = true;
            return;
        }
        if (m.Msg == WM_KEYDOWN && vk == VK_F6 && _config.Hotkey && (m.LParam & (1L << 30)) == 0
            && !_ctx.Game.TextInputOpen && XeroInput.CtrlHeld)
        {
            _editorToggleRequested = true;
            m.Handled = true;
        }
    }

    // ---- Every frame -----------------------------------------------------------------------------------------------

    private void OnUpdate()
    {
        var now = _ctx.Game.Time;
        if (_releaseVk != 0 && now >= _releaseAt)
        {
            _ctx.Game.PostKey(_releaseVk, false);
            _releaseVk = 0;
        }
        switch (_commands.Poll(now))
        {
            case "ToggleEditor": _editorToggleRequested = true; break;
            case "OpenEditor": SetEditor(true); break;
            case "CloseEditor": SetEditor(false); break;
            case "ResetLayout": ResetLayout(); break;
        }
        if (_editorToggleRequested)
        {
            _editorToggleRequested = false;
            SetEditor(!_editorActive);
        }
        // Another editor (the HUD Layout Editor) opened: this one gives way.
        if (_editorActive && XeroInput.OtherEditorOpen(Name))
            SetEditor(false, leave: false);
        _colors.Probe(now);
        // The HUD Layout Editor sends every game HUD piece to the overlay (so it knows which are drawn) only while
        // their boxes are of use: in this editor, or once one of them has a key.
        var wantsHud = _config.AutoDetect && (_editorActive || _config.Overrides.Any(o =>
            o.Key.StartsWith(Name + ":hud/", StringComparison.Ordinal) && o.Value is { VkCode: > 0, Disabled: false }));
        if (AppDomain.CurrentDomain.GetData(WantsHudKey) is true != wantsHud)
            AppDomain.CurrentDomain.SetData(WantsHudKey, wantsHud);
        Gather();
        if (_editorActive)
        {
            _lmbWasDown = true;
            _hovered = null;
            EditorUpdate(now);
        }
        else
            ProcessInput(now);
        if (_saveDue >= 0 && now >= _saveDue)
            Save();
    }

    /// <summary>The screen the boxes are for: what UI Suite (or another owner) says it shows, else the field.</summary>
    private string CurrentScreen()
    {
        if (AppDomain.CurrentDomain.GetData(VirtualHitboxesLink.ScreenPrefix + "UiSuite") is string s && s.Length > 0)
            return s;
        return "Field";
    }

    private void Gather()
    {
        _screen = CurrentScreen();
        var keepSelected = _selectedKey;
        _boxes.Clear();
        if (_config.AutoDetect)
            AddHudBoxes();
        foreach (var c in _config.Custom)
            if (!c.Disabled || _editorActive)
                if (c.Screen == "*" || c.Screen == _screen)
                    AddCustom(c);
        AddPublished();
        _selected = keepSelected == null ? null : _boxes.FirstOrDefault(b => b.Key == keepSelected);
    }

    private void AddPublished()
    {
        if (AppDomain.CurrentDomain.GetData(VirtualHitboxesLink.BoxesKey) is not ConcurrentDictionary<string, object?[]> d)
            return;
        var now = Environment.TickCount64;
        foreach (var (key, a) in d)
        {
            if (a.Length < 13 || a[12] is not long tick || now - tick > 250)
            {
                if (a.Length < 13 || a[12] is not long t2 || now - t2 > 2000)
                    d.TryRemove(key, out _);
                continue;
            }
            var min = new Vector2(Convert.ToSingle(a[4]), Convert.ToSingle(a[5]));
            var max = min + new Vector2(Convert.ToSingle(a[6]), Convert.ToSingle(a[7]));
            var b = new HitboxData
            {
                Key = key, Owner = a[0] as string ?? "", Screen = a[1] as string ?? "", Label = a[3] as string ?? "",
                Kind = BoxKind.Published, BaseMin = min, BaseMax = max, Window = a[8] as string ?? "",
                VkCode = a[9] is int vk ? vk : 0, Click = a[10] as Action, Flags = a[11] is int f ? f : 0,
            };
            if (Apply(b))
                _boxes.Add(b);
        }
    }

    /// <summary>The player's change to a published or HUD box. False when the player turned it off (shown in the editor).</summary>
    private bool Apply(HitboxData b)
    {
        b.Min = b.BaseMin;
        b.Max = b.BaseMax;
        if (!_config.Overrides.TryGetValue(b.Key, out var o))
            return true;
        b.Min += new Vector2(o.Dx, o.Dy);
        b.Max += new Vector2(o.Dx + o.Dw, o.Dy + o.Dh);
        b.Max = Vector2.Max(b.Max, b.Min + new Vector2(8, 8));
        if (o.VkCode >= 0)
        {
            b.VkCode = o.VkCode;
            if (o.VkCode > 0)
                b.Click = null;
        }
        if (o.TriggerMode.Length > 0)
            b.TriggerMode = o.TriggerMode;
        if (o.Label.Length > 0)
            b.Label = o.Label;
        b.Locked = o.Locked;
        return !o.Disabled || _editorActive;
    }

    private void AddCustom(CustomBox c)
    {
        var r = c.Rect;
        Vector2 min = new(r[0], r[1]), size = new(r[2], r[3]);
        if (c.Window.Length > 0)
        {
            // Pinned to a window: at its top-left, scaled with it.
            if (WindowNow(c.Window) is not { } w)
                return;
            min = w.Pos + min * w.Scale;
            size *= w.Scale;
        }
        _boxes.Add(new HitboxData
        {
            Key = $"{Name}:custom/{c.Id}", Owner = Name, Screen = c.Screen, Label = c.Label, Kind = BoxKind.Custom,
            BaseMin = min, BaseMax = min + size, Min = min, Max = min + size, Window = c.Window, VkCode = c.VkCode,
            TriggerMode = c.TriggerMode, Locked = c.Locked, Custom = c,
        });
    }

    /// <summary>Where a window is now and its scale: from the HUD Layout Editor's place for it (its own place plus the
    /// editor's move), else from where the window was last drawn.</summary>
    private static (Vector2 Pos, float Scale)? WindowNow(string key)
    {
        if (AppDomain.CurrentDomain.GetData("HudEditor.SelfPlaced:" + key) is float[] { Length: 4 } sp && sp.All(float.IsFinite))
        {
            var pos = new Vector2(sp[0], sp[1]);
            var scale = 1f;
            if (AppDomain.CurrentDomain.GetData("HudEditor.Move:" + key) is float[] { Length: >= 3 } mv && mv.All(float.IsFinite))
            {
                pos += new Vector2(mv[0], mv[1]);
                scale = Math.Clamp(mv[2], 0.25f, 4f);
            }
            return (pos, scale);
        }
        return XeroInput.WindowRect(key) is { } r ? (r.Min, 1f) : null;
    }

    // ---- The game's HUD --------------------------------------------------------------------------------------------

    private static readonly (string Id, string Label, float L, float T, float R, float B)[] HudFallback =
    {
        ("chat", "Game chat", 8, 2200, 1032, 2904),
        ("prompts", "Game action prompts", 2520, 2280, 4040, 3460),
        ("status", "Game party status", 32, 2500, 1480, 3520),
        ("minimap", "Game minimap", 3472, 152, 4056, 1104),
    };

    private void AddHudBoxes()
    {
        var replaced = AppDomain.CurrentDomain.GetData("HudEditor.Replaces:UiSuite") as string[] ?? Array.Empty<string>();
        // The HUD Layout Editor says where each game HUD piece is now (after its moves), and which are hidden.
        if (AppDomain.CurrentDomain.GetData("HudEditor.Pieces") is Dictionary<string, float[]> pieces)
        {
            var names = AppDomain.CurrentDomain.GetData("HudEditor.PieceNames") as Dictionary<string, string>;
            foreach (var (id, r) in pieces)
            {
                if (r is not { Length: 5 } || r[4] != 0 || replaced.Contains(id))
                    continue;
                AddHud(id, "Game " + (names != null && names.TryGetValue(id, out var n) ? n : id).ToLowerInvariant(),
                    new Vector2(r[0], r[1]), new Vector2(r[2], r[3]));
            }
            return;
        }
        var crt = _ctx.Game.Crt;
        var (pos, size) = crt.Available && crt.PictureSize.X > 0 && crt.PictureSize.Y > 0
            ? (crt.PicturePos, crt.PictureSize) : (Vector2.Zero, Ui.DisplaySize);
        if (size.X <= 0 || size.Y <= 0)
            return;
        foreach (var (id, label, l, t, r, b) in HudFallback)
            if (!replaced.Contains(id))
                AddHud(id, label, pos + new Vector2(l / 4096f, t / 3584f) * size, pos + new Vector2(r / 4096f, b / 3584f) * size);
    }

    private void AddHud(string id, string label, Vector2 min, Vector2 max)
    {
        var b = new HitboxData { Key = $"{Name}:hud/{id}", Owner = Name, Screen = "*", Label = label, Kind = BoxKind.Hud, BaseMin = min, BaseMax = max };
        if (Apply(b))
            _boxes.Add(b);
    }

    // ---- Clicks ----------------------------------------------------------------------------------------------------

    private HitboxData? TopAt(Vector2 p)
    {
        for (var i = _boxes.Count - 1; i >= 0; i--)
            if (_boxes[i].Contains(p))
                return _boxes[i];
        return null;
    }

    /// <summary>The box under the mouse may take it: no other plugin's window is over it. A published box's own plugin
    /// knows how its windows stack (a sub-menu beside its menu), so only other plugins' windows count; a custom box
    /// pinned to a window counts that window as its own.</summary>
    private static bool Reachable(HitboxData b, Vector2 p) =>
        XeroInput.WindowAt(p, b.Kind == BoxKind.Published ? b.Owner + "/" : b.Window.Length > 0 ? b.Window : null) == null;

    private void ProcessInput(double now)
    {
        var mouse = Ui.MousePos;
        var down = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
        var pressed = down && !_lmbWasDown;
        _lmbWasDown = down;
        var top = TopAt(mouse);
        _hovered = top != null && Reachable(top, mouse) ? top : null;
        if (!pressed || _hovered is not { } b || now < _suppressClickUntil)
            return;
        // Clicks are for the game window and our boxes only: not while the Insert menu, a text box or another
        // window is in front, and not while the game is in the background.
        if (!_ctx.Game.IsFocused || _ctx.Game.OverlayMenuOpen || !b.HasAction)
            return;
        if (b.Kind == BoxKind.Published && b.Click != null && !_config.ClickPath)
            return;
        if (b.TriggerMode == "DoubleClick")
        {
            var second = _lastClickKey == b.Key && now - _lastClickTime < 0.4;
            _lastClickKey = second ? null : b.Key;
            _lastClickTime = now;
            if (!second)
                return;
        }
        Fire(b, now);
    }

    private void Fire(HitboxData b, double now)
    {
        if (b.Click is { } action)
        {
            try { action(); }
            catch (Exception ex) { _ctx.Log.Error(ex, $"the click of {b.Key} failed"); }
            return;
        }
        if (b.VkCode <= 0)
            return;
        if (_releaseVk != 0)
            _ctx.Game.PostKey(_releaseVk, false);
        _ctx.Game.PostKey(b.VkCode, true);
        _releaseVk = b.VkCode;
        _releaseAt = now + 0.05;
    }

    /// <summary>For other plugins: run a box's click by its key.</summary>
    private bool Trigger(string key)
    {
        var b = _boxes.FirstOrDefault(x => x.Key == key);
        if (b == null || !b.HasAction)
            return false;
        Fire(b, _ctx.Game.Time);
        return true;
    }

    // ---- Editor state and saving -----------------------------------------------------------------------------------

    private void SetEditor(bool on, bool leave = true)
    {
        if (on == _editorActive)
            return;
        _editorActive = on;
        _capturingKey = false;
        if (on)
            XeroInput.EnterEditor(Name);
        else
        {
            if (leave)
                XeroInput.LeaveEditor(Name);
            _selectedKey = null;
            _selected = null;
            _drag = DragKind.None;
            XeroInput.RemoveWindows(Name + "/");
        }
        AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.EditorKey, on);
        _suppressClickUntil = _ctx.Game.Time + 0.3;
    }

    private void ResetLayout()
    {
        var backup = Path.Combine(_ctx.ConfigDirectory, $"config-before-reset-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        try
        {
            var current = Path.Combine(_ctx.ConfigDirectory, "config.json");
            if (File.Exists(current))
                File.Copy(current, backup, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ctx.Log.Error(ex, "the backup before the reset could not be written; nothing was reset");
            return;
        }
        _config.Custom.Clear();
        _config.Overrides.Clear();
        Changed();
        _ctx.Notify("Virtual Hitboxes", "Boxes reset; the old ones are saved beside the settings.");
    }

    private void Changed() => _saveDue = _ctx.Game.Time + 0.5;

    private void Save()
    {
        _saveDue = -1;
        foreach (var k in _config.Overrides.Where(p => p.Value == null || p.Value.IsEmpty).Select(p => p.Key).ToList())
            _config.Overrides.Remove(k);
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ctx.Log.Error(ex, "settings could not be saved");
        }
    }
}
