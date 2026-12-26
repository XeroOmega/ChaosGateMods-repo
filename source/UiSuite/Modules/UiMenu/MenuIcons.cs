using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// The game's small menu icons (weapons, armour, items, elements) from its icon sheet TEX_xicon00, read from the game's
/// disc image in its Iso folder, as UI Suite's status effects and Custom HUD do. Loaded once, off the render thread.
/// The sheet's small icons are 14 x 18 cells, nine to a row, in three rows from y 285.
/// </summary>
internal sealed class MenuIcons : IDisposable
{
    private const long ImageSize = 1229619200L;
    private const long IconsOffset = 210944L;   // in DATA/DATA.BIN
    private const int IconsPacked = 31320;      // gzip bytes

    private static readonly (long Offset, string Sha256)[] Samples =
    {
        (32768L, "b3bb322248bacc8e0d6efb13cc5e95cdcb83985c10640324cb177a9cc04ac4a8"),
        (536870912L, "c5f713a0cfc2bf8e35d943200fcb33326f1f59ad373349acaad0f9ffb07b6ad5"),
        (1229553664L, "e307603ad5b31c773d3a1e2c0cac5e3c207c67607a309751d8bae9445fd336fd"),
    };

    private readonly PluginContext _ctx;
    private readonly object _lock = new();
    private volatile GameTexture? _tex;
    private volatile int _state; // 0 idle, 1 loading, 2 ready, 3 failed
    private bool _disposed;

    public string Status { get; private set; } = "not loaded";

    public MenuIcons(PluginContext ctx) => _ctx = ctx;

    public bool Failed => _state == 3;

    public GameTexture? Texture
    {
        get
        {
            if (_state == 0)
            {
                _state = 1;
                Status = "loading";
                Task.Run(Load);
            }
            return _tex;
        }
    }

    public const int CellW = 14, CellH = 18;
    private static readonly int[] RowY = { 285, 303, 321 };

    /// <summary>A small icon's corners in the sheet, 0..1: row 0 weapons, 1 armour and items, 2 elements and marks.</summary>
    public (System.Numerics.Vector2 Uv0, System.Numerics.Vector2 Uv1) Uv(int row, int col)
    {
        var t = _tex!;
        var u0 = new System.Numerics.Vector2(col * CellW / (float)t.Width, RowY[row] / (float)t.Height);
        return (u0, u0 + new System.Numerics.Vector2(CellW / (float)t.Width, CellH / (float)t.Height));
    }

    private void Load()
    {
        try
        {
            var iso = FindIso(out var why);
            if (iso == null)
            {
                Fail(why);
                return;
            }
            byte[] packed = new byte[IconsPacked];
            using (var f = File.OpenRead(iso))
            {
                var data = Locate(f, "DATA/DATA.BIN");
                f.Position = data + IconsOffset;
                f.ReadExactly(packed);
            }
            var rgba = Decode(Unpack(packed), "TEX_xicon00", out var w, out var h);
            if (rgba == null)
            {
                Fail("the menu icons were not found in the disc image");
                return;
            }
            lock (_lock)
            {
                if (_disposed)
                    return;
                _tex = UiSuite.SuiteTextures.Create(w, h, rgba);
                if (_tex == null)
                {
                    Fail("the menu icons could not be uploaded");
                    return;
                }
            }
            Status = "ready";
            _state = 2;
        }
        catch (Exception ex)
        {
            _ctx.Log.Error(ex, "menu icons");
            Fail("the disc image could not be read (" + ex.Message + ")");
        }
    }

    /// <summary>The icon pack is small unpacked; stop at 4 MB so a bad image can't grow without limit.</summary>
    private const int MaxUnpacked = 4 << 20;

    internal static byte[] Unpack(byte[] packed)
    {
        using var gz = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
        using var ms = new MemoryStream();
        var buf = new byte[81920];
        int n;
        while ((n = gz.Read(buf, 0, buf.Length)) > 0)
        {
            if (ms.Length + n > MaxUnpacked)
                throw new InvalidDataException("the icon pack is larger than expected");
            ms.Write(buf, 0, n);
        }
        return ms.ToArray();
    }

    private void Fail(string why)
    {
        Status = why;
        _state = 3;
        _ctx.Log.Info("menu icons: " + why);
    }

    // ---- Disc image ---------------------------------------------------------------------------------------------

    internal static string? FindIso(out string why)
    {
        var dirs = new List<string>();
        var args = Environment.GetCommandLineArgs();
        for (var i = 0; i + 1 < args.Length; i++)
            if (args[i] == "--iso")
                dirs.Add(args[i + 1]);
        // "Iso" beside the game exe's folder, or one up; matched without regard to case, for Wine and Proton prefixes.
        var d = Path.GetDirectoryName(Environment.ProcessPath ?? "");
        for (var n = 0; n < 2 && !string.IsNullOrEmpty(d); n++, d = Path.GetDirectoryName(d))
        {
            try
            {
                foreach (var sub in Directory.EnumerateDirectories(d))
                    if (string.Equals(Path.GetFileName(sub), "Iso", StringComparison.OrdinalIgnoreCase))
                        dirs.Add(sub);
            }
            catch (Exception) { }
        }
        var files = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in dirs)
        {
            try
            {
                if (File.Exists(p))
                    files.Add(Path.GetFullPath(p));
                else if (Directory.Exists(p))
                    foreach (var f in Directory.EnumerateFiles(p))
                        if (string.Equals(Path.GetExtension(f), ".iso", StringComparison.OrdinalIgnoreCase))
                            files.Add(Path.GetFullPath(f));
            }
            catch (Exception) { }
        }
        foreach (var f in files)
            if (Matches(f))
            {
                why = "";
                return f;
            }
        if (files.Count == 1)
        {
            why = "";
            return files.Min;
        }
        why = files.Count == 0 ? "no disc image was found in the game's Iso folder" : "none of the disc images in the Iso folder is the game's";
        return null;
    }

    private static bool Matches(string file)
    {
        try
        {
            using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, FileOptions.RandomAccess);
            if (f.Length != ImageSize)
                return false;
            var buf = new byte[65536];
            foreach (var (off, sha) in Samples)
            {
                f.Position = off;
                f.ReadExactly(buf);
                if (!Convert.ToHexString(SHA256.HashData(buf)).Equals(sha, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Byte offset of a file in an ISO 9660 image.</summary>
    internal static long Locate(Stream f, string path)
    {
        var pvd = new byte[2048];
        f.Position = 16 * 2048;
        f.ReadExactly(pvd);
        if (Encoding.ASCII.GetString(pvd, 1, 5) != "CD001")
            throw new InvalidDataException("not an ISO 9660 image");
        long lba = BitConverter.ToUInt32(pvd, 156 + 2);
        var size = BitConverter.ToInt32(pvd, 156 + 10);
        foreach (var part in path.Split('/'))
        {
            var dir = new byte[size];
            f.Position = lba * 2048;
            f.ReadExactly(dir);
            var found = false;
            for (var i = 0; i < dir.Length;)
            {
                int len = dir[i];
                if (len == 0)
                {
                    i = (i / 2048 + 1) * 2048;
                    continue;
                }
                var name = Encoding.ASCII.GetString(dir, i + 33, dir[i + 32]).Split(';')[0];
                if (name.Equals(part, StringComparison.OrdinalIgnoreCase))
                {
                    lba = BitConverter.ToUInt32(dir, i + 2);
                    size = BitConverter.ToInt32(dir, i + 10);
                    found = true;
                    break;
                }
                i += len;
            }
            if (!found)
                throw new FileNotFoundException(path);
        }
        return lba * 2048;
    }

    // ---- Texture pack ---------------------------------------------------------------------------------------------

    /// <summary>Finds a named 4- or 8-bit paletted texture in the game's texture pack and returns it as RGBA.</summary>
    internal static byte[]? Decode(byte[] d, string name, out int w, out int h)
    {
        w = h = 0;
        const uint NamesChunk = 0xCCCC0002, ClutChunk = 0xCCCC0400, ImageChunk = 0xCCCC0300;
        var index = -1;
        var cluts = new Dictionary<uint, (int At, int Count)>();
        int img = -1, imgLen = 0;
        for (var o = 0; o + 8 <= d.Length;)
        {
            var kind = BitConverter.ToUInt32(d, o);
            var words = BitConverter.ToUInt32(d, o + 4);
            var body = o + 8;
            var len = (int)Math.Min(words * 4L, d.Length - body);
            if (kind == NamesChunk && index < 0)
            {
                var skip = BitConverter.ToInt32(d, body);
                var n = BitConverter.ToInt32(d, body + 4);
                var names = body + 8 + skip * 32;
                for (var i = 0; i < n; i++)
                {
                    var at = names + i * 32;
                    var end = Array.IndexOf(d, (byte)0, at, 30);
                    if (Encoding.ASCII.GetString(d, at, (end < 0 ? at + 30 : end) - at) == name)
                    {
                        index = i;
                        break;
                    }
                }
            }
            else if (kind == ClutChunk)
                cluts[BitConverter.ToUInt32(d, body)] = (body + 20, BitConverter.ToInt32(d, body + 16));
            else if (kind == ImageChunk && index >= 0 && BitConverter.ToUInt32(d, body) == (uint)index)
            {
                img = body;
                imgLen = len;
            }
            o = body + len;
        }
        if (img < 0 || imgLen < 28)
            return null;
        var clutId = BitConverter.ToUInt32(d, img + 4);
        int psm = d[img + 13];
        var tw = 1 << d[img + 16];
        var th = 1 << d[img + 17];
        if (!cluts.TryGetValue(clutId, out var clut) || psm is not (19 or 20))
            return null;
        var px = img + 28;
        if (px + (psm == 19 ? tw * th : tw * th / 2) > d.Length)
            return null;
        var rgba = new byte[tw * th * 4];
        for (var y = 0; y < th; y++)
        {
            var sy = th - 1 - y;
            for (var x = 0; x < tw; x++)
            {
                var i = sy * tw + x;
                var c = psm == 19 ? d[px + i] : (i & 1) == 0 ? d[px + i / 2] & 0xF : d[px + i / 2] >> 4;
                if (c >= clut.Count)
                    continue;
                var s = clut.At + c * 4;
                var t = (y * tw + x) * 4;
                rgba[t] = d[s];
                rgba[t + 1] = d[s + 1];
                rgba[t + 2] = d[s + 2];
                rgba[t + 3] = d[s + 3] >= 128 ? (byte)255 : (byte)(d[s + 3] * 2);
            }
        }
        w = tw;
        h = th;
        return rgba;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _tex?.Dispose();
            _tex = null;
        }
    }
}
