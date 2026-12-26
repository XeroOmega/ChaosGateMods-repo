using System.Runtime.InteropServices;

namespace WindowsPlus;

/// <summary>
/// A click is seen when the mouse button goes down, but the game drops a key pressed while a mouse button is still held
/// (seen in game: Talk at the counter did nothing). So a key goes to the game only once the buttons have been up a
/// moment, as the Main menu part's own confirm does (its ConfirmAfterUp).
/// </summary>
internal static partial class MouseGate
{
    public const double AfterUp = 0.06;
    private static double _heldAt = double.MinValue;
    private static bool _broken;

    /// <summary>The mouse buttons have been up for <see cref="AfterUp"/> (always true where they can't be read).</summary>
    public static bool Ready()
    {
        var now = Environment.TickCount64 / 1000.0;
        if (_broken)
            return true;
        try
        {
            if ((GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0)
                _heldAt = now;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            _broken = true;
            return true;
        }
        return now - _heldAt >= AfterUp || now < _heldAt;
    }

    /// <summary>The left button is held now (a scroll bar drag); false where it can't be read.</summary>
    public static bool LeftDown()
    {
        if (_broken)
            return false;
        try { return (GetAsyncKeyState(0x01) & 0x8000) != 0; }
        catch (Exception) { _broken = true; return false; }
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);
}

/// <summary>How an action reaches the game (docs/ModularWindow/DESIGN.md, section 2).</summary>
internal enum ActionTier
{
    /// <summary>Nothing in the game (the test harness, a window's own scroll or tab).</summary>
    Local,
    /// <summary>Tier A: the game's cursor written, then its confirm key once.</summary>
    CursorConfirm,
    /// <summary>Tier B: the game's own handler for the entry, called once.</summary>
    Native,
}

/// <summary>What a button does: exactly one game step. Started by <see cref="ActionRunner"/>, which runs one at a time
/// and steps it every frame until it is done.</summary>
internal interface IGameAction
{
    string Label { get; }
    ActionTier Tier { get; }
    /// <summary>It can run now (false: the button is drawn greyed and takes no click).</summary>
    bool Available { get; }
    /// <summary>Starts it. <paramref name="now"/> is the game time in seconds.</summary>
    void Start(double now);
    /// <summary>One frame of it; true once it is finished (done, refused or given up).</summary>
    bool Step(double now);
    /// <summary>How it ended, for the harness and Mod Tools ("confirmed", "cursor not kept", ...).</summary>
    string Outcome { get; }
}

/// <summary>An action that runs at once: the harness's sample buttons and a window's own controls (a scroll, a tab of
/// UI Suite's own), never the game.</summary>
internal sealed class LocalAction : IGameAction
{
    private readonly Action _run;
    private readonly Func<bool>? _available;

    public LocalAction(string label, Action run, Func<bool>? available = null) => (Label, _run, _available) = (label, run, available);

    public string Label { get; }
    public ActionTier Tier => ActionTier.Local;
    public bool Available => _available?.Invoke() ?? true;
    public string Outcome { get; private set; } = "";
    public void Start(double now)
    {
        _run();
        Outcome = "done";
    }
    public bool Step(double now) => true;
}

/// <summary>
/// Tier A: writes the game's cursor for its list (the value its own arrow keys set) and, once the game shows the cursor
/// there, presses its confirm key once. When the game doesn't keep the write within <see cref="Settle"/>, the
/// fallback walk (the game's arrow keys, one press per landed step) is used if given, else it gives up. It also gives
/// up the moment <c>valid</c> says the list isn't the same any more (the window changed under it).
/// <para>The delegates are the flow adapter's: the framework never knows how a cursor is stored.</para>
/// </summary>
internal sealed class CursorConfirm : IGameAction
{
    /// <summary>Settle: how long a write may take to show; Hold: how long the cursor must have been there (the game
    /// had a frame with it) before the confirm.</summary>
    public const double Settle = 0.25, WalkTimeout = 3.0, Hold = 0.05;

    private readonly Func<int> _cursor;
    private readonly Func<int, bool> _write;
    private readonly Action _confirm;
    private readonly Func<bool> _valid;
    private readonly Func<int, bool>? _walkStep;
    private readonly Func<bool>? _available;
    private readonly int _target;
    private readonly bool _confirmToo;
    private double _startedAt, _thereSince;
    private bool _walking;

    /// <param name="target">The entry's index in the game's list.</param>
    /// <param name="cursor">Reads the game's cursor (-1 when it can't be read).</param>
    /// <param name="write">Writes it; false when the write was refused.</param>
    /// <param name="confirm">Presses the confirm key once.</param>
    /// <param name="valid">The same window and list are still up.</param>
    /// <param name="walkStep">Optional fallback: presses one arrow key toward the target (given the distance), when
    /// the last press has landed; false when it can't.</param>
    /// <param name="confirmToo">False: only moves the cursor (a selection without picking).</param>
    public CursorConfirm(string label, int target, Func<int> cursor, Func<int, bool> write, Action confirm, Func<bool> valid,
        Func<int, bool>? walkStep = null, Func<bool>? available = null, bool confirmToo = true)
    {
        Label = label;
        _target = target;
        _cursor = cursor;
        _write = write;
        _confirm = confirm;
        _valid = valid;
        _walkStep = walkStep;
        _available = available;
        _confirmToo = confirmToo;
    }

    public string Label { get; }
    public ActionTier Tier => ActionTier.CursorConfirm;
    public bool Available => _available?.Invoke() ?? true;
    public string Outcome { get; private set; } = "";
    /// <summary>The confirm key was pressed (once).</summary>
    public bool Confirmed { get; private set; }

    public void Start(double now)
    {
        _startedAt = now;
        _thereSince = -1;
        _walking = false;
        Outcome = "";
        if (_cursor() != _target && !_write(_target))
            _walking = _walkStep != null;
    }

    public bool Step(double now)
    {
        if (!_valid())
        {
            Outcome = "the window changed";
            return true;
        }
        if (_cursor() == _target)
        {
            if (_thereSince < 0)
                _thereSince = now;
            if (_confirmToo && (now - _thereSince < Hold || !MouseGate.Ready()))
                return false;
            if (_confirmToo)
            {
                _confirm();
                Confirmed = true;
                Outcome = _walking ? "walked, confirmed" : "confirmed";
            }
            else
                Outcome = _walking ? "walked" : "moved";
            return true;
        }
        _thereSince = -1;
        if (!_walking)
        {
            if (now - _startedAt < Settle)
                return false;
            if (_walkStep == null)
            {
                Outcome = "cursor not kept";
                return true;
            }
            _walking = true;
            _startedAt = now;
        }
        if (now - _startedAt > WalkTimeout)
        {
            Outcome = "walk timed out";
            return true;
        }
        if (!_walkStep!(_target - _cursor()))
        {
            Outcome = "walk refused";
            return true;
        }
        return false;
    }
}

/// <summary>
/// Tier B: calls the game's own handler for the entry once (as its confirm key would), so its own checks run. Only
/// while <c>inStep</c> says the game's window is in the step the handler belongs to; otherwise, or when the call
/// fails, or while its setting is off, the tier A fallback runs instead. The call itself is the adapter's (a function
/// pointer found and checked by the flow's hook code).
/// </summary>
internal sealed class NativeCall : IGameAction
{
    private readonly Func<bool> _enabled, _inStep, _call;
    private readonly IGameAction? _fallback;
    private IGameAction? _running;

    public NativeCall(string label, Func<bool> enabled, Func<bool> inStep, Func<bool> call, IGameAction? fallback)
        => (Label, _enabled, _inStep, _call, _fallback) = (label, enabled, inStep, call, fallback);

    public string Label { get; }
    public ActionTier Tier => _enabled() ? ActionTier.Native : _fallback?.Tier ?? ActionTier.Native;
    public bool Available => _enabled() ? _inStep() || (_fallback?.Available ?? false) : _fallback?.Available ?? false;
    public string Outcome { get; private set; } = "";

    public void Start(double now)
    {
        _running = null;
        if (_enabled() && _inStep())
        {
            bool ok;
            try { ok = _call(); }
            catch (Exception) { ok = false; }
            if (ok)
            {
                Outcome = "called";
                return;
            }
        }
        if (_fallback == null)
        {
            Outcome = _enabled() ? "not in its step" : "off";
            return;
        }
        _running = _fallback;
        _fallback.Start(now);
    }

    public bool Step(double now)
    {
        if (_running == null)
            return true;
        if (!_running.Step(now))
            return false;
        Outcome = "fallback: " + _running.Outcome;
        _running = null;
        return true;
    }
}

/// <summary>
/// Runs the window's actions one at a time: a click while one is still running is ignored, so one click is one game
/// step and clicks never queue into a sequence. Each finished action is reported (the harness, Mod Tools' trace).
/// </summary>
internal sealed class ActionRunner
{
    private IGameAction? _running;

    public bool Busy => _running != null;
    public IGameAction? Running => _running;
    public event Action<IGameAction>? Finished;

    /// <summary>Starts it unless another is running or it isn't available; true when it started.</summary>
    public bool Run(IGameAction action, double now)
    {
        if (_running != null || !action.Available)
            return false;
        _running = action;
        action.Start(now);
        Step(now);
        return true;
    }

    /// <summary>Once a frame.</summary>
    public void Step(double now)
    {
        var a = _running;
        if (a == null || !a.Step(now))
            return;
        _running = null;
        Finished?.Invoke(a);
    }

    /// <summary>Drops the running action (the window closed).</summary>
    public void Cancel() => _running = null;
}

/// <summary>
/// One press of one of the game's keys for the step it is in (Talk at the counter, the next page of an NPC's words,
/// Back): exactly what the player's own key does, once. Tier A without a cursor.
/// </summary>
internal sealed class KeyPress : IGameAction
{
    private readonly Func<bool> _press;
    private readonly Func<bool>? _available;
    private bool _done;

    /// <param name="press">Presses the key; false while a press is still under way (tried again next frame).</param>
    public KeyPress(string label, Func<bool> press, Func<bool>? available = null) => (Label, _press, _available) = (label, press, available);

    public string Label { get; }
    public ActionTier Tier => ActionTier.CursorConfirm;
    public bool Available => _available?.Invoke() ?? true;
    public string Outcome { get; private set; } = "";
    private double _since;

    public void Start(double now)
    {
        _since = now;
        _done = MouseGate.Ready() && _press();
        Outcome = _done ? "pressed" : "";
    }

    public bool Step(double now)
    {
        if (_done)
            return true;
        if (now - _since > 3.0)
        {
            Outcome = "key busy or mouse held, given up";
            return true;
        }
        _done = MouseGate.Ready() && _press();
        if (_done)
            Outcome = "pressed";
        return _done;
    }
}

/// <summary>The fallback walk of <see cref="CursorConfirm"/> with the game's Up / Down keys: one press, then the next
/// once the cursor has moved (the press landed), or again after <see cref="Retry"/> when it hasn't (the game dropped
/// it), as the Main menu part's own walk does. No press while a mouse button is held (the game drops those).</summary>
internal sealed class KeyWalk
{
    private const int VkUp = 0x26, VkDown = 0x28;
    private readonly Func<int> _cursor;
    private readonly Func<int, bool> _pressNow;
    public const double Retry = 0.25;
    private readonly double _retry;
    private int _pressedAt = int.MinValue;
    private long _pressedMs;

    /// <param name="retry">Seconds to wait for a press to show before pressing again: longer for a cursor read from
    /// what the game drew (the Chaos Gate's), which shows a move only a few frames after the game took it.</param>
    public KeyWalk(Func<int> cursor, Func<int, bool> pressNow, double retry = Retry) => (_cursor, _pressNow, _retry) = (cursor, pressNow, retry);

    public bool Step(int delta)
    {
        var c = _cursor();
        if (c < 0)
            return false;
        var ms = Environment.TickCount64;
        if (c == _pressedAt && ms - _pressedMs < _retry * 1000)
            return true;
        if (!MouseGate.Ready())
            return true;
        if (_pressNow(delta > 0 ? VkDown : VkUp))
            (_pressedAt, _pressedMs) = (c, ms);
        return true;
    }
}
