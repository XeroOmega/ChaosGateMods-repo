using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using ChaosGate;

namespace ChatboxReplacer;

/// <summary>One line of the game's chat log, as the client keeps it.</summary>
internal sealed record ChatMessage(string Name, string Text, byte Channel, byte Kind, bool HasTime, byte Hour, byte Minute, byte Second)
{
    /// <summary>System lines (rewards, notices) are drawn by the game without a name.</summary>
    public bool IsSystem => Kind == GameChat.SystemKind;
}

/// <summary>
/// Finds the client's chat log, hides the game's own chat window and reads its messages.
///
/// The client (refragmented-fieldui, UI\chat_log.rs) draws the chat log in one function whose first argument is the
/// chat UI state. That function is the only one referencing the panic text "bounded chat history has room for text",
/// so it is found by that string in any client build. A 5-byte jump at its entry goes to a small code cave that stores
/// the state pointer for us and, while hiding is on, returns at once, so the game's chat window is not drawn.
/// The state holds the messages in a VecDeque of 72-byte entries:
///   0x00 String name (cap, ptr, len)   0x18 String text (cap, ptr, len)
///   0x30 bool has time, 0x31..0x33 hour, minute, second   0x35 channel   0x46 kind (4 = system, drawn without a name)
/// The deque's offset inside the state differs between client builds, so it is found by shape at run time.
/// Nothing here writes to game data: only the entry jump (restored on unload) and our own memory.
/// </summary>
/// <summary>The memory reads the chat reader needs (an interface so it can be tested against a saved client exe).</summary>
internal interface IMemory
{
    nint ImageBase { get; }
    bool Available { get; }
    int ReadBytes(nint addr, Span<byte> dest);
    bool Probe(nint addr, int len);
}

internal sealed class GameMemoryAdapter : IMemory
{
    private readonly GameMemory _m;
    public GameMemoryAdapter(GameMemory m) => _m = m;
    public nint ImageBase => _m.ImageBase;
    public bool Available => _m.Available;
    public int ReadBytes(nint addr, Span<byte> dest) => _m.ReadBytes(addr, dest);
    public bool Probe(nint addr, int len) => _m.Probe(addr, len);
}

internal sealed unsafe class GameChat : IDisposable
{
    public const int EntrySize = 72;
    public const byte SystemKind = 4;
    private const string AnchorText = "bounded chat history has room for text";
    private const string SecondText = "bounded chat tab has room for text";
    private const int StateScan = 0x6000;
    private const int MaxMessages = 4096;

    private readonly ModuleContext _ctx;
    private readonly IMemory _mem;
    private IMemory Mem => _mem;

    // Our own memory the cave writes to: [0] state pointer, [8] hide flag, [16] call counter.
    private readonly long* _slot;
    private CodePatch? _patch;
    private nint _cave;

    public string Status { get; private set; } = "starting";
    public bool Hooked => _patch is { Active: true };
    public nint FunctionAddress { get; private set; }
    public nint State { get; private set; }
    public int DequeOffset { get; private set; } = -1;
    public int InputOffset { get; private set; } = -1;

    /// <summary>True while the game is calling its chat draw (in town or a field); false on the title and login screens.</summary>
    public bool Active { get; private set; }

    public IReadOnlyList<ChatMessage> Messages => _messages;
    /// <summary>Messages added since the previous <see cref="Poll"/> that changed the list.</summary>
    public int Added { get; private set; }
    public int Version { get; private set; }

    private List<ChatMessage> _messages = new();
    private long _lastCounter = -1;
    private double _lastCall = -100, _nextScan;
    // For the log: whether the game ever ran its chat log draw since the hook went in, and quiet stretches reported.
    private bool _callSeen;
    private double _hookedAt = -1, _nextQuietLog;
    private int _quietLogs;
    private byte[] _lastHeader = Array.Empty<byte>(), _lastTail = Array.Empty<byte>();
    private Task? _find;

    public GameChat(ModuleContext ctx) : this(ctx, new GameMemoryAdapter(ctx.Memory)) { }

    internal GameChat(ModuleContext ctx, IMemory mem)
    {
        _ctx = ctx;
        _mem = mem;
        // The same block across hot reloads, so the cave bytes stay the same and the overlay can reuse the cave.
        const string key = "UiSuite.Chat.Slot";
        if (AppDomain.CurrentDomain.GetData(key) is long existing && existing != 0)
            _slot = (long*)existing;
        else
        {
            _slot = (long*)NativeMemory.AllocZeroed(64);
            AppDomain.CurrentDomain.SetData(key, (long)_slot);
        }
        _slot[0] = 0;
        _slot[2] = 0;
    }

    internal long SlotAddress => (long)_slot;

    public bool HideGameChat
    {
        get => ((byte*)_slot)[8] != 0;
        set => ((byte*)_slot)[8] = value ? (byte)1 : (byte)0;
    }

    /// <summary>Starts finding the chat function off the render thread; the hook goes in on a later <see cref="Poll"/>.</summary>
    public void Start(int? cachedRva, string? cachedKey)
    {
        if (!Mem.Available)
        {
            Status = "memory access is not available (needs ChaosGate 0.8.33 or later)";
            return;
        }
        var key = ImageKey();
        _find = Task.Run(() =>
        {
            try
            {
                if (cachedRva is int rva && cachedKey == key && LooksLikeEntry(Mem.ImageBase + rva))
                    _found = Mem.ImageBase + rva;
                else
                    _found = FindFunction();
            }
            catch (Exception ex)
            {
                _findError = ex.Message;
            }
        });
    }

    private volatile string? _findError;
    private nint _found;

    public string ImageKey()
    {
        Span<byte> dos = stackalloc byte[0x40];
        if (Mem.ReadBytes(Mem.ImageBase, dos) != dos.Length)
            return "";
        var nt = Mem.ImageBase + BinaryPrimitives.ReadInt32LittleEndian(dos[0x3c..]);
        Span<byte> fh = stackalloc byte[0x18 + 0x40];
        if (Mem.ReadBytes(nt, fh) != fh.Length)
            return "";
        var stamp = BinaryPrimitives.ReadUInt32LittleEndian(fh[8..]);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(fh[(0x18 + 0x38)..]);
        return $"{_ctx?.Game.ClientVersion}|{stamp:X8}|{size:X8}";
    }

    /// <summary>Caller saves these so the next start skips the search.</summary>
    public (int Rva, string Key)? FoundFunction => FunctionAddress != 0 ? ((int)(FunctionAddress - Mem.ImageBase), ImageKey()) : null;

    // ---- Finding the function -----------------------------------------------------------------------------------

    private readonly record struct Section(string Name, int Rva, int Size);

    private List<Section> Sections()
    {
        var b = Mem.ImageBase;
        Span<byte> dos = stackalloc byte[0x40];
        Mem.ReadBytes(b, dos);
        var nt = b + BinaryPrimitives.ReadInt32LittleEndian(dos[0x3c..]);
        Span<byte> fh = stackalloc byte[0x18];
        Mem.ReadBytes(nt, fh);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(fh[6..]);
        int optSize = BinaryPrimitives.ReadUInt16LittleEndian(fh[0x14..]);
        var sec = new byte[count * 40];
        Mem.ReadBytes(nt + 0x18 + optSize, sec);
        var list = new List<Section>();
        for (var i = 0; i < count; i++)
        {
            var s = sec.AsSpan(i * 40, 40);
            var name = Encoding.ASCII.GetString(s[..8]).TrimEnd('\0');
            list.Add(new Section(name, BinaryPrimitives.ReadInt32LittleEndian(s[12..]), BinaryPrimitives.ReadInt32LittleEndian(s[8..])));
        }
        return list;
    }

    private byte[] ReadSection(Section s)
    {
        var buf = new byte[s.Size];
        const int chunk = 1 << 20;
        for (var o = 0; o < s.Size; o += chunk)
        {
            var n = Math.Min(chunk, s.Size - o);
            Mem.ReadBytes(Mem.ImageBase + s.Rva + o, buf.AsSpan(o, n));
        }
        return buf;
    }

    private nint FindFunction()
    {
        var secs = Sections();
        var text = secs.FirstOrDefault(s => s.Name == ".text");
        var rdata = secs.FirstOrDefault(s => s.Name == ".rdata");
        var pdata = secs.FirstOrDefault(s => s.Name == ".pdata");
        if (text.Size == 0 || rdata.Size == 0 || pdata.Size == 0)
            throw new InvalidOperationException("the client exe has no .text, .rdata or .pdata");
        var rd = ReadSection(rdata);
        var anchor = FindAll(rd, Encoding.ASCII.GetBytes(AnchorText)).Select(o => rdata.Rva + o).ToList();
        var second = FindAll(rd, Encoding.ASCII.GetBytes(SecondText)).Select(o => rdata.Rva + o).ToList();
        rd = null!;
        if (anchor.Count == 0)
            throw new InvalidOperationException("this client has no chat log text to find it by");
        var code = ReadSection(text);
        var refs = LeaRefs(code, text.Rva, anchor);
        var refs2 = LeaRefs(code, text.Rva, second);
        code = null!;
        var pd = ReadSection(pdata);
        foreach (var r in refs)
        {
            var f = FunctionStart(pd, r);
            if (f == 0)
                continue;
            // The tab text is drawn by the same function; it confirms the match.
            if (refs2.Count > 0 && !refs2.Any(x => FunctionStart(pd, x) == f))
                continue;
            var at = Mem.ImageBase + f;
            if (LooksLikeEntry(at))
                return at;
        }
        throw new InvalidOperationException("the chat log draw function was not found in this client");
    }

    private static List<int> FindAll(byte[] hay, byte[] needle)
    {
        var list = new List<int>();
        var span = hay.AsSpan();
        var from = 0;
        while (true)
        {
            var i = span[from..].IndexOf(needle);
            if (i < 0)
                break;
            list.Add(from + i);
            from += i + 1;
        }
        return list;
    }

    // RVAs of "lea r64, [rip+disp32]" whose target is one of the given RVAs.
    private static List<int> LeaRefs(byte[] code, int textRva, List<int> targets)
    {
        var list = new List<int>();
        if (targets.Count == 0)
            return list;
        var set = targets.ToHashSet();
        for (var i = 3; i + 4 <= code.Length; i++)
        {
            if (code[i - 2] != 0x8D || (code[i - 1] & 0xC7) != 0x05 || (code[i - 3] & 0xFB) != 0x48)
                continue;
            var disp = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(i));
            var target = textRva + i + 4 + disp;
            if (set.Contains(target))
                list.Add(textRva + i - 3);
        }
        return list;
    }

    // The primary function that holds rva, following chained unwind info for split-off cold parts.
    private int FunctionStart(byte[] pd, int rva)
    {
        int lo = 0, hi = pd.Length / 12 - 1, found = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            var b = BinaryPrimitives.ReadInt32LittleEndian(pd.AsSpan(mid * 12));
            var e = BinaryPrimitives.ReadInt32LittleEndian(pd.AsSpan(mid * 12 + 4));
            if (b == 0 || rva < b)
                hi = mid - 1;
            else if (rva >= e)
                lo = mid + 1;
            else
            {
                found = mid;
                break;
            }
        }
        if (found < 0)
            return 0;
        var begin = BinaryPrimitives.ReadInt32LittleEndian(pd.AsSpan(found * 12));
        var unwind = BinaryPrimitives.ReadInt32LittleEndian(pd.AsSpan(found * 12 + 8));
        Span<byte> u = stackalloc byte[4];
        Span<byte> rf = stackalloc byte[12];
        for (var depth = 0; depth < 8; depth++)
        {
            if (Mem.ReadBytes(Mem.ImageBase + unwind, u) != 4)
                return begin;
            if ((u[0] >> 3 & 4) == 0)
                return begin;
            var codes = u[2];
            var chain = Mem.ImageBase + unwind + 4 + ((codes + 1) & ~1) * 2;
            if (Mem.ReadBytes(chain, rf) != 12)
                return begin;
            begin = BinaryPrimitives.ReadInt32LittleEndian(rf);
            unwind = BinaryPrimitives.ReadInt32LittleEndian(rf[8..]);
        }
        return begin;
    }

    /// <summary>Where the hook goes: one or more whole instructions after the function's prologue (so the entry bytes,
    /// which other plugins such as Custom HUD find the function by and watch, stay untouched), and the function's own
    /// epilogue, where the hide path jumps to return.</summary>
    internal readonly record struct HookPlan(nint Hook, int Length, nint Epilogue);

    private bool LooksLikeEntry(nint at) => PlanHook(at) != null;

    private readonly record struct Insn(int Offset, int Length, bool WritesRcx);

    // Reads the prologue: pushes, sub rsp, lea rbp, the xmm saves, then the plain moves that follow them. Only the
    // forms the client's compiler uses here are understood; anything else ends the walk.
    internal HookPlan? PlanHook(nint fn)
    {
        var b = new byte[0x200];
        if (Mem.ReadBytes(fn, b) != b.Length)
            return null;
        var o = 0;
        while (o < 16 && (b[o] is >= 0x50 and <= 0x57 || (b[o] == 0x41 && b[o + 1] is >= 0x50 and <= 0x57)))
            o += b[o] == 0x41 ? 2 : 1;
        if (o == 0)
            return null;
        int frame;
        if (b[o] == 0x48 && b[o + 1] == 0x81 && b[o + 2] == 0xEC)
        {
            frame = BitConverter.ToInt32(b, o + 3);
            o += 7;
        }
        else if (b[o] == 0x48 && b[o + 1] == 0x83 && b[o + 2] == 0xEC)
        {
            frame = b[o + 3];
            o += 4;
        }
        else
            return null;
        if (b[o] == 0x48 && b[o + 1] == 0x8D && b[o + 2] == 0xAC && b[o + 3] == 0x24)
            o += 8;
        else if (b[o] == 0x48 && b[o + 1] == 0x8D && b[o + 2] == 0x6C && b[o + 3] == 0x24)
            o += 5;
        else
            return null;
        // movaps [rbp+disp32], xmmN
        var saves = new HashSet<(int Reg, int Disp)>();
        while (true)
        {
            var rex = b[o] == 0x44 ? 1 : 0;
            if (b[o + rex] == 0x0F && b[o + rex + 1] == 0x29 && (b[o + rex + 2] & 0xC7) == 0x85)
            {
                saves.Add((((b[o + rex + 2] >> 3) & 7) + rex * 8, BitConverter.ToInt32(b, o + rex + 3)));
                o += rex + 7;
            }
            else
                break;
        }
        // The moves after the saves, up to the first that is not understood.
        var insns = new List<Insn>();
        while (o < 0x100)
        {
            var r = b[o];
            if (r == 0x48 && b[o + 1] == 0xC7 && b[o + 2] == 0x85)
                insns.Add(new Insn(o, 11, false));                                   // mov qword [rbp+d32], imm32
            else if ((r & 0xF0) == 0x40 && b[o + 1] is 0x89 or 0x8B)
            {
                var m = b[o + 2];
                var mod = m >> 6;
                var regIsRcx = ((m >> 3) & 7) == 1 && (r & 4) == 0;
                var rmIsRcx = (m & 7) == 1 && (r & 1) == 0;
                bool writesRcx = mod == 3 ? (b[o + 1] == 0x89 ? rmIsRcx : regIsRcx) : (b[o + 1] == 0x8B && regIsRcx);
                if (mod == 3)
                    insns.Add(new Insn(o, 3, writesRcx));                            // mov reg, reg
                else if (mod == 2 && (m & 7) != 4)
                    insns.Add(new Insn(o, 7, writesRcx));                            // mov [reg+d32], reg / reverse
                else if (mod == 1 && (m & 7) != 4)
                    insns.Add(new Insn(o, 4, writesRcx));                            // mov [reg+d8], reg / reverse
                else
                    break;
            }
            else
                break;
            if (insns[^1].WritesRcx)
            {
                insns.RemoveAt(insns.Count - 1);
                break;
            }
            o += insns[^1].Length;
        }
        // A 5-byte jump must sit in one aligned 8-byte block, over whole instructions that still have rcx.
        HookPlan? plan = null;
        for (var i = 0; i < insns.Count && plan == null; i++)
        {
            var at = fn + insns[i].Offset;
            if ((at & 7) > 3)
                continue;
            var len = 0;
            for (var j = i; j < insns.Count && len < 5; j++)
                len += insns[j].Length;
            if (len >= 5)
                plan = new HookPlan(at, len, 0);
        }
        if (plan == null)
            return null;
        var epi = FindEpilogue(fn, saves, frame);
        return epi == 0 ? null : plan.Value with { Epilogue = epi };
    }

    // The xmm restores (the same registers from the same slots) followed by add rsp, frame.
    private nint FindEpilogue(nint fn, HashSet<(int Reg, int Disp)> saves, int frame)
    {
        var code = new byte[0x8000];
        var n = Mem.ReadBytes(fn, code);
        for (var p = 0; p + 16 < n; p++)
        {
            var o = p;
            var seen = new HashSet<(int, int)>();
            while (o + 16 < n)
            {
                var rex = code[o] == 0x44 ? 1 : 0;
                if (code[o + rex] != 0x0F || code[o + rex + 1] != 0x28 || (code[o + rex + 2] & 0xC7) != 0x85)
                    break;
                seen.Add((((code[o + rex + 2] >> 3) & 7) + rex * 8, BitConverter.ToInt32(code, o + rex + 3)));
                o += rex + 7;
            }
            if (o == p || !seen.SetEquals(saves))
                continue;
            var addOk = code[o] == 0x48 && ((code[o + 1] == 0x81 && code[o + 2] == 0xC4 && BitConverter.ToInt32(code, o + 3) == frame)
                || (code[o + 1] == 0x83 && code[o + 2] == 0xC4 && code[o + 3] == frame));
            if (addOk)
                return fn + p;
        }
        return 0;
    }

    // ---- Hook -----------------------------------------------------------------------------------------------------

    private void Hook(nint fn)
    {
        if (PlanHook(fn) is not { } plan)
        {
            Status = "the chat function is not one this version can hook";
            return;
        }
        var displaced = new byte[plan.Length];
        Mem.ReadBytes(plan.Hook, displaced);
        var original = displaced[..5];
        var slot = (long)_slot;
        _cave = _ctx.Memory.WriteCodeCave("chatdraw3", 96, at => BuildCave(at, slot, plan, displaced));
        if (_cave == 0)
        {
            Status = "ChaosGate refused the code cave (see the overlay log)";
            return;
        }
        var jump = new byte[5];
        jump[0] = 0xE9;
        BitConverter.GetBytes((int)((long)_cave - ((long)plan.Hook + 5))).CopyTo(jump, 1);
        _patch = _ctx.Memory.PatchCode(plan.Hook, original, jump);
        if (_patch == null)
        {
            Status = "ChaosGate refused the hook (see the overlay log)";
            return;
        }
        FunctionAddress = fn;
        Status = "waiting for the chat (enter a town or field)";
        _ctx?.Log.Info($"chat log draw at +0x{(long)(fn - Mem.ImageBase):X}, hooked at +0x{(long)(plan.Hook - fn):X}");
    }

    /// <summary>The cave, entered after the prologue with rcx still the chat state: store it and count the call; while
    /// hiding, leave through the function's epilogue, else run the displaced instructions and carry on.</summary>
    internal static byte[] BuildCave(nint at, long slot, HookPlan plan, byte[] displaced)
    {
        var c = new List<byte>();
        void Jmp(nint target)
        {
            c.Add(0xE9);
            c.AddRange(BitConverter.GetBytes((int)((long)target - ((long)at + c.Count + 4))));
        }
        // rax is saved around our own code so displaced instructions that read it still see the game's value.
        c.Add(0x50);                                           // push rax
        c.AddRange(new byte[] { 0x48, 0xB8 });                 // mov rax, slot
        c.AddRange(BitConverter.GetBytes(slot));
        c.AddRange(new byte[] { 0x48, 0x89, 0x08 });           // mov [rax], rcx
        c.AddRange(new byte[] { 0x48, 0xFF, 0x40, 0x10 });     // inc qword [rax+16]
        c.AddRange(new byte[] { 0x80, 0x78, 0x08, 0x00 });     // cmp byte [rax+8], 0
        c.Add(0x58);                                           // pop rax (flags are kept)
        var jne = c.Count;
        c.AddRange(new byte[] { 0x75, 0x00 });                 // jne skip
        c.AddRange(displaced);                                 // the displaced instructions
        Jmp(plan.Hook + plan.Length);                          // back into the function
        c[jne + 1] = (byte)(c.Count - (jne + 2));
        Jmp(plan.Epilogue);                                    // skip: return through the epilogue
        return c.ToArray();
    }

    // For tests against a saved client exe.
    internal nint FindFunctionForTest() => FindFunction();
    internal int FindDequeForTest(nint state) => FindDeque(state);
    internal void ReadForTest(nint at) => Read(at);

    public void Dispose()
    {
        HideGameChat = false;
        _patch?.Dispose();
        _patch = null;
    }

    // ---- Reading --------------------------------------------------------------------------------------------------

    /// <summary>Render thread, every frame.</summary>
    public void Poll()
    {
        Added = 0;
        var now = _ctx.Game.Time;
        if (_find is { IsCompleted: true })
        {
            _find = null;
            if (_found != 0)
                Hook(_found);
            else
                Status = "not supported on this client: " + (_findError ?? "unknown");
        }
        if (!Hooked)
        {
            Active = false;
            return;
        }
        var counter = _slot[2];
        if (_hookedAt < 0)
            (_hookedAt, _nextQuietLog) = (now, now + 30);
        if (counter != _lastCounter)
        {
            _lastCounter = counter;
            _lastCall = now;
            if (!_callSeen)
            {
                _callSeen = true;
                _ctx?.Log.Info($"chat log draw: the game runs it ({now - _hookedAt:0} s after the hook went in)");
            }
        }
        Active = now - _lastCall < 0.5;
        if (!Active && now >= _nextQuietLog && _quietLogs < 3)
        {
            _quietLogs++;
            _nextQuietLog = now + 60;
            _ctx?.Log.Info(_callSeen
                ? $"chat log draw: not run for {now - _lastCall:0} s (the game shows no chat: a menu, a cut scene, or its chat hidden)"
                : $"chat log draw: the game hasn't run it in the {now - _hookedAt:0} s since the hook went in");
        }
        var state = (nint)_slot[0];
        if (state != State)
        {
            State = state;
            _lastHeader = Array.Empty<byte>();
            InputOffset = -1;
            if (state != 0 && DequeOffset >= 0 && !DequeValid(state + DequeOffset, out _))
                DequeOffset = -1;
        }
        if (!Active || State == 0)
            return;
        if (DequeOffset < 0)
        {
            if (now < _nextScan)
                return;
            _nextScan = now + 1.0;
            DequeOffset = FindDeque(State);
            if (DequeOffset < 0)
            {
                Status = "looking for the chat messages (they show once a message arrives)";
                return;
            }
            _ctx?.Log.Info($"chat messages at state+0x{DequeOffset:X}");
        }
        Status = "working";
        Read(State + DequeOffset);
    }

    // VecDeque<T>: cap, ptr, head, len.
    private bool DequeValid(nint at, out (long Cap, nint Ptr, long Head, long Len) d)
    {
        d = default;
        Span<long> h = stackalloc long[4];
        if (Mem.ReadBytes(at, MemoryMarshal.AsBytes(h)) != 32)
            return false;
        d = (h[0], (nint)h[1], h[2], h[3]);
        if (d.Len <= 0 || d.Cap < d.Len || d.Cap > MaxMessages || d.Head < 0 || d.Head >= d.Cap || (d.Ptr & 7) != 0 || d.Ptr < 0x10000)
            return false;
        if (!Mem.Probe(d.Ptr, (int)(d.Cap * EntrySize)))
            return false;
        // Every live entry must look like a chat message.
        var buf = new byte[EntrySize];
        for (long i = 0; i < d.Len; i++)
        {
            var idx = (d.Head + i) % d.Cap;
            if (Mem.ReadBytes(d.Ptr + (nint)(idx * EntrySize), buf) != EntrySize || !EntryShape(buf))
                return false;
        }
        return true;
    }

    private bool EntryShape(ReadOnlySpan<byte> e)
    {
        if (!StringShape(e[..24], 64, true) || !StringShape(e[24..48], 4096, false))
            return false;
        var hasTime = e[0x30];
        if (hasTime > 1 || (hasTime == 1 && (e[0x31] > 23 || e[0x32] > 59 || e[0x33] > 59)))
            return false;
        return e[0x35] < 16 && e[0x46] < 16;
    }

    private bool StringShape(ReadOnlySpan<byte> s, int maxLen, bool allowEmpty)
    {
        var cap = BinaryPrimitives.ReadInt64LittleEndian(s);
        var ptr = BinaryPrimitives.ReadInt64LittleEndian(s[8..]);
        var len = BinaryPrimitives.ReadInt64LittleEndian(s[16..]);
        if (len < 0 || len > maxLen || cap < len || (len == 0 && !allowEmpty))
            return false;
        if (len == 0)
            return true;
        if (ptr < 0x10000)
            return false;
        Span<byte> t = stackalloc byte[(int)len];
        if (Mem.ReadBytes((nint)ptr, t) != len)
            return false;
        foreach (var c in t)
            if (c < 0x20 && c != 0x09)
                return false;
        return System.Text.Unicode.Utf8.IsValid(t);
    }

    private int FindDeque(nint state)
    {
        var block = new byte[StateScan];
        var n = Mem.ReadBytes(state, block);
        for (var o = 0; o + 32 <= n; o += 8)
        {
            var cap = BinaryPrimitives.ReadInt64LittleEndian(block.AsSpan(o));
            var len = BinaryPrimitives.ReadInt64LittleEndian(block.AsSpan(o + 24));
            if (len <= 0 || cap < len || cap > MaxMessages)
                continue;
            if (DequeValid(state + o, out _))
                return o;
        }
        return -1;
    }

    private void Read(nint at)
    {
        // Cheap check first: the deque header and its newest entry. Only a change reads (and checks) everything.
        var header = new byte[32];
        if (Mem.ReadBytes(at, header) != 32)
        {
            DequeOffset = -1;
            return;
        }
        var cap = BinaryPrimitives.ReadInt64LittleEndian(header);
        var ptr = (nint)BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(8));
        var head = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(16));
        var len = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(24));
        var tail = new byte[EntrySize];
        if (len > 0 && cap >= len && cap <= MaxMessages && head >= 0 && head < cap)
            Mem.ReadBytes(ptr + (nint)((head + len - 1) % cap * EntrySize), tail);
        if (header.AsSpan().SequenceEqual(_lastHeader) && tail.AsSpan().SequenceEqual(_lastTail))
            return;
        if (len == 0 && head >= 0 && cap >= 0 && cap <= MaxMessages)
        {
            _lastHeader = header;
            _lastTail = tail;
            if (_messages.Count > 0)
            {
                _messages = new List<ChatMessage>();
                Version++;
            }
            return;
        }
        if (!DequeValid(at, out var d))
        {
            // Torn read while the game was adding a line, or the layout moved: look again soon.
            if (++_badReads > 30)
            {
                _badReads = 0;
                DequeOffset = -1;
            }
            return;
        }
        _badReads = 0;
        _lastHeader = header;
        _lastTail = tail;
        var list = new List<ChatMessage>((int)d.Len);
        var e = new byte[EntrySize];
        for (long i = 0; i < d.Len; i++)
        {
            var idx = (d.Head + i) % d.Cap;
            if (Mem.ReadBytes(d.Ptr + (nint)(idx * EntrySize), e) != EntrySize)
                return;
            list.Add(new ChatMessage(ReadString(e.AsSpan(0, 24)), ReadString(e.AsSpan(24, 24)), e[0x35], e[0x46],
                e[0x30] == 1, e[0x31], e[0x32], e[0x33]));
        }
        Added = CountAdded(_messages, list);
        _messages = list;
        Version++;
    }

    private int _badReads;

    // New lines at the end: the old list's tail, found again in the new list, tells how many came after it.
    private static int CountAdded(List<ChatMessage> old, List<ChatMessage> now)
    {
        if (old.Count == 0)
            return 0;
        var last = old[^1];
        for (var i = now.Count - 1; i >= 0; i--)
            if (now[i] == last && (i == 0 || old.Count < 2 || now[i - 1] == old[^2]))
                return now.Count - 1 - i;
        return Math.Min(now.Count, 1);
    }

    private string ReadString(ReadOnlySpan<byte> s)
    {
        var ptr = BinaryPrimitives.ReadInt64LittleEndian(s[8..]);
        var len = (int)Math.Clamp(BinaryPrimitives.ReadInt64LittleEndian(s[16..]), 0, 4096);
        if (len == 0 || ptr == 0)
            return "";
        var buf = len <= 512 ? stackalloc byte[len] : new byte[len];
        var n = Mem.ReadBytes((nint)ptr, buf);
        return Encoding.UTF8.GetString(buf[..n]);
    }

    // ---- The game's chat input line -------------------------------------------------------------------------------

    /// <summary>Finds the String in the chat state holding what is being typed, by the text we saw typed.</summary>
    public void LearnInput(string typed)
    {
        if (State == 0 || InputOffset >= 0 || typed.Length < 2)
            return;
        var want = Encoding.UTF8.GetBytes(typed);
        var block = new byte[StateScan];
        var n = Mem.ReadBytes(State, block);
        int found = -1, hits = 0;
        for (var o = 0; o + 24 <= n; o += 8)
        {
            var len = BinaryPrimitives.ReadInt64LittleEndian(block.AsSpan(o + 16));
            var cap = BinaryPrimitives.ReadInt64LittleEndian(block.AsSpan(o));
            if (len != want.Length || cap < len || cap > 4096)
                continue;
            var ptr = BinaryPrimitives.ReadInt64LittleEndian(block.AsSpan(o + 8));
            if (ptr < 0x10000)
                continue;
            var got = new byte[len];
            if (Mem.ReadBytes((nint)ptr, got) == len && got.AsSpan().SequenceEqual(want))
            {
                found = o;
                hits++;
            }
        }
        if (hits == 1)
        {
            InputOffset = found;
            _ctx?.Log.Info($"chat input at state+0x{found:X}");
        }
    }

    /// <summary>The text in the game's chat input, when its place is known.</summary>
    public string? ReadInput()
    {
        if (State == 0 || InputOffset < 0)
            return null;
        Span<byte> h = stackalloc byte[24];
        if (Mem.ReadBytes(State + InputOffset, h) != 24)
            return null;
        var cap = BinaryPrimitives.ReadInt64LittleEndian(h);
        var len = BinaryPrimitives.ReadInt64LittleEndian(h[16..]);
        if (len < 0 || len > 1024 || cap < len)
        {
            InputOffset = -1;
            return null;
        }
        return ReadString(h);
    }
}
