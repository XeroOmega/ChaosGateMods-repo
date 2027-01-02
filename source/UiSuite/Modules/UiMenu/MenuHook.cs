using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ChaosGate;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("UiMenuTest")]

namespace UiMenu;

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
    int Draw, int[] Calls, int Popup, int Cursor, int Page, int GateFlag, int EntriesPtr, int EntriesLen, int LogoutA, int LogoutB,
    int TopCursor, int Builder, int HeapGet, int HeapFree, int Desc = 0, int DescState = 0, int DescAux = 0)
{
    /// <summary>Popup states the draw function shows another way (not a list of options); the game draws those.</summary>
    public const long PopupOther1 = unchecked((long)0x8000000000000001UL), PopupOther3 = unchecked((long)0x8000000000000003UL);

    public bool Equals(MenuSites? o) => o is not null && Draw == o.Draw && Calls.SequenceEqual(o.Calls) && Popup == o.Popup
        && Cursor == o.Cursor && Page == o.Page && GateFlag == o.GateFlag && EntriesPtr == o.EntriesPtr && EntriesLen == o.EntriesLen
        && LogoutA == o.LogoutA && LogoutB == o.LogoutB && TopCursor == o.TopCursor && Builder == o.Builder && HeapGet == o.HeapGet
        && HeapFree == o.HeapFree && Desc == o.Desc && DescState == o.DescState && DescAux == o.DescAux;
    public override int GetHashCode() => HashCode.Combine(Draw, Popup, Cursor, Page);
}

/// <summary>
/// Finds the game's personal menu (menu.rs: the M menu) and hooks the start of the function that draws it. The hook is
/// a small code cave: it notes the HUD state the menu is drawn from and counts the frames, and, while UI Menu
/// asks it to, skips the game's drawing of the top-level list. It only skips the drawing: the game still owns the menu,
/// its cursor, its pages and its sub-menus. If UI Menu stops asking (unloaded, crashed, or its window not drawn), the
/// game's menu comes back within a few frames.
/// </summary>
internal sealed unsafe class MenuHook : IDisposable
{
    // Slot: [0] hide budget (byte), [8] last HUD state, [0x10] draw count, [0x14] hidden count.
    private const int SlotSize = 0x1000;

    private readonly PluginContext? _ctx;
    private readonly IMemory _mem;
    private readonly byte* _slot;
    private readonly List<CodePatch> _patches = new();
    private Task<MenuSites?>? _find;
    private volatile string? _findError;

    public string Status { get; private set; } = "starting";
    public MenuSites? Found { get; private set; }
    public bool Hooked => _patches.Count > 0 && _patches.All(p => p.Active);

    public MenuHook(PluginContext ctx, bool yields = false) : this(ctx, new GameMemoryAdapter(ctx.Memory))
    {
        _owner = ctx.Manifest.InternalName;
        _yields = yields;
    }

    // ---- Who hooks the menu ---------------------------------------------------------------------------------------
    // UI Suite, the HUD Layout Editor and Virtual Hitboxes all compile this file. Only one may hook the game's menu at a
    // time (a second hook finds the code already changed): the holder is under OwnerKey (name, Environment.TickCount64
    // of its last Poll). They rank UI Suite, then the HUD Layout Editor, then Virtual Hitboxes: one that outranks the
    // holder waits under WantKey, and the holder unhooks for it; it hooks again once nobody holds the menu or a higher
    // one waits for it. The others still read the menu from the shared block while one holds it. A holder that stopped
    // polling (unloaded without Dispose) is gone after StaleMs.
    private const string OwnerKey = "UiMenu.HookOwner", WantKey = "UiMenu.HookWanted";
    private const long StaleMs = 2000, RetryMs = 1000;
    private readonly string _owner = "";
    private readonly bool _yields;
    private long _nextTry;
    private bool _retry = true;

    /// <summary>The plugin holding the game's menu now (its hooks are in), or null.</summary>
    public static string? Holder
    {
        get
        {
            if (AppDomain.CurrentDomain.GetData(OwnerKey) is not object[] { Length: 2 } o || o[0] is not string name
                || o[1] is not long at || Environment.TickCount64 - at > StaleMs)
                return null;
            return name;
        }
    }

    private static string? Wanted => AppDomain.CurrentDomain.GetData(WantKey) as string;

    // ---- The found places, shared ---------------------------------------------------------------------------------
    // Once one plugin hooks the menu, the code another one scans for is changed, so a plugin started (or turned on)
    // after it can't find the places itself. The first to find them leaves them under SitesKey for this client build
    // (ImageKey); the others take them from there.
    private const string SitesKey = "UiMenu.Sites";
    private string _imageKey = "";
    private bool _findFailed;

    private static MenuSites? SharedSites(string key) =>
        key.Length > 0 && AppDomain.CurrentDomain.GetData(SitesKey) is object[] { Length: 2 } o && o[0] as string == key
            && o[1] is int[] a ? SitesFromArray(a) : null;

    internal static MenuSites? SitesFromArray(int[]? a)
    {
        if (a is not { Length: > 9 })
            return null;
        var n = a[1];
        if (n is < 1 or > 4 || a.Length != 2 + n + 15)
            return null;
        var r = a.AsSpan(2 + n);
        return new MenuSites(a[0], a[2..(2 + n)], r[0], r[1], r[2], r[3], r[4], r[5], r[6], r[7], r[8], r[9], r[10], r[11], r[12], r[13], r[14]);
    }

    internal static int[] SitesToArray(MenuSites s) =>
        new[] { s.Draw, s.Calls.Length }.Concat(s.Calls)
            .Concat(new[] { s.Popup, s.Cursor, s.Page, s.GateFlag, s.EntriesPtr, s.EntriesLen, s.LogoutA, s.LogoutB,
                s.TopCursor, s.Builder, s.HeapGet, s.HeapFree, s.Desc, s.DescState, s.DescAux }).ToArray();

    /// <summary>Who wins the game's menu: UI Suite, then the HUD Layout Editor, then the rest.</summary>
    internal static int Rank(string? name) => name switch
    {
        "UiSuite" => 2,
        "HudEditor" => 1,
        _ => 0,
    };

    private bool Outranks(string? other) => other != null && other != _owner && Rank(other) > Rank(_owner);

    internal MenuHook(PluginContext? ctx, IMemory mem)
    {
        _ctx = ctx;
        _mem = mem;
        // The same block across hot reloads, so the cave bytes stay the same and the overlay reuses the caves.
        const string key = "UiMenu.Slot2";
        if (AppDomain.CurrentDomain.GetData(key) is long existing && existing != 0)
            _slot = (byte*)existing;
        else
        {
            _slot = (byte*)NativeMemory.AllocZeroed(SlotSize);
            AppDomain.CurrentDomain.SetData(key, (long)_slot);
        }
        // The block is shared with the other plugin that may hold the menu: leave its values alone then.
        if (Holder == null)
            _slot[0] = 0;
    }

    /// <summary>Frames the game's top-level menu may still be skipped. Set every frame while our menu is drawn.</summary>
    public void HideFor(int frames) => Volatile.Write(ref _slot[0], (byte)Math.Clamp(frames, 0, 255));
    /// <summary>Hide the game's OK / Cancel popup too (with the hide budget). Set every frame UI Menu draws its own.</summary>
    public void HideConfirm(bool on) => Volatile.Write(ref _slot[ConfirmFlag], on ? (byte)1 : (byte)0);
    public nint State => (nint)(*(long*)(_slot + 8));
    /// <summary>The slot's address: the screens' cave sets the help-line flag in it too.</summary>
    public long SlotAddress => (long)_slot;
    public uint Sequence => Volatile.Read(ref *(uint*)(_slot + 0x10));
    public uint HiddenCount => Volatile.Read(ref *(uint*)(_slot + 0x14));

    // ---- Finding --------------------------------------------------------------------------------------------------

    // Each found exactly once in the client's code. The ?? are offsets in the HUD state that may move between builds.
    internal const string SigPopup = "48 8B 81 ?? ?? 00 00 48 B9 03 00 00 00 00 00 00 80 48 39 C8";
    internal const string SigCursor = "48 8D 87 ?? ?? 00 00 31 C9 48 8B 00";
    internal const string SigPage = "0F B7 87 ?? ?? 00 00 66 89 85 ?? ?? ?? ?? 48 8D 8D ?? ?? ?? ?? 48 89 FA E8";
    // Client 0.1.825a_1 (2027-01-01) keeps the HUD state in r12, not rdi: the same reads with a REX + SIB byte (the
    // offset 4 or 5 bytes in, not 3) and a short lea before the builder's call.
    internal const string SigCursorR12 = "49 8D 84 24 ?? ?? 00 00 31 C9 48 8B 00";
    internal const string SigPageR12 = "41 0F B7 84 24 ?? ?? 00 00 66 89 85 ?? ?? ?? ?? 48 8D 4D ?? 4C 89 E2 E8";
    internal const string SigEntries = "0F B6 92 ?? ?? 00 00 44 0F B6 A7 ?? ?? 00 00 4C 8B B7 ?? ?? 00 00 48 8B 87 ?? ?? 00 00 48 8B 8F ?? ?? 00 00 88 55 FF";
    internal const string SigLogout = "80 BF ?? ?? 00 00 00 74 ?? 0F B6 87 ?? ?? 00 00 24 FE 3C 08";
    // The up/down handler: the top-level list keeps one cursor per page, a qword array in the HUD state.
    internal const string SigTopCursor = "0F B7 8E ?? ?? 00 00 48 83 F9 62 0F 87 ?? ?? ?? ?? 4C 8B 84 CE ?? ?? 00 00";
    // The same handler frees the popup's option texts with the process heap (GetProcessHeap, HeapFree import slots).
    internal const string SigHeap = "4C 8B 2D ?? ?? ?? ?? 48 8B 2D ?? ?? ?? ?? 48 89 DF EB";

    /// <summary>The function prologue of the menu's draw function on 825a, checked before hooking its callers.</summary>
    private static readonly byte[] DrawPrologue = { 0x55, 0x41, 0x57, 0x41, 0x56 };  // same bytes as Displaced

    public void Start(MenuSites? cached, string cachedKey)
    {
        if (!_mem.Available)
        {
            Status = "memory access is not available (needs ChaosGate 0.8.33 or later)";
            return;
        }
        var key = ImageKey();
        _imageKey = key;
        var shared = SharedSites(key);
        _find = Task.Run(() =>
        {
            try
            {
                var text = Sections().FirstOrDefault(s => s.Name == ".text");
                if (text.Size == 0)
                    throw new InvalidOperationException("the client's code section was not found");
                var code = ReadSection(text);
                PageFlags = FindPageFlags(code);
                // Another plugin found them first (its hook may be in, so the draw function no longer matches).
                if (shared != null)
                    return shared;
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

    /// <summary>Where the game keeps the three flags its page lists depend on (the list builder, menu.rs): in a party,
    /// a party request waiting, and the shared-inventory flag. Null when the builder looks different; then the Social
    /// and Party pages stay the game's.</summary>
    internal readonly record struct PageFlagSites(int Party, int Request, int Shared);
    public PageFlagSites? PageFlags { get; private set; }

    // movzx edx, byte [rdx+gate]; movzx r12d, byte [rdi+party]; mov r14, [rdi+request]; mov rax, [rdi+list]
    internal const string SigPageFlags = "0F B6 92 ?? ?? ?? ?? 44 0F B6 A7 ?? ?? ?? ?? 4C 8B B7 ?? ?? ?? ?? 48 8B 87";

    internal static PageFlagSites? FindPageFlags(byte[] code)
    {
        var hits = Scan(code, SigPageFlags, 2);
        if (hits.Count != 1)
            return null;
        var h = hits[0];
        int D(int at) => BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(at));
        // Later in the builder: cmp word [rdi+shared], 0 (Social) and cmp byte [rdi+shared], 0 (Party).
        var end = Math.Min(code.Length - 8, h + 0x500);
        int shared = 0;
        for (var i = h; i < end && shared == 0; i++)
            if (code[i] == 0x66 && code[i + 1] == 0x83 && code[i + 2] == 0xBF && code[i + 7] == 0)
                shared = D(i + 3);
        var party = D(h + 11);
        var request = D(h + 18);
        if (shared is <= 0 or > 0x10000 || party is <= 0 or > 0x10000 || request is <= 0 or > 0x10000)
            return null;
        return new PageFlagSites(party, request, shared);
    }

    /// <summary>The entries of a list page the way the game builds them (menu.rs): Social (0x62) Card, Member Address,
    /// Party (in a party or with the shared flag), Party Request (one waiting); Card (9) Send, Edit, Requests; Party (12)
    /// leader: Remove, Disband, Loot Settings, Change Leader; member: Leave, Loot Settings; plus Shared Inventory with
    /// the shared flag; nothing when not in a party.</summary>
    internal static void BuildPage(int page, int party, bool request, bool shared, List<int> into)
    {
        into.Clear();
        switch (page)
        {
            case 0x62:
                into.Add(10);
                into.Add(11);
                if (party != 0)
                    into.Add(12);
                if (request)
                    into.Add(14);
                if (shared && !into.Contains(12))
                    into.Add(12);
                break;
            case 9:
                into.AddRange(new[] { 21, 22, 23 });
                break;
            case 0x0C:
                if (party == 0)
                    break;
                into.AddRange(party == 1 ? new[] { 18, 19, 15, 16 } : new[] { 20, 15 });
                if (shared)
                    into.Add(17);
                break;
        }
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
        // The first form found: (where, offset of the HUD offset in it, offset of the builder's call rel32).
        (int At, int Disp, int Call) OneOf(string name, params (string Sig, int Disp, int Call)[] forms)
        {
            foreach (var f in forms)
                if (Scan(code, f.Sig, 2) is { Count: 1 } h)
                    return (h[0], f.Disp, f.Call);
            throw new InvalidOperationException($"the menu's {name} was not found (or found more than once)");
        }
        var cursorF = OneOf("cursor", (SigCursor, 3, 0), (SigCursorR12, 4, 0));
        var pageF = OneOf("page", (SigPage, 3, 25), (SigPageR12, 5, 24));
        var (cursorAt, pageAt) = (cursorF.At, pageF.At);
        var entriesAt = One("list", SigEntries);
        var logoutAt = One("log-out rule", SigLogout);
        var topAt = One("top-level cursor", SigTopCursor);
        var heapAt = One("heap calls", SigHeap);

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
        var cursor = D(cursorAt, cursorF.Disp);
        var page = D(pageAt, pageF.Disp);
        var gate = D(entriesAt, 3);
        var ptr = D(entriesAt, 25);
        var len = D(entriesAt, 32);
        var logoutA = D(logoutAt, 2);
        var logoutB = D(logoutAt, 12);
        var top = D(topAt, 21);
        // The page read ends in the call that builds the popup's option texts.
        var builder = textRva + pageAt + pageF.Call + 4 + D(pageAt, pageF.Call);
        var heapGet = textRva + heapAt + 7 + D(heapAt, 3);
        var heapFree = textRva + heapAt + 14 + D(heapAt, 10);
        if (top <= 0 || top > 0x10000 || heapGet <= 0 || heapFree <= 0 || builder <= 0)
            throw new InvalidOperationException("the menu's cursor or heap places look wrong");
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
        var (desc, descState, descAux) = FindDescription(code, textRva, calls);
        return new MenuSites(drawRva, calls.ToArray(), popup, cursor, page, gate, ptr, len, logoutA, logoutB, top, builder, heapGet, heapFree,
            desc, descState, descAux);
    }

    // The help line under the menu ("Select an item you are carrying."): the game draws it with the function it calls
    // right after the menu's draw function, at every call site. When an entry has no help text, that function closes
    // the help window (state word = 7, a dword = 0) and returns. That is the one place both values are written.
    internal const string SigDescClose = "66 C7 87 ?? ?? 00 00 07 00 C7 87 ?? ?? 00 00 00 00 00 00";

    /// <summary>The help-line function and its window's state offsets, or zeros when this client differs (the menu
    /// still works then; only the game's help line keeps showing).</summary>
    internal static (int Desc, int State, int Aux) FindDescription(byte[] code, int textRva, List<int> calls)
    {
        var found = -1;
        foreach (var c in calls)
        {
            var o = c - textRva;
            var target = -1;
            for (var k = o + 5; k < o + 0x40 && k + 5 <= code.Length; k++)
            {
                if (code[k] != 0xE8)
                    continue;
                var t = k + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(k + 1));
                if (t > 0 && t + 0x40 < code.Length && code.AsSpan(t, DrawPrologue.Length).SequenceEqual(DrawPrologue)
                    && code[t - 1] is 0xCC or 0xC3 or 0x90)
                {
                    target = t;
                    break;
                }
            }
            if (target < 0 || (found >= 0 && found != target))
                return (0, 0, 0);
            found = target;
        }
        if (found < 0)
            return (0, 0, 0);
        var window = code.AsSpan(found, Math.Min(0x1000, code.Length - found)).ToArray();
        var hits = Scan(window, SigDescClose, 2);
        if (hits.Count != 1)
            return (0, 0, 0);
        var state = BinaryPrimitives.ReadInt32LittleEndian(window.AsSpan(hits[0] + 3));
        var aux = BinaryPrimitives.ReadInt32LittleEndian(window.AsSpan(hits[0] + 11));
        if (state is <= 0 or > 0x10000 || aux is <= 0 or > 0x10000)
            return (0, 0, 0);
        return (textRva + found, state, aux);
    }

    /// <summary>
    /// The cave at the start of the help-line function. While the menu's or a screen's cave skipped the game's drawing
    /// (the flag at slot+2, a count of help-line calls that runs out by itself), it closes the help window the way the game does when an entry has no help text, and
    /// returns. Otherwise it runs the moved instructions and carries on into the function.
    /// </summary>
    internal static byte[] BuildDescCave(long at, long slot, long desc, MenuSites s)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0x80, 0x7B, 0x02, 0x00);               // cmp byte [r11+2], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0x41, 0xFE, 0x4B, 0x02);                     // dec byte [r11+2]          (runs out by itself)
        a.B(0x66, 0xC7, 0x81).I32(s.DescState).B(0x07, 0x00);   // mov word [rcx+state], 7
        a.B(0xC7, 0x81).I32(s.DescAux).I32(0);           // mov dword [rcx+aux], 0
        a.B(0xC3);                                       // ret
        a.Mark(run);
        a.B(Displaced);
        a.Jmp(desc + Displaced.Length);
        return a.ToArray();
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

    /// <summary>The draw function's first three instructions (push rbp; push r15; push r14), moved into the cave.</summary>
    internal static readonly byte[] Displaced = { 0x55, 0x41, 0x57, 0x41, 0x56 };

    // Slot layout (SlotSize bytes): [0] hide budget, [2] help-line flag, [3] hide the other popups too (ConfirmFlag),
    // [8] HUD state, [0x10] draw count, [0x14] hidden count,
    // [0x18] option copy start count, [0x1C] option copy end count, [0x20] options copied, [0x24] options in all,
    // [0x40 + i*0x40] option i: length (u32) and up to 60 bytes of text.
    /// <summary>Pages whose list UI Menu draws like the top level: Social (0x62), Card (9) and Party (12).</summary>
    internal static readonly byte[] ListPages = { 0x62, 0x09, 0x0C };
    /// <summary>In the screen slot: [4] its text hook is ready (set by ScreenHook); [0x3C] frames the menu cave
    /// captured.</summary>
    internal const int CapReady = 4, CapPages = 0x3C;
    /// <summary>In the menu slot: the popups the game draws another way (PopupOther1/3: Gate Out's and Log Out's OK /
    /// Cancel) are hidden too while this is set and the hide budget lasts.</summary>
    internal const byte ConfirmFlag = 3;
    public const int CaveSize = 1024;
    internal const int OptStart = 0x18, OptEnd = 0x1C, OptCount = 0x20, OptTotal = 0x24, OptBase = 0x40, OptSize = 0x40, OptText = 60, OptMax = 48;

    /// <summary>
    /// The cave at the start of the draw function. ChaosGate only patches inside one aligned 8-byte block, which the
    /// 5-byte calls to the function can cross, so the hook sits on the function's own first five bytes (functions
    /// start 16-byte aligned). While UI Menu asks it to hide the menu, it returns at once (the callers don't use the
    /// result). For a popup (a sub-menu), it first has the game build the popup's option texts, the same call the draw
    /// function makes every frame, copies them for UI Menu, and frees them the way the game does. Otherwise it runs the
    /// moved instructions and carries on into the function, so the game sees its normal call.
    /// </summary>
    internal static byte[] BuildCave(long at, long slot, long draw, MenuSites s, long builder, long heapGet, long heapFree, long capSlot = 0)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        var capture = a.NewLabel();
        var callRun = a.NewLabel();
        var hide = a.NewLabel();
        var popup = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x49, 0x89, 0x4B, 0x08);                     // mov [r11+8], rcx          (the HUD state)
        a.B(0x41, 0xFF, 0x43, 0x10);                     // inc dword [r11+0x10]      (draw count)
        a.B(0x41, 0x80, 0x3B, 0x00);                     // cmp byte [r11], 0
        a.Jcc(0x84, run);                                // je run                    (not hiding)
        a.B(0x0F, 0xB7, 0x81).I32(s.Page);               // movzx eax, word [rcx+page]
        a.B(0x66, 0x83, 0xF8, 0x0A);                     // cmp ax, 10
        a.Jcc(0x84, capSlot != 0 ? capture : run);       // je capture                (Member Address)
        if (capSlot != 0)
        {
            var notCard = a.NewLabel();
            a.B(0x66, 0x83, 0xF8, 0x09);                 // cmp ax, 9
            a.Jcc(0x85, notCard);                        // jne notCard
            a.B(0x48, 0x83, 0xB9).I32(s.Popup).B(0xFF);  // cmp qword [rcx+popup], -1
            a.Jcc(0x85, capture);                        // jne capture               (the Card's sub-screens)
            a.Mark(notCard);
        }
        foreach (var p in ListPages)
        {
            var next = a.NewLabel();
            a.B(0x66, 0x83, 0xF8, p);                    // cmp ax, p
            a.Jcc(0x85, next);                           // jne next
            a.B(0x48, 0x83, 0xB9).I32(s.Popup).B(0xFF);  // cmp qword [rcx+popup], -1
            a.Jcc(0x84, hide);                           // je hide                   (the page's list: UI Menu's)
            a.Jcc(0x85, run);                            // jne run                   (its popups: the game's)
            a.Mark(next);
        }
        a.B(0x48, 0x8B, 0x81).I32(s.Popup);              // mov rax, [rcx+popup]
        a.B(0x48, 0x83, 0xF8, 0xFF);                     // cmp rax, -1
        a.Jcc(0x84, hide);                               // je hide                   (the top-level list)
        var other = a.NewLabel();
        a.B(0x49, 0xBA).I64(MenuSites.PopupOther1);      // mov r10, 0x8000000000000001
        a.B(0x4C, 0x39, 0xD0);                           // cmp rax, r10
        a.Jcc(0x84, other);
        a.B(0x49, 0xBA).I64(MenuSites.PopupOther3);      // mov r10, 0x8000000000000003
        a.B(0x4C, 0x39, 0xD0);                           // cmp rax, r10
        var list = a.NewLabel();
        a.Jcc(0x85, list);                               // jne list
        // The popups the game draws another way (Gate Out's OK / Cancel): hidden only while UI Menu draws them
        // (slot+3), else the game's.
        a.Mark(other);
        a.B(0x41, 0x80, 0x7B, ConfirmFlag, 0x00);        // cmp byte [r11+3], 0
        a.Jcc(0x84, run);                                // je run
        a.Jcc(0x85, hide);                               // jne hide
        a.Mark(list);

        // A popup with a list of options: build them, copy them, free them.
        a.B(0x53, 0x56, 0x57, 0x55);                     // push rbx; push rsi; push rdi; push rbp
        a.B(0x48, 0x83, 0xEC, 0x48);                     // sub rsp, 0x48             (16-aligned, shadow space, out at +0x30)
        a.B(0x48, 0x89, 0xCA);                           // mov rdx, rcx              (HUD state)
        a.B(0x48, 0x8D, 0x4C, 0x24, 0x30);               // lea rcx, [rsp+0x30]       (out: Vec<String>)
        a.B(0x48, 0xB8).I64(builder);                    // mov rax, builder
        a.B(0xFF, 0xD0);                                 // call rax
        a.B(0x48, 0xBB).I64(slot);                       // mov rbx, slot
        a.B(0xFF, 0x43, OptStart);                       // inc dword [rbx+start]
        a.B(0x48, 0x8B, 0x74, 0x24, 0x38);               // mov rsi, [rsp+0x38]       (strings)
        a.B(0x48, 0x8B, 0x7C, 0x24, 0x40);               // mov rdi, [rsp+0x40]       (count)
        a.B(0x89, 0x7B, OptTotal);                       // mov [rbx+total], edi
        a.B(0x45, 0x31, 0xC0);                           // xor r8d, r8d              (i)
        var loopA = a.Here();
        var doneA = a.NewLabel();
        a.B(0x49, 0x39, 0xF8);                           // cmp r8, rdi
        a.Jcc(0x83, doneA);                              // jae doneA
        a.B(0x49, 0x83, 0xF8, OptMax);                   // cmp r8, OptMax
        a.Jcc(0x83, doneA);
        a.B(0x4F, 0x8D, 0x0C, 0x40);                     // lea r9, [r8+r8*2]
        a.B(0x4E, 0x8B, 0x54, 0xCE, 0x08);               // mov r10, [rsi+r9*8+8]     (text)
        a.B(0x4E, 0x8B, 0x5C, 0xCE, 0x10);               // mov r11, [rsi+r9*8+0x10]  (length)
        a.B(0x49, 0x83, 0xFB, OptText);                  // cmp r11, OptText
        var fits = a.NewLabel();
        a.Jcc(0x86, fits);                               // jbe fits
        a.B(0x41, 0xBB).I32(OptText);                    // mov r11d, OptText
        a.Mark(fits);
        a.B(0x4C, 0x89, 0xC0);                           // mov rax, r8
        a.B(0x48, 0xC1, 0xE0, 0x06);                     // shl rax, 6                (i * OptSize)
        a.B(0x48, 0x01, 0xD8);                           // add rax, rbx
        a.B(0x44, 0x89, 0x58, OptBase);                  // mov [rax+base], r11d
        a.B(0x31, 0xD2);                                 // xor edx, edx
        var loopB = a.Here();
        var doneB = a.NewLabel();
        a.B(0x4C, 0x39, 0xDA);                           // cmp rdx, r11
        a.Jcc(0x83, doneB);                              // jae doneB
        a.B(0x41, 0x8A, 0x0C, 0x12);                     // mov cl, [r10+rdx]
        a.B(0x88, 0x4C, 0x10, OptBase + 4);              // mov [rax+rdx+base+4], cl
        a.B(0x48, 0xFF, 0xC2);                           // inc rdx
        a.JmpTo(loopB);
        a.Mark(doneB);
        a.B(0x49, 0xFF, 0xC0);                           // inc r8
        a.JmpTo(loopA);
        a.Mark(doneA);
        a.B(0x44, 0x89, 0x43, OptCount);                 // mov [rbx+count], r8d
        a.B(0x8B, 0x43, OptStart);                       // mov eax, [rbx+start]
        a.B(0x89, 0x43, OptEnd);                         // mov [rbx+end], eax
        // Free each text, then the list, as the game's own drop does.
        a.B(0x31, 0xED);                                 // xor ebp, ebp
        var loopF = a.Here();
        var doneF = a.NewLabel();
        var nextF = a.NewLabel();
        a.B(0x48, 0x39, 0xFD);                           // cmp rbp, rdi
        a.Jcc(0x83, doneF);                              // jae doneF
        a.B(0x48, 0x8D, 0x44, 0x6D, 0x00);               // lea rax, [rbp+rbp*2]
        a.B(0x48, 0x83, 0x3C, 0xC6, 0x00);               // cmp qword [rsi+rax*8], 0  (capacity)
        a.Jcc(0x84, nextF);
        a.B(0x48, 0xB8).I64(heapGet);                    // mov rax, &GetProcessHeap
        a.B(0xFF, 0x10);                                 // call [rax]
        a.B(0x48, 0x89, 0xC1);                           // mov rcx, rax
        a.B(0x31, 0xD2);                                 // xor edx, edx
        a.B(0x48, 0x8D, 0x44, 0x6D, 0x00);               // lea rax, [rbp+rbp*2]
        a.B(0x4C, 0x8B, 0x44, 0xC6, 0x08);               // mov r8, [rsi+rax*8+8]
        a.B(0x48, 0xB8).I64(heapFree);                   // mov rax, &HeapFree
        a.B(0xFF, 0x10);                                 // call [rax]
        a.Mark(nextF);
        a.B(0x48, 0xFF, 0xC5);                           // inc rbp
        a.JmpTo(loopF);
        a.Mark(doneF);
        var noVec = a.NewLabel();
        a.B(0x48, 0x83, 0x7C, 0x24, 0x30, 0x00);         // cmp qword [rsp+0x30], 0   (list capacity)
        a.Jcc(0x84, noVec);
        a.B(0x48, 0xB8).I64(heapGet);                    // mov rax, &GetProcessHeap
        a.B(0xFF, 0x10);                                 // call [rax]
        a.B(0x48, 0x89, 0xC1);                           // mov rcx, rax
        a.B(0x31, 0xD2);                                 // xor edx, edx
        a.B(0x49, 0x89, 0xF0);                           // mov r8, rsi
        a.B(0x48, 0xB8).I64(heapFree);                   // mov rax, &HeapFree
        a.B(0xFF, 0x10);                                 // call [rax]
        a.Mark(noVec);
        a.B(0x48, 0x83, 0xC4, 0x48);                     // add rsp, 0x48
        a.B(0x5D, 0x5F, 0x5E, 0x5B);                     // pop rbp; pop rdi; pop rsi; pop rbx
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot

        if (capSlot != 0)
        {
            // Member Address and the Card's sub-screens: the game draws them with its alpha at 0 while the screen
            // slot's text capture is on (the text cave copies its texts and skips drawing them); UI Menu draws them.
            a.Mark(capture);
            a.B(0x49, 0xBA).I64(capSlot);                // mov r10, capture slot
            a.B(0x41, 0x80, 0x7A, CapReady, 0x00);       // cmp byte [r10+ready], 0
            a.Jcc(0x84, run);                            // je run                    (no text hook: the game's)
            a.B(0x41, 0xFF, 0x42, ScreenHook.CapStart);  // inc dword [r10+capstart]
            a.B(0x41, 0xC7, 0x42, ScreenHook.CapCount).I32(0);   // mov dword [r10+count], 0
            a.B(0x41, 0xC6, 0x42, ScreenHook.CapFlag, 0x01);     // mov byte [r10+2], 1       (capture on)
            a.B(0x48, 0x83, 0xEC, 0x38);                 // sub rsp, 0x38             (16-aligned for the call)
            a.B(0x48, 0x8B, 0x44, 0x24, 0x60);           // mov rax, [rsp+0x60]       (5th argument)
            a.B(0x48, 0x89, 0x44, 0x24, 0x20);           // mov [rsp+0x20], rax
            a.B(0x45, 0x31, 0xC9);                       // xor r9d, r9d              (alpha 0: drawn invisible)
            a.B(0xE8); a.Rel32(callRun);                 // call callRun              (the game's function, returns here)
            a.B(0x48, 0x83, 0xC4, 0x38);                 // add rsp, 0x38
            a.B(0x49, 0xBA).I64(capSlot);                // mov r10, capture slot
            a.B(0x41, 0xC6, 0x42, ScreenHook.CapFlag, 0x00);     // mov byte [r10+2], 0       (capture off)
            a.B(0x41, 0x8B, 0x42, ScreenHook.CapStart);  // mov eax, [r10+capstart]
            a.B(0x41, 0x89, 0x42, ScreenHook.CapEnd);    // mov [r10+capend], eax
            a.B(0x41, 0xFF, 0x42, CapPages);             // inc dword [r10+pages]     (frames captured here)
            a.B(0x49, 0xBB).I64(slot);                   // mov r11, slot
        }
        a.Mark(hide);
        a.B(0x41, 0xC6, 0x43, 0x02, 0x02);               // mov byte [r11+2], 2     (help line: hide it for 2 calls)
        a.B(0x41, 0xFE, 0x0B);                           // dec byte [r11]
        a.B(0x41, 0xFF, 0x43, 0x14);                     // inc dword [r11+0x14]      (hidden count)
        a.B(0xC3);                                       // ret                       (not drawn this frame)
        a.Mark(run);
        a.B(0x41, 0xC6, 0x43, 0x02, 0x00);               // mov byte [r11+2], 0     (the game draws its help line)
        a.Mark(callRun);
        a.B(Displaced);                                  // push rbp; push r15; push r14
        a.Jmp(draw + Displaced.Length);                  // on into the function
        return a.ToArray();
    }

    /// <summary>The screen slot (its text capture), shared through the AppDomain; 0 before ScreenHook made it.</summary>
    private static long CaptureSlot() => AppDomain.CurrentDomain.GetData("UiMenu.Slot4") is long l ? l : 0;

    private void Hook(MenuSites s)
    {
        if (_ctx == null)
            return;
        var slot = (long)_slot;
        var drawAt = _mem.ImageBase + s.Draw;
        var draw = (long)drawAt;
        if ((draw & 7) > 8 - Displaced.Length)
        {
            Status = "the menu's draw function isn't aligned the way ChaosGate can patch; nothing was changed";
            return;
        }
        // Check the draw function still begins the way we expect before sending anything there.
        var head = new byte[Displaced.Length];
        if (_mem.ReadBytes(drawAt, head) != head.Length || !head.AsSpan().SequenceEqual(Displaced))
        {
            // Tried again a moment later: another plugin may be letting go of it.
            _retry = true;
            Status = "the menu's draw function is already changed (another plugin may hook it); nothing was changed";
            return;
        }
        var img = (long)_mem.ImageBase;
        var cave = _ctx.Memory.WriteCodeCave("menudraw7", CaveSize, at => BuildCave(at, slot, draw, s, img + s.Builder, img + s.HeapGet, img + s.HeapFree, CaptureSlot()));
        if (cave == 0)
        {
            Status = "ChaosGate refused the code cave (see the overlay log)";
            return;
        }
        var p = _ctx.Memory.PatchCode(drawAt, head, Jump(drawAt, cave));
        if (p == null)
        {
            Status = $"ChaosGate refused the hook at +0x{s.Draw:X} (see the overlay log)";
            return;
        }
        _patches.Add(p);
        HookDescription(s);
        Status = "ready";
        _ctx.Log.Info($"personal menu at +0x{s.Draw:X} ({s.Calls.Length} callers), hooked at its start; popup +0x{s.Popup:X}, cursor +0x{s.Cursor:X}, page +0x{s.Page:X}, list +0x{s.EntriesPtr:X}");
    }

    /// <summary>Hooks the help line too, when it was found; the menu works without it.</summary>
    private void HookDescription(MenuSites s)
    {
        if (_ctx == null || s.Desc == 0)
        {
            DescriptionStatus = "the game's help line was not found in this client; it keeps showing";
            return;
        }
        var at = _mem.ImageBase + s.Desc;
        var head = new byte[Displaced.Length];
        if (((long)at & 7) > 8 - Displaced.Length || _mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(Displaced))
        {
            DescriptionStatus = "the game's help line can't be hooked here; it keeps showing";
            return;
        }
        var slot = (long)_slot;
        var cave = _ctx.Memory.WriteCodeCave("menudesc2", 128, c => BuildDescCave(c, slot, (long)at, s));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, Jump(at, cave));
        if (p == null)
        {
            DescriptionStatus = "ChaosGate refused the help line hook; it keeps showing";
            return;
        }
        _patches.Add(p);
        DescriptionStatus = "hidden while Windows Basic draws the menu (hover an entry for its help)";
    }

    public string DescriptionStatus { get; private set; } = "";

    private void Unhook()
    {
        if (_patches.Count == 0)
            return;
        HideFor(0);
        HideConfirm(false);
        foreach (var p in _patches)
            p.Dispose();
        _patches.Clear();
        _retry = true;
        if (Holder == _owner)
            AppDomain.CurrentDomain.SetData(OwnerKey, null);
    }

    /// <summary>A 5-byte near call at <paramref name="from"/> to <paramref name="to"/>.</summary>
    internal static byte[] Call(nint from, nint to)
    {
        var c = Jump(from, to);
        c[0] = 0xE8;
        return c;
    }

    internal static byte[] Jump(nint from, nint to)
    {
        var j = new byte[5];
        j[0] = 0xE9;
        BinaryPrimitives.WriteInt32LittleEndian(j.AsSpan(1), (int)((long)to - ((long)from + 5)));
        return j;
    }

    public void Dispose()
    {
        Unhook();
        if (Wanted == _owner)
            AppDomain.CurrentDomain.SetData(WantKey, null);
    }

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
                AppDomain.CurrentDomain.SetData(SitesKey, new object[] { _imageKey, SitesToArray(s) });
            }
            else
            {
                _findFailed = true;
                Status = "not supported on this client: " + (_findError ?? "unknown");
            }
        }
        // The scan failed while another plugin's hook was in (the code it looks for is changed): take the places that
        // plugin found.
        if (Found == null && _findFailed && _find == null && SharedSites(_imageKey) is { } late)
        {
            Found = late;
            _findFailed = false;
            Status = "found (from the plugin that hooked it first)";
        }
        if (Found is not { } found || _ctx == null)
            return;
        var now = Environment.TickCount64;
        var want = Wanted;
        if (Hooked)
        {
            if (_yields && Outranks(want))
            {
                Unhook();
                Status = $"{want} reads the game's menu now";
                return;
            }
            AppDomain.CurrentDomain.SetData(OwnerKey, new object[] { _owner, now });
            return;
        }
        var holder = Holder;
        if (holder == _owner)
            holder = null;   // our own claim from before a hot reload
        if (_yields && Outranks(want) && Holder != want)
        {
            // The plugin that waited is gone without taking the menu: stop waiting for it.
            if (holder == null && AppDomain.CurrentDomain.GetData(WantKey + ".At") is long at && now - at > StaleMs)
                AppDomain.CurrentDomain.SetData(WantKey, null);
            Status = $"{want} reads the game's menu";
            return;
        }
        if (holder != null)
        {
            if (Rank(_owner) > Rank(holder))
            {
                AppDomain.CurrentDomain.SetData(WantKey, _owner);
                AppDomain.CurrentDomain.SetData(WantKey + ".At", now);
            }
            Status = $"waiting for {holder} to let go of the game's menu";
            return;
        }
        if (!_retry || now < _nextTry)
            return;
        _nextTry = now + RetryMs;
        _retry = false;
        Hook(found);
        if (!Hooked)
            return;
        AppDomain.CurrentDomain.SetData(OwnerKey, new object[] { _owner, now });
        if (want == _owner)
            AppDomain.CurrentDomain.SetData(WantKey, null);
    }

    // ---- Reading the menu -----------------------------------------------------------------------------------------

    public sealed class MenuState
    {
        public long Popup;
        public int Page;
        /// <summary>The top-level list's cursor (one per page).</summary>
        public int Cursor;
        /// <summary>The popup's cursor.</summary>
        public int PopupCursor;
        public bool GateFlag;
        public bool LogoutHidden;
        public readonly List<int> Entries = new();
        /// <summary>The popup's options, as the game wrote them this frame (empty when no popup is up).</summary>
        public readonly List<string> Options = new();
        public int OptionsInAll;
        public bool SpecialPage => Page is 9 or 10 or 12 or 0x62;
        /// <summary>Member Address, or a Card sub-screen (Send, Edit, Requests): drawn from the game's captured texts.</summary>
        public bool CapturePage => Page == 10 || (Page == 9 && Popup != -1);
        /// <summary>Social, Card or Party: a list UI Menu draws like the top level (with no popup).</summary>
        public bool ListPage => Page is 9 or 12 or 0x62;
        /// <summary>The top-level list, or a list page's, with no popup: drawn by UI Menu.</summary>
        public bool TopLevel => Popup == -1 && (!SpecialPage || ListPage);
        /// <summary>A popup the game draws another way, not a list (Gate Out's and Log Out's OK / Cancel).</summary>
        public bool OtherPopup => (Popup == MenuSites.PopupOther1 || Popup == MenuSites.PopupOther3) && !SpecialPage;
        /// <summary>A popup (sub-menu) with a list of options: drawn by UI Menu.</summary>
        public bool PopupList => Popup != -1 && Popup != MenuSites.PopupOther1 && Popup != MenuSites.PopupOther3 && !SpecialPage;
    }

    private uint _lastOptSeq;
    private readonly List<string> _options = new();
    private int _optionsInAll;

    /// <summary>Copies the popup's options from the slot when the cave wrote a new set.</summary>
    private void ReadOptions()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var start = Volatile.Read(ref *(uint*)(_slot + OptStart));
            var end = Volatile.Read(ref *(uint*)(_slot + OptEnd));
            if (start != end)
                continue;
            if (start == _lastOptSeq)
                return;
            var n = (int)Math.Min(*(uint*)(_slot + OptCount), (uint)OptMax);
            var all = (int)*(uint*)(_slot + OptTotal);
            var list = new List<string>(n);
            for (var i = 0; i < n; i++)
            {
                var r = _slot + OptBase + i * OptSize;
                var len = (int)Math.Min(*(uint*)r, (uint)OptText);
                list.Add(System.Text.Encoding.UTF8.GetString(new ReadOnlySpan<byte>(r + 4, len)));
            }
            if (Volatile.Read(ref *(uint*)(_slot + OptEnd)) != end)
                continue;
            _lastOptSeq = start;
            _options.Clear();
            _options.AddRange(list);
            _optionsInAll = all;
            return;
        }
    }

    /// <summary>Reads the menu's state and works out its top-level list the same way the game does.</summary>
    public bool Read(MenuState st)
    {
        var s = Found;
        var h = State;
        st.Entries.Clear();
        st.Options.Clear();
        if (s == null || h == 0)
            return false;
        Span<byte> q = stackalloc byte[8];
        if (_mem.ReadBytes(h + s.Popup, q) != 8)
            return false;
        st.Popup = BinaryPrimitives.ReadInt64LittleEndian(q);
        if (_mem.ReadBytes(h + s.Page, q[..2]) != 2)
            return false;
        st.Page = BinaryPrimitives.ReadUInt16LittleEndian(q);
        if (_mem.ReadBytes(h + s.Cursor, q[..4]) != 4)
            return false;
        st.PopupCursor = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(q), 100000u);
        st.Cursor = -1;
        if (st.Page <= 0x62 && _mem.ReadBytes(h + s.TopCursor + st.Page * 8, q[..4]) == 4)
            st.Cursor = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(q), 100000u);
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
        if (st.ListPage)
        {
            if (PageFlags is not { } pf)
                return true;   // no list: the game draws the page
            if (_mem.ReadBytes(h + pf.Party, q[..1]) != 1)
                return false;
            int party = q[0];
            if (_mem.ReadBytes(h + pf.Request, q) != 8)
                return false;
            var request = BinaryPrimitives.ReadInt64LittleEndian(q) != 0;
            if (_mem.ReadBytes(h + pf.Shared, q[..2]) != 2)
                return false;
            // Social tests the word, Party the low byte.
            var shared = st.Page == 0x62 ? (q[0] | q[1]) != 0 : q[0] != 0;
            BuildPage(st.Page, party, request, shared, st.Entries);
        }
        else
            BuildList(raw, st.GateFlag, st.LogoutHidden, st.Entries);
        if (st.Cursor >= st.Entries.Count)
            st.Cursor = st.Entries.Count - 1;
        if (st.PopupList)
        {
            ReadOptions();
            st.Options.AddRange(_options);
            st.OptionsInAll = _optionsInAll;
        }
        return true;
    }

    /// <summary>Count of option sets the cave has copied; changes every frame a popup is drawn by UI Menu.</summary>
    public uint OptionSequence => Volatile.Read(ref *(uint*)(_slot + OptEnd));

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

    /// <summary>Moves the top-level list's cursor (a display value the arrow keys also change); nothing else.</summary>
    public bool SetTopCursor(int page, int from, int to)
    {
        var s = Found;
        var h = State;
        if (s == null || h == 0 || from < 0 || to < 0 || page is < 0 or > 0x62)
            return false;
        return _mem.CompareExchange(h + s.TopCursor + page * 8, (uint)to, (uint)from, out _);
    }

    /// <summary>Moves the popup's cursor, the same way.</summary>
    public bool SetPopupCursor(int from, int to)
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

    /// <summary>The game's help line for an entry (the same texts as personal_menu.rs), or null when it has none.</summary>
    public static string? Description(int id, bool gate) => id switch
    {
        1 => "Manage your Card, Member Addresses and party.",
        2 => "Select a skill currently available.",
        3 => "Select an item you are carrying.",
        4 => "Select a key item you are carrying.",
        5 => "Discard an item you are carrying.",
        6 => "View your character's status.",
        7 => "Change your character's equipment.",
        8 => "Set shortcut commands.",
        9 => "View Area Information",
        10 => "Give your Card to another player or edit it.",
        11 => "View or edit your Member Addresses.",
        12 => "Invite online Member Addresses or manage your party.",
        21 => "Give your Card to another player.",
        22 => "Edit your Card.",
        23 => "Review pending Card requests.",
        26 => gate ? "Return to Town." : "Return to the Fragment top page.",
        _ => null,
    };

    // ---- The exe's sections ---------------------------------------------------------------------------------------

    internal readonly record struct Section(string Name, int Rva, int Size);

    internal List<Section> Sections() => Sections(_mem);
    internal byte[] ReadSection(Section s) => ReadSection(_mem, s);

    internal static List<Section> Sections(IMemory _mem)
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

    internal static byte[] ReadSection(IMemory _mem, Section s)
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
    // Labels for near (rel32) jumps, filled in by ToArray.
    private readonly List<int> _labels = new();
    private readonly List<(int At, int Label)> _fixups = new();
    public int NewLabel() { _labels.Add(-1); return _labels.Count - 1; }
    public void Mark(int label) => _labels[label] = _b.Count;
    public int Here() { var l = NewLabel(); Mark(l); return l; }
    /// <summary>jcc rel32 (op is the second byte: 0x84 je, 0x85 jne, 0x83 jae, 0x86 jbe).</summary>
    public void Jcc(byte op, int label) { B(0x0F, op); _fixups.Add((_b.Count, label)); I32(0); }
    public void JmpTo(int label) { B(0xE9); _fixups.Add((_b.Count, label)); I32(0); }
    /// <summary>A rel32 to a label (after a call or jump opcode written with B).</summary>
    public void Rel32(int label) { _fixups.Add((_b.Count, label)); I32(0); }
    public byte[] ToArray()
    {
        var r = _b.ToArray();
        foreach (var (at, label) in _fixups)
        {
            var target = _labels[label];
            if (target < 0)
                throw new InvalidOperationException("unplaced label");
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(at), target - (at + 4));
        }
        return r;
    }
}
