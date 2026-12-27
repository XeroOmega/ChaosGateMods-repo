using System.Numerics;
using System.Reflection;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// Character select's video under the character: the game draws its grey parchment (256 x 256) behind the 3D view and
/// the model over it, so pictures put into that texture sit under every model at any window size. A swap at 4 times
/// its size (1024 x 1024) gets new pixels each video frame through TextureSwap.Update, which only newer ChaosGate
/// builds have (found by reflection: on older builds <see cref="Available"/> is false and nothing here runs). While it
/// shows, Title Bars' Background leaves the parchment to it (<see cref="ActiveKey"/>).
/// <para>With the parchment held still (<see cref="CharsBackdropFreeze"/>) each texel sits at one place in the picture
/// (512 x 448 units over TitleBars.TitlePicture.Rect), measured with a gradient at 1920 x 1080 and then matched to the
/// video round the box to a quarter pixel: u = 3.9954 X - 1.24 and v = 811.93 - 3.6295 Y texels (v wraps round 1024),
/// with the game's quad holding the texture twice each way. CharsBackdropFreeze makes the quad hold it once, so these
/// halve and one copy covers the whole 3D view (the picture's width, the window's height): tall models' heads, near
/// the view's top, stand in the video too. Each texel takes the video's pixel at its place (bilinear), so the video
/// under the character lines up with the one round it.</para>
/// </summary>
internal sealed class CharsVideoUnder : IDisposable
{
    private static readonly TextureKey Parchment = new(256, 256, 0xaa19aae5a938b844);
    /// <summary>The texture's side: 4 times the game's 256. 2048 (8 times, the most ChaosGate takes) was tried and was no
    /// sharper on screen (the game draws the 3D view at its own resolution and scales it to the picture) for twice the CPU
    /// time, so 1024 it is.</summary>
    public const int Size = 1024;
    /// <summary>AppDomain flag for Title Bars' Background: true while this swap carries the parchment.</summary>
    internal const string ActiveKey = "UiMenu.CharsVideoUnder";

    // With the quad's UVs at 255 (CharsBackdropFreeze): half the game's 511, measured at 511 as u = 3.9954 X - 1.24,
    // v = 811.93 - 3.6295 Y (v counted up from the window's bottom, Y = 505.8).
    // In texels of a 1024 texture; this one is Size wide, so times Size / 1024.
    private const float Texels = Size / 1024f;
    private const float UPerX = 3.9954f * 255f / 511f * Texels, U0 = -1.24f * 255f / 511f * Texels,
        VPerY = 3.6295f * 255f / 511f * Texels, V0 = 3.6295f * 255f / 511f * 505.8f * Texels;
    /// <summary>The picture's Y (in 512 x 448 units) from which down the texture holds the video once (the window's
    /// top, so the whole 3D view).</summary>
    public const float KeepFrom = (V0 - Size) / VPerY;

    private delegate bool UpdateFn(ReadOnlySpan<byte> rgba, int width, int height, int stride);

    /// <summary>The texture is the picture scaled (u and v each a straight line of X and Y), so each texel column takes
    /// the same video column and each row the same video row: per column the video pixel left of its place (byte
    /// offset in a row) and how far right it is towards the next (0..256), per row the row above (byte offset) and how
    /// far down.</summary>
    private sealed class Map
    {
        public int W, H;
        public Vector2 Uv0, Uv1;
        public bool Whole;
        public int[] Col = Array.Empty<int>(), Row = Array.Empty<int>();
        public ushort[] Fx = Array.Empty<ushort>(), Fy = Array.Empty<ushort>();
    }

    private TextureSwap? _swap;
    private volatile UpdateFn? _update;
    private volatile bool _active;
    private volatile Map? _map;
    private sealed record Lay(Vector2 Uv0, Vector2 Uv1, bool Whole);
    private volatile Lay? _layout;
    private readonly byte[] _px = Black();
    private volatile string _status = "";

    public string Status => _status;

    /// <summary>ChaosGate has TextureSwap.Update (a build with live swap pixels).</summary>
    public static bool Available { get; } = typeof(TextureSwap).GetMethod("Update", BindingFlags.Public | BindingFlags.Instance,
        new[] { typeof(ReadOnlySpan<byte>), typeof(int), typeof(int), typeof(int) }) != null;

    /// <summary>Shows the video as the parchment (from its next frame). False when it can't.</summary>
    public bool Show()
    {
        if (!Available)
        {
            _status = "this ChaosGate can't change a texture's pixels while the game runs (TextureSwap.Update), so the video stays round the character";
            return false;
        }
        var fresh = false;
        if (_swap == null)
        {
            lock (_px)
                _swap = TextureSwap.Register(Parchment, Size, Size, _px, 0, "UiSuite character select video");
            fresh = true;
            if (_swap == null)
            {
                _status = "ChaosGate refused the swap for the character's background (texture swap off, or its memory limit)";
                return false;
            }
            var m = typeof(TextureSwap).GetMethod("Update", BindingFlags.Public | BindingFlags.Instance,
                new[] { typeof(ReadOnlySpan<byte>), typeof(int), typeof(int), typeof(int) });
            _update = m == null ? null : (UpdateFn)Delegate.CreateDelegate(typeof(UpdateFn), _swap, m);
        }
        if (!_active)
        {
            // The picture made while off (the swap keeps the last one it was given).
            if (!fresh && _update is { } update)
                lock (_px)
                    update(_px, Size, Size, 0);
            _active = true;
            _swap.Enabled = true;
            AppDomain.CurrentDomain.SetData(ActiveKey, true);
            _status = "the video plays under the character";
        }
        return true;
    }

    /// <summary>The part of the video that covers the picture (as the video round the box is drawn).
    /// <paramref name="whole"/>: character creation's quad, the texture once over the whole picture (CreateBackdrop),
    /// so the texture holds uv0..uv1 of the video, its rows counted up from the bottom as the game's v is.</summary>
    public void Layout(Vector2 uv0, Vector2 uv1, bool whole = false)
    {
        if (_layout is not { } l || l.Uv0 != uv0 || l.Uv1 != uv1 || l.Whole != whole)
            _layout = new Lay(uv0, uv1, whole);
    }

    /// <summary>On the video's worker thread, after each frame is decoded: the frame put into the parchment.</summary>
    public void Push(byte[] rgba, int w, int h)
    {
        if (!Available || _layout is not { } lay)
            return;
        var map = _map;
        if (map == null || map.W != w || map.H != h || map.Uv0 != lay.Uv0 || map.Uv1 != lay.Uv1 || map.Whole != lay.Whole)
            _map = map = lay.Whole ? BuildWhole(w, h, lay.Uv0, lay.Uv1) : Build(w, h, lay.Uv0, lay.Uv1);
        // Filled while off too (the video's first frame, made ready while it's paused), so it shows from the start.
        lock (_px)
        {
            Fill(map, rgba, _px);
            if (_active && _update is { } update && !update(_px, Size, Size, 0))
                _status = "ChaosGate refused the video's new picture (the DX12 renderer can't change it yet)";
        }
    }

    private static Map Build(int w, int h, Vector2 uv0, Vector2 uv1)
    {
        var map = new Map
        {
            W = w, H = h, Uv0 = uv0, Uv1 = uv1, Col = new int[Size], Row = new int[Size], Fx = new ushort[Size], Fy = new ushort[Size],
        };
        for (var t = 0; t < Size; t++)
        {
            var x = (t + 0.5f - U0) / UPerX;
            var vx = Math.Clamp((uv0.X + x / 512f * (uv1.X - uv0.X)) * w - 0.5f, 0f, w - 1.001f);
            var ix = (int)vx;
            map.Col[t] = ix * 4;
            map.Fx[t] = (ushort)((vx - ix) * 256f);
            // v wraps: the texture holds the picture once, from the window's top.
            var y = (V0 - (t + 0.5f)) / VPerY;
            while (y < KeepFrom)
                y += Size / VPerY;
            while (y >= KeepFrom + Size / VPerY)
                y -= Size / VPerY;
            var vy = Math.Clamp((uv0.Y + y / 448f * (uv1.Y - uv0.Y)) * h - 0.5f, 0f, h - 1.001f);
            var iy = (int)vy;
            map.Row[t] = iy * w * 4;
            map.Fy[t] = (ushort)((vy - iy) * 256f);
        }
        return map;
    }

    /// <summary>The texture once over the picture: column t at t / Size across, row t at t / Size up from the bottom.</summary>
    private static Map BuildWhole(int w, int h, Vector2 uv0, Vector2 uv1)
    {
        var map = new Map
        {
            W = w, H = h, Uv0 = uv0, Uv1 = uv1, Whole = true, Col = new int[Size], Row = new int[Size], Fx = new ushort[Size], Fy = new ushort[Size],
        };
        for (var t = 0; t < Size; t++)
        {
            var f = (t + 0.5f) / Size;
            var vx = Math.Clamp((uv0.X + f * (uv1.X - uv0.X)) * w - 0.5f, 0f, w - 1.001f);
            var ix = (int)vx;
            map.Col[t] = ix * 4;
            map.Fx[t] = (ushort)((vx - ix) * 256f);
            var vy = Math.Clamp((uv0.Y + (1f - f) * (uv1.Y - uv0.Y)) * h - 0.5f, 0f, h - 1.001f);
            var iy = (int)vy;
            map.Row[t] = iy * w * 4;
            map.Fy[t] = (ushort)((vy - iy) * 256f);
        }
        return map;
    }

    /// <summary>Bilinear, rows spread over the CPU's cores.</summary>
    private static void Fill(Map map, byte[] src, byte[] dst)
    {
        var w4 = map.W * 4;
        Parallel.For(0, Size / 64, band =>
        {
            for (var tv = band * 64; tv < band * 64 + 64; tv++)
            {
                int r = map.Row[tv], fy = map.Fy[tv], gy = 256 - fy;
                var o = tv * Size * 4;
                for (var tu = 0; tu < Size; tu++, o += 4)
                {
                    int a = r + map.Col[tu], fx = map.Fx[tu], gx = 256 - fx;
                    for (var k = 0; k < 3; k++)
                    {
                        var top = src[a + k] * gx + src[a + 4 + k] * fx;
                        var bottom = src[a + w4 + k] * gx + src[a + w4 + 4 + k] * fx;
                        dst[o + k] = (byte)((top * gy + bottom * fy) >> 16);
                    }
                }
            }
        });
    }

    private static byte[] Black()
    {
        var px = new byte[Size * Size * 4];
        for (var i = 3; i < px.Length; i += 4)
            px[i] = 255;
        return px;
    }

    /// <summary>Back to Title Bars' Background (or the game's parchment): the swap stays registered, off.</summary>
    public void Hide()
    {
        if (!_active)
            return;
        _active = false;
        if (_swap != null)
            _swap.Enabled = false;
        AppDomain.CurrentDomain.SetData(ActiveKey, false);
    }

    public void Dispose()
    {
        Hide();
        _swap?.Dispose();
        _swap = null;
        _update = null;
    }
}
