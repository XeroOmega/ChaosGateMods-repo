using System.Diagnostics;

namespace MouseLook;

/// <summary>
/// Turns the player's mouse movement, wheel and bound inputs into the game's own keys, on its own thread (every 4 ms),
/// with the Companion's timing (refragmented-linux.py run_x11 and CameraTapper): movement adds sensitivity x 0.003 s of
/// key time per pixel, capped at 0.12 s; one wheel notch adds 0.10 s x sensitivity x scroll speed, capped at 0.5 s;
/// every movement holds its key at least 50 ms; "hold" keeps the key down through gaps under 40 ms, "tap" taps 30 ms
/// down and 30 ms up. One input gives one key; nothing is pressed without the player moving or pressing something,
/// and everything is let go when the game loses focus, chat or the login box takes the keyboard, or the ChaosGate
/// menu opens.
/// </summary>
internal sealed class Engine : IDisposable
{
    private const double TapHalf = 0.03, MinMove = 0.05, HoldGrace = 0.04, MoveClamp = 0.12;
    private const double NotchHold = 0.10, MaxScrollHold = 0.5, PixelTime = 0.003;

    private sealed class Tapper
    {
        public int Active;
        public bool Down;
        public double NextToggle;

        public void Reset() => (Active, Down, NextToggle) = (0, false, 0);

        /// <summary>The Companion's CameraTapper.step: which key should be down now for this axis.</summary>
        public (double Pending, int Key, bool Down) Step(double pending, int neg, int pos, double now, bool hold)
        {
            if (pending > 0.001 && Active != pos)
                pending = Math.Max(pending, MinMove);
            else if (pending < -0.001 && Active != neg)
                pending = Math.Min(pending, -MinMove);
            var wanted = pending > 0.001 ? pos : pending < -0.001 ? neg : 0;
            if (hold)
            {
                if (wanted != 0)
                    (Active, Down, NextToggle) = (wanted, true, now + HoldGrace);
                else if (Down && now >= NextToggle)
                    (Active, Down) = (0, false);
                return (pending, Active, Down);
            }
            if (Down && now < NextToggle)
                return (pending, Active, true);
            if (wanted != Active)
                (Active, Down, NextToggle) = (wanted, false, 0);
            if (wanted != 0 && now >= NextToggle)
            {
                Down = !Down;
                NextToggle = now + TapHalf;
            }
            return (pending, wanted, Down && wanted != 0);
        }
    }

    private readonly object _gate = new();
    private double _dx, _dy, _notches;
    private readonly bool[] _inputDown = new bool[256];
    private readonly bool[] _sent = new bool[256];
    private readonly Tapper[] _taps = { new(), new() };
    private readonly double[] _rem = new double[2];
    private readonly Thread _thread;
    private volatile bool _stop;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    /// <summary>Settings the engine reads (written by the plugin, from the render or window thread).</summary>
    public volatile float Sensitivity = 1f, ScrollStep = 1f;
    public volatile bool InvertY, ScrollZoom, HoldCamera = true, KeysWhenOff = true;
    /// <summary>Mouse look is on and not paused (the game has focus, no text box, no ChaosGate menu).</summary>
    public volatile bool Looking;
    /// <summary>Mouse Look 2.0: the camera is moved directly (DirectCamera) rather than by the camera keys; movement and
    /// wheel are kept for <see cref="TakeDirect"/>.</summary>
    public volatile bool Direct;
    private double _ddx, _ddy, _dNotches;
    /// <summary>Keys may be pressed at all (the game has focus, no text box, no ChaosGate menu).</summary>
    public volatile bool Allowed;
    /// <summary>Game key per action, and the inputs bound to it (virtual-key codes, mouse buttons 1 to 6).</summary>
    private volatile (int Output, int[] Inputs, bool[] Mouse)[] _map = Array.Empty<(int, int[], bool[])>();
    public Action<string>? Fault;

    public Engine()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "MouseLook" };
        _thread.Start();
    }

    public double Now => _clock.Elapsed.TotalSeconds;

    public void SetMap(Dictionary<string, string[]> bindings) =>
        _map = Bindings.Actions.Where(a => a.Output != 0).Select(a =>
        {
            var names = bindings.TryGetValue(a.Name, out var n) ? n : a.Default;
            return (a.Output, names.Select(x => Bindings.Inputs[x]).ToArray(), names.Select(Bindings.IsMouse).ToArray());
        }).ToArray();

    public void AddMove(int dx, int dy)
    {
        lock (_gate)
        {
            _dx += dx;
            _dy += dy;
        }
    }

    /// <summary>Wheel movement in notches (120 units each); positive is the wheel turned away from you.</summary>
    public void AddWheel(double notches)
    {
        lock (_gate)
            _notches += notches;
    }

    public void SetInput(int vk, bool down)
    {
        if (vk is > 0 and < 256)
            lock (_gate)
                _inputDown[vk] = down;
    }

    /// <summary>Every input let go (focus lost, a pause, the bindings changed).</summary>
    public void ClearInputs()
    {
        lock (_gate)
        {
            Array.Clear(_inputDown);
            _dx = _dy = _notches = 0;
            _ddx = _ddy = _dNotches = 0;
        }
    }

    private void Run()
    {
        var last = Now;
        try
        {
            while (!_stop)
            {
                Tick(ref last);
                Thread.Sleep(4);
            }
        }
        catch (Exception ex)
        {
            Fault?.Invoke(ex.ToString());
        }
        finally
        {
            ReleaseAll();
        }
    }

    // The engine thread's own buffers for each tick (it runs every few milliseconds).
    private readonly bool[] _tickDown = new bool[256], _tickWant = new bool[256];

    private void Tick(ref double last)
    {
        var now = Now;
        var elapsed = Math.Min(0.1, now - last);
        last = now;
        double dx, dy, notches;
        var down = _tickDown;
        lock (_gate)
        {
            (dx, dy, notches) = (_dx, _dy, _notches);
            _dx = _dy = _notches = 0;
            Array.Copy(_inputDown, down, 256);
        }
        var want = _tickWant;
        Array.Clear(want);
        if (Looking && Direct)
        {
            lock (_gate)
                (_ddx, _ddy, _dNotches) = (_ddx + dx, _ddy + dy, _dNotches + notches);
            _rem[0] = _rem[1] = 0;
            _taps[0].Reset();
            _taps[1].Reset();
        }
        else if (Looking)
        {
            var sens = Sensitivity;
            var ySign = InvertY ? -1 : 1;
            _rem[0] = Math.Clamp(_rem[0] + dx * sens * PixelTime, -MoveClamp, MoveClamp);
            if (ScrollZoom)
            {
                // The wheel turned away from you is the Companion's button 4 (zoom in, I).
                if (notches != 0)
                {
                    var dir = (notches > 0) ^ InvertY ? -1 : 1;
                    _rem[1] = Math.Clamp(_rem[1] + dir * Math.Abs(notches) * NotchHold * sens * ScrollStep, -MaxScrollHold, MaxScrollHold);
                }
            }
            else
                _rem[1] = Math.Clamp(_rem[1] + dy * sens * PixelTime * ySign, -MoveClamp, MoveClamp);
            var hold = HoldCamera;
            for (var axis = 0; axis < 2; axis++)
            {
                var (neg, pos) = axis == 0 ? (Bindings.VkJ, Bindings.VkL) : (Bindings.VkI, Bindings.VkK);
                var (pending, key, isDown) = _taps[axis].Step(_rem[axis], neg, pos, now, hold);
                want[neg] |= key == neg && isDown;
                want[pos] |= key == pos && isDown;
                _rem[axis] = pending > 0 ? Math.Max(0, pending - elapsed) : Math.Min(0, pending + elapsed);
            }
        }
        else
        {
            _rem[0] = _rem[1] = 0;
            _taps[0].Reset();
            _taps[1].Reset();
        }
        if (Allowed)
            foreach (var (output, inputs, mouse) in _map)
                for (var i = 0; i < inputs.Length; i++)
                    if (down[inputs[i]] && (mouse[i] ? Looking : Looking || KeysWhenOff))
                        want[output] = true;
        for (var vk = 1; vk < 256; vk++)
            if (want[vk] != _sent[vk] && Win32.SendKey(vk, want[vk]))
                _sent[vk] = want[vk];
    }

    /// <summary>Mouse movement (pixels) and wheel notches since the last call, for the direct camera (render thread).</summary>
    public (double Dx, double Dy, double Notches) TakeDirect()
    {
        lock (_gate)
        {
            var r = (_ddx, _ddy, _dNotches);
            _ddx = _ddy = _dNotches = 0;
            return r;
        }
    }

    private void ReleaseAll()
    {
        for (var vk = 1; vk < 256; vk++)
            if (_sent[vk])
            {
                Win32.SendKey(vk, false);
                _sent[vk] = false;
            }
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join(500);
    }
}
