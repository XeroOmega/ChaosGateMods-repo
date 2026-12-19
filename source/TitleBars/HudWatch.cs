using ChaosGate;

namespace TitleBars;

/// <summary>
/// Tells whether the game's in-world HUD is being drawn, the way Status Effects Layout and Custom HUD do: a root watch
/// on the HUD draw function (client 0.1.825) gives the HUD object each frame, and your own status entry in it must look
/// real. The HUD is drawn only once you are in a town or field. Nothing in the game is changed.
/// </summary>
internal sealed class HudWatch : IDisposable
{
    private const string HudDrawSig = "55 41 57 41 56 41 55 41 54 56 57 53 48 81 EC 48 04 00 00 48 8D AC 24 80 00 00 00 44 0F 29 BD B0 03 00 00";
    private const int H_MemberCount = 0x15A8;
    private const int H_Self = 0x2770;
    private const int E_MaxHp = 26;

    private readonly PluginContext _ctx;
    private readonly GameMemory _mem;
    private nint _hudDraw;
    private RootWatch? _watch;
    private bool _failed;
    private double _nextArm;
    private ulong _lastHits;
    private double _lastHitTime = -1;
    private nint _h;

    public string Status { get; private set; } = "starting";
    /// <summary>The watch is armed, so <see cref="Live"/> can be trusted.</summary>
    public bool Working => _watch != null;
    /// <summary>The HUD was drawn with a real player entry this frame (within half a second).</summary>
    public bool Live { get; private set; }

    public HudWatch(PluginContext ctx)
    {
        _ctx = ctx;
        _mem = ctx.Memory;
    }

    private void Arm()
    {
        if (_watch != null || _failed || _ctx.Game.Time < _nextArm)
            return;
        _nextArm = _ctx.Game.Time + 5;
        if (!_mem.Available)
        {
            Status = "memory access is unavailable";
            return;
        }
        if (_hudDraw == 0)
            _hudDraw = _mem.Resolve("titlebars-huddraw", HudDrawSig);
        if (_hudDraw == 0)
        {
            _failed = true;
            Status = "the game's HUD was not found in this client version";
            _ctx.Log.Info("HUD watch: " + Status);
            return;
        }
        // Status Effects Layout starts at slot 0 and Custom HUD at slot 2; start elsewhere.
        foreach (var slot in new[] { 1, 3, 2, 0 })
        {
            _watch = _mem.ArmRoot(slot, _hudDraw, out var why);
            if (_watch != null)
            {
                Status = $"working (slot {slot})";
                _ctx.Log.Info("HUD watch: armed in slot " + slot);
                return;
            }
            if (why == RootArmFailure.SlotBusy)
                continue;
            if (why.IsPermanent())
            {
                _failed = true;
                Status = $"not possible on this system ({why})";
                _ctx.Log.Info("HUD watch: " + Status);
            }
            else
                Status = $"waiting ({why})";
            return;
        }
        Status = "no free memory watch slot (other plugins use all four); retrying";
    }

    /// <summary>Every frame on the render thread.</summary>
    public void Poll()
    {
        Arm();
        Live = false;
        if (_watch == null || !_watch.Latest(out var args, out var hits))
            return;
        var now = _ctx.Game.Time;
        if (hits != _lastHits)
        {
            _lastHits = hits;
            _lastHitTime = now;
            _h = (nint)args.Arg1;
        }
        if (_lastHitTime < 0 || now - _lastHitTime > 0.5 || _h == 0)
            return;
        Live = HasPlayer(_h);
    }

    private bool HasPlayer(nint h)
    {
        if (_mem.Read<long>(h + H_MemberCount, out var count) && count is >= 1 and <= 3)
            return true;
        if (!_mem.Read<ulong>(h + H_Self, out var id) || id == ulong.MaxValue)
            return false;
        return _mem.Read<ushort>(h + H_Self + E_MaxHp, out var maxHp) && maxHp is > 0 and <= 9999;
    }

    public void Dispose()
    {
        _watch?.Dispose();
        _watch = null;
    }
}
