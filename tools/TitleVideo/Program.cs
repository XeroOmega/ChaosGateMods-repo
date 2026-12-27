// Builds UI Suite's title screen videos (TitleArt/world-video.bin, TitleArt/chars-video.bin) from a video file, without
// its sound: ffmpeg decodes the frames, and each is stored as a JPEG (the default: small enough to ship in the mod's
// zip; UI Suite decodes them with Windows' own image decoder, WIC) or as BC1 blocks (4 bits a pixel, as Texture Packs
// stores art). Either way the file is read from disk a frame at a time while it plays.
//
//   dotnet run --project tools/TitleVideo -c Release -- <video> <out.bin> [--format jpeg|bc1] [--quality 6]
//       [--loop pingpong|crossfade] [--crossfade 1.5] [--width W --height H]
//
// --loop pingpong (the default): the frames as they are; the player runs them forward, then backward, easing to a stop
// at each end, so every frame shown is one of the video's (a crossfade doubles a moving camera's picture).
// --loop crossfade: the end crossfaded into the start for --crossfade seconds, played round and round.
// --quality: ffmpeg's JPEG quality, 2 (best, biggest) to 31; 6 gives about 20 MB for 10 s of 1280 x 720 at 24 fps.
//
// The file: a 64-byte header (little-endian u32s) "XWVD", version 1, width, height, fps numerator, fps denominator,
// frames, format (1 BC1, 2 JPEG), loop mode (0 round and round, 1 ping-pong). BC1: the frames one after another, each
// width * height / 2 bytes, blocks left to right, top to bottom. JPEG: frames + 1 u64 offsets from the file's start
// (frame i is offset[i] .. offset[i + 1]), then the JPEGs.

using System.Diagnostics;
using System.Globalization;
using System.Text;

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("usage: TitleVideo <video> <out.bin> [--format jpeg|bc1] [--quality 6] [--loop pingpong|crossfade] [--crossfade seconds] [--width W --height H]");
            return 2;
        }
        string input = args[0], output = args[1];
        var crossfade = 1.5;
        var pingpong = true;
        var jpeg = true;
        var quality = 6;
        int width = 0, height = 0;
        for (var i = 2; i + 1 < args.Length; i += 2)
            switch (args[i])
            {
                case "--crossfade": crossfade = double.Parse(args[i + 1], CultureInfo.InvariantCulture); break;
                case "--loop": pingpong = args[i + 1] switch { "pingpong" => true, "crossfade" => false, _ => throw new ArgumentException("--loop pingpong|crossfade") }; break;
                case "--format": jpeg = args[i + 1] switch { "jpeg" => true, "bc1" => false, _ => throw new ArgumentException("--format jpeg|bc1") }; break;
                case "--quality": quality = Math.Clamp(int.Parse(args[i + 1]), 2, 31); break;
                case "--width": width = int.Parse(args[i + 1]); break;
                case "--height": height = int.Parse(args[i + 1]); break;
                default: Console.Error.WriteLine("unknown option " + args[i]); return 2;
            }

        var probe = Run("ffprobe", ["-v", "error", "-select_streams", "v:0", "-count_packets", "-show_entries",
            "stream=width,height,r_frame_rate,nb_read_packets", "-of", "csv=p=0", input]).Trim().Split(',');
        int srcW = int.Parse(probe[0]), srcH = int.Parse(probe[1]);
        var rate = probe[2].Split('/');
        int fpsNum = int.Parse(rate[0]), fpsDen = rate.Length > 1 ? int.Parse(rate[1]) : 1;
        var n = int.Parse(probe[3]);
        if (width == 0 || height == 0)
            (width, height) = (srcW, srcH);
        width = width / 4 * 4;
        height = height / 4 * 4;
        var c = pingpong ? 0 : (int)Math.Round(crossfade * fpsNum / fpsDen);
        c = Math.Clamp(c, 0, n / 2);
        var loop = n - c;
        Console.WriteLine($"{input}: {srcW} x {srcH}, {fpsNum}/{fpsDen} fps, {n} frames -> {width} x {height}, " +
                          (pingpong ? $"{loop} frames, ping-pong" : $"{loop} frames looping ({c} crossfaded)") +
                          (jpeg ? $", JPEG quality {quality}" : ", BC1"));

        var size = width * height * 4;
        // A crossfade needs the end's frames while writing the start's: a first pass keeps them.
        var tails = new List<byte[]>();
        if (c > 0)
            using (var first = Decode(input, width, height))
            {
                var buf = new byte[size];
                for (var i = 0; ReadFull(first.StandardOutput.BaseStream, buf); i++)
                    if (i >= loop)
                        tails.Add((byte[])buf.Clone());
                first.WaitForExit();
            }

        using var file = new FileStream(output, FileMode.Create, FileAccess.Write);
        var header = new byte[64];
        Encoding.ASCII.GetBytes("XWVD").CopyTo(header, 0);
        uint[] fields = [1, (uint)width, (uint)height, (uint)fpsNum, (uint)fpsDen, (uint)loop, jpeg ? 2u : 1u, pingpong ? 1u : 0u];
        for (var i = 0; i < fields.Length; i++)
            BitConverter.TryWriteBytes(header.AsSpan(4 + i * 4), fields[i]);
        file.Write(header);

        var temp = jpeg ? Directory.CreateTempSubdirectory("titlevideo-") : null;
        Process? enc = null;
        if (temp != null)
            enc = Process.Start(new ProcessStartInfo("ffmpeg", ["-v", "error", "-f", "rawvideo", "-pix_fmt", "rgba",
                "-s", $"{width}x{height}", "-i", "-", "-q:v", quality.ToString(CultureInfo.InvariantCulture), "-pix_fmt", "yuvj420p",
                Path.Combine(temp.FullName, "%05d.jpg")]) { RedirectStandardInput = true })!;
        var bc = jpeg ? null : new byte[width * height / 2];
        var got = 0;
        using (var p = Decode(input, width, height))
        {
            var frame = new byte[size];
            while (got < loop && ReadFull(p.StandardOutput.BaseStream, frame))
            {
                if (got < c)
                {
                    // Out frame k (0..c-1): the end's frame loop + k fading into the start's frame k.
                    var w = (float)got / c;
                    var tail = tails[got];
                    for (var b = 0; b < size; b++)
                        frame[b] = (byte)MathF.Round(tail[b] * (1 - w) + frame[b] * w);
                }
                got++;
                if (enc != null)
                    enc.StandardInput.BaseStream.Write(frame);
                else
                {
                    Bc1.Encode(frame, width, height, bc!);
                    file.Write(bc);
                }
            }
            try { p.Kill(); } catch (InvalidOperationException) { }
        }
        if (got != loop)
        {
            Console.Error.WriteLine($"ffmpeg gave {got} frames, ffprobe said {n}");
            return 1;
        }
        if (enc != null && temp != null)
        {
            enc.StandardInput.Close();
            enc.WaitForExit();
            if (enc.ExitCode != 0)
                throw new Exception($"ffmpeg's JPEG encoder failed ({enc.ExitCode})");
            var jpgs = Enumerable.Range(1, loop).Select(i => File.ReadAllBytes(Path.Combine(temp.FullName, $"{i:00000}.jpg"))).ToList();
            var at = 64L + 8L * (loop + 1);
            foreach (var j in jpgs.Prepend(null))
            {
                if (j != null)
                    at += j.Length;
                file.Write(BitConverter.GetBytes(j == null ? 64L + 8L * (loop + 1) : at));
            }
            foreach (var j in jpgs)
                file.Write(j);
            temp.Delete(true);
        }
        Console.WriteLine($"{output}: {file.Length} bytes");
        return 0;
    }

    static Process Decode(string input, int width, int height) =>
        Process.Start(new ProcessStartInfo("ffmpeg", ["-v", "error", "-i", input, "-an", "-vf", $"scale={width}:{height}:flags=lanczos",
            "-f", "rawvideo", "-pix_fmt", "rgba", "-"]) { RedirectStandardOutput = true })!;

    static bool ReadFull(Stream s, byte[] buf)
    {
        var off = 0;
        while (off < buf.Length)
        {
            var r = s.Read(buf, off, buf.Length - off);
            if (r <= 0)
                return false;
            off += r;
        }
        return true;
    }

    static string Run(string exe, string[] args)
    {
        var psi = new ProcessStartInfo(exe, args) { RedirectStandardOutput = true };
        using var p = Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0)
            throw new Exception($"{exe} failed ({p.ExitCode})");
        return o;
    }
}

/// <summary>A plain BC1 encoder: each block's colours along the diagonal of its bounding box that follows how its
/// channels vary together, inset a little, each pixel the nearest of the four.</summary>
static class Bc1
{
    public static void Encode(byte[] rgba, int w, int h, byte[] dst)
    {
        var bw = w / 4;
        Parallel.For(0, h / 4, by =>
        {
            Span<int> px = stackalloc int[48];
            for (var bx = 0; bx < bw; bx++)
            {
                for (var y = 0; y < 4; y++)
                    for (var x = 0; x < 4; x++)
                    {
                        var s = ((by * 4 + y) * w + bx * 4 + x) * 4;
                        var d = (y * 4 + x) * 3;
                        px[d] = rgba[s];
                        px[d + 1] = rgba[s + 1];
                        px[d + 2] = rgba[s + 2];
                    }
                Block(px, dst.AsSpan((by * bw + bx) * 8, 8));
            }
        });
    }

    static void Block(Span<int> px, Span<byte> o)
    {
        Span<int> lo = stackalloc int[3], hi = stackalloc int[3], mean = stackalloc int[3];
        for (var ch = 0; ch < 3; ch++)
        {
            lo[ch] = 255;
            hi[ch] = 0;
            var sum = 0;
            for (var i = 0; i < 16; i++)
            {
                var v = px[i * 3 + ch];
                lo[ch] = Math.Min(lo[ch], v);
                hi[ch] = Math.Max(hi[ch], v);
                sum += v;
            }
            mean[ch] = sum / 16;
        }
        // Green and blue against red (or green when red is flat): flip a channel's ends when it falls as red rises.
        long crg = 0, crb = 0, cgb = 0;
        for (var i = 0; i < 16; i++)
        {
            int r = px[i * 3] - mean[0], g = px[i * 3 + 1] - mean[1], b = px[i * 3 + 2] - mean[2];
            crg += r * g;
            crb += r * b;
            cgb += g * b;
        }
        var flat = hi[0] - lo[0] < 4;
        if (!flat && crg < 0)
            (lo[1], hi[1]) = (hi[1], lo[1]);
        if (flat ? cgb < 0 : crb < 0)
            (lo[2], hi[2]) = (hi[2], lo[2]);
        for (var ch = 0; ch < 3; ch++)
        {
            var inset = (hi[ch] - lo[ch]) / 16;
            hi[ch] -= inset;
            lo[ch] += inset;
        }
        var c0 = To565(hi);
        var c1 = To565(lo);
        if (c0 < c1)
            (c0, c1) = (c1, c0);
        uint idx = 0;
        if (c0 != c1)
        {
            Span<int> pal = stackalloc int[12];
            From565(c0, pal[..3]);
            From565(c1, pal.Slice(3, 3));
            for (var ch = 0; ch < 3; ch++)
            {
                pal[6 + ch] = (2 * pal[ch] + pal[3 + ch]) / 3;
                pal[9 + ch] = (pal[ch] + 2 * pal[3 + ch]) / 3;
            }
            for (var i = 0; i < 16; i++)
            {
                var best = 0;
                var bestD = int.MaxValue;
                for (var k = 0; k < 4; k++)
                {
                    int dr = px[i * 3] - pal[k * 3], dg = px[i * 3 + 1] - pal[k * 3 + 1], db = px[i * 3 + 2] - pal[k * 3 + 2];
                    var dd = dr * dr * 3 + dg * dg * 4 + db * db * 2;
                    if (dd < bestD)
                        (bestD, best) = (dd, k);
                }
                idx |= (uint)best << (i * 2);
            }
        }
        BitConverter.TryWriteBytes(o, (ushort)c0);
        BitConverter.TryWriteBytes(o[2..], (ushort)c1);
        BitConverter.TryWriteBytes(o[4..], idx);
    }

    static int To565(ReadOnlySpan<int> c) =>
        ((c[0] * 31 + 127) / 255 << 11) | ((c[1] * 63 + 127) / 255 << 5) | ((c[2] * 31 + 127) / 255);

    static void From565(int c, Span<int> o)
    {
        int r = c >> 11 & 31, g = c >> 5 & 63, b = c & 31;
        o[0] = r << 3 | r >> 2;
        o[1] = g << 2 | g >> 4;
        o[2] = b << 3 | b >> 2;
    }
}
