using ChaosGate;

namespace UiSuite;

/// <summary>
/// Every texture UI Suite makes goes through here, so on unload anything still alive is freed, including one a worker
/// finished just after its owner was disposed. After <see cref="ReleaseAll"/> no more are made.
/// </summary>
internal static class SuiteTextures
{
    private static readonly object Lock = new();
    private static readonly List<GameTexture> Made = new();
    private static bool _closed;

    public static GameTexture? Create(int width, int height, byte[] rgba)
    {
        lock (Lock)
        {
            if (_closed)
                return null;
            var t = GameTexture.Create(width, height, rgba);
            if (t != null)
            {
                Made.RemoveAll(x => x.IsDisposed);
                Made.Add(t);
            }
            return t;
        }
    }

    /// <summary>On start: textures may be made again (a plugin switched off and on in the same load).</summary>
    public static void Open()
    {
        lock (Lock)
            _closed = false;
    }

    /// <summary>On unload, last: frees what is left and makes no more.</summary>
    public static int ReleaseAll()
    {
        lock (Lock)
        {
            _closed = true;
            var left = 0;
            foreach (var t in Made)
                if (!t.IsDisposed)
                {
                    left++;
                    t.Dispose();
                }
            Made.Clear();
            return left;
        }
    }
}
