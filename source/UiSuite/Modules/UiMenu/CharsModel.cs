using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// Moves and turns the character on character select. The character select function (+0x30CEE0) places the model
/// itself every frame: its turn (xmm6) from a small table (+22.5 / +45 degrees by the character), its place from a
/// table by class (xmm11 = x, xmm12 = y and z; the ground is y, z runs away from the camera), then sin (+0x14A624E) and
/// cos (+0x14A625A) of the turn. The call of cos (+0x30D980, 5 bytes) is made a call of a cave that adds UI Suite's
/// turn to xmm6, works out sin again, adds UI Suite's x / y / z to the place and goes on to cos: so the game's own
/// turn and place stay, ours are added. The 12 bytes the cave reads (turn, x, y, z: floats) are UI Suite's, kept
/// across hot reloads so the cave's bytes stay the same. Found by the bytes round it (client 0.1.825a, 2026-12-27); on
/// another client nothing matches and nothing changes; with nothing to add the game's own call is back.
/// </summary>
internal sealed unsafe class CharsModel
{
    /// <summary>Which way the game's matrix turns the place (+1 / -1), to turn ours back.</summary>
    private const int Sign = 1;
    private const int Rva = 0x30D965, CallAt = 0x30D980, SinRva = 0x14A624E, CosRva = 0x14A625A;
    // movss xmm11, [rax+rcx]; movsd xmm12, [rax+rcx+4]; movaps xmm0, xmm6; call sin; movaps xmm7, xmm0;
    // movaps xmm0, xmm6; call cos; movaps xmm6, xmm0
    private static readonly byte[] Bytes =
    {
        0xF3, 0x44, 0x0F, 0x10, 0x1C, 0x08, 0xF2, 0x44, 0x0F, 0x10, 0x64, 0x08, 0x04, 0x0F, 0x28, 0xC6, 0xE8, 0xD4, 0x88,
        0x19, 0x01, 0x0F, 0x28, 0xF8, 0x0F, 0x28, 0xC6, 0xE8, 0xD5, 0x88, 0x19, 0x01, 0x0F, 0x28, 0xF0,
    };

    private readonly GameMemory _mem;
    private readonly float* _slot;
    private CodePatch? _patch;
    private nint _cave, _at;
    private bool _tried;

    public string Status { get; private set; } = "";

    public CharsModel(GameMemory mem)
    {
        _mem = mem;
        const string key = "UiMenu.CharsModel1";
        if (AppDomain.CurrentDomain.GetData(key) is long existing && existing != 0)
            _slot = (float*)existing;
        else
        {
            _slot = (float*)NativeMemory.AllocZeroed(16);
            AppDomain.CurrentDomain.SetData(key, (long)_slot);
        }
    }

    /// <summary>The character select model was found (so its keys are UI Suite's).</summary>
    public bool Found
    {
        get
        {
            Find();
            return _cave != 0;
        }
    }

    /// <summary>UI Suite's turn (radians) and place (game units, added to the game's). All 0: the game's own call.</summary>
    public void Set(float turn, float x, float y, float z)
    {
        Find();
        if (_cave == 0)
            return;
        Volatile.Write(ref _slot[0], turn);
        Volatile.Write(ref _slot[1], x);
        Volatile.Write(ref _slot[2], y);
        Volatile.Write(ref _slot[3], z);
        var want = turn != 0 || x != 0 || y != 0 || z != 0;
        if (want && _patch == null)
        {
            _patch = _mem.PatchCode(_at, Bytes.AsSpan(CallAt - Rva, 5), Call(_at, _cave));
            if (_patch == null)
                Status = "ChaosGate refused the hook on character select's model (see the overlay log), so it can't be moved";
        }
        else if (!want && _patch != null)
        {
            _patch.Dispose();
            _patch = null;
        }
    }

    private void Find()
    {
        if (_tried)
            return;
        _tried = true;
        var start = _mem.ImageBase + Rva;
        var b = new byte[Bytes.Length];
        if (_mem.ReadBytes(start, b) != b.Length || !b.AsSpan().SequenceEqual(Bytes))
        {
            Status = "character select's model wasn't where expected (a different client build), so it can't be moved";
            return;
        }
        _at = _mem.ImageBase + CallAt;
        long slot = (long)_slot, sin = _mem.ImageBase + SinRva, cos = _mem.ImageBase + CosRva;
        // The game's matrix turns the place with the model (seen 2026-12-27: our x / z swung round with the turn), so
        // our x / z are turned back by the whole turn first: x' = x cos - S z sin, z' = z cos + S x sin.
        byte xop = Sign > 0 ? (byte)0x5C : (byte)0x58, zop = Sign > 0 ? (byte)0x58 : (byte)0x5C;
        _cave = _mem.WriteCodeCave("charsmodel3", 160, c =>
        {
            var a = new Asm(c);
            a.B(0x49, 0xBB).I64(slot);           // mov r11, slot   (r11: scratch at a call)
            a.B(0xF3, 0x41, 0x0F, 0x58, 0x33);   // addss xmm6, [r11]        the turn: the game's + ours
            a.B(0x0F, 0x28, 0xC6);               // movaps xmm0, xmm6
            a.B(0x48, 0x83, 0xEC, 0x28);         // sub rsp, 0x28  (we came in by a call: 16-aligned again, with shadow space)
            Call(a, c, sin);                     // call sin
            a.B(0x0F, 0x28, 0xF8);               // movaps xmm7, xmm0        sin, as the game keeps it (callee-saved)
            a.B(0x0F, 0x28, 0xC6);               // movaps xmm0, xmm6
            Call(a, c, cos);                     // call cos  (xmm0 = cos, as the game's call leaves it)
            a.B(0x48, 0x83, 0xC4, 0x28);         // add rsp, 0x28
            a.B(0x49, 0xBB).I64(slot);           // mov r11, slot
            a.B(0xF3, 0x41, 0x0F, 0x10, 0x4B, 0x04);   // movss xmm1, [r11+4]   x
            a.B(0xF3, 0x41, 0x0F, 0x10, 0x53, 0x0C);   // movss xmm2, [r11+12]  z
            a.B(0x0F, 0x28, 0xD9, 0xF3, 0x0F, 0x59, 0xD8);   // xmm3 = x cos
            a.B(0x0F, 0x28, 0xE2, 0xF3, 0x0F, 0x59, 0xE7);   // xmm4 = z sin
            a.B(0xF3, 0x0F, xop, 0xDC);                // xmm3 -= / += xmm4
            a.B(0x0F, 0x28, 0xE2, 0xF3, 0x0F, 0x59, 0xE0);   // xmm4 = z cos
            a.B(0x0F, 0x28, 0xE9, 0xF3, 0x0F, 0x59, 0xEF);   // xmm5 = x sin
            a.B(0xF3, 0x0F, zop, 0xE5);                // xmm4 += / -= xmm5
            a.B(0xF3, 0x44, 0x0F, 0x58, 0xDB);         // addss xmm11, xmm3      x
            a.B(0xF3, 0x41, 0x0F, 0x10, 0x6B, 0x08);   // movss xmm5, [r11+8]   y
            a.B(0x0F, 0x14, 0xEC);                     // unpcklps xmm5, xmm4    (y, z', 0, 0)
            a.B(0x44, 0x0F, 0x58, 0xE5);               // addps xmm12, xmm5      (y, z)
            a.B(0xC3);                                 // ret (xmm0 = cos)
            return a.ToArray();
        });
        Status = _cave == 0
            ? "ChaosGate refused the code cave for character select's model (see the overlay log), so it can't be moved"
            : "found character select's model: it can be walked round";
    }

    /// <summary>call rel32 to an absolute target. The distance is from the END of the 5-byte call, so it's taken before
    /// the E8 byte is added (2026-12-27: worked out after it, both calls landed one byte early and the model vanished).</summary>
    private static void Call(Asm a, long cave, long target)
    {
        var end = cave + a.Count + 5;
        a.B(0xE8).I32((int)(target - end));
    }

    private static byte[] Call(nint from, nint to)
    {
        var c = new byte[5];
        c[0] = 0xE8;
        BinaryPrimitives.WriteInt32LittleEndian(c.AsSpan(1), (int)((long)to - ((long)from + 5)));
        return c;
    }

    public void Dispose()
    {
        _patch?.Dispose();
        _patch = null;
    }
}
