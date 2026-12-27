using System.Diagnostics;
using System.Text;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// A title screen's background video (TitleArt/world-video.bin or chars-video.bin, built by tools/TitleVideo): frames
/// stored as JPEGs (decoded with Windows' own WIC) or BC1 blocks (as Texture Packs stores its art), read from disk as
/// they play, so only one frame is in memory. A worker thread reads the frame that's due, decodes it and updates one texture; it sleeps while the video
/// isn't wanted. Loop mode 1 (ping-pong, tools/TitleVideo's default) plays the frames forward, then backward, easing to
/// a stop at each end, so every picture shown is one of the video's; mode 0 plays round and round (its end crossfaded
/// into its start by the builder).
/// File: a 64-byte header "XWVD", version 1, width, height, fps numerator, fps denominator, frames, format (1 BC1,
/// 2 JPEG), loop mode (0 in older files), all u32 little-endian. BC1: the frames, each width * height / 2 bytes. JPEG:
/// frames + 1 u64 offsets from the file's start, then the JPEGs (frame i from offset i to offset i + 1).
/// </summary>
internal sealed class TitleVideo : IDisposable
{
    public int Width { get; }
    public int Height { get; }
    public GameTexture Texture { get; }
    /// <summary>A frame has been shown (the texture isn't the blank it starts as).</summary>
    public bool HasFrame => Volatile.Read(ref _shown) >= 0;
    /// <summary>Why it stopped playing (empty while it plays or waits), for the settings page.</summary>
    public string Problem { get; private set; } = "";
    /// <summary>Called on the worker thread with each frame shown (its RGBA pixels, reused for the next frame).</summary>
    public volatile Action<byte[], int, int>? FrameTap;

    private readonly string _path;
    private readonly double _fps;
    private readonly int _frames, _frameBytes;
    private readonly bool _pingPong;
    /// <summary>JPEG frames: where each starts (and the last one ends) in the file; null for BC1.</summary>
    private readonly long[]? _offsets;
    /// <summary>Seconds of easing to a stop (and back up to speed) at each end of a ping-pong.</summary>
    private const double Ease = 0.6;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _wake = new(false);
    private readonly Stopwatch _clock = new();
    private volatile bool _wanted, _stop;
    private int _shown = -1;

    private TitleVideo(string path, int w, int h, double fps, int frames, bool pingPong, long[]? offsets, GameTexture tex)
    {
        _offsets = offsets;
        _pingPong = pingPong && frames > 1;
        _path = path;
        Width = w;
        Height = h;
        _fps = fps;
        _frames = frames;
        _frameBytes = w * h / 2;
        Texture = tex;
        _thread = new Thread(Run) { IsBackground = true, Name = "UiSuite title video", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    /// <summary>The video at <paramref name="path"/>, or null with why not.</summary>
    public static TitleVideo? Open(string path, out string why)
    {
        why = "";
        var name = Path.GetFileName(path);
        if (!File.Exists(path))
        {
            why = "no video (" + name + ")";
            return null;
        }
        var h = new byte[64];
        using (var f = File.OpenRead(path))
            if (f.Read(h, 0, 64) != 64)
            {
                why = name + " is too short";
                return null;
            }
        uint U(int i) => BitConverter.ToUInt32(h, 4 + i * 4);
        if (Encoding.ASCII.GetString(h, 0, 4) != "XWVD" || U(0) != 1 || U(6) is not (1 or 2))
        {
            why = name + " isn't a version 1 BC1 or JPEG video (build it with tools/TitleVideo)";
            return null;
        }
        var jpeg = U(6) == 2;
        int w = (int)U(1), ht = (int)U(2), frames = (int)U(5);
        var fps = U(3) / (double)Math.Max(1u, U(4));
        var length = new FileInfo(path).Length;
        if (w <= 0 || ht <= 0 || w % 4 != 0 || ht % 4 != 0 || w > GameTexture.MaxSize || ht > GameTexture.MaxSize || frames <= 0
            || frames > 100000 || fps <= 0 || length < 64 + (jpeg ? 8L * (frames + 1) : (long)w * ht / 2 * frames))
        {
            why = name + "'s header doesn't fit the file";
            return null;
        }
        long[]? offsets = null;
        if (jpeg)
        {
            var table = new byte[8 * (frames + 1)];
            using (var f = File.OpenRead(path))
            {
                f.Position = 64;
                f.ReadExactly(table);
            }
            offsets = new long[frames + 1];
            for (var i = 0; i <= frames; i++)
                offsets[i] = BitConverter.ToInt64(table, i * 8);
            for (var i = 0; i < frames; i++)
                if (offsets[i] < 64 + table.Length || offsets[i + 1] <= offsets[i] || offsets[i + 1] - offsets[i] > 16 << 20 || offsets[i + 1] > length)
                {
                    why = name + "'s frame table doesn't fit the file";
                    return null;
                }
        }
        var tex = GameTexture.Create(w, ht, new byte[w * ht * 4]);
        if (tex == null)
        {
            why = "the overlay refused the video's texture";
            return null;
        }
        var pingPong = U(7) == 1;
        why = $"{w} x {ht}, {frames} frames at {fps:0.##} fps, " + (jpeg ? "JPEG, " : "BC1, ") + (pingPong ? "forward and back" : "looping");
        return new TitleVideo(path, w, ht, fps, frames, pingPong, offsets, tex);
    }

    /// <summary>Playing (from its first frame each time it starts) or paused.</summary>
    public bool Wanted
    {
        set
        {
            if (value == _wanted)
                return;
            _wanted = value;
            if (value)
            {
                _clock.Restart();
                _wake.Set();
            }
        }
    }

    private void Run()
    {
        var bc = new byte[_offsets == null ? _frameBytes : 0];
        var rgba = new byte[Width * Height * 4];
        using var file = File.OpenHandle(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        WicJpeg? wic = null;
        if (_offsets != null && (wic = WicJpeg.Create(out var why)) == null)
        {
            Problem = why;
            return;
        }
        using var wicOwner = wic;
        var jpg = Array.Empty<byte>();
        var bad = 0;
        var primed = false;
        while (!_stop)
        {
            // Paused: with a frame tap, the first frame is made ready once (every play starts from it), so whatever
            // the tap feeds holds it before the video is next wanted.
            var idle = !_wanted;
            if (idle && (primed || FrameTap == null || Volatile.Read(ref _shown) == 0))
            {
                _wake.Reset();
                if (!_wanted)
                    _wake.Wait(500);
                continue;
            }
            if (idle)
                primed = true;
            else
                primed = false;
            var t = idle ? 0 : _clock.Elapsed.TotalSeconds;
            var due = idle ? 0 : Due(t);
            if (due != _shown)
            {
                try
                {
                    var ok = false;
                    if (_offsets == null)
                    {
                        if (RandomAccess.Read(file, bc, 64 + (long)_frameBytes * due) == _frameBytes)
                        {
                            DecodeBc1(bc, rgba, Width, Height);
                            ok = true;
                        }
                    }
                    else
                    {
                        var len = (int)(_offsets[due + 1] - _offsets[due]);
                        if (jpg.Length < len)
                            jpg = new byte[len];
                        ok = RandomAccess.Read(file, jpg.AsSpan(0, len), _offsets[due]) == len && wic!.Decode(jpg, len, rgba, Width, Height);
                        if (!ok && ++bad >= 10)
                        {
                            Problem = "its frames couldn't be decoded (Windows' image decoder refused them)";
                            return;
                        }
                    }
                    if (ok)
                    {
                        bad = 0;
                        if (!Texture.Update(rgba))
                        {
                            Problem = "the overlay stopped taking its frames";
                            return;
                        }
                        Volatile.Write(ref _shown, due);
                        try
                        {
                            FrameTap?.Invoke(rgba, Width, Height);
                        }
                        catch (Exception e) when (e is not OutOfMemoryException)
                        {
                            FrameTap = null;
                            Problem = "its frames couldn't be passed on under the character: " + e.Message;
                        }
                    }
                }
                catch (IOException)
                {
                }
            }
            if (idle)
                continue;
            // Until the next frame is due (or a little while, easing at a ping-pong's end).
            var next = (Math.Floor(t * _fps) + 1) / _fps;
            var wait = _pingPong ? (int)Math.Clamp(500 / _fps, 5, 25)
                : (int)Math.Clamp((next - _clock.Elapsed.TotalSeconds) * 1000, 1, 50);
            Thread.Sleep(wait);
        }
    }

    /// <summary>The frame due <paramref name="t"/> seconds into playing.</summary>
    private int Due(double t)
    {
        if (!_pingPong)
            return (int)((long)(t * _fps) % _frames);
        // One leg covers the video's length L at full speed, slowing to a stop over Ease at its end and starting up
        // again over Ease at its start (each ramp covers Ease / 2 of the video), so a leg takes L + Ease.
        var len = (_frames - 1) / _fps;
        var r = Math.Min(Ease, len / 2);
        var leg = len + r;
        var s = t % (2 * leg);
        var back = s >= leg;
        if (back)
            s -= leg;
        double pos;
        if (s < r)
            pos = s * s / (2 * r);
        else if (s <= len)
            pos = r / 2 + (s - r);
        else
        {
            var q = leg - s;
            pos = len - q * q / (2 * r);
        }
        if (back)
            pos = len - pos;
        return Math.Clamp((int)Math.Round(pos * _fps), 0, _frames - 1);
    }

    private static void DecodeBc1(byte[] src, byte[] dst, int w, int h)
    {
        var bw = w / 4;
        Span<byte> pal = stackalloc byte[16];
        for (int by = 0, b = 0; by < h / 4; by++)
            for (var bx = 0; bx < bw; bx++, b += 8)
            {
                int c0 = src[b] | src[b + 1] << 8, c1 = src[b + 2] | src[b + 3] << 8;
                var idx = BitConverter.ToUInt32(src, b + 4);
                Rgb(c0, pal[..4]);
                Rgb(c1, pal.Slice(4, 4));
                for (var ch = 0; ch < 3; ch++)
                    if (c0 > c1)
                    {
                        pal[8 + ch] = (byte)((2 * pal[ch] + pal[4 + ch]) / 3);
                        pal[12 + ch] = (byte)((pal[ch] + 2 * pal[4 + ch]) / 3);
                    }
                    else
                    {
                        pal[8 + ch] = (byte)((pal[ch] + pal[4 + ch]) / 2);
                        pal[12 + ch] = 0;
                    }
                pal[11] = 255;
                pal[15] = 255;
                for (var y = 0; y < 4; y++)
                {
                    var row = ((by * 4 + y) * w + bx * 4) * 4;
                    for (var x = 0; x < 4; x++, idx >>= 2)
                    {
                        var k = (int)(idx & 3) * 4;
                        var d = row + x * 4;
                        dst[d] = pal[k];
                        dst[d + 1] = pal[k + 1];
                        dst[d + 2] = pal[k + 2];
                        dst[d + 3] = 255;
                    }
                }
            }
    }

    private static void Rgb(int c, Span<byte> o)
    {
        int r = c >> 11 & 31, g = c >> 5 & 63, b = c & 31;
        o[0] = (byte)(r << 3 | r >> 2);
        o[1] = (byte)(g << 2 | g >> 4);
        o[2] = (byte)(b << 3 | b >> 2);
        o[3] = 255;
    }

    public void Dispose()
    {
        _stop = true;
        _wanted = false;
        _wake.Set();
        _thread.Join(1000);
        Texture.Dispose();
        _wake.Dispose();
    }
}
