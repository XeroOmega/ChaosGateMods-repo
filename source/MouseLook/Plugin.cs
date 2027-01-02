using System.Numerics;
using ChaosGate;

namespace MouseLook;

/// <summary>
/// The ReFragmented Linux Companion's mouse and keyboard controls as a ChaosGate plugin. The mouse is read in the game
/// window (raw input, or the cursor when raw input doesn't arrive), the bound inputs from its window messages, and only
/// the game's own keys are pressed. Windows and Wine/Proton work the same way: no X11 helper, uinput or root.
/// </summary>
public sealed partial class Plugin : IChaosPlugin
{
    private PluginContext _ctx = null!;
    private Config _config = new();
    private Engine _engine = null!;
    private Dictionary<string, string[]> _bindings = new();
    /// <summary>Virtual-key code to action name, for the inputs bound now.</summary>
    private volatile Dictionary<int, string> _byInput = new();
    private volatile int[] _captureVks = { 0x77 };
    private int _scrollVk = 0x78;

    private volatile bool _capture, _focused, _textOpen, _menuOpen, _wantCapture;
    private volatile bool _lostFocus;
    private double _unfocusedSince = -1, _saveAt = -1;

    // Raw input: registered on the window thread at the first message.
    private volatile bool _rawChecked, _weRegistered, _noLegacy, _rawEver;
    private volatile bool _cursorHidden;
    /// <summary>How many times this mod lowered the cursor's show count (window thread), to raise it back exactly.</summary>
    private int _hideCount;
    /// <summary>The pointer's show count was checked (at the first message, and after each release).</summary>
    private volatile bool _cursorChecked;
    private Win32.POINT _clipCentre, _clipSize;
    private double _clipAt;
    private bool _wasLooking;
    private string _status = "";
    private readonly Queue<(string Title, string Text)> _notes = new();

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _config = context.LoadConfig<Config>();
        _engine = new Engine { Fault = e => _ctx.Log.Error("input thread stopped: " + e) };
        if (!_config.ImportChecked)
        {
            _config.ImportChecked = true;
            if (CompanionImport.Find() is { } path)
                Import(path, quiet: false);
            Save();
        }
        if (!_config.ToggleRAdded)
        {
            _config.ToggleRAdded = true;
            if (_config.Bindings.TryGetValue("capture", out var cap) && cap.Length == 1 && cap[0] == "f8")
                _config.Bindings["capture"] = new[] { "r", "f8" };
            Save();
        }
        ApplyConfig();
        _capture = _config.StartOn;
        InitDirect();
        context.Update += Update;
        context.WindowMessage += OnWindowMessage;
    }

    public void Dispose()
    {
        XeroMods.ModLink.HookList.Clear("MouseLook");
        DisposeDirect();
        _window?.Dispose();
        _ctx.Update -= Update;
        // Show the cursor again (on the window thread, which owns its show count) before letting go of the messages.
        if (_cursorHidden || Volatile.Read(ref _hideCount) > 0)
        {
            ReleasePointer();
            var until = Environment.TickCount64 + 150;
            while (Volatile.Read(ref _hideCount) > 0 && Environment.TickCount64 < until)
                Thread.Sleep(5);
        }
        _ctx.WindowMessage -= OnWindowMessage;
        _engine.Looking = false;
        _engine.Allowed = false;
        _engine.Dispose();
        ReleasePointer();
        if (_weRegistered)
            Win32.UnregisterMouse();
        if (_saveAt >= 0)
            Save();
    }

    private void ApplyConfig()
    {
        _bindings = Bindings.Load(_config.Bindings, w => _ctx.Log.Info("bindings: " + w));
        _captureVks = _bindings["capture"].Select(n => Bindings.Inputs[n]).ToArray();
        _scrollVk = Bindings.Inputs[_bindings["scroll_mode"][0]];
        var by = new Dictionary<int, string>();
        foreach (var (action, inputs) in _bindings)
            foreach (var n in inputs)
                by[Bindings.Inputs[n]] = action;
        _byInput = by;
        _engine.SetMap(_bindings);
        _engine.ClearInputs();
        _engine.Sensitivity = Math.Clamp(_config.Sensitivity, 0.05f, 100f);
        _engine.ScrollStep = Math.Clamp(_config.ScrollStep, 0.1f, 10f);
        _engine.InvertY = _config.InvertY;
        _engine.ScrollZoom = _config.ScrollZoom;
        _engine.HoldCamera = _config.CameraKeys != "tap";
        _engine.KeysWhenOff = _config.KeysWhenOff;
    }

    private void Changed()
    {
        ApplyConfig();
        _saveAt = _ctx.Game.Time + 1.0;
    }

    private void Save()
    {
        _saveAt = -1;
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) { _ctx.Log.Error(ex, "saving the settings"); }
    }

    private void Note(string title, string text)
    {
        lock (_notes)
            _notes.Enqueue((title, text));
    }

    // ---- Every frame (render thread) -----------------------------------------------------------------------------

    private void Update()
    {
        var now = _ctx.Game.Time;
        _focused = _ctx.Game.IsFocused;
        _textOpen = _ctx.Game.TextInputOpen;
        _menuOpen = _ctx.Game.OverlayMenuOpen;
        lock (_notes)
            while (_notes.TryDequeue(out var n))
                _ctx.Notify(n.Title, n.Text);
        while (_heard.TryDequeue(out var h))
            Bind(h.Action, h.Input);
        // Listening for a new binding ends after 10 seconds, or when the menu closes (it holds mouse look off meanwhile).
        if (_listen != null && (now - _listenSince > 10 || !_menuOpen))
        {
            _listen = null;
            _bindNote = _menuOpen ? "Nothing pressed; cancelled." : "Cancelled (the menu closed).";
        }

        if (_wantCapture)
        {
            _wantCapture = false;
            if (!DirectToggle())
            {
                _capture = !_capture;
                _status = _capture ? "Mouse look on" : "Mouse look off";
            }
        }
        // The game losing focus turns mouse look off (brief focus flicker is ignored), as in the Companion.
        if (_lostFocus || !_focused)
        {
            if (_unfocusedSince < 0)
                _unfocusedSince = now;
            if (_capture && (now - _unfocusedSince > 0.3 || _lostFocus))
            {
                _capture = false;
                _status = "Mouse look off: the game lost focus";
            }
            _lostFocus = false;
        }
        else
            _unfocusedSince = -1;

        var allowed = _focused && !_textOpen && !_menuOpen && _listen == null && GrabAllowed(now);
        // Mouse Look 2.0 (developer key): the camera moved directly, looking whenever no game menu is up.
        var looking = DirectFrame(now, _capture) && allowed;
        _engine.Allowed = allowed;
        _engine.Looking = looking;
        if (looking)
            HoldPointer(now);
        else if (_wasLooking)
        {
            ReleasePointer();
            _engine.ClearInputs();
        }
        if (!allowed && _wasAllowed)
            _engine.ClearInputs();
        _wasAllowed = allowed;
        _wasLooking = looking;
        DirectMove(looking);

        if (_saveAt >= 0 && now >= _saveAt)
            Save();
    }

    private bool _wasAllowed;

    // ---- Mouse grab: one mouse mod at a time ------------------------------------------------------------------------
    // Two mods holding and hiding the pointer at once fight over it (the game stutters when the mouse stops). The
    // player picks; by default a mouse mod they already have on keeps the mouse.
    private static readonly (string Name, string Title)[] OtherMouseMods = { ("KeyboardMouse", "Chaos KBM") };
    private string? _otherMouse;
    private double _otherCheckedAt = -10;

    /// <summary>The title of another mouse mod switched on in ChaosGate's plugin list, or null.</summary>
    private string? OtherMouse(double now)
    {
        if (now - _otherCheckedAt < 2)
            return _otherMouse;
        _otherCheckedAt = now;
        try
        {
            var list = Path.GetFullPath(Path.Combine(_ctx.ConfigDirectory, "..", "..", "plugins.json"));
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(list));
            string? found = null;
            if (doc.RootElement.TryGetProperty("Enabled", out var en) && en.ValueKind == System.Text.Json.JsonValueKind.Array)
                foreach (var e in en.EnumerateArray())
                    foreach (var (name, title) in OtherMouseMods)
                        if (e.ValueKind == System.Text.Json.JsonValueKind.String && e.GetString() == name)
                            found = title;
            _otherMouse = found;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            // Kept as it was: the list is being written.
        }
        return _otherMouse;
    }

    private bool GrabAllowed(double now) => _config.MouseGrab switch
    {
        1 => true,
        2 => false,
        _ => OtherMouse(now) == null,
    };

    /// <summary>Keeps the hidden cursor in the middle of the game window, held there with a clip rect, and turns its
    /// movement into camera movement when raw input hasn't arrived (some Wine setups).</summary>
    private void HoldPointer(double now)
    {
        var hwnd = _ctx.Game.WindowHandle;
        if (!Win32.WindowCentre(hwnd, out var c, out var size))
            return;
        if (!_cursorHidden)
        {
            _cursorHidden = true;
            Win32.PostMessageW(hwnd, 0 /* WM_NULL: the window thread hides the cursor */, 0, 0);
        }
        var have = Win32.GetCursorPos(out var p);
        if (!_rawEver)
        {
            // No raw input: the pointer's own movement is the mouse, so it goes back to the middle every frame.
            if (have && _wasLooking)
                _engine.AddMove(p.X - c.X, p.Y - c.Y);
            Win32.SetCursorPos(c.X, c.Y);
        }
        else if (!have || Math.Abs(p.X - c.X) > Math.Max(8, size.X / 10) || Math.Abs(p.Y - c.Y) > Math.Max(8, size.Y / 10))
            // Raw input moves the camera; the hidden pointer only goes back when it drifted (every move of it is a
            // pointer warp under Wine, a small hitch).
            Win32.SetCursorPos(c.X, c.Y);
        // Clip when the window moved or changed size, or the clip was dropped; not on a timer (Wine grabs the pointer
        // again on every clip).
        int hw = Math.Max(4, size.X / 4), hh = Math.Max(4, size.Y / 4);
        if (c.X != _clipCentre.X || c.Y != _clipCentre.Y || size.X != _clipSize.X || size.Y != _clipSize.Y
            || (now - _clipAt > 0.5 && !Win32.Clipped(c, hw, hh)))
        {
            if (c.X != _clipCentre.X || c.Y != _clipCentre.Y || size.X != _clipSize.X || size.Y != _clipSize.Y || !Win32.Clipped(c, hw, hh))
                Win32.Clip(c, hw, hh);
            (_clipCentre, _clipSize, _clipAt) = (c, size, now);
        }
    }

    private void ReleasePointer()
    {
        if (!_cursorHidden && _clipAt == 0)
            return;
        _cursorHidden = false;
        _cursorChecked = false;
        Win32.PostMessageW(_ctx.Game.WindowHandle, 0 /* WM_NULL: the window thread shows the cursor */, 0, 0);
        _clipAt = 0;
        _clipCentre = default;
        Win32.Unclip();
    }

    // ---- Window messages (window thread) --------------------------------------------------------------------------

    private void OnWindowMessage(WindowMessage m)
    {
        if (!_rawChecked)
        {
            _rawChecked = true;
            var (registered, noLegacy) = Win32.MouseRegistration();
            _noLegacy = noLegacy;
            if (!registered)
                _weRegistered = Win32.RegisterMouse(m.Hwnd);
            _ctx.Log.Info(registered ? $"the game takes raw mouse input{(noLegacy ? " (no legacy messages)" : "")}"
                : _weRegistered ? "raw mouse input asked for" : "raw mouse input not available; the cursor is used");
        }
        SyncCursor();
        var msg = m.Msg;
        switch (msg)
        {
            case Win32.WM_ACTIVATEAPP when m.WParam == 0:
            case Win32.WM_KILLFOCUS:
                _lostFocus = true;
                _engine.ClearInputs();
                return;
            case Win32.WM_SETCURSOR when _cursorHidden && (m.LParam & 0xFFFF) == 1 /* HTCLIENT */:
                Win32.SetCursor(0);
                m.Result = 1;
                m.Handled = true;
                return;
            case Win32.WM_INPUT:
                OnRawInput(m);
                return;
        }
        if (Win32.GetMessageExtraInfo() == Win32.Tag)
            return; // one of this mod's own key presses
        if (msg is Win32.WM_KEYDOWN or Win32.WM_SYSKEYDOWN or Win32.WM_KEYUP or Win32.WM_SYSKEYUP)
            OnKey(m);
        else if (msg is >= Win32.WM_MOUSEFIRST and <= Win32.WM_MOUSELAST and not 0x0200 /* WM_MOUSEMOVE */)
            OnMouse(m);
    }

    /// <summary>Hides the cursor while mouse look holds it, shows it again after. ShowCursor counts per thread (the
    /// window's), and the overlay's ImGui sets the cursor itself every frame, so hiding it by show count is what keeps it
    /// gone. Window thread only.</summary>
    private void SyncCursor()
    {
        if (_cursorHidden && _hideCount == 0)
        {
            // Lower the count until it is hidden (the game may have raised it), at most a few steps.
            // Every ShowCursor(false) made is counted, so showing it again later undoes exactly these.
            while (_hideCount < 8)
            {
                _hideCount++;
                if (Win32.ShowCursor(false) < 0)
                    break;
            }
        }
        else if (!_cursorHidden && (_hideCount > 0 || !_cursorChecked))
        {
            for (; _hideCount > 0; _hideCount--)
                Win32.ShowCursor(true);
            // And shown for sure: a count lowered by an earlier copy of this mod that was unloaded before it could put it
            // back (or anything else) would keep the pointer hidden. Raised to 0 and no further.
            _cursorChecked = true;
            var c = Win32.ShowCursor(true);
            for (var i = 0; c < 0 && i < 16; i++)
                c = Win32.ShowCursor(true);
            if (c > 0)
                Win32.ShowCursor(false);
        }
    }

    private static int KeyVk(WindowMessage m)
    {
        var vk = (int)(m.WParam & 0xFF);
        var extended = (m.LParam & (1L << 24)) != 0;
        return vk == 0x12 ? (extended ? 0xA5 : 0xA4) : vk;
    }

    private void OnKey(WindowMessage m)
    {
        var down = m.Msg is Win32.WM_KEYDOWN or Win32.WM_SYSKEYDOWN;
        var repeat = down && (m.LParam & (1L << 30)) != 0;
        var vk = KeyVk(m);
        if (_listen != null)
        {
            if (down && !repeat)
                Heard(vk);
            m.Handled = true;
            return;
        }
        if (_menuOpen)
            return;
        // The toggles (F8, F9 by default): not while typing in chat or the login box.
        var capture = Array.IndexOf(_captureVks, vk) >= 0;
        if ((capture || vk == _scrollVk) && !_textOpen)
        {
            if (down && !repeat)
            {
                if (capture)
                    _wantCapture = true;
                else
                    ScrollKey();
            }
            m.Handled = true;
            return;
        }
        if (!_byInput.TryGetValue(vk, out _) || _textOpen || !_focused)
            return;
        if (!_config.KeysWhenOff && !_capture)
            return;
        _engine.SetInput(vk, down);
        if (_config.SwallowBound)
            m.Handled = true;
    }

    /// <summary>F9: scroll zoom on or off; with Shift faster, with Ctrl slower (x 1.25, 0.1 to 10).</summary>
    private void ScrollKey()
    {
        var shift = Win32.GetKeyState(0x10) < 0;
        var ctrl = Win32.GetKeyState(0x11) < 0;
        if (shift || ctrl)
        {
            var step = shift ? _config.ScrollStep * 1.25f : _config.ScrollStep / 1.25f;
            _config.ScrollStep = MathF.Round(Math.Clamp(step, 0.1f, 10f), 2);
            Note("Scroll speed", $"{_config.ScrollStep:0.##}");
        }
        else
        {
            _config.ScrollZoom = !_config.ScrollZoom;
            Note("Scroll zoom " + (_config.ScrollZoom ? "on" : "off"),
                _config.ScrollZoom ? "The wheel zooms; the mouse only turns the camera." : "Moving the mouse up and down zooms again.");
        }
        _engine.ScrollZoom = _config.ScrollZoom;
        _engine.ScrollStep = _config.ScrollStep;
        _saveAt = 0; // saved on the next frame
    }

    private void OnMouse(WindowMessage m)
    {
        var msg = m.Msg;
        if (msg == Win32.WM_MOUSEWHEEL || msg == 0x020E /* WM_MOUSEHWHEEL */)
        {
            if (_listen == null && _engine.Looking)
            {
                if (msg == Win32.WM_MOUSEWHEEL)
                    _engine.AddWheel((short)((m.WParam >> 16) & 0xFFFF) / 120.0);
                m.Handled = true;
            }
            return;
        }
        int vk;
        bool down;
        switch (msg)
        {
            case 0x0201 or 0x0203: (vk, down) = (0x01, true); break;
            case 0x0202: (vk, down) = (0x01, false); break;
            case 0x0204 or 0x0206: (vk, down) = (0x02, true); break;
            case 0x0205: (vk, down) = (0x02, false); break;
            case 0x0207 or 0x0209: (vk, down) = (0x04, true); break;
            case 0x0208: (vk, down) = (0x04, false); break;
            case 0x020B or 0x020D: (vk, down) = (((m.WParam >> 16) & 0xFFFF) == 1 ? 0x05 : 0x06, true); break;
            case 0x020C: (vk, down) = (((m.WParam >> 16) & 0xFFFF) == 1 ? 0x05 : 0x06, false); break;
            default: return;
        }
        if (_listen != null)
        {
            HeardMouse(vk, down);
            if (_listenArmed)
                m.Handled = true;
            return;
        }
        if (!_engine.Looking)
            return;
        // While mouse look is on every click is the mod's: bound ones press their key, the others do nothing (the
        // hidden cursor sits in the middle of the window, so a click there would hit whatever is drawn there).
        _engine.SetInput(vk, down);
        m.Result = msg is >= 0x020B and <= 0x020D ? 1 : 0;
        m.Handled = true;
    }

    private void OnRawInput(WindowMessage m)
    {
        if (!_engine.Looking && _listen == null)
            return;
        if (!Win32.RawMouse((nint)m.LParam, out var dx, out var dy, out var buttons, out var wheel))
            return;
        if (dx != 0 || dy != 0)
        {
            _rawEver = true;
            if (_engine.Looking)
                _engine.AddMove(dx, dy);
        }
        // With RIDEV_NOLEGACY (the game's choice) no button or wheel messages arrive: take them from here.
        if (!_noLegacy || buttons == 0)
            return;
        ReadOnlySpan<(ushort Down, ushort Up, int Vk)> map = stackalloc (ushort, ushort, int)[]
        {
            (0x0001, 0x0002, 0x01), (0x0004, 0x0008, 0x02), (0x0010, 0x0020, 0x04), (0x0040, 0x0080, 0x05), (0x0100, 0x0200, 0x06),
        };
        foreach (var (d, u, vk) in map)
        {
            if ((buttons & d) != 0)
            {
                if (_listen != null) HeardMouse(vk, true);
                else _engine.SetInput(vk, true);
            }
            if ((buttons & u) != 0)
            {
                if (_listen != null) HeardMouse(vk, false);
                else _engine.SetInput(vk, false);
            }
        }
        if ((buttons & 0x0400) != 0 && _listen == null)
            _engine.AddWheel(wheel / 120.0);
    }

    // ---- Drawing --------------------------------------------------------------------------------------------------

    public void Draw()
    {
        XeroMods.ModLink.HookList.Beat("MouseLook");
        DrawWindow();
        if (!_config.ShowIndicator || !_capture)
            return;
        var paused = !_engine.Looking;
        var text = paused ? "Mouse look (paused)" : _config.ScrollZoom ? "Mouse look  \u00b7  scroll zoom" : "Mouse look";
        var size = 15f;
        var ts = Ui.CalcTextSize(text) * (size / Math.Max(1f, Ui.CalcTextSize("M").Y));
        var pos = new Vector2((Ui.DisplaySize.X - ts.X) / 2, 6);
        ChaosGate.Draw.RectFilled(pos - new Vector2(8, 3), pos + ts + new Vector2(8, 3), new Vector4(0, 0, 0, 0.45f), 4, foreground: true);
        ChaosGate.Draw.Text(pos, paused ? Colors.Dim : new Vector4(0.85f, 0.95f, 1f, 0.95f), text, Font.Body, size, foreground: true);
    }
}
