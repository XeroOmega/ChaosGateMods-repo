using System.Buffers.Binary;
using System.IO.Compression;
using ChaosGate;

namespace SkillBar;

/// <summary>Pictures shipped inside the plugin (PNG resources: the slot borders, the window frames), decoded and uploaded
/// on first use, one at a time in the background. Only plain 8-bit RGBA PNGs (as the build stores them) are read.</summary>
internal sealed class FrameTextures : IDisposable
{
    private readonly Action<string> _log;
    private readonly string _prefix;
    private readonly string[] _files;
    private readonly object _lock = new();
    private readonly Dictionary<int, GameTexture?> _tex = new();
    private readonly HashSet<int> _loading = new();
    private bool _disposed;

    public FrameTextures(ModuleContext ctx) : this(m => ctx.Log.Info("[Skill bar] border " + m), "frames/",
        SlotFrame.All.Select(f => f.File).ToArray())
    {
    }

    public FrameTextures(Action<string> log, string prefix, string[] files)
    {
        _log = log;
        _prefix = prefix;
        _files = files;
    }

    /// <summary>The border's texture, or null while it loads (or when it could not be read).</summary>
    public GameTexture? Get(int index)
    {
        if (index < 0 || index >= _files.Length)
            return null;
        lock (_lock)
        {
            if (_tex.TryGetValue(index, out var t))
                return t;
            if (_loading.Add(index))
                Task.Run(() => Load(index));
            return null;
        }
    }

    private void Load(int index)
    {
        GameTexture? tex = null;
        try
        {
            var file = _files[index];
            using var s = typeof(FrameTextures).Assembly.GetManifestResourceStream(_prefix + file)
                ?? throw new InvalidDataException("not in the plugin");
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            var rgba = DecodePng(ms.ToArray(), out var w, out var h);
            lock (_lock)
            {
                if (_disposed)
                    return;
                tex = UiSuite.SuiteTextures.Create(w, h, rgba);
            }
            if (tex == null)
                _log($"{file}: the picture could not be uploaded");
        }
        catch (Exception ex)
        {
            _log($"{index}: {ex.Message}");
        }
        lock (_lock)
        {
            if (_disposed)
            {
                tex?.Dispose();
                return;
            }
            _tex[index] = tex;
            _loading.Remove(index);
        }
    }

    /// <summary>A non-interlaced 8-bit RGBA (colour type 6) PNG to RGBA bytes.</summary>
    internal static byte[] DecodePng(byte[] png, out int width, out int height)
    {
        ReadOnlySpan<byte> sig = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        if (png.Length < 8 || !png.AsSpan(0, 8).SequenceEqual(sig))
            throw new InvalidDataException("not a PNG");
        width = height = 0;
        using var idat = new MemoryStream();
        var p = 8;
        while (p + 12 <= png.Length)
        {
            var len = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(p));
            var type = System.Text.Encoding.ASCII.GetString(png, p + 4, 4);
            if (len < 0 || p + 12 + len > png.Length)
                throw new InvalidDataException("cut short");
            var data = png.AsSpan(p + 8, len);
            if (type == "IHDR")
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data);
                height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                if (data[8] != 8 || data[9] != 6 || data[12] != 0)
                    throw new InvalidDataException("only 8-bit RGBA, not interlaced");
                if (width is <= 0 or > 4096 || height is <= 0 or > 4096)
                    throw new InvalidDataException("size out of range");
            }
            else if (type == "IDAT")
                idat.Write(data);
            else if (type == "IEND")
                break;
            p += 12 + len;
        }
        if (width == 0)
            throw new InvalidDataException("no header");
        var stride = width * 4;
        var raw = new byte[(stride + 1) * height];
        idat.Position = 0;
        using (var z = new ZLibStream(idat, CompressionMode.Decompress))
            z.ReadExactly(raw);
        var px = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            var filter = raw[y * (stride + 1)];
            var src = raw.AsSpan(y * (stride + 1) + 1, stride);
            var row = px.AsSpan(y * stride, stride);
            var up = y > 0 ? px.AsSpan((y - 1) * stride, stride) : default;
            for (var x = 0; x < stride; x++)
            {
                int a = x >= 4 ? row[x - 4] : 0, b = y > 0 ? up[x] : 0, c = x >= 4 && y > 0 ? up[x - 4] : 0;
                row[x] = (byte)(src[x] + filter switch
                {
                    0 => 0,
                    1 => a,
                    2 => b,
                    3 => (a + b) >> 1,
                    4 => Paeth(a, b, c),
                    _ => throw new InvalidDataException("bad filter"),
                });
            }
        }
        return px;
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            foreach (var t in _tex.Values)
                t?.Dispose();
            _tex.Clear();
        }
    }
}
