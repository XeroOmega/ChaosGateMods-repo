using System.Diagnostics;
using System.Text;

namespace TitleBars;

/// <summary>
/// Follows the game client's own log (Logs\Public\client-&lt;pid&gt;.log next to the client's Data folder) on a background
/// task. The client writes a line naming its town or field module once the player is in the world, and a disconnect
/// line when it drops back to the front end. Nothing else is read.
/// </summary>
internal sealed class ClientLog : IDisposable
{
    public enum Event { None = 0, World = 1, BackToTitle = 2 }

    private static readonly string[] WorldMarks = ["::fragment_town", "::fragment_field", "::fragment_dungeon"];
    private static readonly string[] TitleMarks = ["disconnect transition", "Disconnected from the server"];

    private readonly CancellationTokenSource _stop = new();
    private readonly Task _task;
    private volatile int _last;
    private int _count;
    private volatile string _status = "looking for the client log";

    public string Path { get; }
    public Event Last => (Event)_last;
    /// <summary>Goes up by one for every World or BackToTitle line read.</summary>
    public int Count => Volatile.Read(ref _count);
    public string Status => _status;

    public ClientLog() : this(FindPath()) { }

    internal ClientLog(string path)
    {
        Path = path;
        _task = Path.Length == 0 ? Task.CompletedTask : Task.Run(() => Run(_stop.Token));
        if (Path.Length == 0)
            _status = "the client's folder could not be found";
    }

    private static string FindPath()
    {
        try
        {
            var exe = Process.GetCurrentProcess().MainModule?.FileName ?? "";
            var root = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(exe));
            if (!string.IsNullOrEmpty(root))
                return System.IO.Path.Combine(root, "Logs", "Public", $"client-{Environment.ProcessId}.log");
        }
        catch (Exception) { }
        return "";
    }

    private async Task Run(CancellationToken stop)
    {
        long offset = 0;
        var pending = new StringBuilder();
        var buffer = new byte[64 * 1024];
        var decoder = Encoding.UTF8.GetDecoder();
        var chars = new char[Encoding.UTF8.GetMaxCharCount(buffer.Length)];
        while (!stop.IsCancellationRequested)
        {
            try
            {
                if (File.Exists(Path))
                {
                    using var f = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    if (f.Length < offset)
                    {
                        offset = 0;
                        pending.Clear();
                        decoder.Reset();
                    }
                    f.Position = offset;
                    int read;
                    while ((read = f.Read(buffer, 0, buffer.Length)) > 0 && !stop.IsCancellationRequested)
                    {
                        offset += read;
                        var n = decoder.GetChars(buffer, 0, read, chars, 0);
                        for (var i = 0; i < n; i++)
                        {
                            var c = chars[i];
                            if (c == '\n')
                            {
                                Line(pending.ToString());
                                pending.Clear();
                            }
                            else if (pending.Length < 8192)
                                pending.Append(c);
                        }
                    }
                    _status = "reading the client log";
                }
                else
                    _status = "the client log is not there (yet)";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _status = "the client log could not be read: " + ex.Message;
            }
            try { await Task.Delay(400, stop); }
            catch (TaskCanceledException) { break; }
        }
    }

    private void Line(string line)
    {
        var e = Event.None;
        foreach (var m in WorldMarks)
            if (line.Contains(m, StringComparison.Ordinal))
                e = Event.World;
        if (e == Event.None)
            foreach (var m in TitleMarks)
                if (line.Contains(m, StringComparison.OrdinalIgnoreCase))
                    e = Event.BackToTitle;
        if (e == Event.None)
            return;
        _last = (int)e;
        Interlocked.Increment(ref _count);
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _task.Wait(2000); } catch (Exception) { }
        _stop.Dispose();
    }
}
