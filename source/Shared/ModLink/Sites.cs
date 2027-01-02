using System.Buffers.Binary;
using ChaosGate;

namespace XeroMods.ModLink;

/// <summary>
/// Simple-ModLink's sites (docs/ModLink.md, part 2): places in the game's code that survive client updates.
/// <para><see cref="Find"/> tries each finder in order (newest client first, or the way that worked longest first),
/// checks what it found, and keeps it in one cache every Xero mod shares, <c>data\pluginConfigs\xero-sites.txt</c>,
/// keyed by the game's build (its PE timestamp and image size) and the finder's version: a second start doesn't scan,
/// and a new client or a fixed finder never reads an old place.</para>
/// <para>The file is plain text, one place per line: <c>build|owner.name|version|rva</c> (hex). Lines of another build
/// are dropped when the file is written.</para>
/// </summary>
internal static class Sites
{
    private static readonly object Gate = string.Intern("ModLink.Sites.v1");

    /// <summary>The game's build: PE timestamp and image size ("" when its header can't be read).</summary>
    public static string Build(GameMemory mem)
    {
        var hdr = new byte[0x400];
        if (mem.ReadBytes(mem.ImageBase, hdr) != hdr.Length)
            return "";
        var nt = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x3C));
        if (nt is <= 0 or > 0x300)
            return "";
        var stamp = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(nt + 8));
        var size = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(nt + 24 + 56));
        return $"{stamp:X8}-{size:X}";
    }

    private static string PathIn(string configDirectory) =>
        Path.GetFullPath(Path.Combine(configDirectory, "..", "xero-sites.txt"));

    /// <summary>A place: from the cache when this build and finder version have it (and <paramref name="check"/> still
    /// passes), else each finder in turn until one finds a place that passes <paramref name="check"/>; cached then.
    /// Returns the address (0: not found) and which finder found it (-1: the cache, -2: none).</summary>
    public static nint Find(GameMemory mem, string configDirectory, string owner, string name, int version,
        IReadOnlyList<Func<nint>> finders, Func<nint, bool> check, out int by)
    {
        by = -2;
        var build = Build(mem);
        var key = $"{owner}.{name}";
        var img = mem.ImageBase;
        if (build.Length > 0 && Read(configDirectory, build, key, version) is { } rva && rva > 0)
        {
            var at = img + (nint)rva;
            if (check(at))
            {
                by = -1;
                return at;
            }
        }
        for (var i = 0; i < finders.Count; i++)
        {
            nint at;
            try { at = finders[i](); }
            catch (Exception) { at = 0; }
            if (at == 0 || !check(at))
                continue;
            by = i;
            if (build.Length > 0)
                Write(configDirectory, build, key, version, (long)(at - img));
            return at;
        }
        return 0;
    }

    private static long? Read(string dir, string build, string key, int version)
    {
        try
        {
            var path = PathIn(dir);
            if (!File.Exists(path))
                return null;
            foreach (var l in File.ReadAllLines(path))
            {
                var p = l.Split('|');
                if (p.Length == 4 && p[0] == build && p[1] == key && p[2] == version.ToString())
                    return long.Parse(p[3], System.Globalization.NumberStyles.HexNumber);
            }
        }
        catch (Exception) { }
        return null;
    }

    private static void Write(string dir, string build, string key, int version, long rva)
    {
        lock (Gate)
        {
            try
            {
                var path = PathIn(dir);
                var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
                // Only this build's places are kept, and one line per place.
                lines = lines.Where(l => l.Split('|') is { Length: 4 } p && p[0] == build && p[1] != key).ToList();
                lines.Add($"{build}|{key}|{version}|{rva:X}");
                File.WriteAllText(path + ".tmp", string.Join("\n", lines) + "\n");
                File.Move(path + ".tmp", path, overwrite: true);
            }
            catch (Exception) { }
        }
    }
}
