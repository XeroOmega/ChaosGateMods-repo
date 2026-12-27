using System.Runtime.InteropServices;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// Character creation's background, for its video: the client draws it from its unpacked vertex lists (two copies, one
/// per frame being built), which it makes again each time a screen opens, so they're looked for while creation shows.
/// Each quad is a count (4), its corners (x, y, z as int16), 16 bytes of the client's own, then 16 bytes of colours
/// (and on a textured quad its UVs). Two of them, both across the whole 4:3 picture (x +-4096, y +-3072):
/// <list type="bullet">
/// <item>the flat grey (z 0, colours 0x80736E64): its alpha set to 0, so nothing of it shows over the parchment;</item>
/// <item>character select's parchment texture (z -14, colours 0x80808080, UVs 511 to 0): its UVs halved to 255, so the
/// texture covers the picture once, and the video in it (CharsVideoUnder's whole-picture layout) fills it once;</item>
/// <item>a second textured layer over it (z 0, colours 0x80808080, UVs 256 to 0) that hazes the picture: its alpha set
/// to 0.</item>
/// </list>
/// The parchment's brightness also pulses (0.5 / 0.65, which halves the video's contrast): the client keeps that track,
/// a record (5, 0x0C, n) with five keys (frame, value, tangent), in several copies, and every copy is held at 1 with
/// flat tangents (as <see cref="CharsBackdropFreeze"/> does for character select's one).
/// Found by those bytes only (client 0.1.825a, 2026-12-27); on another client nothing matches and nothing changes.
/// </summary>
internal sealed partial class CreateBackdrop
{
    private static readonly byte[] Middle = { 0x00, 0x00, 0x40, 0x01, 0x00, 0x00, 0x40, 0x01, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00, 0x40, 0x00 };
    // Corners: (4096, -3072, z), (-4096, -3072, z), (4096, 3072, z), (-4096, 3072, z).
    private static readonly byte[] GreyCorners = Corners(0);
    private static readonly byte[] ParchmentCorners = Corners(-14);
    private static readonly byte[] GreyColours = Repeat(new byte[] { 0x64, 0x6E, 0x73, 0x80 }, 4);
    private static readonly byte[] ClearColours = Repeat(new byte[] { 0x64, 0x6E, 0x73, 0x00 }, 4);
    private static readonly byte[] White = Repeat(new byte[] { 0x80 }, 16);
    private static readonly byte[] GameUv = { 0xFF, 0x01, 0, 0, 0, 0, 0, 0, 0xFF, 0x01, 0xFF, 0x01, 0, 0, 0xFF, 0x01 };
    private static readonly byte[] OnceUv = { 0xFF, 0x00, 0, 0, 0, 0, 0, 0, 0xFF, 0x00, 0xFF, 0x00, 0, 0, 0xFF, 0x00 };
    private static readonly byte[] HazeUv = { 0x00, 0x01, 0, 0, 0, 0, 0, 0, 0x00, 0x01, 0x00, 0x01, 0, 0, 0x00, 0x01 };
    private static readonly byte[] Clear = Repeat(new byte[] { 0x80, 0x80, 0x80, 0x00 }, 4);
    // The pulse's keys: the game's (0.5 / 0.65, tangents +-0.15) and ours (1, flat); its first key starts "00 FA 00 00"
    // (frame 0xFA00) and the value, found by either.
    private static readonly byte[] PulseGame = Keys(new uint[] { 0x3F000000, 0x3F266666, 0x3F000000, 0x3F266666, 0x3F000000 },
        new uint[] { 0x3E199998, 0xBE199998, 0x3E199998, 0xBE199998, 0 });
    private static readonly byte[] PulseOurs = Keys(new uint[] { 0x3F800000, 0x3F800000, 0x3F800000, 0x3F800000, 0x3F800000 },
        new uint[] { 0, 0, 0, 0, 0 });
    private const long MaxRegion = 64L << 20;

    /// <summary>A place changed: where, the game's bytes and ours.</summary>
    private readonly record struct Site(nint At, byte[] Game, byte[] Ours);

    private readonly GameMemory _mem;
    private Site[] _sites = Array.Empty<Site>();
    private bool _on;
    private Task<Site[]>? _scan;
    private double _scanAt = double.NegativeInfinity, _checkAt;

    public string Status { get; private set; } = "";

    public CreateBackdrop(GameMemory mem) => _mem = mem;

    /// <summary>Called every frame: creation's background ready for the video (true) or the game's (false).</summary>
    public void Tick(bool on, double now)
    {
        if (_scan is { IsCompleted: true } s)
        {
            _scan = null;
            Restore();
            _sites = s.IsCompletedSuccessfully ? s.Result : Array.Empty<Site>();
            int quads = _sites.Count(x => ReferenceEquals(x.Game, GameUv)), pulses = _sites.Count(x => ReferenceEquals(x.Game, PulseGame));
            Status = quads == 0
                ? "character creation's background isn't in memory (it's made when a creation step opens)"
                : $"character creation's background found ({quads} cop{(quads == 1 ? "y" : "ies")} of the picture, "
                    + $"{_sites.Count(x => ReferenceEquals(x.Game, GreyColours))} of the grey, {_sites.Count(x => ReferenceEquals(x.Game, White))} of the haze, "
                    + $"{pulses} brightness track{(pulses == 1 ? "" : "s")} held)";
        }
        if (!on)
        {
            Restore();
            return;
        }
        // The lists are made again when each step opens: looked for again when ours are gone, and every few seconds
        // (a step may make a new copy elsewhere).
        if (now - _checkAt > 0.5)
        {
            _checkAt = now;
            var gone = _sites.Length == 0 || !_sites.All(Holds);
            if (_scan == null && (gone ? now - _scanAt > 0.5 : now - _scanAt > 3))
            {
                _scanAt = now;
                var mem = _mem;
                _scan = Task.Run(() => Find(mem));
            }
        }
        foreach (var site in _sites)
            Write(site, true);
        _on = true;
    }

    /// <summary>The game's bytes back where ours still are.</summary>
    public void Restore()
    {
        if (!_on)
            return;
        foreach (var site in _sites)
            Write(site, false);
        _on = false;
    }

    private void Write(Site site, bool ours)
    {
        var (from, to) = ours ? (site.Game, site.Ours) : (site.Ours, site.Game);
        Span<byte> now = stackalloc byte[from.Length];
        if (_mem.ReadBytes(site.At, now) != now.Length || !now.SequenceEqual(from))
            return;
        // Four bytes at a time, each only if it still holds the expected value.
        for (var i = 0; i + 4 <= from.Length; i += 4)
        {
            var f = MemoryMarshal.Read<uint>(from.AsSpan(i));
            var t = MemoryMarshal.Read<uint>(to.AsSpan(i));
            if (f != t)
                _mem.CompareExchange(site.At + i, t, f, out _);
        }
    }

    private bool Holds(Site site)
    {
        Span<byte> b = stackalloc byte[site.Game.Length];
        return _mem.ReadBytes(site.At, b) == b.Length && (b.SequenceEqual(site.Game) || b.SequenceEqual(site.Ours));
    }

    private static Site[] Find(GameMemory mem)
    {
        const int Chunk = 1 << 20;
        var buf = new byte[Chunk + 256];
        var found = new List<Site>();
        var size = Marshal.SizeOf<MemoryBasicInformation>();
        nint at = 0x10000;
        while (at < unchecked((nint)0x7FFF_FFFF_0000) && found.Count < 64)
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
                    var span = buf.AsSpan(0, Math.Min(got, Chunk + 128));
                    for (var o = span.IndexOf(Middle); o >= 0;)
                    {
                        // Middle at o: corners just before it, the colours (and UVs) after it.
                        if (o >= 24 && o + 48 <= span.Length && o < Chunk)
                        {
                            var corners = span.Slice(o - 24, 24);
                            var colours = span.Slice(o + 16, 16);
                            if (corners.SequenceEqual(GreyCorners) && (colours.SequenceEqual(GreyColours) || colours.SequenceEqual(ClearColours)))
                                found.Add(new Site(p + o + 16, GreyColours, ClearColours));
                            else if (corners.SequenceEqual(ParchmentCorners) && colours.SequenceEqual(White))
                            {
                                var uv = span.Slice(o + 32, 16);
                                if (uv.SequenceEqual(GameUv) || uv.SequenceEqual(OnceUv))
                                    found.Add(new Site(p + o + 32, GameUv, OnceUv));
                            }
                            else if (corners.SequenceEqual(GreyCorners) && (colours.SequenceEqual(White) || colours.SequenceEqual(Clear))
                                && span.Slice(o + 32, 16).SequenceEqual(HazeUv))
                                found.Add(new Site(p + o + 16, White, Clear));
                        }
                        var n = span[(o + 1)..].IndexOf(Middle);
                        o = n < 0 ? -1 : o + 1 + n;
                    }
                    // The pulse: its record header (5, 0x0C, n, 0x8075) just before the keys.
                    foreach (var keys in new[] { PulseGame, PulseOurs })
                    {
                        var anchor = keys.AsSpan(0, 8);
                        for (var o = span.IndexOf(anchor); o >= 0;)
                        {
                            if (o >= 8 && o < Chunk && o + keys.Length <= span.Length && span[o - 8] == 5 && span[o - 7] == 0
                                && span[o - 6] == 0x0C && span[o - 5] == 0 && span[o - 3] == 0 && span[o - 2] == 0x75 && span[o - 1] == 0x80
                                && span.Slice(o, keys.Length).SequenceEqual(keys))
                                found.Add(new Site(p + o, PulseGame, PulseOurs));
                            var n = span[(o + 1)..].IndexOf(anchor);
                            o = n < 0 ? -1 : o + 1 + n;
                        }
                    }
                }
            }
            at = end;
        }
        return found.ToArray();
    }

    private static byte[] Corners(short z)
    {
        var b = new byte[24];
        short[] xy = { 4096, -3072, -4096, -3072, 4096, 3072, -4096, 3072 };
        for (var i = 0; i < 4; i++)
        {
            MemoryMarshal.Write(b.AsSpan(i * 6), xy[i * 2]);
            MemoryMarshal.Write(b.AsSpan(i * 6 + 2), xy[i * 2 + 1]);
            MemoryMarshal.Write(b.AsSpan(i * 6 + 4), z);
        }
        return b;
    }

    private static byte[] Keys(uint[] values, uint[] tangents)
    {
        var b = new byte[60];
        for (var k = 0; k < 5; k++)
        {
            MemoryMarshal.Write(b.AsSpan(12 * k), k < 4 ? 0xFA00u : 0x100u);
            MemoryMarshal.Write(b.AsSpan(12 * k + 4), values[k]);
            MemoryMarshal.Write(b.AsSpan(12 * k + 8), tangents[k]);
        }
        return b;
    }

    private static byte[] Repeat(byte[] unit, int n) => Enumerable.Range(0, n).SelectMany(_ => unit).ToArray();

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
