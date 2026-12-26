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
// Compiled into the HUD Layout Editor (HUDEDITOR_HOSTED), this class must not be exported: ChaosGate runs the first
// exported IChaosPlugin it finds in a plugin's DLL, which would then be this one instead of the editor.
#if HUDEDITOR_HOSTED
internal sealed partial class Plugin : IChaosPlugin
#else
public sealed partial class Plugin : IChaosPlugin
#endif
{
    internal const string Name = "VirtualHitboxes";
    private const uint WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
    private const int VK_F6 = 0x75, VK_LBUTTON = 0x01;
    private const string WantsHudKey = "VirtualHitboxes.WantsHud";
    // The lights and labels are drawn on the boxes they belong to: the HUD Layout Editor must not offer to move them.
    private const string FixedLooseKey = "HudEditor.Fixed:" + Name + "/#overlay";

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    private PluginContext _ctx = null!;
    private Config _config = new();
    private readonly MenuColorsReader _colors = new();
    private CompanionCommands _commands = null!;
    private GameMenu? _gameMenu;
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

    /// <summary>Run as a part of the HUD Layout Editor (1.7.3 and later), which owns the plugin: no settings window of
    /// its own (its pages are in the editor's), and its settings stay in data\pluginConfigs\VirtualHitboxes, so boxes
    /// saved by the separate plugin and the Companion's commands keep working.</summary>
    internal bool Hosted { get; init; }

    /// <summary>Where its settings are: its own config folder, also when run by the HUD Layout Editor.</summary>
    private string _dir = "";

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _dir = Hosted ? Path.GetFullPath(Path.Combine(context.ConfigDirectory, "..", Name)) : context.ConfigDirectory;
        _config = Hosted ? LoadHosted() : context.LoadConfig<Config>();
        Migrate();
        _commands = new CompanionCommands(_dir);
        context.WindowMessage += OnWindowMessage;
        context.Update += OnUpdate;
        AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.ProbeKey, new Func<Dictionary<string, object>>(() => new()
        {
            ["Version"] = _ctx.Manifest.Version,
            ["EditorActive"] = _editorActive,
            ["Screen"] = _screen,
            ["Boxes"] = _boxes.Count,
        }));
        _diag = new ModToolsLink("VirtualHitboxes", "Virtual Hitboxes");
        _diag.Probe("Debug", "Clicks and boxes", () =>
        {
            var presses = _presses.ToArray();
            _presses.Clear();
            return new Dictionary<string, object> { ["screen"] = _screen, ["presses"] = presses, ["placement"] = _gameMenu?.Placement ?? "" };
        });
        AppDomain.CurrentDomain.SetData("VirtualHitboxes.Trigger", new Func<string, bool>(Trigger));
        AppDomain.CurrentDomain.SetData(ProfileKey, new Func<string, bool>(p => SetProfile(p, notify: false)));
        AppDomain.CurrentDomain.SetData(ProfileNowKey, _config.Profile);
        AppDomain.CurrentDomain.SetData(FixedLooseKey, true);
        PublishClickPath();
        SetGameMenu(_config.GameMenu);
    }

    public void Dispose()
    {
        _window?.Dispose();
        _ctx.WindowMessage -= OnWindowMessage;
        _ctx.Update -= OnUpdate;
        SetGameMenu(false);
        _diag?.Dispose();
        if (_releaseVk != 0)
            _ctx.Game.PostKey(_releaseVk, false);
        SetEditor(false);
        AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.ProbeKey, null);
        AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.ClickPathKey, null);
        AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.FiredKey, null);
        AppDomain.CurrentDomain.SetData("VirtualHitboxes.Trigger", null);
        AppDomain.CurrentDomain.SetData(ProfileKey, null);
        AppDomain.CurrentDomain.SetData(ProfileNowKey, null);
        AppDomain.CurrentDomain.SetData(WantsHudKey, null);
        AppDomain.CurrentDomain.SetData(FixedLooseKey, null);
        XeroInput.RemoveWindows(Name + "/");
        if (_saveDue >= 0)
            Save();
    }

    /// <summary>Starts or stops reading the game's own menu and screens.</summary>
    private void SetGameMenu(bool on)
    {
        if (on == (_gameMenu != null))
            return;
        if (on)
        {
            try { _gameMenu = new GameMenu(_ctx, () => _config.GamePlace); }
            catch (Exception ex) { _ctx.Log.Error(ex, "the game's menu can't be read"); }
        }
        else
        {
            _gameMenu?.Dispose();
            _gameMenu = null;
        }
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
        if (_config.Version < 3)
        {
            // 1.2.0: the outlines in the HUD Layout Editor are off by default; settings from before had them on.
            _config.ShowInHudEditor = false;
            _saveDue = 0;
        }
        _config.Version = 3;
        foreach (var c in _config.Custom)
        {
            if (string.IsNullOrEmpty(c.Id))
                c.Id = NewId();
            if (c.Rect is not { Length: 4 } || !c.Rect.All(float.IsFinite))
                c.Rect = new float[] { 100, 100, 160, 40 };
        }
        _config.GamePlace ??= new();
        if (_config.GamePlace.Version < 2)
        {
            // The boxes over the game's menu and screens are measured now: guessed places and the moves made to line
            // them up are dropped (a key, label or lock set on them stays).
            _config.GamePlace = new GameMenuPlace { Version = 2 };
            foreach (var (key, o) in _config.Overrides.Where(o => o.Key.StartsWith(Name + ":Game ", StringComparison.Ordinal)).ToList())
            {
                (o.Dx, o.Dy, o.Dw, o.Dh) = (0, 0, 0, 0);
                if (o.IsEmpty)
                    _config.Overrides.Remove(key);
            }
            _saveDue = 0;
        }
        _config.HoverAlpha = Math.Clamp(float.IsFinite(_config.HoverAlpha) ? _config.HoverAlpha : 0.3f, 0.05f, 0.9f);
        _config.EditorBorderThickness = Math.Clamp(float.IsFinite(_config.EditorBorderThickness) ? _config.EditorBorderThickness : 2f, 1f, 6f);
    }

    private static string NewId() => Guid.NewGuid().ToString("N")[..8];

    // ---- Profiles: which boxes run ---------------------------------------------------------------------------------
    // Switched live, no reload: vanilla (the game's own windows and HUD), mods (what other plugins publish), both, none.
    // Your own boxes run in every profile but none. The editor shows every box whatever the profile.
    internal static readonly string[] Profiles = { "both", "vanilla", "mods", "none" };
    private const string ProfileKey = "VirtualHitboxes.SetProfile", ProfileNowKey = "VirtualHitboxes.Profile";
    private volatile bool _cycleProfile;

    internal static string ProfileName(string p) => p switch
    {
        "vanilla" => "Vanilla: the game's own windows and HUD",
        "mods" => "Mods: the windows of the plugins hooked in",
        "none" => "None: no boxes run",
        _ => "Both: the game's and the plugins'",
    };

    private bool SetProfile(string p, bool notify)
    {
        p = (p ?? "").Trim().ToLowerInvariant();
        if (!Profiles.Contains(p))
            return false;
        if (p != _config.Profile)
        {
            _config.Profile = p;
            AppDomain.CurrentDomain.SetData(ProfileNowKey, p);
            _hovered = null;
            Changed();
        }
        if (notify)
            _ctx.Notify("Virtual Hitboxes", ProfileName(p));
        return true;
    }

    private bool RunVanilla => _editorActive || _config.Profile is "both" or "vanilla";
    private bool RunMods => _editorActive || _config.Profile is "both" or "mods";
    private bool RunAny => _editorActive || _config.Profile != "none";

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
            && !_ctx.Game.TextInputOpen && XeroInput.CtrlHeld && (GetAsyncKeyState(0x10) & 0x8000) != 0)
        {
            _cycleProfile = true;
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
            case { } c when c.StartsWith("Profile:", StringComparison.Ordinal): SetProfile(c[8..], notify: true); break;
        }
        if (_cycleProfile)
        {
            _cycleProfile = false;
            SetProfile(Profiles[(Array.IndexOf(Profiles, _config.Profile) + 1) % Profiles.Length], notify: true);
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
        try { _gameMenu?.Update(now); }
        catch (Exception ex)
        {
            _ctx.Log.Error(ex, "reading the game's menu failed; its boxes are off until the next start");
            SetGameMenu(false);
        }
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
        return _gameMenu?.Screen ?? "Field";
    }

    private void Gather()
    {
        _screen = CurrentScreen();
        var keepSelected = _selectedKey;
        _boxes.Clear();
        if (!RunAny)
        {
            _selected = null;
            return;
        }
        if (_config.AutoDetect && RunVanilla)
            AddHudBoxes();
        foreach (var c in _config.Custom)
            if (!c.Disabled || _editorActive)
                if (c.Screen == "*" || c.Screen == _screen)
                    AddCustom(c);
        AddPublished();
        _selected = keepSelected == null ? null : _boxes.FirstOrDefault(b => b.Key == keepSelected);
    }

    private static float Num(object? o) => o switch
    {
        float f => f,
        double d => (float)d,
        int i => i,
        long l => l,
        _ => float.NaN,
    };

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
            // Another plugin's numbers, of whatever type it sent: a bad entry is dropped, not thrown on every frame.
            float x = Num(a[4]), y = Num(a[5]), w = Num(a[6]), h = Num(a[7]);
            if (!float.IsFinite(x + y + w + h))
            {
                d.TryRemove(key, out _);
                continue;
            }
            var min = new Vector2(x, y);
            var max = min + new Vector2(w, h);
            // This plugin's own published boxes are the ones over the game's menu and screens.
            if ((a[0] as string == Name ? !RunVanilla : !RunMods))
                continue;
            var b = new HitboxData
            {
                Key = key, Owner = a[0] as string ?? "", Screen = a[1] as string ?? "", Label = a[3] as string ?? "",
                Kind = BoxKind.Published, BaseMin = min, BaseMax = max, Window = a[8] as string ?? "",
                VkCode = a[9] is int vk ? vk : 0, Click = a[10] as Action, Flags = a[11] is int f ? f : 0,
            };
            if (b.Owner == Name && _gameMenu?.RoundingOf(key) is >= 0 and var r)
                b.Rounding = r;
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
        if (o.Rounding >= 0)
            b.Rounding = o.Rounding;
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
            TriggerMode = c.TriggerMode, Locked = c.Locked, Custom = c, Rounding = c.Rounding,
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
        if (_gameMenu?.Screen != null && id != "chat" && !_editorActive)
            return;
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

    // Dormant tap for Mod Tools (switched on only by it, under "ModTools.Flag:VirtualHitboxes.Debug"): the last presses
    // with what became of them, read and emptied through the "VirtualHitboxes/Debug" probe. Mod Tools logs them.
    // Mod Tools' Virtual Hitboxes switch: an older key, not in ModToolsLink's "<plugin>/<name>" form, so read as it is.
    internal static bool ModToolsTap => AppDomain.CurrentDomain.GetData("ModTools.Flag:VirtualHitboxes.Debug") is true;

    /// <summary>Its readout on Mod Tools' Linked mods page (and the Virtual Hitboxes card Mod Tools has).</summary>
    private ModToolsLink? _diag;
    private readonly Queue<string> _presses = new();

    private void ProcessInput(double now)
    {
        var mouse = Ui.MousePos;
        var down = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
        var pressed = down && !_lmbWasDown;
        _lmbWasDown = down;
        var top = TopAt(mouse);
        _hovered = top != null && Reachable(top, mouse) ? top : null;
        if (!pressed)
            return;
        var outcome = Press(top, mouse, now);
        if (ModToolsTap)
        {
            if (_presses.Count >= 40)
                _presses.Dequeue();
            _presses.Enqueue($"click at ({mouse.X:0},{mouse.Y:0}) screen '{_screen}', {_boxes.Count} boxes: " + outcome);
        }
    }

    /// <summary>A left press: runs the box under the mouse if it may; says what happened.</summary>
    private string Press(HitboxData? top, Vector2 mouse, double now)
    {
        if (top == null)
            return "no box here";
        var b = top;
        if (_hovered == null)
            return $"{b.Key} is under {XeroInput.WindowAt(mouse, b.Kind == BoxKind.Published ? b.Owner + "/" : b.Window.Length > 0 ? b.Window : null)}";
        if (now < _suppressClickUntil)
            return $"{b.Key}: just after the editor closed";
        // Clicks are for the game window and our boxes only: not while the Insert menu, a text box or another
        // window is in front, and not while the game is in the background.
        if (!_ctx.Game.IsFocused)
            return $"{b.Key}: the game window isn't focused";
        if (!MouseOnGame)
            return $"{b.Key}: one of the Insert menu's windows is over it";
        if (!b.HasAction)
            return $"{b.Key}: nothing to do" + (b.SelfClick ? " (its plugin clicks it)" : "");
        if (b.Kind == BoxKind.Published && b.Click != null && !_config.ClickPath)
            return $"{b.Key}: its plugin clicks it (click path off)";
        if (b.TriggerMode == "DoubleClick")
        {
            var second = _lastClickKey == b.Key && now - _lastClickTime < 0.4;
            _lastClickKey = second ? null : b.Key;
            _lastClickTime = now;
            if (!second)
                return $"{b.Key}: first of a double click";
        }
        Fire(b, now);
        return $"{b.Key}: ran" + (b.Click != null ? "" : $" (key 0x{b.VkCode:X2})");
    }

    private void Fire(HitboxData b, double now)
    {
        // Owners whose own click is the fallback see that this one was run here.
        AppDomain.CurrentDomain.SetData(VirtualHitboxesLink.FiredKey, new object[] { b.Key, b.Owner, Environment.TickCount64 });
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
        var backup = Path.Combine(_dir, $"config-before-reset-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        try
        {
            var current = Path.Combine(_dir, "config.json");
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
        try
        {
            if (Hosted)
                SaveHosted();
            else
                _ctx.SaveConfig(_config);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ctx.Log.Error(ex, "Virtual Hitboxes' settings could not be saved");
        }
    }

    // ChaosGate's own config format (its LoadConfig / SaveConfig), in Virtual Hitboxes' folder.
    private static readonly System.Text.Json.JsonSerializerOptions HostedJson = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private Config LoadHosted()
    {
        var path = Path.Combine(_dir, "config.json");
        try
        {
            if (File.Exists(path))
                return System.Text.Json.JsonSerializer.Deserialize<Config>(File.ReadAllText(path), HostedJson) ?? new Config();
        }
        catch (Exception ex)
        {
            _ctx.Log.Error(ex, "Virtual Hitboxes' settings could not be read, using defaults");
        }
        return new Config();
    }

    private void SaveHosted()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "config.json");
        var temp = path + ".tmp";
        File.WriteAllText(temp, System.Text.Json.JsonSerializer.Serialize(_config, HostedJson));
        File.Move(temp, path, overwrite: true);
    }
}
