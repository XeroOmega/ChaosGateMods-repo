using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ChaosGate;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("UiSuiteTest")]

namespace UiSuite;

/// <summary>The memory reads the finder needs (an interface so it can be tested against a saved client exe).</summary>
internal interface IMemory
{
    nint ImageBase { get; }
    bool Available { get; }
    int ReadBytes(nint addr, Span<byte> dest);
    bool CompareExchange(nint addr, uint value, uint expected, out uint observed);
}

internal sealed class GameMemoryAdapter : IMemory
{
    private readonly GameMemory _m;
    public GameMemoryAdapter(GameMemory m) => _m = m;
    public nint ImageBase => _m.ImageBase;
    public bool Available => _m.Available;
    public int ReadBytes(nint addr, Span<byte> dest) => _m.ReadBytes(addr, dest);
    public bool CompareExchange(nint addr, uint value, uint expected, out uint observed) => _m.CompareExchange(addr, value, expected, out observed);
}

/// <summary>Where the personal menu (M) is in this client. Code places are RVAs; the rest are offsets into the HUD
/// state the menu is drawn from.</summary>
public sealed record MenuSites(
    int Draw, int[] Calls, int Popup, int Cursor, int Page, int GateFlag, int EntriesPtr, int EntriesLen, int LogoutA, int LogoutB)
{
    public bool Equals(MenuSites? o) => o is not null && Draw == o.Draw && Calls.SequenceEqual(o.Calls) && Popup == o.Popup
        && Cursor == o.Cursor && Page == o.Page && GateFlag == o.GateFlag && EntriesPtr == o.EntriesPtr && EntriesLen == o.EntriesLen
        && LogoutA == o.LogoutA && LogoutB == o.LogoutB;
    public override int GetHashCode() => HashCode.Combine(Draw, Popup, Cursor, Page);
}

/// <summary>
/// Finds the game's personal menu (menu.rs: the M menu) and hooks the two places that draw it. The hook is a small
/// code cave at each call: it notes the HUD state the menu is drawn from and counts the frames, and, while UI Suite
/// asks it to, skips the game's drawing of the top-level list. It only skips the drawing: the game still owns the menu,
/// its cursor, its pages and its sub-menus. If UI Suite stops asking (unloaded, crashed, or its window not drawn), the
/// game's menu comes back within a few frames.
/// </summary>
internal sealed unsafe class MenuHook : IDisposable
{
    // Slot: [0] hide budget (byte), [8] last HUD state, [0x10] draw count, [0x14] hidden count.
    private const int SlotSize = 64;

    private readonly PluginContext? _ctx;
    private readonly IMemory _mem;
    private readonly byte* _slot;
    private readonly List<CodePatch> _patches = new();
    private Task<MenuSites?>? _find;
    private volatile string? _findError;

    public string Status { get; private set; } = "starting";
    public MenuSites? Found { get; private set; }
    public bool Hooked => _patches.Count > 0 && _patches.All(p => p.Active);

    public MenuHook(PluginContext ctx) : this(ctx, new GameMemoryAdapter(ctx.Memory)) { }

    internal MenuHook(PluginContext? ctx, IMemory mem)
    {
        _ctx = ctx;
        _mem = mem;
        // The same block across hot reloads, so the cave bytes stay the same and the overlay reuses the caves.
        const string key = "UiSuite.Slot";
        if (AppDomain.CurrentDomain.GetData(key) is long existing && existing != 0)
            _slot = (byte*)existing;
        else
        {
            _slot = (byte*)NativeMemory.AllocZeroed(SlotSize);
            AppDomain.CurrentDomain.SetData(key, (long)_slot);
        }
        _slot[0] = 0;
    }

    /// <summary>Frames the game's top-level menu may still be skipped. Set every frame while our menu is drawn.</summary>
    public void HideFor(int frames) => Volatile.Write(ref _slot[0], (byte)Math.Clamp(frames, 0, 255));
    public nint State => (nint)(*(long*)(_slot + 8));
    public uint Sequence => Volatile.Read(ref *(uint*)(_slot + 0x10));
    public uint HiddenCount => Volatile.Read(ref *(uint*)(_slot + 0x14));

    // ---- Finding --------------------------------------------------------------------------------------------------

    // Each found exactly once in the client's code. The ?? are offsets in the HUD state that may move between builds.
    internal const string SigPopup = "48 8B 81 ?? ?? 00 00 48 B9 03 00 00 00 00 00 00 80 48 39 C8";
    internal const string SigCursor = "48 8D 87 ?? ?? 00 00 31 C9 48 8B 00";
    internal const string SigPage = "0F B7 87 ?? ?? 00 00 66 89 85 ?? ?? ?? ?? 48 8D 8D ?? ?? ?? ?? 48 89 FA E8";
    internal const string SigEntries = "0F B6 92 ?? ?? 00 00 44 0F B6 A7 ?? ?? 00 00 4C 8B B7 ?? ?? 00 00 48 8B 87 ?? ?? 00 00 48 8B 8F ?? ?? 00 00 88 55 FF";
    internal const string SigLogout = "80 BF ?? ?? 00 00 00 74 ?? 0F B6 87 ?? ?? 00 00 24 FE 3C 08";

    /// <summary>The function prologue of the menu's draw function on 825a, checked before hooking its callers.</summary>
    private static readonly byte[] DrawPrologue = { 0x55, 0x41, 0x57, 0x41, 0x56 };

    public void Start(MenuSites? cached, string cachedKey)
    {
        if (!_mem.Available)
        {
            Status = "memory access is not available (needs ChaosGate 0.8.33 or later)";
            return;
        }
        var key = ImageKey();
        _find = Task.Run(() =>
        {
            try
            {
                var text = Sections().FirstOrDefault(s => s.Name == ".text");
                if (text.Size == 0)
                    throw new InvalidOperationException("the client's code section was not found");
                var code = ReadSection(text);
                if (cached != null && cachedKey == key && Check(code, text.Rva, cached))
                    return cached;
                return Find(code, text.Rva);
            }
            catch (Exception ex)
            {
                _findError = ex.Message;
                return null;
            }
        });
    }

    /// <summary>A cached result still fits: the call sites still call the draw function.</summary>
    private static bool Check(byte[] code, int textRva, MenuSites s)
    {
        foreach (var c in s.Calls)
        {
            var o = c - textRva;
            if (o < 0 || o + 5 > code.Length || code[o] != 0xE8)
                return false;
            if (c + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1)) != s.Draw)
                return false;
        }
        return s.Calls.Length > 0;
    }

    internal static MenuSites Find(byte[] code, int textRva)
    {
        int One(string name, string sig)
        {
            var hits = Scan(code, sig, 2);
            if (hits.Count != 1)
                throw new InvalidOperationException($"the menu's {name} was {(hits.Count == 0 ? "not found" : "found more than once")}");
            return hits[0];
        }
        int D(int at, int off) => BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(at + off));

        var popupAt = One("popup test", SigPopup);
        var cursorAt = One("cursor", SigCursor);
        var pageAt = One("page", SigPage);
        var entriesAt = One("list", SigEntries);
        var logoutAt = One("log-out rule", SigLogout);

        // The popup test sits near the start of the draw function; walk back to its prologue.
        var draw = -1;
        for (var back = 0; back <= 0x200 && popupAt - back >= 0; back++)
        {
            var o = popupAt - back;
            if (code.AsSpan(o, DrawPrologue.Length).SequenceEqual(DrawPrologue) && (o == 0 || code[o - 1] is 0xCC or 0xC3 or 0x90))
            {
                draw = o;
                break;
            }
        }
        if (draw < 0)
            throw new InvalidOperationException("the menu's draw function was not found");
        var drawRva = textRva + draw;

        var popup = D(popupAt, 3);
        var cursor = D(cursorAt, 3);
        var page = D(pageAt, 3);
        var gate = D(entriesAt, 3);
        var ptr = D(entriesAt, 25);
        var len = D(entriesAt, 32);
        var logoutA = D(logoutAt, 2);
        var logoutB = D(logoutAt, 12);
        if (len != ptr + 8 || popup <= 0 || cursor <= 0 || page <= 0 || popup > 0x10000 || cursor > 0x10000 || page > 0x10000)
            throw new InvalidOperationException("the menu's state offsets look wrong");

        // Every 5-byte call to the draw function, each set up the way the game does (alpha cap in r9d).
        var calls = new List<int>();
        for (var o = 0; o + 5 <= code.Length; o++)
        {
            if (code[o] != 0xE8)
                continue;
            if (o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1)) != draw)
                continue;
            calls.Add(textRva + o);
        }
        if (calls.Count is 0 or > 4)
            throw new InvalidOperationException($"the menu's draw function has {calls.Count} callers");
        return new MenuSites(drawRva, calls.ToArray(), popup, cursor, page, gate, ptr, len, logoutA, logoutB);
    }

    /// <summary>Byte pattern search, "??" any byte. Stops after <paramref name="max"/> hits.</summary>
    internal static List<int> Scan(byte[] data, string pattern, int max)
    {
        var parts = pattern.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var pat = new byte[parts.Length];
        var any = new bool[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            any[i] = parts[i] == "??";
            if (!any[i])
                pat[i] = Convert.ToByte(parts[i], 16);
        }
        var first = Array.FindIndex(any, a => !a);
        var hits = new List<int>();
        var span = data.AsSpan();
        var from = 0;
        while (hits.Count < max)
        {
            var rel = span[(from + first)..].IndexOf(pat[first]);
            if (rel < 0)
                break;
            var start = from + rel;
            from = start + 1;
            if (start + pat.Length > data.Length)
                break;
            var ok = true;
            for (var i = 0; i < pat.Length && ok; i++)
                ok = any[i] || data[start + i] == pat[i];
            if (ok)
                hits.Add(start);
        }
        return hits;
    }

    // ---- The hook -------------------------------------------------------------------------------------------------

    /// <summary>The cave for one call site. Runs in place of "call draw"; every register the call would see is kept.</summary>
    internal static byte[] BuildCave(long at, long slot, long site, long draw, MenuSites s)
    {
        var a = new Asm(at);
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x49, 0x89, 0x4B, 0x08);                     // mov [r11+8], rcx          (the HUD state)
        a.B(0x41, 0xFF, 0x43, 0x10);                     // inc dword [r11+0x10]      (draw count)
        a.B(0x41, 0x80, 0x3B, 0x00);                     // cmp byte [r11], 0
        var j1 = a.Short(0x74);                          // je draw                   (not hiding)
        a.B(0x48, 0x83, 0xB9).I32(s.Popup).B(0xFF);      // cmp qword [rcx+popup], -1
        var j2 = a.Short(0x75);                          // jne draw                  (a popup is up)
        a.B(0x0F, 0xB7, 0x81).I32(s.Page);               // movzx eax, word [rcx+page]
        var specials = new List<int>();
        foreach (var p in new byte[] { 0x09, 0x0A, 0x0C, 0x62 })
        {
            a.B(0x66, 0x83, 0xF8, p);                    // cmp ax, p
            specials.Add(a.Short(0x74));                 // je draw                   (a page we don't replace)
        }
        a.B(0x41, 0xFE, 0x0B);                           // dec byte [r11]
        a.B(0x41, 0xFF, 0x43, 0x14);                     // inc dword [r11+0x14]      (hidden count)
        a.Jmp(site + 5);                                 // back, as if the call had returned
        a.Land(j1);
        a.Land(j2);
        foreach (var j in specials)
            a.Land(j);
        // The call itself, with the original return address, so the game's unwinding sees its own caller.
        a.B(0x49, 0xBB).I64(site + 5);                   // mov r11, site+5
        a.B(0x41, 0x53);                                 // push r11
        a.Jmp(draw);                                     // jmp draw
        return a.ToArray();
    }

    private void Hook(MenuSites s)
    {
        if (_ctx == null)
            return;
        var slot = (long)_slot;
        var draw = (long)(_mem.ImageBase + s.Draw);
        // Check the draw function still begins the way we expect before sending anything there.
        Span<byte> head = stackalloc byte[DrawPrologue.Length];
        if (_mem.ReadBytes((nint)draw, head) != head.Length || !head.SequenceEqual(DrawPrologue))
        {
            Status = "the menu's draw function did not look right; nothing was changed";
            return;
        }
        for (var i = 0; i < s.Calls.Length; i++)
        {
            var site = _mem.ImageBase + s.Calls[i];
            var original = new byte[5];
            if (_mem.ReadBytes(site, original) != 5 || original[0] != 0xE8)
            {
                Unhook();
                Status = "a menu call site has changed (another plugin may hook it); nothing was changed";
                return;
            }
            var siteL = (long)site;
            var cave = _ctx.Memory.WriteCodeCave("menu" + i, 128, at => BuildCave(at, slot, siteL, draw, s));
            if (cave == 0)
            {
                Unhook();
                Status = "ChaosGate refused the code cave (see the overlay log)";
                return;
            }
            var p = _ctx.Memory.PatchCode(site, original, Jump(site, cave));
            if (p == null)
            {
                Unhook();
                Status = "ChaosGate refused the hook (see the overlay log)";
                return;
            }
            _patches.Add(p);
        }
        Status = "ready (open the menu with M)";
        _ctx.Log.Info($"personal menu at +0x{s.Draw:X}, hooked {s.Calls.Length} calls; popup +0x{s.Popup:X}, cursor +0x{s.Cursor:X}, page +0x{s.Page:X}, list +0x{s.EntriesPtr:X}");
    }

    private void Unhook()
    {
        HideFor(0);
        foreach (var p in _patches)
            p.Dispose();
        _patches.Clear();
    }

    private static byte[] Jump(nint from, nint to)
    {
        var j = new byte[5];
        j[0] = 0xE9;
        BinaryPrimitives.WriteInt32LittleEndian(j.AsSpan(1), (int)((long)to - ((long)from + 5)));
        return j;
    }

    public void Dispose() => Unhook();

    /// <summary>Render thread, every frame.</summary>
    public void Poll()
    {
        if (_find is { IsCompleted: true })
        {
            var s = _find.Result;
            _find = null;
            if (s != null)
            {
                Found = s;
                Hook(s);
            }
            else
                Status = "not supported on this client: " + (_findError ?? "unknown");
        }
    }

    // ---- Reading the menu -----------------------------------------------------------------------------------------

    public sealed class MenuState
    {
        public long Popup;
        public int Page;
        public int Cursor;
        public bool GateFlag;
        public bool LogoutHidden;
        public readonly List<int> Entries = new();
        /// <summary>The page is one this version draws itself (the top-level list).</summary>
        public bool TopLevel => Popup == -1 && Page is not (9 or 10 or 12 or 0x62);
    }

    /// <summary>Reads the menu's state and works out its top-level list the same way the game does.</summary>
    public bool Read(MenuState st)
    {
        var s = Found;
        var h = State;
        st.Entries.Clear();
        if (s == null || h == 0)
            return false;
        Span<byte> q = stackalloc byte[8];
        if (_mem.ReadBytes(h + s.Popup, q) != 8)
            return false;
        st.Popup = BinaryPrimitives.ReadInt64LittleEndian(q);
        if (_mem.ReadBytes(h + s.Page, q[..2]) != 2)
            return false;
        st.Page = BinaryPrimitives.ReadUInt16LittleEndian(q);
        if (_mem.ReadBytes(h + s.Cursor, q) != 8)
            return false;
        st.Cursor = (int)Math.Clamp(BinaryPrimitives.ReadInt64LittleEndian(q), -1, 1000);
        if (_mem.ReadBytes(h + s.GateFlag, q[..1]) != 1)
            return false;
        st.GateFlag = q[0] != 0;
        if (_mem.ReadBytes(h + s.LogoutA, q[..2]) != 2)
            return false;
        st.LogoutHidden = q[0] != 0 && (q[1] & 0xFE) != 8;
        if (_mem.ReadBytes(h + s.EntriesPtr, q) != 8)
            return false;
        var ptr = (nint)BinaryPrimitives.ReadInt64LittleEndian(q);
        if (_mem.ReadBytes(h + s.EntriesLen, q) != 8)
            return false;
        var len = BinaryPrimitives.ReadInt64LittleEndian(q);
        if (len is < 0 or > 64 || (len > 0 && ptr == 0))
            return false;
        var raw = new byte[len * 8];
        if (len > 0 && _mem.ReadBytes(ptr, raw) != raw.Length)
            return false;
        BuildList(raw, st.GateFlag, st.LogoutHidden, st.Entries);
        return true;
    }

    /// <summary>The game's top-level list (menu.rs): its entries in order, without 11 and 12, with 10 shown as 1, 9 only
    /// with the gate flag (and added before Log Out when missing), and Log Out dropped when the game hides it.</summary>
    internal static void BuildList(ReadOnlySpan<byte> raw, bool gate, bool logoutHidden, List<int> into)
    {
        into.Clear();
        for (var o = 0; o + 8 <= raw.Length; o += 8)
        {
            int id = raw[o + 6];
            if (id is 11 or 12)
                continue;
            if (id == 10)
                id = 1;
            if (id == 9 && !gate)
                continue;
            into.Add(id);
        }
        if (gate && !into.Contains(9))
        {
            var at = into.IndexOf(26);
            into.Insert(at < 0 ? into.Count : at, 9);
        }
        if (logoutHidden)
            into.Remove(26);
    }

    /// <summary>Moves the game's cursor. Only the cursor (a display value the arrow keys also change); nothing else.</summary>
    public bool SetCursor(int from, int to)
    {
        var s = Found;
        var h = State;
        if (s == null || h == 0 || from < 0 || to < 0)
            return false;
        return _mem.CompareExchange(h + s.Cursor, (uint)to, (uint)from, out _);
    }

    /// <summary>The game's name for an entry, the way its own menu writes it.</summary>
    public static string Label(int id, bool gate) => id switch
    {
        0 => "Personal",
        1 => "Social",
        2 => "Skills",
        3 => "Items",
        4 => "Key Items",
        5 => "Discard Item",
        6 => "Status",
        7 => "Equipment",
        8 => "Shortcut",
        9 => "Area Info",
        10 => "Card",
        11 => "Member Address",
        12 => "Party",
        13 => "Invite",
        14 => "Party Request",
        15 => "Loot Settings",
        16 => "Change Leader",
        17 => "Shared Inventory",
        18 => "Remove",
        19 => "Disband",
        20 => "Leave",
        21 => "Send Card",
        22 => "Edit Card",
        23 => "Card Requests",
        24 => "Online",
        25 => "Offline",
        26 => gate ? "Gate Out" : "Log Out",
        _ => $"Entry {id}",
    };

    // ---- The exe's sections ---------------------------------------------------------------------------------------

    internal readonly record struct Section(string Name, int Rva, int Size);

    internal List<Section> Sections()
    {
        var list = new List<Section>();
        var b = _mem.ImageBase;
        Span<byte> dos = stackalloc byte[0x40];
        if (_mem.ReadBytes(b, dos) != dos.Length)
            return list;
        var nt = b + BinaryPrimitives.ReadInt32LittleEndian(dos[0x3c..]);
        Span<byte> fh = stackalloc byte[24];
        if (_mem.ReadBytes(nt, fh) != fh.Length)
            return list;
        int count = BinaryPrimitives.ReadUInt16LittleEndian(fh[6..]);
        int optSize = BinaryPrimitives.ReadUInt16LittleEndian(fh[20..]);
        var sh = new byte[count * 40];
        if (_mem.ReadBytes(nt + 24 + optSize, sh) != sh.Length)
            return list;
        for (var i = 0; i < count; i++)
        {
            var e = sh.AsSpan(i * 40, 40);
            var name = System.Text.Encoding.ASCII.GetString(e[..8]).TrimEnd('\0');
            var vsize = BinaryPrimitives.ReadInt32LittleEndian(e[8..]);
            var rva = BinaryPrimitives.ReadInt32LittleEndian(e[12..]);
            list.Add(new Section(name, rva, vsize));
        }
        return list;
    }

    internal byte[] ReadSection(Section s)
    {
        var buf = new byte[s.Size];
        const int chunk = 1 << 20;
        for (var o = 0; o < s.Size; o += chunk)
            _mem.ReadBytes(_mem.ImageBase + s.Rva + o, buf.AsSpan(o, Math.Min(chunk, s.Size - o)));
        return buf;
    }

    /// <summary>A short key for this client build (its PE timestamp and size), so the found places can be reused.</summary>
    public string ImageKey()
    {
        try
        {
            var b = _mem.ImageBase;
            Span<byte> dos = stackalloc byte[0x40];
            if (_mem.ReadBytes(b, dos) != dos.Length)
                return "";
            var nt = b + BinaryPrimitives.ReadInt32LittleEndian(dos[0x3c..]);
            Span<byte> h = stackalloc byte[0x60];
            if (_mem.ReadBytes(nt, h) != h.Length)
                return "";
            var stamp = BinaryPrimitives.ReadUInt32LittleEndian(h[8..]);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(h[(24 + 56)..]);
            return $"{stamp:X8}-{size:X8}";
        }
        catch (Exception) { return ""; }
    }
}

/// <summary>A tiny x64 assembler for the caves: bytes, rel8 forward jumps, and rel32 jumps to absolute targets.</summary>
internal sealed class Asm
{
    private readonly List<byte> _b = new();
    private readonly long _at;
    public Asm(long at) => _at = at;
    public int Count => _b.Count;
    public Asm B(params byte[] b) { _b.AddRange(b); return this; }
    public Asm I32(int v) { Span<byte> t = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(t, v); _b.AddRange(t.ToArray()); return this; }
    public Asm I64(long v) { Span<byte> t = stackalloc byte[8]; BinaryPrimitives.WriteInt64LittleEndian(t, v); _b.AddRange(t.ToArray()); return this; }
    /// <summary>A short jump with its offset to fill in by <see cref="Land"/>; returns where the offset byte is.</summary>
    public int Short(byte op) { _b.Add(op); _b.Add(0); return _b.Count - 1; }
    public void Land(int at)
    {
        var d = _b.Count - (at + 1);
        if (d > 127)
            throw new InvalidOperationException("short jump too far");
        _b[at] = (byte)d;
    }
    public void Jmp(long target)
    {
        var from = _at + _b.Count + 5;
        var d = target - from;
        if (d is < int.MinValue or > int.MaxValue)
            throw new InvalidOperationException("cave too far from the code");
        B(0xE9).I32((int)d);
    }
    public byte[] ToArray() => _b.ToArray();
}
