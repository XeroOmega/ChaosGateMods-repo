using System.Text.RegularExpressions;
using ChaosGate;

namespace SkillBar;

internal sealed partial class Plugin : IModule
{
    /// <summary>Its readout on Mod Tools' Linked mods page (and the page Mod Tools has for it).</summary>
    private ModToolsLink? _diag;

    private const string WindowName = "Skill Bar";
    private const string PanelKey = "UiSuite/" + WindowName;
    private const string SelfPlacedKey = "HudEditor.SelfPlaced:" + PanelKey, MoveKey = "HudEditor.Move:" + PanelKey;
    // The full ImGui name: the HUD Layout Editor finds a window by it ("##SkillBar" is not shown but is part of it).
    private const string ButtonWindowName = "Shortcut Button##SkillBar";
    private const string ButtonKey = "UiSuite/" + ButtonWindowName;
    private const string ButtonSelfPlacedKey = "HudEditor.SelfPlaced:" + ButtonKey, ButtonMoveKey = "HudEditor.Move:" + ButtonKey;
    // Broken apart: one window per face button (by the game's button: 0 right, 1 top, 2 left, 3 bottom).
    private static readonly string[] PieceNames =
        { "Skill Button Right##SkillBar", "Skill Button Top##SkillBar", "Skill Button Left##SkillBar", "Skill Button Bottom##SkillBar" };
    private static string PieceKey(int b) => "UiSuite/" + PieceNames[b];

    private ModuleContext _ctx = null!;
    private ControllerGate _xgate = null!;
    private FrameTextures _frames = null!;
    private string _xgateLogged = "";
    private Config _config = new();
    private GameHooks _hooks = null!;
    private double _saveDue = -1;

    private Catalog? _catalog;
    private Task<Catalog>? _catalogTask;
    private string _catalogStatus = "loading";

    public bool HasSettings => true;

    private MenuColors _colours = null!;
    /// <summary>The colours to draw with: the game's menus, or the neutral 1.0 look.</summary>
    internal MenuColors.Palette Scheme => _config.ColourStyle == 0 ? _colours.Current : Classic;
    internal static readonly MenuColors.Palette Classic = new("classic",
        Plate: new(0.06f, 0.07f, 0.10f, 1f), Edge: new(0.55f, 0.60f, 0.72f, 1f), Tab: new(0.30f, 0.32f, 0.38f, 1f),
        Highlight: new(0.18f, 0.42f, 0.78f, 1f), Track: new(0.30f, 0.32f, 0.38f, 1f), Line: new(0.55f, 0.60f, 0.72f, 1f),
        Trim: new(0.86f, 0.88f, 0.93f, 1f), TrimBright: new(0.95f, 0.80f, 0.35f, 1f), Text: new(0.95f, 0.96f, 0.98f, 1f),
        TextDim: new(0.6f, 0.62f, 0.7f, 1f), PlateAlpha: 0.78f);

    // Other plugins (the menu replacer) open the picker through these; set while Skill Bar runs.
    internal const string ApiOpen = "SkillBar.Picker.Open", ApiToggle = "SkillBar.Picker.Toggle", ApiIsOpen = "SkillBar.Picker.IsOpen";

    public void Initialize(ModuleContext context)
    {
        _diag = new ModToolsLink("UiSuite", "UI Suite");
        _diag.Probe("Skill Bar", "Skill bar", () => new[] {
            "game: " + _hooks.Status,
            "names: " + _catalogStatus,
            _haveSnap ? $"set {_snap.Set + 1}, page {_snap.Page + 1}, shoulder {ShoulderName(_snap.Combo)}, SP {_snap.Sp}" : "no shortcut bar read yet",
            _hooks.Found is { } f ? $"shortcut prompt at +0x{f.Function:X}, table at state+0x{f.Table:X}" : "shortcut prompt not found",
            "controller gate: " + _xgate.Status});
        _ctx = context;
        _config = context.LoadConfig<Config>();
        Normalize();
        _hooks = new GameHooks(context) { Hide = _config.HideGamePrompt };
        _xgate = new ControllerGate(context);
        _frames = new FrameTextures(context);
        _hooks.Start(Sites.FromArray(_config.Sites), _config.SitesKey);
        StartCatalog();
        _colours = new MenuColors(context.ConfigDirectory);
        // Any thread may call these; they only set a flag the next frame reads.
        AppDomain.CurrentDomain.SetData(ApiOpen, new Action<bool>(open => { if (open && !_pickerOpen) OpenedByApi = true; _pickerOpen = open; }));
        AppDomain.CurrentDomain.SetData(ApiToggle, new Action(() => _pickerOpen = !_pickerOpen));
        AppDomain.CurrentDomain.SetData(ApiIsOpen, new Func<bool>(() => _pickerOpen));
        // Tell the HUD Layout Editor at once that the bar and its button place themselves, before the editor's first
        // layout pass: otherwise it also moves their windows itself, and the bar is moved twice until the box is touched.
        // Draw replaces these with the real rects every frame.
        if (_config.BreakApart)
            for (var b = 0; b < 4; b++)
                AppDomain.CurrentDomain.SetData("HudEditor.SelfPlaced:" + PieceKey(b), new[] { 0f, 0f, 1f, 1f });
        else
            AppDomain.CurrentDomain.SetData(SelfPlacedKey, new[] { 0f, 0f, 1f, 1f });
        if (_config.ShowPickerButton)
            AppDomain.CurrentDomain.SetData(ButtonSelfPlacedKey, new[] { 0f, 0f, 1f, 1f });
        context.Update += OnUpdate;
        context.WindowMessage += OnWindowMessage;
    }

    public void Dispose()
    {
        _diag?.Dispose();
        _ctx.Update -= OnUpdate;
        _ctx.WindowMessage -= OnWindowMessage;
        _xgate.Dispose();
        _frames.Dispose();
        AppDomain.CurrentDomain.SetData(SelfPlacedKey, null);
        AppDomain.CurrentDomain.SetData(ButtonSelfPlacedKey, null);
        for (var b = 0; b < 4; b++)
            AppDomain.CurrentDomain.SetData("HudEditor.SelfPlaced:" + PieceKey(b), null);
        AppDomain.CurrentDomain.SetData(ApiOpen, null);
        AppDomain.CurrentDomain.SetData(ApiToggle, null);
        AppDomain.CurrentDomain.SetData(ApiIsOpen, null);
        _ctx.HidesGamePart("prompt", null);
        _hooks.Dispose();
        if (_saveDue >= 0)
            Save();
    }

    private void Normalize()
    {
        var d = new Config();
        _config.SlotLooks ??= new();
        foreach (var key in _config.SlotLooks.Where(p => p.Value == null || p.Value.IsPlain || !int.TryParse(p.Key, out _)).Select(p => p.Key).ToList())
            _config.SlotLooks.Remove(key);
        if (_config.Version < 2)
        {
            // 1.1.0 had the picker's controller on by default; it is now off unless turned on.
            _config.PickerController = false;
            _config.Version = 2;
            _saveDue = 0;
        }
        if (_config.Version < 3)
        {
            // 1.3.1: keyboard and controller drive the picker by default (Xero asked for both).
            _config.PickerController = true;
            _config.Version = 3;
            _saveDue = 0;
        }
        _config.Presets ??= new();
        _config.Presets.RemoveAll(pr => pr == null || string.IsNullOrWhiteSpace(pr.Name) || pr.Table is not { Length: GameHooks.EntrySize * GameHooks.EntryCount * 2 });
        if (!float.IsFinite(_config.ButtonX) || !float.IsFinite(_config.ButtonY) || Math.Abs(_config.ButtonX) > 4000 || Math.Abs(_config.ButtonY) > 4000)
        {
            _config.ButtonMoved = false;
            _config.ButtonX = _config.ButtonY = 0;
        }
        float F(float v, float def, float lo, float hi) => Math.Clamp(float.IsFinite(v) ? v : def, lo, hi);
        _config.Scale = F(_config.Scale, d.Scale, 0.4f, 4f);
        _config.Opacity = F(_config.Opacity, d.Opacity, 0f, 1f);
        _config.SlotWidth = F(_config.SlotWidth, d.SlotWidth, 90f, 360f);
        _config.Gap = F(_config.Gap, d.Gap, 0f, 40f);
        _config.Layout = Math.Clamp(_config.Layout, 0, LayoutNames.Length - 1);
        _config.ColourStyle = Math.Clamp(_config.ColourStyle, 0, 1);
        string[] Four(string[]? a) => a is { Length: 4 } ? a.Select(x => (x ?? "").Trim()).Select(x => x.Length > 12 ? x[..12] : x).ToArray() : new[] { "", "", "", "" };
        _config.FaceKeys = Four(_config.FaceKeys);
        _config.ShoulderKeys = Four(_config.ShoulderKeys);
        _config.Glyphs = Math.Clamp(_config.Glyphs, 0, GlyphNames.Length - 1);
        if (_config.Order is not { Length: 4 } || _config.Order.Distinct().Count() != 4 || _config.Order.Any(i => i is < 0 or > 3))
            _config.Order = d.Order;
        if (!float.IsFinite(_config.X) || !float.IsFinite(_config.Y))
            _config.X = _config.Y = -1;
        float[] Places(float[]? a) => a is { Length: 4 } ? a.Select(v => float.IsFinite(v) && v <= 1f ? v : -1f).ToArray() : new[] { -1f, -1f, -1f, -1f };
        _config.PieceX = Places(_config.PieceX);
        _config.PieceY = Places(_config.PieceY);
    }

    private void Changed()
    {
        _saveDue = _ctx.Game.Time + 1.0;
        _hooks.Hide = HideGame;
    }

    /// <summary>Window Control lets the skill bar draw (no choice made, or UI Suite's picked); read on the window thread too.</summary>
    private volatile bool _may = true;

    /// <summary>The game's prompt is hidden: the bar may draw, and the player hides the game's (or picked UI Suite's in
    /// Window Control), unless the HUD Layout Editor asks for the game's back.</summary>
    private bool HideGame => _may && (_config.HideGamePrompt || ModuleContext.Picked("prompt", "SkillBar")) && !_ctx.ShowGamePart("prompt");

    private void Save()
    {
        _saveDue = -1;
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) { _ctx.Log.Error(ex, "settings could not be saved"); }
    }

    private void StartCatalog()
    {
        if (!_ctx.Memory.Available)
        {
            _catalogStatus = "memory access is not available";
            return;
        }
        var hooks = _hooks;
        _catalogTask = Task.Run(() =>
        {
            var secs = hooks.Sections();
            if (secs.All(s => s.Name != ".rdata"))
                return new Catalog();
            return GameHooks.ReadCatalog(secs, hooks.ReadSection);
        });
    }

    // ---- Render thread: what the bar shows ------------------------------------------------------------------------

    /// <summary>One button's shortcut as the bar shows it.</summary>
    internal readonly record struct SlotView(int Kind, string Name, int Cost, int Count, bool Usable, bool Live);

    private readonly GameHooks.Snapshot _snap = new();
    private bool _haveSnap;
    private double _nextRead, _lastSeqChange = -100;
    private uint _lastSeq;
    private bool _swap;

    // Texts the game made for each table entry, kept while the entry stays the same, for the rows it isn't showing.
    private readonly Dictionary<int, (byte[] Entry, string Text, bool Usable)> _seen = new();
    private readonly SlotView[,] _views = new SlotView[4, 4];

    /// <summary>True while the game is drawing its shortcut prompt (in a town or field, out of menus).</summary>
    internal bool PromptActive { get; private set; }

    private void OnUpdate()
    {
        // The HUD Layout Editor can ask for the game's own button prompt back.
        _may = _ctx.MayDraw("prompt", "SkillBar", true);
        _ctx.HidesGamePart("prompt", _may && (_config.HideGamePrompt || ModuleContext.Picked("prompt", "SkillBar")) ? "The game's button prompt (UI Suite draws its own skill bar)" : null);
        _hooks.Hide = HideGame;
        _ctx.OffersWindow("prompt", "SkillBar", "UI Suite: skill bar",
            !_hooks.Hooked ? "not found: " + _hooks.Status
            : ModuleContext.DrawState("prompt", _may, true,
                _hooks.Hide ? "drawing" : "drawing beside the game's own (Hide the game's prompt is off)"));
        _hooks.Poll();
        // The controller is held back from the game while the picker is open (the keyboard by OnWindowMessage).
        _xgate.Set(_pickerOpen && _config.PickerBlocksGame && !_ctx.Game.TextInputOpen);
        if (_xgate.Status != _xgateLogged)
        {
            _xgateLogged = _xgate.Status;
            _ctx.Log.Info("controller gate: " + _xgate.Status);
        }
        var now = _ctx.Game.Time;
        _colours.Poll(now);
        if (_hooks.Found is { } f && (_config.Sites == null || !_config.Sites.SequenceEqual(f.ToArray())))
        {
            _config.Sites = f.ToArray();
            _config.SitesKey = _hooks.ImageKey();
            _saveDue = now + 1.0;
        }
        if (_catalogTask is { IsCompleted: true })
        {
            if (_catalogTask.IsFaulted)
                _catalogStatus = "could not be read: " + _catalogTask.Exception?.GetBaseException().Message;
            else
            {
                _catalog = _catalogTask.Result;
                _catalogStatus = $"{_catalog.SkillCount} skills, {_catalog.ItemCount} items";
            }
            _catalogTask = null;
        }

        var seq = _hooks.Sequence;
        if (seq != _lastSeq)
        {
            _lastSeq = seq;
            _lastSeqChange = now;
        }
        PromptActive = _hooks.Hooked && now - _lastSeqChange < 0.35;

        if (now >= _nextPadCheck)
        {
            // Read-only: whether any controller is plugged in, for the keyboard key labels.
            _nextPadCheck = now + 2.0;
            _padSeen.Poll(now);
            ControllerConnected = _padSeen.Connected;
        }

        if (_hooks.Hooked && now >= _nextRead)
        {
            _nextRead = now + 1.0 / 30;
            _haveSnap = _hooks.Read(_snap);
            if (_haveSnap)
            {
                Rebuild(seq);
                LearnKeys();
            }
        }

        if (_saveDue >= 0 && now >= _saveDue)
            Save();
    }

    // ---- Keyboard keys ---------------------------------------------------------------------------------------------

    private readonly Gamepad _padSeen = new();
    private double _nextPadCheck;
    private readonly byte[] _prevPress = new byte[4];
    private int _prevCombo = -1;

    internal bool ControllerConnected { get; private set; }

    /// <summary>True when the bar shows keyboard keys: chosen in the settings, or no controller is connected.</summary>
    internal bool KeyboardGlyphs => _config.Glyphs == 3 || (_config.KeysWithoutController && !ControllerConnected);

    // When the game starts a button's press animation or switches the shoulder row, the key held is that button's.
    private void LearnKeys()
    {
        var learn = !ControllerConnected && _ctx.Game.IsFocused && !_ctx.Game.OverlayMenuOpen && PromptActive;
        List<int>? down = null;
        for (var slot = 0; slot < 4; slot++)
        {
            var p = _snap.Press[slot];
            if (learn && p > 0 && _prevPress[slot] == 0)
            {
                down ??= KeyLearner.KeysDown();
                var k = KeyLearner.Single(down, _config.ShoulderKeys);
                var button = GameHooks.SlotOf(slot, _swap);
                if (k != 0 && _config.FaceKeys[button] != KeyLearner.Name(k))
                {
                    _config.FaceKeys[button] = KeyLearner.Name(k);
                    _saveDue = _ctx.Game.Time + 1.0;
                }
            }
            _prevPress[slot] = p;
        }
        if (_snap.Combo != _prevCombo)
        {
            if (learn && _prevCombo >= 0)
            {
                down ??= KeyLearner.KeysDown();
                var k = KeyLearner.Single(down, _config.FaceKeys);
                if (k != 0 && _config.ShoulderKeys[_snap.Combo] != KeyLearner.Name(k))
                {
                    _config.ShoulderKeys[_snap.Combo] = KeyLearner.Name(k);
                    _saveDue = _ctx.Game.Time + 1.0;
                }
            }
            _prevCombo = _snap.Combo;
        }
    }

    private static readonly Regex SpLabel = new(@"^SP\s*(\d+)\s*:\s*(.*)$", RegexOptions.Compiled);
    private static readonly Regex CountLabel = new(@"^(\d+)x\s+(.*)$", RegexOptions.Compiled);

    private void Rebuild(uint seq)
    {
        // The live texts the game just made for the shoulder it shows.
        for (var b = 0; b < 4; b++)
        {
            if (_hooks.ReadLabel(b) is not { } l || seq - l.Sequence > 3)
                continue;
            _swap = l.Swap;
            var idx = GameHooks.Index(_snap.Set, _snap.Page, _snap.Combo, GameHooks.SlotOf(b, l.Swap));
            var entry = Entry(idx);
            _seen[idx] = (entry, l.Text, Usable(l.Color));
        }
        for (var c = 0; c < 4; c++)
            for (var b = 0; b < 4; b++)
                _views[c, b] = Build(c, b);
    }

    private byte[] Entry(int idx) => _snap.Table.AsSpan(idx * GameHooks.EntrySize, GameHooks.EntrySize).ToArray();

    // The game draws a usable shortcut in its normal grey (0x80 per channel) and one it can't use now darker.
    private static bool Usable(uint color) => (color & 0xFF) >= 0x78 && ((color >> 8) & 0xFF) >= 0x78;

    private SlotView Build(int combo, int button)
    {
        var idx = GameHooks.Index(_snap.Set, _snap.Page, combo, GameHooks.SlotOf(button, _swap));
        var e = _snap.Table.AsSpan(idx * GameHooks.EntrySize, GameHooks.EntrySize);
        int kind = e[0];
        if (kind == 0 || kind > 5)
            return new SlotView(0, "", 0, 0, true, false);
        var live = combo == _snap.Combo;
        int id = e[2] | e[3] << 8;
        if (_seen.TryGetValue(idx, out var s) && s.Entry.AsSpan().SequenceEqual(e))
        {
            var v = Parse(kind, s.Text, s.Usable, live);
            // The game cuts long names short; the catalog has them whole.
            if (v.Name.EndsWith("...") || v.Name.EndsWith("\u2026"))
            {
                var full = kind is 2 or 4 ? _catalog?.FindSkill(id)?.Name : kind is 3 or 5 ? _catalog?.FindItem(e[4], id) : null;
                if (full != null)
                    v = v with { Name = full };
            }
            return v;
        }
        switch (kind)
        {
            case 1:
            {
                var len = e[1..21].IndexOf((byte)0);
                var msg = System.Text.Encoding.ASCII.GetString(e.Slice(1, len < 0 ? 20 : len));
                return new SlotView(1, msg, 0, 0, true, false);
            }
            case 2 or 4:
            {
                var sk = _catalog?.FindSkill(id);
                if (sk is { } k)
                    return new SlotView(kind, k.Name, k.Sp, 0, k.Sp <= _snap.Sp, false);
                return new SlotView(kind, $"Skill {id}", 0, 0, true, false);
            }
            default:
            {
                var name = _catalog?.FindItem(e[4], id) ?? $"Item {id}";
                return new SlotView(kind, name, 0, -1, true, false);
            }
        }
    }

    private static SlotView Parse(int kind, string text, bool usable, bool live)
    {
        var m = SpLabel.Match(text);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var sp))
            return new SlotView(kind, m.Groups[2].Value, sp, 0, usable, live);
        m = CountLabel.Match(text);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var n))
            return new SlotView(kind, m.Groups[2].Value, 0, n, usable, live);
        return new SlotView(kind, text, 0, 0, usable, live);
    }

    // ---- While the picker is open the game gets no key presses or controller input, as with its own menus ----------

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public uint Type, Size;
        public nint Device, WParam;
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static unsafe partial uint GetRawInputData(nint input, uint command, void* data, ref uint size, uint headerSize);

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static unsafe partial uint GetRawInputData(nint input, uint command, byte* data, ref uint size, uint headerSize);

    /// <summary>
    /// Keeps key presses (key down, characters) and raw keyboard and controller input from the game while the picker
    /// is open, the way the game's own menus and chat box stop the character: the picker reads the keyboard and
    /// controller itself, and the character no longer walks or opens the map. Key releases and the mouse still pass,
    /// so nothing stays held. Off while the game's chat box has the keyboard.
    /// </summary>
    private unsafe void OnWindowMessage(WindowMessage m)
    {
        if (!_pickerOpen || !_config.PickerBlocksGame || _ctx.Game.TextInputOpen)
            return;
        switch (m.Msg)
        {
            case 0x0104 when m.WParam == 0x73:      // Alt+F4 still closes the game
                return;
            case 0x0100 when XeroMods.XeroInput.IsEditorHotkey((int)(m.WParam & 0xFF)):   // Ctrl+F6 / Ctrl+F7: the editors
                return;
            case 0x0100 or 0x0104 or 0x0102 or 0x0106 or 0x0109:   // key down, sys key down, char, sys char, unichar
                m.Handled = true;
                m.Result = 0;
                return;
            case 0x00FF:                            // WM_INPUT
            {
                var size = 0u;
                var hs = (uint)sizeof(RawInputHeader);
                if (GetRawInputData((nint)m.LParam, 0x10000003, (void*)null, ref size, hs) != 0 || size < hs || size > 4096)
                    return;
                var buf = stackalloc byte[(int)size];
                if (GetRawInputData((nint)m.LParam, 0x10000003, buf, ref size, hs) == uint.MaxValue)
                    return;
                var type = ((RawInputHeader*)buf)->Type;
                // Keyboard: only presses (a release has RI_KEY_BREAK in its flags); controllers (HID): everything.
                var block = type == 2 || (type == 1 && size >= hs + 4 && (*(ushort*)(buf + hs + 2) & 1) == 0);
                if (block)
                {
                    m.Handled = true;
                    m.Result = 0;
                }
                return;
            }
        }
    }
}
