using System.Runtime.InteropServices;

namespace SkillBar;

/// <summary>
/// Reads the first connected XInput controller for the shortcut picker's own navigation. It only reads; the game
/// reads the same controller as always. Presses come out as edges, with a repeat for held directions.
/// </summary>
internal sealed partial class Gamepad
{
    [Flags]
    public enum Buttons : uint
    {
        None = 0, Up = 0x1, Down = 0x2, Left = 0x4, Right = 0x8, Start = 0x10, Back = 0x20,
        LB = 0x100, RB = 0x200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000,
        LT = 0x10000, RT = 0x20000,
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LX, LY, RX, RY;
    }

    [LibraryImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static partial uint GetState14(uint user, out XInputState state);

    [LibraryImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
    private static partial uint GetState910(uint user, out XInputState state);

    private int _api; // 0 untried, 1 xinput1_4, 2 xinput9_1_0, -1 none
    private int _user = -1;
    private double _nextScan;
    private Buttons _held, _pressed;
    private double _repeatAt;
    private const Buttons Directions = Buttons.Up | Buttons.Down | Buttons.Left | Buttons.Right;

    public bool Connected => _user >= 0;

    /// <summary>Buttons that went down this poll (directions also repeat while held).</summary>
    public Buttons Pressed => _pressed;

    public void Poll(double now)
    {
        _pressed = Buttons.None;
        if (_api < 0)
            return;
        if (_user < 0)
        {
            if (now < _nextScan)
                return;
            _nextScan = now + 1.0;
            for (uint u = 0; u < 4; u++)
                if (Get(u, out _))
                {
                    _user = (int)u;
                    break;
                }
            if (_user < 0)
                return;
        }
        if (!Get((uint)_user, out var s))
        {
            _user = -1;
            _held = Buttons.None;
            return;
        }
        var b = (Buttons)s.Buttons;
        const short dead = 16000;
        if (s.LY > dead) b |= Buttons.Up;
        if (s.LY < -dead) b |= Buttons.Down;
        if (s.LX < -dead) b |= Buttons.Left;
        if (s.LX > dead) b |= Buttons.Right;
        if (s.LeftTrigger > 128) b |= Buttons.LT;
        if (s.RightTrigger > 128) b |= Buttons.RT;
        _pressed = b & ~_held;
        if ((_pressed & Directions) != 0)
            _repeatAt = now + 0.35;
        else if ((b & Directions) != 0 && now >= _repeatAt)
        {
            _pressed |= b & Directions;
            _repeatAt = now + 0.08;
        }
        _held = b;
    }

    /// <summary>Forget what is held, so a press that opened something isn't taken again.</summary>
    public void Swallow()
    {
        _pressed = Buttons.None;
    }

    private bool Get(uint user, out XInputState s)
    {
        s = default;
        try
        {
            if (_api is 0 or 1)
            {
                var r = GetState14(user, out s);
                _api = 1;
                return r == 0;
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            _api = 2;
        }
        try
        {
            var r = GetState910(user, out s);
            _api = 2;
            return r == 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            _api = -1;
            return false;
        }
    }
}
