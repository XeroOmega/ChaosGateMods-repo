using ChaosGate;

namespace StatusLayout;

/// <summary>
/// Reads your status effects and buff timers from the game's HUD object, with the same fields as the Custom HUD plugin.
/// The HUD object comes from <see cref="HudHooks"/>, not a memory watch slot, so Custom HUD keeps the slot it needs.
/// Offsets are for client 0.1.825.
/// </summary>
internal sealed class GameData : IDisposable
{
    // The HUD draw function's entry (client 0.1.825). Custom HUD watches the same function.
    private const string HudDrawSig = "55 41 57 41 56 41 55 41 54 56 57 53 48 81 EC 48 04 00 00 48 8D AC 24 80 00 00 00 44 0F 29 BD B0 03 00 00";

    private const int H_Members = 0x15A0;      // pointer to the party list
    private const int H_MemberCount = 0x15A8;
    private const int MemberStride = 56;
    private const int H_Self = 0x2770;         // your own entry, used when not in a party
    private const int H_TimersOn = 0x537B;     // the game's Buff Timers option
    private const int H_OwnTimers = 0x5388;    // your 15 timer bytes when not in a party
    private const int H_IdentCap = 0xE58, H_Idents = 0xE60, H_IdentCount = 0xE68;
    private const int IdentStride = 168, I_Timers = 86;
    private const int E_Hp = 24, E_MaxHp = 26, E_Cond = 32;
    private const int H_MenuState = 0x51BA;    // 1-3 while a game menu is up
    private const int H_Action = 0x2C50;       // 9 while the main menu is open
    public const int TimerBytes = 15, FirstTimed = 20, LastTimed = 34;

    private readonly ModuleContext _ctx;
    private readonly GameMemory _mem;
    private readonly HudHooks _hooks = new();
    private Task<(List<HookSite> Sites, string Why)>? _find;
    private bool _failed;
    private long _lastCalls = -1;
    private double _lastHitTime = -1;
    private nint _h;

    public string Status { get; private set; } = "starting";
    public bool Warn { get; private set; }

    /// <summary>True while the HUD is being drawn and your entry could be read this frame.</summary>
    public bool Live { get; private set; }
    public ulong Conditions { get; private set; }
    public bool TimersOn { get; private set; }
    public byte[] Timers { get; } = new byte[TimerBytes];
    /// <summary>A game menu is open (the game hides its own HUD then). Read the same way as Custom HUD.</summary>
    public bool GameMenuOpen { get; private set; }
    private bool _menuHeld;
    private double _menuClosedAt = -1;

    public GameData(ModuleContext ctx)
    {
        _ctx = ctx;
        _mem = ctx.Memory;
    }

    public int Timer(int bit) => TimersOn && bit is >= FirstTimed and <= LastTimed ? Timers[bit - FirstTimed] : -1;

    public int Hooks => _hooks.Count;

    private void Hook()
    {
        if (_failed || _hooks.Count > 0)
            return;
        if (_find == null)
        {
            if (!_mem.Available)
            {
                (Status, Warn, _failed) = ("Memory access is unavailable. ChaosGate needs an update.", true, true);
                return;
            }
            var draw = _mem.Resolve("statuslayout-huddraw", HudDrawSig);
            if (draw == 0)
            {
                (Status, Warn, _failed) = ("The game's HUD was not found in this client version.", true, true);
                _ctx.Log.Info(Status);
                return;
            }
            var target = (int)(draw - _mem.ImageBase);
            var img = new GameImage(_mem);
            Status = "looking for the HUD";
            _find = Task.Run(() =>
            {
                var sites = HudHook.Find(img, target, out var why);
                return (sites, why);
            });
            return;
        }
        if (!_find.IsCompleted)
            return;
        var (found, reason) = _find.IsCompletedSuccessfully ? _find.Result : (new List<HookSite>(), _find.Exception?.InnerException?.Message ?? "search failed");
        _find = null;
        _failed = true;
        if (found.Count == 0)
        {
            (Status, Warn) = ("Not supported on this client: " + reason + ".", true);
            _ctx.Log.Info(Status);
            return;
        }
        var err = _hooks.Install(_ctx, found);
        (Status, Warn) = err.Length == 0 ? ("working", false) : (err, true);
    }

    /// <summary>Every frame on the render thread.</summary>
    public void Poll()
    {
        Hook();
        Live = false;
        GameMenuOpen = false;
        if (_hooks.Count == 0)
            return;
        var now = _ctx.Game.Time;
        var calls = _hooks.Calls;
        if (calls != _lastCalls)
        {
            _lastCalls = calls;
            _lastHitTime = now;
            _h = _hooks.Hud;
        }
        if (_lastHitTime < 0 || now - _lastHitTime > 0.5 || _h == 0)
            return;
        GameMenuOpen = ReadMenuOpen(now);
        Live = Read();
    }

    private bool ReadMenuOpen(double now)
    {
        var state = _mem.Read<ushort>(_h + H_MenuState, out var v) ? v : (ushort)0;
        if (state is >= 1 and <= 3 && (_menuHeld || (state != 3 && _mem.Read<byte>(_h + H_Action, out var act) && act == 9)))
        {
            _menuHeld = true;
            _menuClosedAt = -1;
            return true;
        }
        if (!_menuHeld)
            return false;
        // Stay hidden a moment after a menu closes, so the box doesn't flash between menus.
        if (_menuClosedAt < 0)
            _menuClosedAt = now;
        if (now - _menuClosedAt < 0.2)
            return true;
        _menuHeld = false;
        return false;
    }

    private bool Read()
    {
        var h = _h;
        if (!_mem.Read<ulong>(h + H_Self, out var selfId))
            return false;
        TimersOn = _mem.Read<byte>(h + H_TimersOn, out var t) && t != 0;
        if (!_mem.Read<nint>(h + H_Members, out var list) || !_mem.Read<long>(h + H_MemberCount, out var count) || count is < 0 or > 3)
            return false;
        if (count == 0)
        {
            if (selfId == ulong.MaxValue || !Entry(h + H_Self, out var cond))
                return false;
            Conditions = cond;
            if (_mem.ReadBytes(h + H_OwnTimers, Timers) != TimerBytes)
                Array.Clear(Timers);
            return true;
        }
        for (var i = 0; i < count; i++)
        {
            var e = list + i * MemberStride;
            if (!_mem.Read<ulong>(e, out var id) || id != selfId || !Entry(e, out var cond))
                continue;
            Conditions = cond;
            var rec = Ident(h, i);
            if (rec == 0 || _mem.ReadBytes(rec + I_Timers, Timers) != TimerBytes)
                Array.Clear(Timers);
            return true;
        }
        return false;
    }

    private bool Entry(nint e, out ulong cond)
    {
        cond = 0;
        if (!_mem.Read<ulong>(e, out var id) || id == ulong.MaxValue)
            return false;
        // The same sanity check as Custom HUD: a real entry has a max HP between 1 and 9999.
        if (!_mem.Read<ushort>(e + E_MaxHp, out var maxHp) || maxHp is 0 or > 9999)
            return false;
        return _mem.Read(e + E_Cond, out cond);
    }

    private nint Ident(nint h, int i)
    {
        if (!_mem.Read<long>(h + H_IdentCap, out var cap) || cap == -1 || !_mem.Read<nint>(h + H_Idents, out var p)
            || !_mem.Read<long>(h + H_IdentCount, out var n) || i >= n || p == 0)
            return 0;
        return p + i * IdentStride;
    }

    public void Dispose()
    {
        _hooks.Dispose();
    }
}
