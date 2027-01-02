using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ChaosGate;

namespace MouseLook;

/// <summary>Feeds mouse turns and tilts into the game's camera INSIDE its own update: a small cave before each call
/// to the camera update takes what is pending (atomically) and adds it to the camera's angles. Every game frame gets
/// exactly what arrived, nothing is lost to a write racing the game's own, and the game draws it in step.
/// The calls are hooked, not the function's start, so other mods that look for or patch the start still work
/// (the cave goes on at the start itself). ChaosGate writes code only inside one aligned 8-byte block: only the
/// rel32 bytes that change are written, and a call whose changed bytes would cross a block goes through a 5-byte
/// stub in the game's int3 padding (never run; checked still int3 before writing).</summary>
internal sealed unsafe class CameraFeed : IDisposable
{
    // Slot: [0] camera address (the cave adds only for it), [8] pending turn (int32), [12] pending tilt (int32).
    private const int CamAt = 0, TurnAt = 8, TiltAt = 12;
    private readonly GameMemory _mem;
    private readonly byte* _slot;
    private readonly List<CodePatch> _patches = new();
    private readonly int _angles, _tiltMin, _tiltMax;

    public bool Active => _patches.Count > 0 && _patches.All(p => p.Active);
    public string Status { get; private set; } = "not installed";

    public CameraFeed(GameMemory mem, int angles, int tiltMin, int tiltMax)
    {
        _mem = mem;
        (_angles, _tiltMin, _tiltMax) = (angles, tiltMin, tiltMax);
        _slot = (byte*)NativeMemory.AllocZeroed(64);
    }

    public void SetCamera(nint cam) => Volatile.Write(ref *(long*)(_slot + CamAt), cam);

    /// <summary>Adds to what the next camera update takes.</summary>
    public void Add(int turn, int tilt)
    {
        if (turn != 0)
            Interlocked.Add(ref *(int*)(_slot + TurnAt), turn);
        if (tilt != 0)
            Interlocked.Add(ref *(int*)(_slot + TiltAt), tilt);
    }

    /// <summary>Drops what is still pending (mouse look stopped).</summary>
    public void Clear()
    {
        Interlocked.Exchange(ref *(int*)(_slot + TurnAt), 0);
        Interlocked.Exchange(ref *(int*)(_slot + TiltAt), 0);
    }

    public bool Install(nint fn)
    {
        if (Active)
            return true;
        var calls = CallsTo(fn);
        if (calls.Count == 0)
        {
            Status = "the camera update's calls were not found";
            return false;
        }
        var cave = _mem.WriteCodeCave("mouselook-camera-feed", 128, c => BuildCave(c, fn));
        if (cave == 0)
        {
            Status = "ChaosGate gave no room for the camera feed";
            return false;
        }
        var done = new List<CodePatch>();
        foreach (var site in calls)
        {
            var rel = new byte[4];
            if (_mem.ReadBytes(site + 1, rel) != 4 || site + 5 + BinaryPrimitives.ReadInt32LittleEndian(rel) != fn)
                return Fail(done, "a camera call changed while hooking");
            CodePatch? stubPatch = null;
            nint to = cave;
            if (!OneBlock(site, rel, to, out _, out _, out _))
            {
                var stub = FindStub(site, rel, fn);
                if (stub == 0 || _mem.PatchCode(stub, new byte[] { 0xCC, 0xCC, 0xCC, 0xCC, 0xCC }, Jump(stub, cave)) is not { } sp)
                    return Fail(done, "no room for a camera call's stub");
                stubPatch = sp;
                to = stub;
            }
            OneBlock(site, rel, to, out var from, out var count, out var nrel);
            var p = _mem.PatchCode(site + 1 + from, rel[from..(from + count)], nrel[from..(from + count)]);
            if (p == null)
            {
                stubPatch?.Dispose();
                return Fail(done, "ChaosGate refused a camera call's hook");
            }
            // The call first, then its stub: taken out in this order, a call never lands on an int3.
            done.Add(p);
            if (stubPatch != null)
                done.Add(stubPatch);
        }
        _patches.AddRange(done);
        _text = null;
        Status = $"in the game's camera update ({calls.Count} calls)";
        return true;
    }

    private bool Fail(List<CodePatch> done, string why)
    {
        foreach (var q in done)
            q.Dispose();
        _text = null;
        Status = why;
        return false;
    }

    private byte[] BuildCave(nint at, nint fn)
    {
        var b = new List<byte>();
        void B(params byte[] x) => b.AddRange(x);
        void I32(int v) { var t = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(t, v); b.AddRange(t); }
        void I64(long v) { var t = new byte[8]; BinaryPrimitives.WriteInt64LittleEndian(t, v); b.AddRange(t); }
        // rcx = the camera (this). rax, r10, r11 and the flags are free at a call.
        B(0x49, 0xBB); I64((long)_slot);                       // mov r11, slot
        B(0x49, 0x3B, 0x0B);                                   // cmp rcx, [r11]
        B(0x75, 0x00); var skip = b.Count - 1;                 // jne go
        B(0x31, 0xC0);                                         // xor eax, eax
        B(0x41, 0x87, 0x43, TurnAt);                           // xchg [r11+8], eax     (locked by itself)
        B(0x66, 0x01, 0x81); I32(_angles);                     // add word [rcx+angles], ax   (turn wraps)
        B(0x31, 0xC0);                                         // xor eax, eax
        B(0x41, 0x87, 0x43, TiltAt);                           // xchg [r11+12], eax
        B(0x85, 0xC0);                                         // test eax, eax
        B(0x74, 0x00); var noTilt = b.Count - 1;               // jz go
        B(0x44, 0x0F, 0xBF, 0x91); I32(_angles + 2);           // movsx r10d, word [rcx+angles+2]
        B(0x41, 0x01, 0xC2);                                   // add r10d, eax
        B(0xB8); I32(_tiltMin);                                // mov eax, min
        B(0x44, 0x39, 0xD0);                                   // cmp eax, r10d
        B(0x44, 0x0F, 0x4F, 0xD0);                             // cmovg r10d, eax
        B(0xB8); I32(_tiltMax);                                // mov eax, max
        B(0x44, 0x39, 0xD0);                                   // cmp eax, r10d
        B(0x44, 0x0F, 0x4C, 0xD0);                             // cmovl r10d, eax
        B(0x66, 0x44, 0x89, 0x91); I32(_angles + 2);           // mov word [rcx+angles+2], r10w
        var go = b.Count;
        b[skip] = (byte)(go - (skip + 1));
        b[noTilt] = (byte)(go - (noTilt + 1));
        B(Jump(at + go, fn));                                  // jmp the camera update's start
        return b.ToArray();
    }

    private static byte[] Jump(nint from, nint to)
    {
        var j = new byte[5];
        j[0] = 0xE9;
        BinaryPrimitives.WriteInt32LittleEndian(j.AsSpan(1), (int)((long)to - ((long)from + 5)));
        return j;
    }

    // ---- Finding the calls and the stubs ----------------------------------------------------------------------------
    private byte[]? _text;
    private nint _textAt;

    private bool LoadText()
    {
        if (_text != null)
            return true;
        var img = _mem.ImageBase;
        var hdr = new byte[0x1000];
        if (_mem.ReadBytes(img, hdr) != hdr.Length)
            return false;
        var nt = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x3C));
        if (nt is <= 0 or > 0xE00)
            return false;
        int n = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(nt + 6)), opt = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(nt + 20));
        for (var i = 0; i < n && nt + 24 + opt + 40 * i + 40 <= hdr.Length; i++)
        {
            var sh = hdr.AsSpan(nt + 24 + opt + 40 * i);
            int vsize = BinaryPrimitives.ReadInt32LittleEndian(sh[8..]), va = BinaryPrimitives.ReadInt32LittleEndian(sh[12..]);
            if (!sh[..5].SequenceEqual(".text"u8) || vsize is <= 0 or > 0x8000000)
                continue;
            var buf = new byte[vsize];
            if (_mem.ReadBytes(img + va, buf) != buf.Length)
                return false;
            (_text, _textAt) = (buf, img + va);
            return true;
        }
        return false;
    }

    private List<nint> CallsTo(nint fn)
    {
        var list = new List<nint>();
        if (!LoadText())
            return list;
        var code = _text!;
        for (var o = 0; o + 5 <= code.Length; o++)
            if (code[o] == 0xE8 && _textAt + o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1)) == fn)
                list.Add(_textAt + o);
        return list;
    }

    private static bool OneBlock(nint site, byte[] rel, nint to, out int from, out int count, out byte[] nrel)
    {
        nrel = new byte[4];
        from = count = 0;
        var d = (long)to - ((long)site + 5);
        if (d is < int.MinValue or > int.MaxValue)
            return false;
        BinaryPrimitives.WriteInt32LittleEndian(nrel, (int)d);
        int first = -1, last = -1;
        for (var i = 0; i < 4; i++)
            if (rel[i] != nrel[i])
            {
                if (first < 0)
                    first = i;
                last = i;
            }
        if (first < 0)
            return false;
        (from, count) = (first, last - first + 1);
        return ((long)site + 1 + first) >> 3 == ((long)site + 1 + last) >> 3;
    }

    private nint FindStub(nint site, byte[] rel, nint fn)
    {
        if (!LoadText())
            return 0;
        var code = _text!;
        var at = (int)(fn - _textAt);
        for (var dist = 16; dist < 0x1000000; dist++)
            foreach (var o in new[] { at - dist, at + dist })
            {
                if (o < 1 || o + 5 > code.Length || (o & 7) > 3 || code[o - 1] != 0xCC
                    || code[o] != 0xCC || code[o + 1] != 0xCC || code[o + 2] != 0xCC || code[o + 3] != 0xCC || code[o + 4] != 0xCC)
                    continue;
                var stub = _textAt + o;
                var b = new byte[5];
                if (OneBlock(site, rel, stub, out _, out _, out _) && _mem.ReadBytes(stub, b) == 5 && b.All(x => x == 0xCC))
                    return stub;
            }
        return 0;
    }

    public void Dispose()
    {
        foreach (var p in _patches)
            p.Dispose();
        _patches.Clear();
        // The slot stays allocated: a game thread may still be inside the cave reading it.
    }
}
