using System.Runtime.InteropServices;

namespace ChatboxReplacer;

/// <summary>Types a short text (a channel command) into the game's chat input, opening it first with Enter.
/// It is the player's own click that asks for it; nothing is sent: the player still presses Enter to send.</summary>
internal sealed partial class Typer
{
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct INPUT
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Vk;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public uint Flags;
        [FieldOffset(16)] public uint Time;
        [FieldOffset(24)] public nint ExtraInfo;
    }

    private const uint INPUT_KEYBOARD = 1, KEYEVENTF_KEYUP = 2, KEYEVENTF_UNICODE = 4;

    [LibraryImport("user32.dll")]
    private static partial uint SendInput(uint count, [In] INPUT[] inputs, int size);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    private readonly string _text;
    private double _openedAt = -1, _startedAt = -1;
    private volatile bool _cancel, _finished;
    private Thread? _thread;

    public Typer(string text) => _text = text;

    public bool Done => _finished;

    public void Cancel() => _cancel = true;

    public void Tick(Plugin p)
    {
        if (_finished || _thread != null)
            return;
        if (_cancel)
        {
            _finished = true;
            return;
        }
        var now = p.Now;
        if (_startedAt < 0)
            _startedAt = now;
        if (!p.GameTyping)
        {
            if (_openedAt < 0)
            {
                _openedAt = now;
                p.PressEnter();
            }
            else if (now - _openedAt > 1.5)
                _finished = true;
            return;
        }
        // Give the game a moment after its input opens.
        if (_openedAt >= 0 && now - _openedAt < 0.12)
            return;
        var hwnd = p.GameWindow;
        _thread = new Thread(() => Run(hwnd)) { IsBackground = true, Name = "ChatboxReplacer typing" };
        _thread.Start();
    }

    private void Run(nint hwnd)
    {
        try
        {
            foreach (var c in _text)
            {
                if (_cancel || GetForegroundWindow() != hwnd)
                    break;
                var inputs = new INPUT[2];
                inputs[0] = new INPUT { Type = INPUT_KEYBOARD, Scan = c, Flags = KEYEVENTF_UNICODE };
                inputs[1] = inputs[0];
                inputs[1].Flags |= KEYEVENTF_KEYUP;
                if (SendInput(2, inputs, Marshal.SizeOf<INPUT>()) != 2)
                    break;
                // One character per gap, so a game that reads one text event per frame misses nothing.
                Thread.Sleep(25);
            }
        }
        catch
        {
            // Never let this thread take the game down.
        }
        finally
        {
            _finished = true;
        }
    }
}
