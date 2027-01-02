using System.Runtime.InteropServices;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// Character select's parchment (the texture behind the character, which carries the video under the model) scrolls
/// diagonally and pulses in brightness: the client plays it from tracks in the same command list as the view's grey
/// (records kind / size / sequence number / 0x8075, see <see cref="CharsViewBackground"/>). While the video plays
/// under the character they are held still, so each texel stays at one place on screen:
/// <list type="bullet">
/// <item>the scroll: a record (3, 0x10, n) going from 0 to +1 over 1000 frames (across) and the next one (3, 0x10, n+1)
/// from 0 to -1 (down); their ends are set to 0, so the texture stays where it starts;</item>
/// <item>the brightness: a record (5, 0x0C, m) with five keys pulsing 0.5 / 0.65, right after a record (5, 0x08, m-1)
/// holding a fade table (F8 F8 F8 00, FF FF FF 0B ...); its keys are set to 1 (the texture's own colours) with flat
/// tangents.</item>
/// <item>its size: the quad (the whole 3D view, the picture's width and the window's height) has UVs 0 to 511 times
/// 1/256, the texture twice each way; with 255 it holds the texture once, so nothing repeats behind the character.</item>
/// </list>
/// The client keeps more than one copy of these lists, so every match is held. Read on a worker thread; every write is
/// the framework's guarded compare-exchange, only while the value is still the game's (or ours), and put back after.
/// </summary>
internal sealed partial class CharsBackdropFreeze
{
    private const uint One = 0x3F800000, MinusOne = 0xBF800000, Zero = 0, Half = 0x3F000000, Pulse = 0x3F266666,
        Up = 0x3E199998, Down = 0xBE199998;
    private const long MaxRegion = 64L << 20;
    private static readonly byte[] ScrollAnchor = { 0x00, 0xE8, 0x03, 0x00, 0x00, 0x00, 0x00, 0x80 };
    private static readonly byte[][] PulseAnchors =
    {
        new byte[] { 0x00, 0xFA, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3F },
        new byte[] { 0x00, 0xFA, 0x00, 0x00, 0x00, 0x00, 0x80, 0x3F },
    };
    private static readonly byte[] FadeTable = { 0xF8, 0xF8, 0xF8, 0x00, 0xFF, 0xFF, 0xFF, 0x0B };
    // The parchment's quad (MDL_xwbback01 in the loaded title file): 16-bit UVs (511, 0), (0, 0), (511, 511), (0, 511)
    // in the unpacked vertex lists the game builds the quad's vertices from (character select opening, or the scroll
    // changing): a list (3, 0x18, k) of four 0x80808080 colours and 24 bytes more, then (3, 0x18, k+1) with the UVs (k
    // differs from one session to the next: 5, 0x1C). The game takes them times 1/256, so the quad (the whole 3D view)
    // holds the texture twice each way; 255 holds it once. The model file's own copy (no list headers) isn't read and is
    // left alone.
    private static readonly byte[] QuadUvGameBytes = { 0xFF, 0x01, 0, 0, 0, 0, 0, 0, 0xFF, 0x01, 0xFF, 0x01, 0, 0, 0xFF, 0x01 };
    private static readonly byte[] QuadUvOnceBytes = { 0xFF, 0x00, 0, 0, 0, 0, 0, 0, 0xFF, 0x00, 0xFF, 0x00, 0, 0, 0xFF, 0x00 };
    private static readonly byte[] QuadMiddle = { 0, 0, 0x40, 1, 0, 0, 0x40, 1, 0, 0, 0x40, 0, 0, 0, 0x40, 0 };
    private static readonly uint[] QuadUvGame = { 0x000001FF, 0, 0x01FF01FF, 0x01FF0000 };
    private static readonly uint[] QuadUvOnce = { 0x000000FF, 0, 0x00FF00FF, 0x00FF0000 };

    private readonly record struct Site(nint At, uint Game, uint Still);

    private readonly GameMemory _mem;
    private Site[] _sites = Array.Empty<Site>();
    private int _scrolls, _pulses, _quads;
    private bool _held;
    private Task<(Site[] Sites, int Scrolls, int Pulses, int Quads)>? _scan;
    private double _scanAt = double.NegativeInfinity, _checkAt;
    private int _scans;

    public string Status { get; private set; } = "";
    /// <summary>The parchment is held still (every site found holds our value).</summary>
    public bool Still => _held && _sites.Length > 0;

    public CharsBackdropFreeze(GameMemory mem) => _mem = mem;

    /// <summary>Called every frame: hold the parchment still (true) or let the game play it (false).
    /// <paramref name="soon"/>: character select is open, so look for the lists every second until they're found
    /// (they're made when it first opens).</summary>
    public void Tick(bool hold, double now, bool soon)
    {
        if (_scan is { IsCompleted: true } s)
        {
            _scan = null;
            _scans++;
            if (s.IsCompletedSuccessfully && s.Result.Scrolls > 0 && s.Result.Pulses > 0 && s.Result.Quads > 0)
            {
                (_sites, _scrolls, _pulses, _quads) = s.Result;
                _held = false;
            }
            else
                Status = "the scroll of character select's parchment isn't in memory yet (looked "
                         + $"{_scans} time{(_scans == 1 ? "" : "s")}; it's made the first time character select opens)";
        }
        if (_sites.Length > 0 && now - _checkAt > 1.0)
        {
            _checkAt = now;
            if (!_sites.All(Holds))
            {
                _sites = Array.Empty<Site>();
                _held = false;
            }
        }
        if (_sites.Length == 0)
        {
            if (hold && _scan == null && now - _scanAt > (soon ? 1 : Math.Min(3 + 3 * _scans, 20)))
            {
                _scanAt = now;
                var mem = _mem;
                _scan = Task.Run(() => Find(mem));
            }
            return;
        }
        if (hold == _held)
            return;
        var done = 0;
        foreach (var site in _sites)
        {
            var (from, to) = hold ? (site.Game, site.Still) : (site.Still, site.Game);
            if (_mem.CompareExchange(site.At, to, from, out var seen) && seen == from || seen == to)
                done++;
        }
        _held = hold;
        Status = done == _sites.Length
            ? hold
                ? $"character select's parchment is held still for the video ({_scrolls} scroll{(_scrolls == 1 ? "" : "s")}, "
                  + $"{_pulses} brightness track{(_pulses == 1 ? "" : "s")}, {_quads} cop{(_quads == 1 ? "y" : "ies")} of its quad holding it once)"
                : "character select's parchment moves as the game plays it"
            : $"character select's parchment: only {done} of its {_sites.Length} values could be changed";
    }

    /// <summary>Forget the lists found (given back to the game first) and look again: character creation makes its own
    /// when it opens, next to character select's.</summary>
    public void Rescan()
    {
        Restore();
        _sites = Array.Empty<Site>();
        _scanAt = -10;
        _scans = 0;
    }

    /// <summary>Let the game play it again (on unload).</summary>
    public void Restore()
    {
        if (_held)
            foreach (var site in _sites)
                _mem.CompareExchange(site.At, site.Game, site.Still, out _);
        _held = false;
    }

    private bool Holds(Site site)
    {
        Span<byte> b = stackalloc byte[4];
        if (_mem.ReadBytes(site.At, b) != 4)
            return false;
        var v = MemoryMarshal.Read<uint>(b);
        return v == site.Game || v == site.Still;
    }

    private static bool Header(ReadOnlySpan<byte> b, int o, byte kind, byte size, byte seq) =>
        o >= 0 && o + 8 <= b.Length && b[o] == kind && b[o + 1] == 0 && b[o + 2] == size && b[o + 3] == 0
        && b[o + 4] == seq && b[o + 5] == 0 && b[o + 6] == 0x75 && b[o + 7] == 0x80;

    private static uint W(ReadOnlySpan<byte> b, int o) => MemoryMarshal.Read<uint>(b.Slice(o, 4));

    /// <summary>A scroll pair at record <paramref name="h"/>: (3, 0x10, n) 0 to +1, then (3, 0x10, n+1) 0 to -1, each
    /// end the game's or ours (0). Adds the four ends.</summary>
    private static bool Scroll(ReadOnlySpan<byte> b, int h, nint at, List<Site> sites)
    {
        if (h < 0 || h + 0x60 > b.Length)
            return false;
        var seq = b[h + 4];
        if (seq == 0xFF || !Header(b, h, 3, 0x10, seq) || !Header(b, h + 0x30, 3, 0x10, (byte)(seq + 1)))
            return false;
        for (var r = 0; r < 2; r++)
        {
            var d = h + 8 + 0x30 * r;
            var end = r == 0 ? One : MinusOne;
            if (W(b, d) != 0x0003E800 || W(b, d + 4) != 0x80000000 || W(b, d + 12) != 0x100 || W(b, d + 20) != 0
                || W(b, d + 8) is var e1 && e1 != end && e1 != Zero || W(b, d + 16) is var e2 && e2 != end && e2 != Zero)
                return false;
        }
        for (var r = 0; r < 2; r++)
        {
            var d = h + 8 + 0x30 * r;
            var end = r == 0 ? One : MinusOne;
            sites.Add(new Site(at + d + 8, end, Zero));
            sites.Add(new Site(at + d + 16, end, Zero));
        }
        return true;
    }

    /// <summary>The brightness pulse at record <paramref name="h"/>: (5, 0x0C, m) after the fade table's (5, 0x08, m-1),
    /// five keys (frame, value, tangent), values 0.5 / 0.65 / 0.5 / 0.65 / 0.5, tangents +-0.15 (or ours: 1 and 0).</summary>
    private static bool Pulses(ReadOnlySpan<byte> b, int h, nint at, List<Site> sites)
    {
        if (h < 0x50 || h + 8 + 60 > b.Length)
            return false;
        var seq = b[h + 4];
        if (seq == 0 || !Header(b, h, 5, 0x0C, seq) || !Header(b, h - 0x50, 5, 0x08, (byte)(seq - 1))
            || !b.Slice(h - 0x48, FadeTable.Length).SequenceEqual(FadeTable))
            return false;
        uint[] values = { Half, Pulse, Half, Pulse, Half };
        uint[] tangents = { Up, Down, Up, Down, Zero };
        for (var k = 0; k < 5; k++)
        {
            var d = h + 8 + 12 * k;
            if (W(b, d) != (k < 4 ? 0xFA00u : 0x100u) || W(b, d + 4) is var v && v != values[k] && v != One
                || W(b, d + 8) is var t && t != tangents[k] && t != Zero)
                return false;
        }
        for (var k = 0; k < 5; k++)
        {
            var d = h + 8 + 12 * k;
            sites.Add(new Site(at + d + 4, values[k], One));
            if (tangents[k] != Zero)
                sites.Add(new Site(at + d + 8, tangents[k], Zero));
        }
        return true;
    }

    /// <summary>The quad's UVs (the game's or ours) at <paramref name="d"/>, after its list header (3, 0x18, k+1) and the
    /// colours list (3, 0x18, k) 56 bytes before them.</summary>
    private static bool Quad(ReadOnlySpan<byte> b, int d, nint at, List<Site> sites)
    {
        if (d < 60 || d + 16 > b.Length)
            return false;
        var seq = b[d - 4];
        var old = seq != 0 && Header(b, d - 8, 3, 0x18, seq) && Header(b, d - 56, 3, 0x18, (byte)(seq - 1));
        if (old)
        {
            for (var k = d - 48; k < d - 32; k++)
                if (b[k] != 0x80)
                    return false;
        }
        // Client 0.1.825a_1 keeps the quad flat, without list headers: count 4, the corners (x 4096 first), the client's
        // "Middle" bytes, the four 0x80808080 colours, then the UVs.
        else if (!(W(b, d - 60) == 4 && b[d - 56] == 0x00 && b[d - 55] == 0x10
                   && b.Slice(d - 32, 16).SequenceEqual(QuadMiddle) && b.Slice(d - 16, 16).IndexOfAnyExcept((byte)0x80) < 0))
            return false;
        var game = true;
        var once = true;
        for (var k = 0; k < 4; k++)
        {
            var v = W(b, d + 4 * k);
            game &= v == QuadUvGame[k];
            once &= v == QuadUvOnce[k];
        }
        if (!game && !once)
            return false;
        for (var k = 0; k < 4; k++)
            if (QuadUvGame[k] != QuadUvOnce[k])
                sites.Add(new Site(at + d + 4 * k, QuadUvGame[k], QuadUvOnce[k]));
        return true;
    }

    private static (Site[], int, int, int) Find(GameMemory mem)
    {
        const int Chunk = 1 << 20, Over = 256;
        var buf = new byte[Chunk + Over];
        var size = Marshal.SizeOf<MemoryBasicInformation>();
        var sites = new List<Site>();
        int scrolls = 0, pulses = 0, quads = 0;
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
                // Chunks overlap by Over bytes; a record is taken only where it starts in the chunk's own part.
                for (var p = m.BaseAddress; p < end; p += Chunk)
                {
                    var want = (int)Math.Min(Chunk + Over, end - p);
                    var got = mem.ReadBytes(p, buf.AsSpan(0, want));
                    var span = buf.AsSpan(0, got);
                    var own = Math.Min(Chunk, got);
                    // Scroll: the anchor is its first data words, 8 bytes after the header.
                    for (var o = span.IndexOf(ScrollAnchor); o >= 0;)
                    {
                        var h = o - 8;
                        if (h >= 0 && h < own && ((long)p + h) % 8 == 0 && Scroll(span, h, p, sites))
                            scrolls++;
                        var n = span[(o + 1)..].IndexOf(ScrollAnchor);
                        o = n < 0 ? -1 : o + 1 + n;
                    }
                    foreach (var anchor in new[] { QuadUvGameBytes, QuadUvOnceBytes })
                        for (var o = span.IndexOf(anchor); o >= 0;)
                        {
                            var h = o - 56;
                            if (h >= 0 && h < own && ((long)p + o) % 8 == 0 && Quad(span, o, p, sites))
                                quads++;
                            var n = span[(o + 1)..].IndexOf(anchor);
                            o = n < 0 ? -1 : o + 1 + n;
                        }
                    // Brightness: its first key (frame, 0.5), or 1 where a copy was left held.
                    foreach (var anchor in PulseAnchors)
                        for (var o = span.IndexOf(anchor); o >= 0;)
                        {
                            var h = o - 8;
                            if (h >= 0 && h < own && ((long)p + h) % 8 == 0 && Pulses(span, h, p, sites))
                                pulses++;
                            var n = span[(o + 1)..].IndexOf(anchor);
                            o = n < 0 ? -1 : o + 1 + n;
                        }
                }
            }
            at = end;
        }
        return (sites.ToArray(), scrolls, pulses, quads);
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
