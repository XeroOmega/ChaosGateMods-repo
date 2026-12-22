using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using ChaosGate;

namespace VirtualHitboxes;

public sealed partial class Plugin : IChaosPlugin
{
    private const uint WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_KEYDOWN = 0x100;
    private const int VK_F6 = 0x75, VK_CONTROL = 0x11;

    [LibraryImport("user32.dll")]
    private static partial short GetKeyState(int key);

    private PluginContext _ctx = null!;
    private Config _config = new();
    private MenuColorsReader _colors = null!;
    private ScreenDetector _screenDetector = null!;
    private double _saveDue = -1, _suppressClickUntil;

    // Editor overlay toggle.
    private bool _editorActive;
    private volatile bool _editorToggleRequested;

    // Current hitboxes for the active screen.
    private List<HitboxData> _activeHitboxes = new();
    private string _lastScreen = "";

    // Hover tracking.
    private HitboxData? _hoveredHitbox;
    private double _hoverStartTime;

    // Click tracking for double-click detection.
    private HitboxData? _lastClickHitbox;
    private double _lastClickTime;

    // Re-scan trigger.
    private volatile bool _reScanRequested;

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _config = context.LoadConfig<Config>();
        _colors = new MenuColorsReader(context.ConfigDirectory);
        _screenDetector = new ScreenDetector();
        _editorActive = _config.EditorActive;

        context.WindowMessage += OnWindowMessage;
        context.Update += OnUpdate;

        // Publish API for companion mods: hitbox trigger callback.
        AppDomain.CurrentDomain.SetData("VirtualHitboxes.Trigger",
            new Func<string, bool>(TriggerHitboxAction));

        // Publish probe for companion mods to discover this plugin.
        AppDomain.CurrentDomain.SetData("VirtualHitboxes.Probe",
            new Func<Dictionary<string, object>>(() => new Dictionary<string, object>
            {
                { "Version", _ctx.Manifest.Version },
                { "EditorActive", _editorActive },
                { "CurrentScreen", _screenDetector.CurrentScreen },
                { "HitboxCount", _activeHitboxes.Count },
            }));
    }

    public void Dispose()
    {
        _ctx.WindowMessage -= OnWindowMessage;
        _ctx.Update -= OnUpdate;

        AppDomain.CurrentDomain.SetData("VirtualHitboxes.Trigger", null);
        AppDomain.CurrentDomain.SetData("VirtualHitboxes.Probe", null);

        if (_saveDue >= 0 && _ctx.Game.Time >= _saveDue)
            Save();
    }

    /// <summary>Called from the Update event each frame.</summary>
    private void OnUpdate()
    {
        var time = _ctx.Game.Time;

        // Handle editor toggle request.
        if (_editorToggleRequested)
        {
            _editorToggleRequested = false;
            SetEditorActive(!_editorActive);
        }

        // Probe screen detection and colours.
        _screenDetector.Probe(time);
        _colors.Probe();

        // Update hitboxes for the current screen.
        UpdateHitboxes();

        // Handle hover and click logic when not in editor mode.
        if (_editorActive) { _lmbWasDown = true; _hoveredHitbox = null; }
        else if (time >= _suppressClickUntil)
            ProcessInput();

        // Auto-save config periodically.
        if (_saveDue < 0)
            _saveDue = time + 30; // First save after 30 seconds.
        else if (time >= _saveDue)
        {
            Save();
            _saveDue = time + 60; // Then every 60 seconds.
        }
    }

    /// <summary>Update the active hitboxes based on the current screen.</summary>
    private double _lastVanillaScan; private int _lastExtRev = -1;
    private void UpdateHitboxes() {
        long nowMs = Environment.TickCount64;
        bool expired = false;
        if (AppDomain.CurrentDomain.GetData("VirtualHitboxes.ExtBoxes") is System.Collections.Concurrent.ConcurrentDictionary<string, object?[]> dict) {
            foreach (var kv in dict)
                if (kv.Value.Length > 10 && kv.Value[10] is long ts && nowMs - ts > 250 && dict.TryRemove(kv.Key, out _))
                    expired = true;
            if (expired && !dict.Keys.Any(k => !k.StartsWith("*/")))
                AppDomain.CurrentDomain.SetData("VirtualHitboxes.ExternalScreen", null);
        }
        var ext = AppDomain.CurrentDomain.GetData("VirtualHitboxes.ExternalScreen") as string;
        var sc = !string.IsNullOrEmpty(ext) ? ext : (!string.IsNullOrEmpty(_screenDetector.CurrentScreen) ? _screenDetector.CurrentScreen : "Default");
        int rev = AppDomain.CurrentDomain.GetData("VirtualHitboxes.ExtRev") is int rv ? rv : 0;
        bool vanillaTick = _ctx.Game.Time - _lastVanillaScan >= 0.5 && (AppDomain.CurrentDomain.GetData("VirtualHitboxes.ExtBoxes") is not System.Collections.IDictionary ed || ed.Count == 0);
        bool rescan = _reScanRequested || expired || sc != _lastScreen || rev != _lastExtRev || vanillaTick;
        _reScanRequested = false;
        if (!rescan) return;
        if (vanillaTick) _lastVanillaScan = _ctx.Game.Time;
        _lastScreen = sc; _lastExtRev = rev; _activeHitboxes.Clear(); _hoveredHitbox = null;

        if (_config.AutoDetect) {
            ScanVanillaClips(sc);
        }
        MergeCompanionHitboxes(sc); MergeSavedOverrides(sc);
    }
    private void ScanVanillaClips(string sc) {
        try {
            var hl = typeof(IChaosPlugin).Assembly.GetType("ChaosGate.HudLayout");
            if (hl == null) {
                var crt = _ctx.Game.Crt;
                var ap = crt.Available && crt.PictureSize.X > 0 ? crt.PicturePos : Vector2.Zero;
                var asz = crt.Available && crt.PictureSize.X > 0 ? crt.PictureSize : Ui.DisplaySize;
                if (asz.X <= 0 || asz.Y <= 0) return;
                var rep = AppDomain.CurrentDomain.GetData("HudEditor.Replaces:UiSuite") as string[] ?? Array.Empty<string>();
                void AddHud(string id, string lbl, float l, float t, float r, float b, int vk = 0x0D) {
                    float x = ap.X + l / 4096f * asz.X, y = ap.Y + t / 3584f * asz.Y, w = (r - l) / 4096f * asz.X, h = (b - t) / 3584f * asz.Y;
                    if (!_activeHitboxes.Any(b2 => b2.Id == id))
                        _activeHitboxes.Add(new HitboxData { Id = id, Label = lbl, Rect = new[] { x, y, w, h }, VkCode = vk, AutoDetected = true });
                }
                if (!rep.Contains("chat")) AddHud($"{sc}.VanillaChat", "Vanilla: Chat Box", 8, 2200, 1032, 2904, 0x0D);
                if (!rep.Contains("prompts")) AddHud($"{sc}.VanillaPrompts", "Vanilla: Action Prompts", 2520, 2280, 4040, 3460, 0x0D);
                if (!rep.Contains("status")) AddHud($"{sc}.VanillaStatus", "Vanilla: Party Status", 32, 2500, 1480, 3520, 0);
                AddHud($"{sc}.VanillaMinimap", "Vanilla: Minimap", 3472, 152, 4056, 1104, 0x4D);
                if (AppDomain.CurrentDomain.GetData("HudEditor.Vanilla:UiSuite/menu") == null)
                    AddHud($"{sc}.VanillaMenu", "Vanilla: Main Menu", 2680, 520, 3840, 2880, 0x0D);
                return;
            }
            var rc = hl.GetMethod("RecentClips");
            var sa = hl.GetProperty("ScreenArea")?.GetValue(null);
            if (rc != null && sa is ValueTuple<Vector2, Vector2> area && area.Item2.X > 0 && area.Item2.Y > 0
                && rc.Invoke(null, null) is System.Collections.IEnumerable list) {
                int ci = 0;
                foreach (var item in list) {
                    var t = item.GetType();
                    uint hits = t.GetProperty("Hits")?.GetValue(item) is uint h ? h : 0;
                    var rect = t.GetProperty("Rect")?.GetValue(item);
                    if (hits == 0 || rect == null) continue;
                    var rt = rect.GetType();
                    int l = (int)rt.GetProperty("Left")!.GetValue(rect)!, top = (int)rt.GetProperty("Top")!.GetValue(rect)!;
                    int rw = (int)rt.GetProperty("Width")!.GetValue(rect)!, rh = (int)rt.GetProperty("Height")!.GetValue(rect)!;
                    if (rw <= 40 || rh <= 24 || rw > 3600 || rh > 3000) continue;
                    float x = area.Item1.X + l / 4096f * area.Item2.X;
                    float y = area.Item1.Y + top / 3584f * area.Item2.Y;
                    float w = rw / 4096f * area.Item2.X;
                    float h2 = rh / 3584f * area.Item2.Y;
                    if (_activeHitboxes.Any(b2 => MathF.Abs(b2.Left - x) < 6 && MathF.Abs(b2.Top - y) < 6 && MathF.Abs(b2.Width - w) < 10)) continue;
                    _activeHitboxes.Add(new HitboxData { Id = $"{sc}.Vanilla{++ci}", Label = $"Vanilla UI {ci}", Rect = new[] { x, y, w, h2 }, VkCode = 0x0D, AutoDetected = true });
                }
            }
        } catch { }
    }


    private void MergeSavedOverrides(string sc) {
        if (!_config.Hitboxes.TryGetValue(sc, out var es) || es is null) return;
        foreach (var e in es) {
            var ex = _activeHitboxes.FirstOrDefault(h => h.Label == e.Label || h.Id.EndsWith("." + e.Label, StringComparison.OrdinalIgnoreCase));
            if (ex is not null) { if (e.Rect.Length == 4) ex.Rect = e.Rect; ex.ParentWindow = e.ParentWindow; ex.VkCode = e.VkCode; ex.TriggerMode = e.TriggerMode; ex.Locked = e.Locked; ex.ActionCallback = e.ActionCallback; ex.AutoDetected = false; }
            else _activeHitboxes.Add(HitboxData.FromEntry(e, $"{sc}.{e.Label}"));
        }
    }
    private static string RegisterExtCb(string sc, string id, Action cb) { var k = $"{sc}.{id}"; AppDomain.CurrentDomain.SetData($"VirtualHitboxes.Action:{k}", cb); return k; }
    private void MergeCompanionHitboxes(string sc) {
        if (AppDomain.CurrentDomain.GetData("VirtualHitboxes.ExtBoxes") is System.Collections.IDictionary d)
            foreach (System.Collections.DictionaryEntry de in d)
                if (de.Value is object?[] { Length: >= 7 } a && a[0] is string s && (s == sc || s == "*"))
                    _activeHitboxes.Add(new HitboxData { Id = $"{s}.{a[1]}", Label = $"{a[2]}", ParentWindow = $"{a[7]}", Rect = new[] { Convert.ToSingle(a[3]), Convert.ToSingle(a[4]), Convert.ToSingle(a[5]), Convert.ToSingle(a[6]) }, VkCode = a.Length > 8 && a[8] is int v ? v : 0, ActionCallback = a.Length > 9 && a[9] is Action cb ? RegisterExtCb(s, $"{a[1]}", cb) : "", AutoDetected = true });
    }
    private void ProcessInput() {
        var m = Ui.MousePos;
        var hov = _activeHitboxes.FirstOrDefault(h => { var (mn, mx) = GetEffectiveRect(h); return IsPointInRect(m, mn, mx); });
        if (hov != _hoveredHitbox) { _hoveredHitbox = hov; _hoverStartTime = _ctx.Game.Time; }
        if (hov is not null && IsLeftMouseClick()) ProcessHitboxClick(hov);
    }
    /// <summary>Check if the left mouse button was just clicked this frame.</summary>
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    private static bool _lmbWasDown;
    private static bool IsLeftMouseClick() { bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0; bool clicked = down && !_lmbWasDown; _lmbWasDown = down; return clicked; }

    /// <summary>Process a click on a hitbox.</summary>
    private void ProcessHitboxClick(HitboxData hitbox)
    {
        var time = _ctx.Game.Time;

        if (hitbox.TriggerMode == "DoubleClick")
        {
            // Check for double-click.
            if (_lastClickHitbox == hitbox && (time - _lastClickTime) < 0.4)
            {
                FireHitboxAction(hitbox);
                _lastClickHitbox = null;
                _lastClickTime = 0;
            }
            else
            {
                _lastClickHitbox = hitbox;
                _lastClickTime = time;
            }
        }
        else
        {
            // Single click.
            FireHitboxAction(hitbox);
        }
    }

    /// <summary>Fire the action for a hitbox: send key or invoke callback.</summary>
    private void FireHitboxAction(HitboxData hitbox)
    {
        if (hitbox.VkCode > 0)
        {
            // Send virtual key code via PostKey (Wine-safe).
            try
            {
                _ctx.Game.PostKey(hitbox.VkCode, true);
                _ctx.Game.PostKey(hitbox.VkCode, false);
            }
            catch
            {
                // PostKey failed; try SendInput fallback.
                SendKeyFallback(hitbox.VkCode);
            }
        }

        // Invoke action callback if set.
        if (!string.IsNullOrEmpty(hitbox.ActionCallback))
        {
            InvokeActionCallback(hitbox.ActionCallback);
        }
    }

    /// <summary>Fallback: send key via SendInput when PostKey fails.</summary>
    [LibraryImport("user32.dll")]
    private static partial uint SendInput(uint count, INPUT[] inputs, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public int Type;
        public InputUnion Union;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public InputMouse Mouse;
        [FieldOffset(0)]
        public InputKeyboard Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InputMouse
    {
        public int Dx, Dy, MouseData, DwFlags;
        public uint DwExtraInfo;
        public IntPtr HwDev;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InputKeyboard
    {
        public short Vk, Scan;
        public uint DwFlags, DwExtraInfo;
        public IntPtr HwDev;
    }

    private static void SendKeyFallback(int vkCode)
    {
        const int INPUT_KEYBOARD = 1, KEYEVENTF_KEYUP = 0x0002;

        var inputs = new INPUT[2];
        inputs[0] = new INPUT
        {
            Type = INPUT_KEYBOARD,
            Union = new InputUnion
            {
                Keyboard = new InputKeyboard { Vk = (short)vkCode, DwFlags = 0 },
            },
        };
        inputs[1] = new INPUT
        {
            Type = INPUT_KEYBOARD,
            Union = new InputUnion
            {
                Keyboard = new InputKeyboard { Vk = (short)vkCode, DwFlags = KEYEVENTF_KEYUP },
            },
        };

        SendInput(2, inputs, Marshal.SizeOf<INPUT>());
    }

    /// <summary>Invoke an action callback published by a companion mod.</summary>
    private void InvokeActionCallback(string callbackKey)
    {
        try
        {
            var data = AppDomain.CurrentDomain.GetData($"VirtualHitboxes.Action:{callbackKey}");
            if (data is Action action)
                action();
        }
        catch
        {
            // Callback not found or failed.
        }
    }

    /// <summary>Trigger a hitbox action by name (for companion mods).</summary>
    private bool TriggerHitboxAction(string hitboxId)
    {
        var hitbox = _activeHitboxes.FirstOrDefault(h => h.Id == hitboxId);
        if (hitbox is not null)
        {
            FireHitboxAction(hitbox);
            return true;
        }
        return false;
    }

    /// <summary>Set editor active state and persist.</summary>
    private void SetEditorActive(bool active)
    {
        _editorActive = active;
        _config.EditorActive = active;
        AppDomain.CurrentDomain.SetData("VirtualHitboxes.EditorActive", active);
        _suppressClickUntil = _ctx.Game.Time + 0.25;
        _saveDue = _ctx.Game.Time + 2;
    }

    /// <summary>Save config to disk.</summary>
    private void Save()
    {
        try
        {
            // Merge current hitboxes back into config for persistence.
            var screen = _screenDetector.CurrentScreen;
            if (!string.IsNullOrEmpty(screen))
            {
                var entries = _activeHitboxes
                    .Where(h => !h.AutoDetected)
                    .Select(h => new HitboxEntry
                    {
                        Label = h.Label,
                        ParentWindow = h.ParentWindow,
                        Rect = h.Rect,
                        VkCode = h.VkCode,
                        TriggerMode = h.TriggerMode,
                        Locked = h.Locked,
                        ActionCallback = h.ActionCallback,
                    }).ToList();

                if (entries.Count > 0)
                    _config.Hitboxes[screen] = entries;
            }

            _ctx.SaveConfig(_config);
            _saveDue = -1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ctx.Log.Error(ex, "Failed to save VirtualHitboxes config");
        }
    }
}
