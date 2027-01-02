using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using ChaosGate;

namespace SkillBar;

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

/// <summary>Where things are in this client, found by <see cref="GameHooks.Find"/>. Code places are RVAs; the rest
/// are offsets into the shortcut state or the draw function's stack frame.</summary>
internal sealed record Sites(
    int Function, int HookStart, int HookLabel,
    int FrameState, int FrameAlpha, int FrameLabel, int FrameButton, int FrameSwap,
    int Table, int Set, int Page, int Combo, int Press, int Sp)
{
    /// <summary>For the shortcut picker; null when this client's layout wasn't recognised (the bar still works).</summary>
    public EditSites? Edit { get; init; }

    public int[] ToArray()
    {
        var core = new[] { Function, HookStart, HookLabel, FrameState, FrameAlpha, FrameLabel, FrameButton, FrameSwap,
            Table, Set, Page, Combo, Press, Sp };
        return Edit == null ? core : core.Concat(Edit.ToArray()).ToArray();
    }

    public static Sites? FromArray(int[]? a) => a is { Length: 14 or 14 + EditSites.Length }
        ? new Sites(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8], a[9], a[10], a[11], a[12], a[13])
            { Edit = a.Length > 14 ? EditSites.FromArray(a[14..]) : null }
        : null;
}

/// <summary>
/// Offsets in the same shortcut state that the game's own shortcut menu uses (shortcuts.rs): the skills the
/// character can put on a shortcut, the two bags, and the "save the shortcuts" flag. Found by two small functions:
/// the one that tells whether a shortcut can be used now (it walks the skill list and both bags), and the one that
/// stores a shortcut when you drop something on a slot in the game's menu (it writes the table entry and sets the
/// flag word to 0x0101; the save step writes the shortcut file when the second byte is set, then clears it).
/// </summary>
internal sealed record EditSites(int Ready, int SkillPtr, int SkillLen, int BagPtr, int BagLen, int Bag2Ptr, int Bag2Len, int Table, int Dirty)
{
    public const int Length = 9;
    public int[] ToArray() => new[] { Ready, SkillPtr, SkillLen, BagPtr, BagLen, Bag2Ptr, Bag2Len, Table, Dirty };
    public static EditSites FromArray(int[] a) => new(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8]);
}

/// <summary>
/// The client (refragmented-fieldui, UI\shortcuts.rs) draws the shortcut prompt, the four face buttons with a skill,
/// item or message on each and the shoulder button above them, in one function. It is the only function that formats
/// "SP{}: {}" and "Set {}", so it is found by those two texts in any client build.
///
/// Its first argument is the shortcut state. The state holds the shortcut table: 96 entries of 22 bytes, indexed by
/// set * 32 + page * 16 + shoulder * 4 + button, with the current set, page and shoulder next to it. Each entry is
///   +0 kind (0 empty, 1 message, 2 and 4 skill, 3 and 5 item)   +2 id (u16)   +4 item category   +1..+20 message text
///
/// Two small code caves (5-byte jumps to our own code, placed after the prologue so the function's first bytes, which
/// other plugins look for, stay as they are):
///   * start: after the game has worked out the prompt's fade, it stores the state pointer and counts the call; while
///     hiding is on, it sets the fade to 0 so everything the function draws is invisible. The function still runs in
///     full, so the game keeps its shortcut logic exactly as before.
///   * label: just before each button's text is drawn, it copies the text the game made ("SP10: Double Sweep",
///     "3x Health Drink", a message), its colour (grey when usable, dim blue when not) and the button.
/// Nothing here writes to game data; the jumps are restored when the plugin unloads.
/// </summary>
internal sealed unsafe class GameHooks : IDisposable
{
    // ---- Shared slot layout (keep in step with the caves below) ----------------------------------------------------
    // +0x00 u64 state pointer      +0x08 u32 call sequence     +0x0C u8 hide flag      +0x10 u32 label calls
    // +0x40 + button * 0x80: label record
    //   +0x00 u32 sequence at the start   +0x04 u32 colour   +0x08 u32 length   +0x0C u32 swap flag
    //   +0x10 u32 sequence at the end     +0x20 text, up to 0x60 bytes
    public const int SlotSize = 0x400, RecordBase = 0x40, RecordSize = 0x80, TextOffset = 0x20, TextMax = 0x60;
    public const int EntrySize = 22, EntryCount = 96;

    private readonly ModuleContext? _ctx;
    private readonly IMemory _mem;
    private readonly byte* _slot;
    private CodePatch? _startPatch, _labelPatch;
    private Task<Sites?>? _find;
    private volatile string? _findError;

    public string Status { get; private set; } = "starting";
    public bool Hooked => _startPatch is { Active: true } && _labelPatch is { Active: true };
    public Sites? Found { get; private set; }

    public GameHooks(ModuleContext ctx) : this(ctx, new GameMemoryAdapter(ctx.Memory)) { }

    internal GameHooks(ModuleContext? ctx, IMemory mem)
    {
        _ctx = ctx;
        _mem = mem;
        // The same block across hot reloads, so the cave bytes stay the same and the overlay reuses the caves.
        const string key = "UiSuite.SkillBar.Slot";
        if (AppDomain.CurrentDomain.GetData(key) is long existing && existing != 0)
            _slot = (byte*)existing;
        else
        {
            _slot = (byte*)NativeMemory.AllocZeroed(SlotSize);
            AppDomain.CurrentDomain.SetData(key, (long)_slot);
        }
        Hide = false;
    }

    internal long SlotAddress => (long)_slot;

    public bool Hide
    {
        get => _slot[0x0C] != 0;
        set => _slot[0x0C] = value ? (byte)1 : (byte)0;
    }

    public nint State => (nint)(*(long*)_slot);
    public uint Sequence => *(uint*)(_slot + 0x08);

    /// <summary>One button's text as the game last made it.</summary>
    public readonly record struct Label(string Text, uint Color, bool Swap, uint Sequence);

    public Label? ReadLabel(int button)
    {
        if (button is < 0 or > 3)
            return null;
        var r = _slot + RecordBase + button * RecordSize;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var start = Volatile.Read(ref *(uint*)r);
            var color = *(uint*)(r + 4);
            var len = (int)Math.Min(*(uint*)(r + 8), TextMax);
            var swap = *(uint*)(r + 0x0C) != 0;
            var text = Encoding.UTF8.GetString(new ReadOnlySpan<byte>(r + TextOffset, len));
            var end = Volatile.Read(ref *(uint*)(r + 0x10));
            if (start == end)
                return start == 0 && len == 0 && color == 0 ? null : new Label(text, color, swap, start);
        }
        return null;
    }

    // ---- Finding --------------------------------------------------------------------------------------------------

    /// <summary>Starts the search off the render thread; the hooks go in on a later <see cref="Poll"/>.</summary>
    public void Start(Sites? cached, string cachedKey)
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
                if (cached is { Edit: not null } && cachedKey == key && Verify(cached.Function) is { } v && (v with { Edit = cached.Edit }) == cached)
                    return cached;
                return Find();
            }
            catch (Exception ex)
            {
                _findError = ex.Message;
                return null;
            }
        });
    }

    public string ImageKey()
    {
        Span<byte> dos = stackalloc byte[0x40];
        if (_mem.ReadBytes(_mem.ImageBase, dos) != dos.Length)
            return "";
        var nt = _mem.ImageBase + BinaryPrimitives.ReadInt32LittleEndian(dos[0x3c..]);
        Span<byte> fh = stackalloc byte[0x18 + 0x40];
        if (_mem.ReadBytes(nt, fh) != fh.Length)
            return "";
        var stamp = BinaryPrimitives.ReadUInt32LittleEndian(fh[8..]);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(fh[(0x18 + 0x38)..]);
        return $"{_ctx?.Game.ClientVersion}|{stamp:X8}|{size:X8}";
    }

    internal readonly record struct Section(string Name, int Rva, int Size);

    /// <summary>The catalog from the exe's read-only data, with the items the client defines in its code.</summary>
    internal static Catalog ReadCatalog(System.Collections.Generic.List<GameHooks.Section> secs, Func<GameHooks.Section, byte[]> read)
    {
        var rdata = secs.FirstOrDefault(s => s.Name == ".rdata");
        var text = secs.FirstOrDefault(s => s.Name == ".text");
        var rd = read(rdata);
        var cat = Catalog.Parse(rd);
        if (text.Size > 0)
            cat.AddItems(XeroMods.CodeItems.Find(read(text), text.Rva, rd, rdata.Rva).Select(i => (i.Category, i.Id, i.Name, i.Description)));
        return cat;
    }

    internal List<Section> Sections()
    {
        var b = _mem.ImageBase;
        Span<byte> dos = stackalloc byte[0x40];
        _mem.ReadBytes(b, dos);
        var nt = b + BinaryPrimitives.ReadInt32LittleEndian(dos[0x3c..]);
        Span<byte> fh = stackalloc byte[0x18];
        _mem.ReadBytes(nt, fh);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(fh[6..]);
        int optSize = BinaryPrimitives.ReadUInt16LittleEndian(fh[0x14..]);
        var sec = new byte[count * 40];
        _mem.ReadBytes(nt + 0x18 + optSize, sec);
        var list = new List<Section>();
        for (var i = 0; i < count; i++)
        {
            var s = sec.AsSpan(i * 40, 40);
            var name = Encoding.ASCII.GetString(s[..8]).TrimEnd('\0');
            list.Add(new Section(name, BinaryPrimitives.ReadInt32LittleEndian(s[12..]), BinaryPrimitives.ReadInt32LittleEndian(s[8..])));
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

    // The format templates the function uses (Rust's packed format strings): "SP{}: {}" and "Set {}" + "x 2".
    private static readonly byte[] SpTemplate = { 0x02, 0x53, 0x50, 0xC0, 0x02, 0x3A, 0x20, 0xC0, 0x00 };
    private static readonly byte[] SetTemplate = { 0x04, 0x53, 0x65, 0x74, 0x20, 0xC0, 0x00, 0x78, 0x20, 0x32 };

    internal Sites Find()
    {
        var secs = Sections();
        var text = secs.FirstOrDefault(s => s.Name == ".text");
        var rdata = secs.FirstOrDefault(s => s.Name == ".rdata");
        var pdata = secs.FirstOrDefault(s => s.Name == ".pdata");
        if (text.Size == 0 || rdata.Size == 0 || pdata.Size == 0)
            throw new InvalidOperationException("the client exe has no .text, .rdata or .pdata");
        var rd = ReadSection(rdata);
        var sp = FindAll(rd, SpTemplate).Select(o => rdata.Rva + o).ToList();
        var set = FindAll(rd, SetTemplate).Select(o => rdata.Rva + o).ToList();
        rd = null!;
        if (sp.Count == 0 || set.Count == 0)
            throw new InvalidOperationException("this client has no shortcut prompt texts to find it by");
        var code = ReadSection(text);
        var pd = ReadSection(pdata);
        var spFuncs = LeaRefs(code, text.Rva, sp).Select(r => FunctionStart(pd, r)).Where(f => f != 0).ToHashSet();
        var setFuncs = LeaRefs(code, text.Rva, set).Select(r => FunctionStart(pd, r)).Where(f => f != 0).ToHashSet();
        EditSites? edit = null;
        try { edit = FindEdit(code); }
        catch (Exception ex) { _editWhy = ex.Message; }
        code = null!;
        spFuncs.IntersectWith(setFuncs);
        if (spFuncs.Count != 1)
            throw new InvalidOperationException(spFuncs.Count == 0
                ? "the shortcut prompt draw function was not found in this client"
                : "more than one function looks like the shortcut prompt");
        var sites = Verify(spFuncs.First()) ?? throw new InvalidOperationException(_why ?? "the shortcut prompt is not one this version can hook");
        if (edit != null && edit.Table != sites.Table)
        {
            _editWhy = "the shortcut menu's table is not the prompt's table";
            edit = null;
        }
        return sites with { Edit = edit };
    }

    private volatile string? _editWhy;
    /// <summary>Why the shortcut picker can't be offered on this client, when it can't.</summary>
    public string? EditWhy => _editWhy;

    internal EditSites FindEdit(byte[] code)
    {
        // The usable check: cmp qword [rcx+R], -1; je; movzx eax, byte [rdx]; add eax, -2; cmp eax, 3 (kinds 2..5).
        var usable = Scan(code, "48 83 B9 D FF 0F 84 ?? ?? ?? ?? 0F B6 02 83 C0 FE 83 F8 03");
        if (usable.Count != 1)
            throw new InvalidOperationException("the shortcut usable check was not found");
        var w = code.AsSpan(usable[0].At, Math.Min(0x160, code.Length - usable[0].At));
        // The entry layout it walks: 0xA0-byte entries, a skill has 3 at +0x40 and its id at +0x42; a bag entry has
        // its category at +0x99, id at +0x86, a count flag at +0x84 and the count at +0x85.
        foreach (var lit in new[] { "80 78 40 03", "66 39 50 42", "48 05 A0 00 00 00", "44 38 88 99 00 00 00",
                     "66 44 39 80 86 00 00 00", "80 B8 84 00 00 00 01", "80 B8 85 00 00 00 00", "80 78 40 02" })
            if (Match(w, lit).Count == 0)
                throw new InvalidOperationException("the shortcut usable check is not laid out as expected");
        var skills = Match(w, "4C 8B 81 D 4D 85 C0 0F 84 ?? ?? ?? ?? 0F B7 52 02 48 8B 81 D");
        var bags = Match(w, "4C 8B 99 D 48 8B 91 D 4C 8B 91 D 4D 85 DB");
        var bag1 = Match(w, "48 8B 81 D 49 C1 E3 05");
        if (skills.Count != 1 || bags.Count != 1 || bag1.Count != 1)
            throw new InvalidOperationException("the skill list or the bags were not found");
        // The menu's store: movups [rcx+r8+T], xmm0; mov word [rcx+F], 0x0101.
        var commit = Scan(code, "0F 11 84 01 D 66 C7 81 D 01 01");
        if (commit.Count != 1)
            throw new InvalidOperationException("the shortcut menu's store was not found");
        var e = new EditSites(usable[0].Groups[0], skills[0].Groups[1], skills[0].Groups[0], bag1[0].Groups[0], bags[0].Groups[0],
            bags[0].Groups[1], bags[0].Groups[2], commit[0].Groups[0], commit[0].Groups[1]);
        if (e.ToArray().Any(v => v is <= 0 or > 0x100000))
            throw new InvalidOperationException("the shortcut menu's offsets look wrong");
        return e;
    }

    // Match over a large buffer: jump between hits of the pattern's leading literal bytes.
    private static List<Hit> Scan(ReadOnlySpan<byte> hay, string pattern)
    {
        var toks = pattern.Split(' ');
        var lead = toks.TakeWhile(t => t is not ("D" or "??")).Select(t => Convert.ToByte(t, 16)).ToArray();
        var len = toks.Sum(t => t == "D" ? 4 : 1);
        var list = new List<Hit>();
        var from = 0;
        while (from + len <= hay.Length)
        {
            var i = hay[from..].IndexOf(lead);
            if (i < 0)
                break;
            var at = from + i;
            if (at + len > hay.Length)
                break;
            foreach (var h in Match(hay.Slice(at, len), pattern))
                list.Add(h with { At = at });
            from = at + 1;
        }
        return list;
    }

    private string? _why;

    /// <summary>Reads the function and picks out every place and offset the hooks need; null when one is missing.</summary>
    internal Sites? Verify(int fn)
    {
        _why = null;
        var body = new byte[0x2400];
        var n = _mem.ReadBytes(_mem.ImageBase + fn, body);
        if (n < 0x400)
        {
            _why = "the shortcut function could not be read";
            return null;
        }
        var b = body.AsMemory(0, n);
        int? Disp(string what, string pattern, int group = 0, bool first = false)
        {
            var hits = Match(b.Span, pattern);
            if (hits.Count == 0 || (!first && hits.Count > 1))
            {
                _why ??= $"the shortcut prompt's {what} was not found";
                return null;
            }
            return hits[0].Groups[group];
        }
        int? At(string what, string pattern)
        {
            var hits = Match(b.Span, pattern);
            if (hits.Count != 1)
            {
                _why ??= $"the shortcut prompt's {what} was not found";
                return null;
            }
            return hits[0].At;
        }

        // Stack frame: mov [rbp+S], rcx (the state, first after the prologue); mov dword [rbp+A], 0x80 (the fade).
        var frameState = Disp("state slot", "48 89 8D D", first: true);
        // Client 0.1.825a_1 keeps the fade in r15d (mov r15d, 0x80; test bl, 1) instead of the frame.
        var frameAlpha = Match(b.Span, "41 BF 80 00 00 00 F6 C3 01").Count == 1 && Match(b.Span, "C7 85 D 80 00 00 00").Count == 0
            ? AlphaInR15 : Disp("fade", "C7 85 D 80 00 00 00");
        // Start hook: mov r8d, 0x5A0; xor edx, edx; call (the sprite list it allocates after the fade is known). The start
        // cave uses rax, r8 and flags: r8 is the displaced instruction's own target, and rax and flags are overwritten
        // by the xor and the call before anything reads them.
        var hookStart = At("start", "41 B8 A0 05 00 00 31 D2 E8");
        // Label hook: mov r14, [rbp+P]; mov rdi, [rbp+P+8]; mov [rsp+0x38], esi (text pointer, length, colour), then
        // the stores of the other arguments, rcx, rdx and r8 loaded afresh, and the call. The whole run is required, so
        // on any build the registers the label cave uses (rax, rcx, rdx, r8 to r11, flags) are known to be dead there:
        // rcx, rdx and r8 are written before they are read, and nothing reads rax or r9 to r11 before the call.
        var labelHits = Match(b.Span, "4C 8B B5 D 48 8B BD D 89 74 24 38 48 89 7C 24 30 4C 89 74 24 28 F3 44 0F 11 54 24 20 "
            + "48 8B 8D ?? ?? ?? ?? 48 8B 95 ?? ?? ?? ?? 44 8B 85 ?? ?? ?? ?? 0F 28 DF E8");
        // Client 0.1.825a_1: the same loads and stores, then rcx, rdx and r8 by way of rbx, rsi and r15 (all written
        // there before they are read), and the jump goes 14 bytes in (mov [rsp+0x38], esi; mov [rsp+0x30], rdi), where
        // it fits one aligned 8-byte block; the text is read from the frame, the colour from esi, as before.
        var labelHitsB = labelHits.Count == 1 ? labelHits : Match(b.Span, "4C 8B B5 D 48 8B BD D 89 74 24 38 48 89 7C 24 30 4C 89 74 24 28 "
            + "F3 44 0F 11 54 24 20 48 8B 9D ?? ?? ?? ?? 48 89 D9 48 8B B5 ?? ?? ?? ?? 48 89 F2 44 8B BD ?? ?? ?? ?? 45 89 F8 0F 28 DF E8");
        int? hookLabel = null, frameLabel = null;
        if (labelHits.Count == 1 && labelHits[0].Groups[1] == labelHits[0].Groups[0] + 8)
        {
            hookLabel = labelHits[0].At;
            frameLabel = labelHits[0].Groups[0];
        }
        else if (labelHitsB.Count == 1 && labelHitsB[0].Groups[1] == labelHitsB[0].Groups[0] + 8)
        {
            hookLabel = labelHitsB[0].At + 14;
            frameLabel = labelHitsB[0].Groups[0];
        }
        else
            _why ??= "the shortcut prompt's text was not found";
        // lea rax, [rbx+1]; mov [rbp+X], rax: the next button, so the current one is [rbp+X] - 1.
        var btn = Match(b.Span, "48 8D 43 01 48 89 45 ??");
        if (btn.Count == 0)
            btn = Match(b.Span, "48 8D 46 01 48 89 45 ??");   // 0.1.825a_1 counts in rsi
        int? frameButton = btn.Count >= 1 ? (sbyte)b.Span[btn[0].At + 7] : null;
        if (frameButton == null)
            _why ??= "the shortcut prompt's button counter was not found";
        // movzx eax, byte [rax+d]; mov [rbp+W], al; mov rdx, [rbp+S]: the confirm and cancel swap.
        var frameSwap = Disp("button swap", "0F B6 80 D 88 85 D 48 8B 95", 1);
        // State: lea rcx, [rdx+T] (table); mov rax, [rdx+S]; shl rax, 5 (set); mov rsi, [rax+P]; cmp rsi, 1 (page);
        // mov r14, [rax+C] then the fade (shoulder); movzx eax, byte [rax+r14+K] (press); movsx edx, word [rdx+V] (SP).
        var table = Disp("table", "48 8D 8A D 48 89 4D");
        var set = Disp("set", "48 8B 82 D 48 C1 E0 05");
        var page = Disp("page", "48 8B B0 D 48 83 FE 01");
        var combo = Match(b.Span, "4C 8B B0 D C7 85").Count == 1 ? Disp("shoulder", "4C 8B B0 D C7 85") : Disp("shoulder", "4C 8B B0 D 41 BF 80 00 00 00");
        var press = Disp("press", "42 0F B6 84 30 D");
        var spOff = Disp("SP", "0F BF 92 D");

        if (frameState == null || frameAlpha == null || hookStart == null || hookLabel == null || frameLabel == null
            || frameButton == null || frameSwap == null || table == null || set == null || page == null || combo == null
            || press == null || spOff == null)
            return null;
        // Each jump is written in one aligned 8-byte block.
        if (((fn + hookStart.Value) & 7) > 3 || ((fn + hookLabel.Value) & 7) > 3)
        {
            _why = "the shortcut prompt's code is laid out in a way this version can't hook";
            return null;
        }
        return new Sites(fn, fn + hookStart.Value, fn + hookLabel.Value,
            frameState.Value, frameAlpha.Value, frameLabel.Value, frameButton.Value, frameSwap.Value,
            table.Value, set.Value, page.Value, combo.Value, press.Value, spOff.Value);
    }

    private readonly record struct Hit(int At, int[] Groups);

    // Pattern: hex bytes, "??" for any byte, "D" for a 32-bit value that is returned.
    private static List<Hit> Match(ReadOnlySpan<byte> hay, string pattern)
    {
        var toks = pattern.Split(' ');
        var len = toks.Sum(t => t == "D" ? 4 : 1);
        var list = new List<Hit>();
        for (var i = 0; i + len <= hay.Length; i++)
        {
            var o = i;
            var groups = new List<int>();
            var ok = true;
            foreach (var t in toks)
            {
                if (t == "D")
                {
                    groups.Add(BinaryPrimitives.ReadInt32LittleEndian(hay[o..]));
                    o += 4;
                }
                else if (t == "??")
                    o++;
                else if (hay[o++] != Convert.ToByte(t, 16))
                {
                    ok = false;
                    break;
                }
            }
            if (ok)
                list.Add(new Hit(i, groups.ToArray()));
        }
        return list;
    }

    internal static List<int> FindAll(byte[] hay, byte[] needle)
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
            if (_mem.ReadBytes(_mem.ImageBase + unwind, u) != 4)
                return begin;
            if ((u[0] >> 3 & 4) == 0)
                return begin;
            var codes = u[2];
            var chain = _mem.ImageBase + unwind + 4 + ((codes + 1) & ~1) * 2;
            if (_mem.ReadBytes(chain, rf) != 12)
                return begin;
            begin = BinaryPrimitives.ReadInt32LittleEndian(rf);
            unwind = BinaryPrimitives.ReadInt32LittleEndian(rf[8..]);
        }
        return begin;
    }

    // ---- Caves ----------------------------------------------------------------------------------------------------

    // mov r8d, 0x5A0: what the start jump covers.
    internal static readonly byte[] StartDisplaced = { 0x41, 0xB8, 0xA0, 0x05, 0x00, 0x00 };

    /// <summary>FrameAlpha when the fade is kept in r15d (client 0.1.825a_1), not in the frame.</summary>
    internal const int AlphaInR15 = int.MinValue;

    /// <summary>What the label jump covers: mov r14, [rbp+ptr]; or in 0.1.825a_1 (14 bytes further in)
    /// mov [rsp+0x38], esi; mov [rsp+0x30], rdi.</summary>
    internal static readonly byte[] LabelDisplacedB = { 0x89, 0x74, 0x24, 0x38, 0x48, 0x89, 0x7C, 0x24, 0x30 };

    internal static byte[] LabelDisplaced(Sites s, ReadOnlySpan<byte> at = default)
    {
        if (at.Length >= LabelDisplacedB.Length && at[..LabelDisplacedB.Length].SequenceEqual(LabelDisplacedB))
            return LabelDisplacedB;
        var d = new byte[] { 0x4C, 0x8B, 0xB5, 0, 0, 0, 0 };
        BinaryPrimitives.WriteInt32LittleEndian(d.AsSpan(3), s.FrameLabel);
        return d;
    }

    private sealed class Asm
    {
        private readonly List<byte> _c = new();
        private readonly nint _at;
        public Asm(nint at) => _at = at;
        public int Count => _c.Count;
        public Asm B(params byte[] b) { _c.AddRange(b); return this; }
        public Asm I32(int v) { _c.AddRange(BitConverter.GetBytes(v)); return this; }
        public Asm I64(long v) { _c.AddRange(BitConverter.GetBytes(v)); return this; }
        public Asm Jmp(nint target)
        {
            _c.Add(0xE9);
            _c.AddRange(BitConverter.GetBytes((int)((long)target - ((long)_at + _c.Count + 4))));
            return this;
        }
        public int Short(byte op) { _c.Add(op); _c.Add(0); return _c.Count - 1; }
        public void Land(int at) => _c[at] = Rel8(_c.Count - (at + 1));
        public void Back(byte op, int target) { _c.Add(op); _c.Add(Rel8(target - (_c.Count + 1))); }
        private static byte Rel8(int d) => d is >= -128 and <= 127 ? unchecked((byte)d) : throw new InvalidOperationException("short jump out of range");
        public byte[] ToArray() => _c.ToArray();
    }

    /// <summary>Start cave: store the state, count the call, and while hiding set the prompt's fade to 0.</summary>
    internal static byte[] BuildStartCave(nint at, long slot, Sites s, nint back)
    {
        var a = new Asm(at);
        a.B(0x48, 0xB8).I64(slot);                              // mov rax, slot
        a.B(0x4C, 0x8B, 0x85).I32(s.FrameState);                // mov r8, [rbp+state]
        a.B(0x4C, 0x89, 0x00);                                  // mov [rax], r8
        a.B(0xF0, 0xFF, 0x40, 0x08);                            // lock inc dword [rax+8]
        a.B(0x80, 0x78, 0x0C, 0x00);                            // cmp byte [rax+0xC], 0
        var show = a.Short(0x74);                               // je show
        if (s.FrameAlpha == AlphaInR15)
            a.B(0x45, 0x31, 0xFF);                              // xor r15d, r15d          (0.1.825a_1's fade)
        else
            a.B(0xC7, 0x85).I32(s.FrameAlpha).I32(0);           // mov dword [rbp+fade], 0
        a.Land(show);
        a.B(StartDisplaced);                                    // mov r8d, 0x5A0
        a.Jmp(back);
        return a.ToArray();
    }

    /// <summary>Label cave: copy the button's text, colour and the swap flag into its record, then carry on.</summary>
    internal static byte[] BuildLabelCave(nint at, long slot, Sites s, nint back, byte[]? displaced = null)
    {
        var a = new Asm(at);
        a.B(0x48, 0xB8).I64(slot);                              // mov rax, slot
        a.B(0xFF, 0x40, 0x10);                                  // inc dword [rax+0x10]
        a.B(0x48, 0x8B, 0x4D, unchecked((byte)s.FrameButton));      // mov rcx, [rbp+button]
        a.B(0x48, 0xFF, 0xC9);                                  // dec rcx
        a.B(0x48, 0x83, 0xF9, 0x03);                            // cmp rcx, 3
        var skip = a.Short(0x77);                               // ja skip
        a.B(0x48, 0xC1, 0xE1, 0x07);                            // shl rcx, 7
        a.B(0x4C, 0x8D, 0x44, 0x08, RecordBase);                // lea r8, [rax+rcx+0x40]
        a.B(0x8B, 0x50, 0x08);                                  // mov edx, [rax+8]
        a.B(0x41, 0x89, 0x10);                                  // mov [r8], edx            (sequence at the start)
        a.B(0x41, 0x89, 0x70, 0x04);                            // mov [r8+4], esi          (colour)
        a.B(0x4C, 0x8B, 0x8D).I32(s.FrameLabel + 8);            // mov r9, [rbp+len]
        a.B(0x4C, 0x8B, 0x95).I32(s.FrameLabel);                // mov r10, [rbp+ptr]
        a.B(0x49, 0x83, 0xF9, TextMax);                         // cmp r9, TextMax
        var fits = a.Short(0x76);                               // jbe fits
        a.B(0x41, 0xB9).I32(TextMax);                           // mov r9d, TextMax
        a.Land(fits);
        a.B(0x45, 0x89, 0x48, 0x08);                            // mov [r8+8], r9d          (length)
        a.B(0x45, 0x31, 0xDB);                                  // xor r11d, r11d
        var loop = a.Count;
        a.B(0x4D, 0x39, 0xCB);                                  // cmp r11, r9
        var done = a.Short(0x73);                               // jae done
        a.B(0x43, 0x8A, 0x14, 0x1A);                            // mov dl, [r10+r11]
        a.B(0x43, 0x88, 0x54, 0x18, TextOffset);                // mov [r8+r11+0x20], dl
        a.B(0x49, 0xFF, 0xC3);                                  // inc r11
        a.Back(0xEB, loop);                                     // jmp loop
        a.Land(done);
        a.B(0x0F, 0xB6, 0x95).I32(s.FrameSwap);                 // movzx edx, byte [rbp+swap]
        a.B(0x41, 0x89, 0x50, 0x0C);                            // mov [r8+0xC], edx
        a.B(0x8B, 0x50, 0x08);                                  // mov edx, [rax+8]
        a.B(0x41, 0x89, 0x50, 0x10);                            // mov [r8+0x10], edx       (sequence at the end)
        a.Land(skip);
        a.B(displaced ?? LabelDisplaced(s));                    // the instructions the jump covers
        a.Jmp(back);
        return a.ToArray();
    }

    private void Hook(Sites s)
    {
        if (_ctx == null)
            return;
        var slot = (long)_slot;
        var startAt = _mem.ImageBase + s.HookStart;
        var labelAt = _mem.ImageBase + s.HookLabel;
        var here = new byte[LabelDisplacedB.Length];
        _mem.ReadBytes(labelAt, here);
        var labelDisplaced = LabelDisplaced(s, here);
        var startCave = _ctx.Memory.WriteCodeCave("start", 64, at => BuildStartCave(at, slot, s, startAt + StartDisplaced.Length));
        var labelCave = _ctx.Memory.WriteCodeCave("label", 160, at => BuildLabelCave(at, slot, s, labelAt + labelDisplaced.Length, labelDisplaced));
        if (startCave == 0 || labelCave == 0)
        {
            Status = "ChaosGate refused the code cave (see the overlay log)";
            return;
        }
        // The label hook first: it only copies, so it is harmless on its own.
        _labelPatch = _ctx.Memory.PatchCode(labelAt, labelDisplaced.AsSpan(0, 5), Jump(labelAt, labelCave));
        _startPatch = _labelPatch == null ? null : _ctx.Memory.PatchCode(startAt, StartDisplaced.AsSpan(0, 5), Jump(startAt, startCave));
        if (_labelPatch == null || _startPatch == null)
        {
            _labelPatch?.Dispose();
            _labelPatch = null;
            Status = "ChaosGate refused the hook (see the overlay log)";
            return;
        }
        Status = "waiting for the shortcut prompt (enter a town or field)";
        _ctx.Log.Info($"shortcut prompt at +0x{s.Function:X}, hooked at +0x{s.HookStart - s.Function:X} and +0x{s.HookLabel - s.Function:X}; "
            + $"table +0x{s.Table:X}, set +0x{s.Set:X}, page +0x{s.Page:X}, shoulder +0x{s.Combo:X}");
    }

    private static byte[] Jump(nint from, nint to)
    {
        var j = new byte[5];
        j[0] = 0xE9;
        BinaryPrimitives.WriteInt32LittleEndian(j.AsSpan(1), (int)((long)to - ((long)from + 5)));
        return j;
    }

    public void Dispose()
    {
        Hide = false;
        _startPatch?.Dispose();
        _startPatch = null;
        _labelPatch?.Dispose();
        _labelPatch = null;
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
                Hook(s);
            }
            else
                Status = "not supported on this client: " + (_findError ?? "unknown");
        }
        if (Hooked && Status.StartsWith("waiting") && State != 0)
            Status = "working";
    }

    // ---- Reading the state ----------------------------------------------------------------------------------------

    /// <summary>The whole shortcut table and where the prompt is, read from the state.</summary>
    public sealed class Snapshot
    {
        public byte[] Table = new byte[EntrySize * EntryCount];
        public int Set, Page, Combo, Sp;
        public byte[] Press = new byte[4];
    }

    public bool Read(Snapshot snap)
    {
        var s = Found;
        var state = State;
        if (s == null || state == 0)
            return false;
        if (_mem.ReadBytes(state + s.Table, snap.Table) != snap.Table.Length)
            return false;
        Span<byte> q = stackalloc byte[8];
        if (_mem.ReadBytes(state + s.Set, q) != 8)
            return false;
        snap.Set = (int)Math.Clamp(BinaryPrimitives.ReadInt64LittleEndian(q), 0, 2);
        if (_mem.ReadBytes(state + s.Page, q) != 8)
            return false;
        snap.Page = (int)Math.Clamp(BinaryPrimitives.ReadInt64LittleEndian(q), 0, 1);
        if (_mem.ReadBytes(state + s.Combo, q) != 8)
            return false;
        snap.Combo = (int)Math.Clamp(BinaryPrimitives.ReadInt64LittleEndian(q), 0, 3);
        if (_mem.ReadBytes(state + s.Sp, q[..2]) == 2)
            snap.Sp = BinaryPrimitives.ReadInt16LittleEndian(q);
        _mem.ReadBytes(state + s.Press, snap.Press);
        return true;
    }

    /// <summary>Table index of a shortcut, as the game works it out.</summary>
    public static int Index(int set, int page, int combo, int slot) => set * 32 + page * 16 + combo * 4 + slot;

    /// <summary>The table slot a button position shows: with the confirm and cancel swap on, the right and bottom
    /// buttons trade places.</summary>
    public static int SlotOf(int button, bool swap) => !swap ? button : button switch { 0 => 3, 3 => 0, _ => button };
}
