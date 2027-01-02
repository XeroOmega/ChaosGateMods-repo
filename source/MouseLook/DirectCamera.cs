using ChaosGate;

namespace MouseLook;

/// <summary>
/// Mouse Look 2.0's camera: the mouse turns and tilts the game's camera itself and the wheel zooms it, by the game's own
/// camera state rather than by pressing J / L / I / K. The game's camera update (found by its code, the same in the
/// Re-Fragmented clients 0.1.825a and 0.1.825a_1) is watched once by ChaosGate's root capture for its camera object;
/// in it, from the object's start:
/// <list type="bullet">
/// <item>+0x170 float: the zoom the game wants (its wall collision still applies);</item>
/// <item>+0x174 u16: the turn, +0x176 u16: the tilt (65536 a full turn; the game adds its keys to both each frame and
///   keeps the tilt within -0x2000 .. 0x1FFF, 45 degrees either way);</item>
/// <item>+0x24C dword: while not 0 the game holds the tilt at 0x5E8 (8.3 degrees down) each frame. Set to 0 while mouse
///   look is on and put back when it stops.</item>
/// </list>
/// Every write is a compare-exchange of one aligned dword: it is made only while the value is still the one just read,
/// so nothing the game wrote in between is overwritten. The object is checked (the tilt slope at +0x140 matches the
/// tilt, zoom in range) before anything is written, and checked again every second.
/// </summary>
internal sealed class DirectCamera : IDisposable
{
    private const string Sig = "41 57 41 56 41 55 41 54 56 57 55 53 48 81 EC E8 00 00 00 0F 29 B4 24 D0 00 00 00 49 89 CD 80 B9 ?? ?? 00 00 01";
    private const int Zoom = 0x170, Angles = 0x174, TiltMode = 0x24C, Slope = 0x140;
    private const float ZoomMin = 280f, ZoomMax = 1950f;
    private const int TiltMin = -0x2000, TiltMax = 0x1FFF, TiltDefault = 0x5E8;

    // The camera is a member of the game's HUD object: its offset there from the code that copies its 0x264 bytes
    // (lea rcx, [hud + offset]; client 0.1.825a: r13 + 0x7A08, 0.1.825a_1: r12 + 0x7A90).
    private const string CamOffOld = "49 8D 8D ?? ?? 00 00 48 8D 95 ?? ?? 00 00 41 B8 64 02 00 00";
    private const string CamOffNew = "49 8D 8C 24 ?? ?? 00 00 48 8D 95 ?? ?? 00 00 41 B8 64 02 00 00";
    // The HUD's "a window has the input" word: the HUD update writes 0 while one of the game's menus, shops, talk or
    // questions is up and 2 when the player is free (mov word [rsi + 0x51BC], 2 in both clients).
    private const string MenuFlagSig = "44 89 96 ?? ?? 00 00 7C 09 66 C7 86 ?? ?? 00 00 02 00";
    private int _camOff = -1, _flagOff = -1;

    private readonly GameMemory _mem;
    private RootWatch? _watch;
    private nint _fn, _cam;
    private CameraFeed? _feed;
    /// <summary>Where the turns go: the game's camera update itself, or (when that can't be hooked) written from here.</summary>
    public string FeedStatus => _feed?.Status ?? "not installed";
    public bool InUpdate => _feed?.Active == true;
    private double _nextTry, _checkedAt;
    private uint _savedMode;
    private bool _modeHeld;

    /// <summary>For the settings page: whether the camera was found, or why not.</summary>
    public string Status
    {
        get => _status;
        private set
        {
            if (value == _status)
                return;
            _status = value;
            Log?.Invoke("camera: " + value);
        }
    }
    private string _status = "not looked for yet";
    /// <summary>Each new status, for the log.</summary>
    public Action<string>? Log;
    public bool Ready => _cam != 0;

    public DirectCamera(GameMemory mem) => _mem = mem;

    /// <summary>Render thread, each frame: finds the camera (once, retried every 2 s) and keeps it checked.</summary>
    public void Tick(double now)
    {
        if (!_mem.Available)
        {
            Status = "ChaosGate's memory access is not available";
            return;
        }
        if (_cam != 0)
        {
            if (now - _checkedAt > 1)
            {
                _checkedAt = now;
                if (!Valid(_cam))
                {
                    ReleaseTilt();
                    _cam = 0;
                    Status = "the camera moved (a new area?); looking for it again";
                }
            }
            return;
        }
        if (now < _nextTry)
            return;
        _nextTry = now + 2;
        if (_fn == 0)
        {
            _fn = _mem.Resolve("mouselook-camera-update", Sig);
            if (_fn == 0)
            {
                Status = "the game's camera code was not found in this client (mouse look uses the camera keys)";
                _nextTry = now + 30;
                return;
            }
        }
        if (_watch == null)
        {
            _watch = _mem.ArmRoot(0, _fn, out var why);
            if (_watch == null)
            {
                Status = $"the camera can't be watched ({why})" + (why.IsPermanent() ? "; mouse look uses the camera keys" : "; trying again");
                if (why.IsPermanent())
                    _nextTry = now + 1e9;
                return;
            }
        }
        if (!_watch.Latest(out var args, out var hits) || hits == 0)
        {
            Status = "waiting for the game's camera (in the world)";
            return;
        }
        var cam = (nint)(long)args.Arg1;
        if (!Valid(cam))
        {
            Status = "the game's camera doesn't look as expected; mouse look uses the camera keys";
            return;
        }
        _cam = cam;
        _feed ??= new CameraFeed(_mem, Angles, TiltMin, TiltMax);
        _feed.SetCamera(cam);
        if (!_feed.Active && _feed.Install(_fn))
            Log?.Invoke("camera: turns go in the game's own camera update (" + _feed.Status + ")");
        else if (!_feed.Active)
            Log?.Invoke("camera: turns are written from outside (" + _feed.Status + ")");
        _checkedAt = now;
        FindMenuFlag();
        // Found: the watch is no longer needed (it is armed again if the camera moves).
        _watch.Dispose();
        _watch = null;
        Status = "found: the mouse turns and tilts the camera, the wheel zooms";
    }

    /// <summary>The game's own menu switch, found once with the camera: null when unknown (the offsets weren't found,
    /// or the word holds something else than 0 / 2).</summary>
    public bool? MenuUp
    {
        get
        {
            if (_cam == 0 || _camOff <= 0 || _flagOff <= 0 || !_mem.Read<ushort>(_cam - _camOff + _flagOff, out var v))
                return null;
            return v switch { 0 => true, 2 => false, _ => null };
        }
    }

    public string MenuStatus { get; private set; } = "not looked for yet";

    private void FindMenuFlag()
    {
        if (_camOff > 0 && _flagOff > 0)
            return;
        var site = _mem.Resolve("mouselook-camera-offset-a", CamOffOld);
        var at = 3;
        if (site == 0)
        {
            site = _mem.Resolve("mouselook-camera-offset-b", CamOffNew);
            at = 4;
        }
        var flag = _mem.Resolve("mouselook-menu-flag", MenuFlagSig);
        if (site == 0 || flag == 0 || !_mem.Read<int>(site + at, out var camOff) || !_mem.Read<int>(flag + 12, out var flagOff)
            || camOff is <= 0 or > 0x20000 || flagOff is <= 0 or > 0x20000)
        {
            MenuStatus = "the game's menu switch was not found in this client";
            return;
        }
        (_camOff, _flagOff) = (camOff, flagOff);
        MenuStatus = MenuUp == null ? $"the game's menu switch (+0x{flagOff:X}) doesn't read as expected"
            : $"the game's own menu switch (HUD +0x{flagOff:X})";
        Log?.Invoke("menus: " + MenuStatus);
    }

    /// <summary>The object is the camera: its zoom in range and its tilt slope the tilt's angle (or the game's
    /// default).</summary>
    private bool Valid(nint cam)
    {
        if (cam == 0 || !_mem.Read<float>(cam + Zoom, out var zoom) || !_mem.Read<uint>(cam + Angles, out var angles)
            || !_mem.Read<float>(cam + Slope, out var slope))
            return false;
        if (!float.IsFinite(zoom) || zoom < 100 || zoom > 4000 || !float.IsFinite(slope))
            return false;
        var tilt = (short)(angles >> 16);
        var want = tilt * MathF.PI / 32768f;
        return MathF.Abs(slope - want) < 0.02f || MathF.Abs(slope - TiltDefault * MathF.PI / 32768f) < 0.02f;
    }

    /// <summary>Turns by <paramref name="turn"/> and tilts by <paramref name="tilt"/> (angle units, 65536 a turn), and
    /// zooms by <paramref name="zoom"/> (game units). Render thread.</summary>
    public void Apply(int turn, int tilt, float zoom)
    {
        if (_cam == 0)
            return;
        HoldTilt();
        if (_feed is { Active: true })
        {
            _feed.Add(turn, tilt);
            turn = tilt = 0;
        }
        if (turn != 0 || tilt != 0)
            for (var tries = 0; tries < 3; tries++)
            {
                if (!_mem.Read<uint>(_cam + Angles, out var old))
                    break;
                var t = (ushort)((old & 0xFFFF) + turn);
                var p = (short)(old >> 16);
                var np = (short)Math.Clamp(p + tilt, TiltMin, TiltMax);
                var value = t | (uint)(ushort)np << 16;
                if (value == old || _mem.CompareExchange(_cam + Angles, value, old, out _))
                    break;
            }
        if (zoom != 0 && _mem.Read<uint>(_cam + Zoom, out var zBits))
        {
            var z = BitConverter.UInt32BitsToSingle(zBits);
            var nz = Math.Clamp(z + zoom, ZoomMin, ZoomMax);
            if (nz != z)
                _mem.CompareExchange(_cam + Zoom, BitConverter.SingleToUInt32Bits(nz), zBits, out _);
        }
    }

    /// <summary>Lets the mouse hold the tilt: the game's "hold the tilt at its default" switch off, its value kept.</summary>
    private void HoldTilt()
    {
        if (_modeHeld || !_mem.Read<uint>(_cam + TiltMode, out var mode))
            return;
        if (mode == 0 || _mem.CompareExchange(_cam + TiltMode, 0, mode, out _))
        {
            (_savedMode, _modeHeld) = (mode, true);
        }
    }

    /// <summary>Mouse look stopped: the game's tilt switch back as it was (the game puts the tilt back by itself).</summary>
    public void ReleaseTilt()
    {
        _feed?.Clear();
        if (!_modeHeld)
            return;
        _modeHeld = false;
        if (_cam != 0 && _savedMode != 0 && _mem.Read<uint>(_cam + TiltMode, out var now) && now == 0)
            _mem.CompareExchange(_cam + TiltMode, _savedMode, 0, out _);
    }

    public void Dispose()
    {
        ReleaseTilt();
        _feed?.Dispose();
        _watch?.Dispose();
        _watch = null;
    }
}
