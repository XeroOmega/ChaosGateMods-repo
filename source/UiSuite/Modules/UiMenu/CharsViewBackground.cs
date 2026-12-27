using System.Runtime.InteropServices;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// Character select's 3D view (the picture your character stands in) is first filled with a flat grey, the same grey
/// quad the PS2 original clears its model buffer with. The client keeps it as a record in a command list it builds
/// once (in its heap, not its code): a record (kind 3, size 0x18, a sequence number n, tag 0x8075) holding the quad's four corner
/// colours <c>0x80736E64</c> (0xAABBGGRR), then, a few entries on, records n+1 and n+2 (the quad's corners). With the four alphas set to 0
/// the view is see-through, so only the character is drawn. The list is read each time character select opens, so a
/// change shows from the next time it opens (UI Suite makes it before, on the login box and the World screen).
/// <para>Found by reading (the framework's guarded reads) on a worker thread; written only through the framework's
/// guarded compare-exchange, each colour only while it still holds the value expected.</para>
/// </summary>
internal sealed partial class CharsViewBackground
{
    private const uint Grey = 0x80736E64, Clear = 0x00736E64;
    // A record header: kind, size, sequence number (it varies with what was made before), 0x8075.
    private static readonly byte[] ColourStart = { 0x64, 0x6E, 0x73 };
    private static readonly byte[] CornerBytes =
    {
        0x00, 0x10, 0x42, 0xFD, 0x00, 0x00, 0x00, 0xF0, 0x42, 0xFD, 0x00, 0x00, 0x00, 0x10, 0xBE, 0x02,
    };
    private const int ColoursAt = 8, Window = 224;
    private const long MaxRegion = 64L << 20;

    private readonly GameMemory _mem;
    private nint _at;
    private bool _cleared;
    private Task<nint>? _scan;
    private double _scanAt = double.NegativeInfinity;
    private int _scans;

    public string Status { get; private set; } = "";

    public CharsViewBackground(GameMemory mem) => _mem = mem;

    /// <summary>Called every frame: clear (true) or the game's grey (false).</summary>
    public void Tick(bool clear, double now)
    {
        if (_scan is { IsCompleted: true } s)
        {
            _scan = null;
            _at = s.IsCompletedSuccessfully ? s.Result : 0;
            _scans++;
            if (_at == 0)
                Status = "character select's grey picture behind the character isn't in memory yet (looked "
                         + $"{_scans} time{(_scans == 1 ? "" : "s")}; it's made the first time character select opens)";
        }
        if (_at != 0 && !Holds(_at))
        {
            _at = 0;
            _cleared = false;
        }
        if (_at == 0)
        {
            if (clear && _scan == null && now - _scanAt > Math.Min(5 + 5 * _scans, 30))
            {
                _scanAt = now;
                var mem = _mem;
                _scan = Task.Run(() => Find(mem));
            }
            return;
        }
        if (clear == _cleared)
            return;
        var from = clear ? Grey : Clear;
        var to = clear ? Clear : Grey;
        var done = 0;
        for (var i = 0; i < 4; i++)
        {
            var c = _at + ColoursAt + 4 * i;
            if (_mem.CompareExchange(c, to, from, out var seen) && seen == from || seen == to)
                done++;
        }
        _cleared = clear;
        Status = done == 4
            ? clear
                ? $"character select's grey picture behind the character is see-through (at 0x{_at:X}; from the next time character select opens)"
                : "character select's grey picture behind the character is back (from the next time character select opens)"
            : $"character select's grey picture: only {done} of its 4 corners could be changed";
    }

    /// <summary>Put the grey back (on unload), if it was cleared.</summary>
    public void Restore()
    {
        if (_at != 0 && _cleared && Holds(_at))
            for (var i = 0; i < 4; i++)
                _mem.CompareExchange(_at + ColoursAt + 4 * i, Grey, Clear, out _);
        _cleared = false;
    }

    /// <summary>The record is still there: its header, the next two records, and colours that are ours or the game's.</summary>
    private bool Holds(nint at)
    {
        Span<byte> b = stackalloc byte[Window];
        if (_mem.ReadBytes(at, b) != b.Length)
            return false;
        return Matches(b, 0);
    }

    private static bool Header(ReadOnlySpan<byte> b, int o, byte kind, byte size, byte seq) =>
        b[o] == kind && b[o + 1] == 0 && b[o + 2] == size && b[o + 3] == 0 && b[o + 4] == seq && b[o + 5] == 0
        && b[o + 6] == 0x75 && b[o + 7] == 0x80;

    /// <summary>At <paramref name="o"/>: record (3, 0x18, n) with the four colours, then within a few entries records
    /// (3, 0x18, n+1) and (3, 0x10, n+2), the last holding the quad's corners.</summary>
    private static bool Matches(ReadOnlySpan<byte> b, int o)
    {
        if (o < 0 || o + Window > b.Length)
            return false;
        var seq = b[o + 4];
        if (seq > 0xFD || !Header(b, o, 3, 0x18, seq))
            return false;
        for (var i = 0; i < 4; i++)
        {
            var c = MemoryMarshal.Read<uint>(b.Slice(o + ColoursAt + 4 * i, 4));
            if (c != Grey && c != Clear)
                return false;
        }
        var next = -1;
        for (var k = o + 24; k + 8 <= o + Window; k += 8)
            if (next < 0 && Header(b, k, 3, 0x18, (byte)(seq + 1)))
                next = k;
            else if (next >= 0 && Header(b, k, 3, 0x10, (byte)(seq + 2)))
                return k + 8 + CornerBytes.Length <= b.Length && b.Slice(k + 8, CornerBytes.Length).SequenceEqual(CornerBytes);
        return false;
    }

    private static nint Find(GameMemory mem)
    {
        const int Chunk = 1 << 20;
        var buf = new byte[Chunk + 256];
        var size = Marshal.SizeOf<MemoryBasicInformation>();
        nint at = 0x10000;
        while (at < unchecked((nint)0x7FFF_FFFF_0000))
        {
            if (VirtualQuery(at, out var m, size) == 0)
                break;
            var end = m.BaseAddress + m.RegionSize;
            if (end <= at)
                break;
            const uint Commit = 0x1000, Private = 0x20000, ReadWrite = 0x04, Guard = 0x100;
            if (m.State == Commit && m.Type == Private && (m.Protect & 0xFF) == ReadWrite && (m.Protect & Guard) == 0
                && m.RegionSize <= MaxRegion)
            {
                for (var p = m.BaseAddress; p < end; p += Chunk)
                {
                    var want = (int)Math.Min(Chunk + 256, end - p);
                    var got = mem.ReadBytes(p, buf.AsSpan(0, want));
                    var span = buf.AsSpan(0, got);
                    for (var o = span.IndexOf(ColourStart); o >= 0;)
                    {
                        var h = o - ColoursAt;
                        if (h >= 0 && ((long)p + h) % 8 == 0 && Matches(span, h))
                            return p + h;
                        var n = span[(o + 1)..].IndexOf(ColourStart);
                        o = n < 0 ? -1 : o + 1 + n;
                    }
                }
            }
            at = end;
        }
        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryBasicInformation
    {
        public nint BaseAddress, AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nint RegionSize;
        public uint State, Protect, Type;
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint VirtualQuery(nint address, out MemoryBasicInformation info, nint length);
}
