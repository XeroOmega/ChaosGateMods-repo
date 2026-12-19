using System.Runtime.InteropServices;
using System.Text;

namespace UiMenu;

/// <summary>
/// Records how the game's menu state changes while the player walks through its screens with the keyboard, so the
/// next UI Menu can draw those screens itself. Only on while the player presses Start in the settings. It reads the
/// menu's HUD state block (the one the game draws the menu from) before and after each key press, and writes which
/// numbers changed, with the menu's page, popup and cursors, to menu-report.txt. It reads, never writes, and it records
/// no text the player typed: only which navigation keys were pressed.
/// </summary>
internal sealed partial class ScreenReport
{
    private const int Size = 0x6000;
    private static readonly (int Vk, string Name)[] Keys =
    {
        (0x26, "Up"), (0x28, "Down"), (0x25, "Left"), (0x27, "Right"), (0x0D, "Enter"), (0x1B, "Escape"), (0x08, "Backspace"),
        (0x20, "Space"), (0x4D, "M"), (0x5A, "Z"), (0x58, "X"), (0x46, "F"), (0x51, "Q"), (0x45, "E"), (0x31, "1"), (0x32, "2"),
        (0x09, "Tab"),
    };

    private readonly ChaosGate.PluginContext _ctx;
    private readonly MenuHook _hook;
    private readonly bool[] _was = new bool[256];
    private readonly List<string> _lines = new();
    private readonly Dictionary<int, int> _changes = new();
    private byte[]? _before;
    private string _beforeWhat = "";
    private double _afterAt = -1;
    private nint _state;
    private int _events;

    public bool Recording { get; private set; }
    public string Status { get; private set; } = "off";

    public ScreenReport(ChaosGate.PluginContext ctx, MenuHook hook)
    {
        _ctx = ctx;
        _hook = hook;
    }

    public void Start()
    {
        _lines.Clear();
        _changes.Clear();
        _events = 0;
        _before = null;
        _afterAt = -1;
        for (var k = 0; k < 256; k++)
            _was[k] = GetAsyncKeyState(k) < 0;
        Recording = true;
        Status = "recording: open each screen of the menu";
        _menuSig = "";
        _padWas = PadButtons();
        _last = null;
        _lines.Add($"UI Menu screen report, client {_hook.ImageKey()}, started {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        var s = _hook.Found;
        if (s != null)
            _lines.Add($"sites: draw +0x{s.Draw:X} popup +0x{s.Popup:X} cursor +0x{s.Cursor:X} page +0x{s.Page:X} list +0x{s.EntriesPtr:X} top +0x{s.TopCursor:X} help +0x{s.Desc:X}");
    }

    public void Stop() => Recording = false;

    /// <summary>Every frame while recording.</summary>
    public void Poll(MenuHook.MenuState menu, bool haveMenu)
    {
        if (!Recording)
            return;
        var now = _ctx.Game.Time;
        if (_afterAt >= 0 && now >= _afterAt)
        {
            _afterAt = -1;
            var after = Snapshot();
            if (_before != null && after != null)
                Diff(_before, after, _beforeWhat, menu, haveMenu);
        }
        if (_ctx.Game.TextInputOpen)
            return;
        // What happened: a navigation key, a controller button, or the menu itself changed (page, popup, cursor).
        string? what = null;
        foreach (var (vk, name) in Keys)
        {
            var down = GetAsyncKeyState(vk) < 0;
            if (down && !_was[vk])
                what ??= "key " + name;
            _was[vk] = down;
        }
        var pad = PadButtons();
        var newPad = pad & ~_padWas;
        _padWas = pad;
        if (newPad != 0)
            what ??= "controller " + PadName(newPad);
        var sig = haveMenu ? $"{menu.Page}/{menu.Popup}/{menu.Cursor}/{menu.PopupCursor}" : "closed";
        if (sig != _menuSig)
        {
            what ??= $"menu changed ({_menuSig} -> {sig})";
            _menuSig = sig;
        }
        if (what == null || _afterAt >= 0)
            return;
        if (_hook.State == 0)
        {
            _events++;
            _lines.Add($"#{_events} {what}; the hook has not seen the menu drawn yet (hook: {_hook.Status}; draws {_hook.Sequence})");
            Status = $"recording: {_events} presses noted, but the hook hasn't seen the menu";
            return;
        }
        _before = _last ?? Snapshot();
        _beforeWhat = $"{what}; before: {_lastDescribe}";
        _afterAt = now + 0.35;
    }

    private string _menuSig = "";
    private uint _padWas;
    private byte[]? _last;
    private string _lastDescribe = "";

    /// <summary>Keeps the latest picture of the state, a few times a second, so a change has a "before" to compare.</summary>
    public void Keep(MenuHook.MenuState menu, bool haveMenu)
    {
        if (!Recording || _afterAt >= 0)
            return;
        var now = _ctx.Game.Time;
        if (now < _keepAt)
            return;
        _keepAt = now + 0.2;
        _last = Snapshot();
        _lastDescribe = Describe(menu, haveMenu);
    }

    private double _keepAt;

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LX, LY, RX, RY;
    }

    [LibraryImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static partial uint XInputGetState(uint user, out XInputState state);

    private bool _noXInput;

    private uint PadButtons()
    {
        if (_noXInput)
            return 0;
        try
        {
            for (uint u = 0; u < 4; u++)
                if (XInputGetState(u, out var st) == 0)
                    return st.Buttons | (st.LeftTrigger > 100 ? 0x10000u : 0) | (st.RightTrigger > 100 ? 0x20000u : 0)
                        | (st.LY > 16000 ? 0x40000u : 0) | (st.LY < -16000 ? 0x80000u : 0);
        }
        catch (Exception) { _noXInput = true; }
        return 0;
    }

    private static string PadName(uint b)
    {
        var names = new List<string>();
        (uint Bit, string Name)[] all = { (0x1, "Up"), (0x2, "Down"), (0x4, "Left"), (0x8, "Right"), (0x10, "Start"), (0x20, "Back"),
            (0x100, "L1"), (0x200, "R1"), (0x1000, "Cross/A"), (0x2000, "Circle/B"), (0x4000, "Square/X"), (0x8000, "Triangle/Y"),
            (0x10000, "L2"), (0x20000, "R2"), (0x40000, "Stick up"), (0x80000, "Stick down") };
        foreach (var (bit, name) in all)
            if ((b & bit) != 0)
                names.Add(name);
        return string.Join("+", names);
    }

    private static string Describe(MenuHook.MenuState m, bool have) => !have ? "menu not up"
        : $"page {m.Page} popup 0x{m.Popup:X} cursor {m.Cursor} popupCursor {m.PopupCursor} entries [{string.Join(",", m.Entries)}] options [{string.Join(" | ", m.Options)}]";

    private byte[]? Snapshot()
    {
        var h = _hook.State;
        if (h == 0)
            return null;
        var buf = new byte[Size];
        if (_ctx.Memory.ReadBytes(h, buf) != buf.Length)
            return null;
        _state = h;
        return buf;
    }

    private void Diff(byte[] a, byte[] b, string what, MenuHook.MenuState m, bool have)
    {
        _events++;
        var sb = new StringBuilder();
        sb.Append($"#{_events} {what}\n   after: {Describe(m, have)}\n   changed:");
        var n = 0;
        for (var o = 0; o + 4 <= Size; o += 4)
        {
            var x = BitConverter.ToUInt32(a, o);
            var y = BitConverter.ToUInt32(b, o);
            if (x == y)
                continue;
            _changes[o] = _changes.GetValueOrDefault(o) + 1;
            if (n++ < 160)
                sb.Append($" +0x{o:X}:{x:X}>{y:X}");
        }
        if (n > 160)
            sb.Append($" (+{n - 160} more)");
        // Lists the screen may point to: a pointer next to a small count, either of them changed. First bytes of each.
        var shown = 0;
        for (var o = 0; o + 16 <= Size && shown < 12; o += 8)
        {
            var p = BitConverter.ToInt64(b, o);
            var len = BitConverter.ToInt64(b, o + 8);
            if (p < 0x10000 || p > 0x7FFFFFFFFFFF || len is < 1 or > 4096)
                continue;
            if (BitConverter.ToInt64(a, o) == p && BitConverter.ToInt64(a, o + 8) == len)
                continue;
            var data = new byte[96];
            if (_ctx.Memory.ReadBytes((nint)p, data) != data.Length)
                continue;
            shown++;
            sb.Append($"\n   list +0x{o:X} len {len}: {Convert.ToHexString(data)}");
        }
        _lines.Add(sb.ToString());
        Status = $"recording: {_events} key presses noted";
    }

    /// <summary>Writes the report next to the config and returns its path.</summary>
    public string Save(string dir)
    {
        var path = Path.Combine(dir, "menu-report.txt");
        var lines = new List<string>(_lines);
        // Numbers that change on almost every press are timers or animation; listed once so they can be ignored.
        var noisy = _changes.Where(kv => _events > 4 && kv.Value > _events * 3 / 4).Select(kv => $"+0x{kv.Key:X}").ToList();
        lines.Add($"changing on most presses (timers): {string.Join(" ", noisy)}");
        lines.Add($"state block at 0x{_state:X}, {Size:X} bytes read per snapshot");
        lines.Add($"hook: {_hook.Status}; hooked {_hook.Hooked}; menu draws seen {_hook.Sequence}, hidden {_hook.HiddenCount}");
        lines.Add($"help line: {_hook.DescriptionStatus}");
        Directory.CreateDirectory(dir);
        File.WriteAllLines(path, lines);
        return path;
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);
}
