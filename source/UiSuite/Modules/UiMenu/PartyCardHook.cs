using System.Runtime.InteropServices;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// The game's party card (bottom left: portrait, name, HP / SP, level, buffs). The game draws it with one call per
/// member (Epitaph.exe +0x789730 in client 0.1.825; a ret at its start removes the whole card, portrait and buffs
/// included: Cyote, 2026-12-27). Its callers run inside the HUD draw with rdi = the HUD object, the one that holds the
/// party (h+0x15A0: 56-byte entries, name / HP / SP; h+0x2770 your own entry out of a party).
///
/// One code cave at its start writes down rdi (the HUD object) and counts the calls; while UI Suite draws its own card
/// it returns at once (a budget of calls, set every UI Suite frame, so it runs out by itself if UI Suite stops). Nothing
/// it is handed is changed; the callers use nothing it returns.
/// </summary>
internal sealed unsafe class PartyCardHook : IDisposable
{
    // Its first 19 bytes (push rbp .. sub rsp, 0x2C8), its xmm saves, then its argument loads (movaps xmm8, xmm3 ..
    // mov r15, [rbp+0x2B0]). Only this function matches in client 0.1.825.
    private static readonly string Sig = "55 41 57 41 56 41 55 41 54 56 57 53 48 81 EC C8 02 00 00 "
        + string.Concat(Enumerable.Repeat("?? ", 98))
        + "44 0F 28 C3 4C 89 45 00 48 89 8D F8 00 00 00 48 8B 85 C0 02 00 00 8B 8D B8 02 00 00 4C 8B BD B0 02 00 00";

    // The slot: byte 0 the budget (calls left to skip), +8 the HUD object (rdi), +16 calls (dword).
    private const int Budget = 0, Hud = 8, Calls = 16;
    private readonly byte* _slot;
    private CodePatch? _patch;

    public PartyCardHook()
    {
        // The same block across hot reloads, so the cave's bytes match and ChaosGate hands back the same cave.
        const string key = "UiSuite.PartyCardSlot";
        if (AppDomain.CurrentDomain.GetData(key) is long existing && existing != 0)
            _slot = (byte*)existing;
        else
        {
            _slot = (byte*)NativeMemory.AllocZeroed(32);
            AppDomain.CurrentDomain.SetData(key, (long)_slot);
        }
    }

    public bool Hooked => _patch != null;
    public string Status { get; private set; } = "not looked for yet";

    /// <summary>The HUD object the game last drew the card from (0 before the first call).</summary>
    public nint HudObject => (nint)Volatile.Read(ref *(long*)(_slot + Hud));
    public uint CallCount => Volatile.Read(ref *(uint*)(_slot + Calls));

    /// <summary>The game skips its card for the next <paramref name="calls"/> calls (one a member each frame).</summary>
    public void SkipFor(int calls) => Volatile.Write(ref _slot[Budget], (byte)Math.Clamp(calls, 0, 255));

    public void Install(ModuleContext ctx)
    {
        if (_patch != null)
            return;
        var mem = ctx.Memory;
        if (!mem.Available)
        {
            Status = "memory access is unavailable (ChaosGate needs an update)";
            return;
        }
        var at = mem.Resolve("uisuite-partycard", Sig);
        if (at == 0)
        {
            Status = "the game's party card was not found in this client; it stays the game's";
            return;
        }
        var head = new byte[MenuHook.Displaced.Length];
        if (((long)at & 7) > 8 - head.Length || mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
        {
            Status = $"the game's party card (+0x{at - mem.ImageBase:X}) is changed by another plugin (Custom HUD's party card?); it stays the game's";
            return;
        }
        var slot = (long)_slot;
        var cave = mem.WriteCodeCave("partycard1", 96, c => BuildCave(c, slot, at));
        _patch = cave == 0 ? null : mem.PatchCode(at, head, MenuHook.Jump(at, cave));
        Status = _patch != null ? $"party card found (+0x{at - mem.ImageBase:X})"
            : $"the game's party card (+0x{at - mem.ImageBase:X}) could not be hooked (another plugin may have it)";
        ctx.Log.Info("party card: " + Status);
    }

    internal static byte[] BuildCave(long caveAt, long slot, long fn)
    {
        var a = new Asm(caveAt);
        var run = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);              // mov r11, slot
        a.B(0x49, 0x89, 0x7B, Hud);             // mov [r11+8], rdi        (the HUD object)
        a.B(0x41, 0xFF, 0x43, Calls);           // inc dword [r11+16]
        a.B(0x41, 0x80, 0x3B, 0x00);            // cmp byte [r11], 0
        a.Jcc(0x84, run);                       // je run
        a.B(0x41, 0xFE, 0x0B);                  // dec byte [r11]          (runs out by itself)
        a.B(0xC3);                              // ret                     (UI Suite draws the card)
        a.Mark(run);
        a.B(MenuHook.Displaced);                // push rbp; push r15; push r14
        a.Jmp(fn + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    public void Dispose()
    {
        SkipFor(0);
        _patch?.Dispose();
        _patch = null;
    }
}
