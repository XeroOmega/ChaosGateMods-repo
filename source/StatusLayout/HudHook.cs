using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ChaosGate;

namespace StatusLayout;

/// <summary>Reads memory; the game's memory through ChaosGate, or a saved exe in tests.</summary>
internal interface IImage
{
    nint ImageBase { get; }
    int ReadBytes(nint addr, Span<byte> dest);
}

internal sealed class GameImage(GameMemory m) : IImage
{
    public nint ImageBase => m.ImageBase;
    public int ReadBytes(nint addr, Span<byte> dest) => m.ReadBytes(addr, dest);
}

/// <summary>A place just before a call to the HUD draw function where a jump can go: <see cref="Start"/> and the
/// instructions it moves into the cave (<see cref="Length"/> bytes, all within one aligned 8-byte block).</summary>
internal readonly record struct HookSite(int Start, int Length, int Call);

/// <summary>
/// Gets the game's HUD object without one of ChaosGate's four memory watch slots (Custom HUD needs one, and other
/// plugins take the rest). Just before each call to the HUD draw function, a few register moves are moved into a code
/// cave that also writes down the HUD pointer (rcx) and counts the call, then goes back. Nothing else changes: the
/// game runs the same instructions, the draw function's entry is left alone (Custom HUD watches it), and it is read-only
/// as far as the game is concerned.
/// </summary>
internal static unsafe class HudHook
{
    /// <summary>The instructions allowed in the moved bytes: plain register moves and rbp-relative loads and leas,
    /// which run the same anywhere. (bytes, length, whether it writes rcx).</summary>
    private static readonly (byte[] Prefix, int Length, bool Rcx)[] Moves =
    {
        (new byte[] { 0x48, 0x89, 0xF9 }, 3, true),   // mov rcx, rdi
        (new byte[] { 0x48, 0x89, 0xF1 }, 3, true),   // mov rcx, rsi
        (new byte[] { 0x48, 0x89, 0xD9 }, 3, true),   // mov rcx, rbx
        (new byte[] { 0x49, 0x89, 0xF0 }, 3, false),  // mov r8, rsi
        (new byte[] { 0x49, 0x89, 0xD8 }, 3, false),  // mov r8, rbx
        (new byte[] { 0x49, 0x89, 0xF8 }, 3, false),  // mov r8, rdi
        (new byte[] { 0x48, 0x89, 0xDA }, 3, false),  // mov rdx, rbx
        (new byte[] { 0x48, 0x89, 0xF2 }, 3, false),  // mov rdx, rsi
        (new byte[] { 0x4C, 0x8D, 0x4D }, 4, false),  // lea r9, [rbp+d8]
        (new byte[] { 0x4C, 0x8D, 0x8D }, 7, false),  // lea r9, [rbp+d32]
        (new byte[] { 0x48, 0x8D, 0x55 }, 4, false),  // lea rdx, [rbp+d8]
        (new byte[] { 0x48, 0x8D, 0x95 }, 7, false),  // lea rdx, [rbp+d32]
        (new byte[] { 0x4C, 0x8D, 0x45 }, 4, false),  // lea r8, [rbp+d8]
        (new byte[] { 0x4C, 0x8D, 0x85 }, 7, false),  // lea r8, [rbp+d32]
        (new byte[] { 0x4C, 0x8B, 0x45 }, 4, false),  // mov r8, [rbp+d8]
        (new byte[] { 0x4C, 0x8B, 0x85 }, 7, false),  // mov r8, [rbp+d32]
    };

    private static (int Length, bool Rcx) Decode(ReadOnlySpan<byte> code, int at)
    {
        foreach (var (p, len, rcx) in Moves)
            if (at + len <= code.Length && code.Slice(at, p.Length).SequenceEqual(p))
                return (len, rcx);
        return (0, false);
    }

    /// <summary>Every call to <paramref name="target"/> in .text with a usable place before it.</summary>
    public static List<HookSite> Find(IImage img, int target, out string why)
    {
        var sites = new List<HookSite>();
        var (textRva, code) = ReadText(img);
        if (code.Length == 0)
        {
            why = "the client exe could not be read";
            return sites;
        }
        var calls = 0;
        for (var i = 16; i + 5 <= code.Length; i++)
        {
            if (code[i] != 0xE8 || textRva + i + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(i + 1)) != target)
                continue;
            calls++;
            if (Pick(code, i) is { } s)
                sites.Add(new HookSite(textRva + s.Start, s.Length, textRva + i));
        }
        why = calls == 0 ? "the HUD draw is never called directly in this client"
            : sites.Count == 0 ? "the calls to the HUD draw have no place this version can hook" : "";
        return sites;
    }

    /// <summary>Instructions from some start up to the call, all known moves; then the first 5-8 bytes of them that fit
    /// one aligned 8-byte block, after which nothing up to the call changes rcx again.</summary>
    private static (int Start, int Length)? Pick(byte[] code, int call)
    {
        for (var start = call - 3; start >= call - 24; start--)
        {
            var steps = new List<(int At, int Len, bool Rcx)>();
            var at = start;
            while (at < call)
            {
                var (len, rcx) = Decode(code, at);
                if (len == 0)
                    break;
                steps.Add((at, len, rcx));
                at += len;
            }
            if (at != call)
                continue;
            for (var first = 0; first < steps.Count; first++)
            {
                int s = steps[first].At, total = 0, k = first;
                while (k < steps.Count && total < 5)
                    total += steps[k++].Len;
                if (total is < 5 or > 8 || (s & 7) + total > 8)
                    continue;
                // rcx must hold the HUD pointer when the cave reads it and keep it up to the call.
                var rcxBefore = steps.Take(k).Any(x => x.Rcx);
                var rcxAfter = steps.Skip(k).Any(x => x.Rcx);
                if (rcxBefore && !rcxAfter)
                    return (s, total);
            }
        }
        return null;
    }

    private static (int Rva, byte[] Code) ReadText(IImage img)
    {
        var b = img.ImageBase;
        Span<byte> dos = stackalloc byte[0x40];
        if (img.ReadBytes(b, dos) != dos.Length)
            return (0, Array.Empty<byte>());
        var nt = b + BinaryPrimitives.ReadInt32LittleEndian(dos[0x3c..]);
        Span<byte> fh = stackalloc byte[0x18];
        img.ReadBytes(nt, fh);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(fh[6..]);
        int optSize = BinaryPrimitives.ReadUInt16LittleEndian(fh[0x14..]);
        var sec = new byte[count * 40];
        img.ReadBytes(nt + 0x18 + optSize, sec);
        for (var i = 0; i < count; i++)
        {
            var s = sec.AsSpan(i * 40, 40);
            if (System.Text.Encoding.ASCII.GetString(s[..8]).TrimEnd('\0') != ".text")
                continue;
            var rva = BinaryPrimitives.ReadInt32LittleEndian(s[12..]);
            var size = BinaryPrimitives.ReadInt32LittleEndian(s[8..]);
            var buf = new byte[size];
            for (var o = 0; o < size; o += 1 << 20)
                img.ReadBytes(b + rva + o, buf.AsSpan(o, Math.Min(1 << 20, size - o)));
            return (rva, buf);
        }
        return (0, Array.Empty<byte>());
    }

    // push rax ; movabs rax, slot ; mov [rax], rcx ; inc qword [rax+8] ; pop rax
    // rax is kept, so whatever runs after the cave (and any later client's moves) sees it unchanged.
    private static readonly byte[] Record = { 0x50, 0x48, 0xB8, 0, 0, 0, 0, 0, 0, 0, 0, 0x48, 0x89, 0x08, 0x48, 0xFF, 0x40, 0x08, 0x58 };

    /// <summary>The cave: the moved instructions, the record, and a jump back.</summary>
    public static byte[] BuildCave(nint at, ReadOnlySpan<byte> moved, long slot, nint back)
    {
        var c = new List<byte>(moved.ToArray());
        var rec = (byte[])Record.Clone();
        BinaryPrimitives.WriteInt64LittleEndian(rec.AsSpan(3), slot);
        c.AddRange(rec);
        c.Add(0xE9);
        c.AddRange(BitConverter.GetBytes((int)((long)back - ((long)at + c.Count + 4))));
        return c.ToArray();
    }
}

/// <summary>The installed hooks and the two numbers they write: the HUD pointer and a call count.</summary>
internal sealed unsafe class HudHooks : IDisposable
{
    private readonly long* _slot;
    private readonly List<CodePatch> _patches = new();

    public HudHooks()
    {
        // The same block across hot reloads, so the caves' bytes match and ChaosGate hands back the same caves.
        const string key = "StatusLayout.HudSlot";
        if (AppDomain.CurrentDomain.GetData(key) is long existing && existing != 0)
            _slot = (long*)existing;
        else
        {
            _slot = (long*)NativeMemory.AllocZeroed(16);
            AppDomain.CurrentDomain.SetData(key, (long)_slot);
        }
    }

    public nint Hud => (nint)Volatile.Read(ref _slot[0]);
    public long Calls => Volatile.Read(ref _slot[1]);
    public int Count => _patches.Count;

    /// <summary>Puts a hook at each site; returns why none went in, or "".</summary>
    public string Install(PluginContext ctx, IReadOnlyList<HookSite> sites)
    {
        var mem = ctx.Memory;
        var why = "";
        for (var i = 0; i < sites.Count; i++)
        {
            var s = sites[i];
            var at = mem.ImageBase + s.Start;
            var moved = new byte[s.Length];
            if (mem.ReadBytes(at, moved) != moved.Length)
                continue;
            var back = at + s.Length;
            var cave = mem.WriteCodeCave("hud" + i, s.Length + 19 + 5, a => HudHook.BuildCave(a, moved, (long)_slot, back));
            if (cave == 0)
            {
                why = "ChaosGate refused the code cave (see the overlay log)";
                continue;
            }
            var jump = new byte[s.Length];
            jump[0] = 0xE9;
            BitConverter.GetBytes((int)((long)cave - ((long)at + 5))).CopyTo(jump, 1);
            for (var k = 5; k < jump.Length; k++)
                jump[k] = 0x90;
            var patch = mem.PatchCode(at, moved, jump);
            if (patch == null)
            {
                why = "ChaosGate refused the hook (see the overlay log)";
                continue;
            }
            _patches.Add(patch);
            ctx.Log.Info($"HUD hook at +0x{s.Start:X} ({s.Length} bytes) before the call at +0x{s.Call:X}");
        }
        return _patches.Count > 0 ? "" : why;
    }

    public void Dispose()
    {
        foreach (var p in _patches)
            p.Dispose();
        _patches.Clear();
    }
}
