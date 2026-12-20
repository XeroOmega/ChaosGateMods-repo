using ChaosGate;

namespace SkillBar;

/// <summary>
/// Holds the controller back from the game while the Shortcut Picker is open, the way the game's own menus hold the
/// character still. The game reads the controller through SDL, and SDL already drops controller presses and stick
/// moves while the game window has no keyboard focus (SDL_PrivateJoystickShouldIgnoreEvent; a release or a stick going
/// back to rest still passes, so nothing stays held). The game's window is winit's, not SDL's, so SDL has no window and
/// that check never gets as far as the focus test. While the gate is closed three small patches in that one check make
/// it answer "ignore": its "background events allowed" test is skipped, its "SDL has windows" call answers yes, and its
/// keyboard-focus call answers no window, except when the check was asked about a stick (SDL_PrivateJoystickAxis),
/// which goes to SDL's real calls as before: the left stick still
/// moves the character, as in the game's own menus, while the D-pad and buttons only drive the picker. Both patches
/// are put back when the picker closes and when the plugin stops. Only memory changes; no file is touched. The picker
/// reads the controller itself through XInput, so it still works.
/// </summary>
internal sealed unsafe class ControllerGate : IDisposable
{
    // SDL_PrivateJoystickShouldIgnoreEvent, after its prologue:
    //   cmp [allow_background_events], 0; je +4; xor eax,eax; jmp end; call SDL_HasWindows; test eax,eax; je +0x11;
    //   call SDL_GetKeyboardFocus; test rax,rax; jne +7; mov eax, 1
    private const string Pattern = "83 3D ?? ?? ?? ?? 00 74 04 33 C0 EB 1C E8 ?? ?? ?? ?? 85 C0 74 11 E8 ?? ?? ?? ?? 48 85 C0 75 07 B8 01 00 00 00";
    private const int SkipAt = 7, WindowsCallAt = 0xD, FocusCallAt = 0x16;
    // SDL_PrivateJoystickAxis: ... movzx eax, <value>; ... call SDL_PrivateJoystickShouldIgnoreEvent; test eax, eax.
    // The call is found as the one call to the check inside the function that sends SDL_JOYAXISMOTION (0x600).
    private nint _axisReturn;

    private readonly ModuleContext _ctx;
    private nint _at, _cave, _cave2;
    private CodePatch? _skip, _windows, _focus;
    private bool _looked, _failed;
    public string Status { get; private set; } = "not looked for yet";
    public bool Closed => _focus != null;

    public ControllerGate(ModuleContext ctx) => _ctx = ctx;

    private bool Find()
    {
        if (_looked)
            return _at != 0 && _cave != 0 && _cave2 != 0;
        _looked = true;
        _at = _ctx.Memory.Resolve("skillbar-joyignore", Pattern);
        if (_at == 0)
        {
            Status = "SDL's controller check not found (the controller isn't held back)";
            return false;
        }
        var call = _at + FocusCallAt;
        var orig = new byte[5];
        if (_ctx.Memory.ReadBytes(call, orig) != 5 || orig[0] != 0xE8)
        {
            Status = "SDL's controller check looks different (the controller isn't held back)";
            return false;
        }
        var focus = (long)call + 5 + BitConverter.ToInt32(orig, 1);
        var wcall = _at + WindowsCallAt;
        if (_ctx.Memory.ReadBytes(wcall, orig) != 5 || orig[0] != 0xE8)
        {
            Status = "SDL's controller check looks different (the controller isn't held back)";
            return false;
        }
        var windows = (long)wcall + 5 + BitConverter.ToInt32(orig, 1);
        _axisReturn = FindAxisReturn(_at - 4);
        // The stubs: "no window has keyboard focus" and "SDL has windows", unless a stick asks.
        _cave = _ctx.Memory.WriteCodeCave("joygate2", 48, c => Stub(c, focus, _axisReturn, 0));
        _cave2 = _ctx.Memory.WriteCodeCave("joygate3", 48, c => Stub(c, windows, _axisReturn, 1));
        if (_cave == 0 || _cave2 == 0)
        {
            Status = "ChaosGate refused the code cave (the controller isn't held back)";
            return false;
        }
        Status = $"SDL's controller check at +0x{(long)(_at - _ctx.Memory.ImageBase):X}, open"
            + (_axisReturn == 0 ? " (the stick isn't told apart: it is held back too)" : "");
        return true;
    }

    /// <summary>The return address of SDL_PrivateJoystickAxis's call to the check (at checkStart): the E8 call to it in
    /// the function just before Ball's (0x601), found by scanning back from the check for "call check" within 0x2000
    /// bytes whose function sends 0x600 (mov ..., 0x600).</summary>
    private nint FindAxisReturn(nint checkStart)
    {
        var span = 0x2000;
        var buf = new byte[span];
        var from = checkStart - span;
        if (_ctx.Memory.ReadBytes(from, buf) != span)
            return 0;
        // Every call to the check, in order; the axis function is the first caller that has the constant 0x600 after
        // its call within 0x200 bytes (the event type it sends).
        for (var i = 0; i + 5 <= span; i++)
        {
            if (buf[i] != 0xE8 || from + i + 5 + BitConverter.ToInt32(buf, i + 1) != checkStart)
                continue;
            for (var j = i + 5; j + 4 <= Math.Min(span, i + 0x200); j++)
                if (BitConverter.ToInt32(buf, j) == 0x600)
                    return from + i + 5;
            return 0;
        }
        return 0;
    }

    /// <summary>mov rax, [rsp+0x30] (the check's own return address, into its caller); if it is the axis function's,
    /// go on to the real call (focus or "has windows"); else return answer (0: no window; 1: SDL has windows).</summary>
    internal static byte[] Stub(nint at, long focus, nint axisReturn, int answer)
    {
        var b = new List<byte> { 0x48, 0x8B, 0x44, 0x24, 0x30 };   // mov rax, [rsp+0x30]
        b.AddRange(new byte[] { 0x49, 0xBA });                      // mov r10, axisReturn
        b.AddRange(BitConverter.GetBytes((long)axisReturn));
        b.AddRange(new byte[] { 0x4C, 0x39, 0xD0 });                // cmp rax, r10
        if (answer == 0)
        {
            b.AddRange(new byte[] { 0x74, 0x03 });                  // je real
            b.AddRange(new byte[] { 0x31, 0xC0, 0xC3 });            // xor eax, eax; ret
        }
        else
        {
            b.AddRange(new byte[] { 0x74, 0x06 });                  // je real
            b.Add(0xB8); b.AddRange(BitConverter.GetBytes(answer)); b.Add(0xC3);   // mov eax, answer; ret
        }
        var rel = focus - ((long)at + b.Count + 5);
        b.Add(0xE9);                                                // real: jmp SDL_GetKeyboardFocus
        b.AddRange(BitConverter.GetBytes((int)rel));
        return b.ToArray();
    }

    /// <summary>Closed: the game ignores controller presses and stick moves. Open: as normal.</summary>
    public void Set(bool closed)
    {
        if (closed == Closed)
            return;
        if (!closed)
        {
            _failed = false;
            _focus?.Dispose();
            _windows?.Dispose();
            _skip?.Dispose();
            _focus = _windows = _skip = null;
            if (_at != 0)
                Status = $"SDL's controller check at +0x{(long)(_at - _ctx.Memory.ImageBase):X}, open";
            return;
        }
        if (_failed || !Find())
            return;
        _failed = true;     // until the picker closes, unless it works below
        var call = _at + FocusCallAt;
        var orig = new byte[5];
        if (_ctx.Memory.ReadBytes(call, orig) != 5 || orig[0] != 0xE8)
            return;
        var wcall = _at + WindowsCallAt;
        var worig = new byte[5];
        if (_ctx.Memory.ReadBytes(wcall, worig) != 5 || worig[0] != 0xE8)
            return;
        var repl = CallTo(call, _cave);
        var wrepl = CallTo(wcall, _cave2);
        if (repl == null || wrepl == null)
        {
            Status = "the code cave is too far away (the controller isn't held back)";
            return;
        }
        _skip = _ctx.Memory.PatchCode(_at + SkipAt, new byte[] { 0x74, 0x04 }, new byte[] { 0xEB, 0x04 });
        _windows = _ctx.Memory.PatchCode(wcall, worig, wrepl);
        _focus = _ctx.Memory.PatchCode(call, orig, repl);
        if (_skip == null || _windows == null || _focus == null)
        {
            _focus?.Dispose();
            _windows?.Dispose();
            _skip?.Dispose();
            _focus = _windows = _skip = null;
            Status = "ChaosGate refused the patch (the controller isn't held back)";
            return;
        }
        _failed = false;
        Status = $"SDL's controller check at +0x{(long)(_at - _ctx.Memory.ImageBase):X}, holding the D-pad and buttons back";
    }

    private static byte[]? CallTo(nint call, nint target)
    {
        var rel = (long)target - ((long)call + 5);
        if (rel is < int.MinValue or > int.MaxValue)
            return null;
        var repl = new byte[5];
        repl[0] = 0xE8;
        BitConverter.GetBytes((int)rel).CopyTo(repl, 1);
        return repl;
    }

    public void Dispose() => Set(false);
}
