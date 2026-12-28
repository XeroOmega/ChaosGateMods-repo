using System.Buffers.Binary;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// Turns the character model round on character creation's two model steps (Character Edit 1, the look, and Character
/// Edit 2, point allocation). The client places the model each frame with one function (+0x31DC30) whose fifth argument
/// is the model's base turn (radians; it adds its own small table turn to it). Each step's call passes a fixed 0 with
/// <c>mov dword [rsp+0x20], 0</c>: the look's at +0x2F3716, point allocation's at +0x306A96. Only that instruction's
/// 4-byte value is changed (it sits in one aligned 8-byte block, no other instruction starts in it, as
/// <see cref="GameMemory.PatchCode"/> wants), so no cave is needed. Each site is checked against the bytes around it
/// first (client 0.1.825a, 2026-12-27); on another client nothing matches and nothing changes. 0 is the game's own
/// value: nothing is patched then.
/// </summary>
internal sealed class ModelTurn
{
    /// <summary>A step's call: where its bytes start, the bytes there, and where the turn's 4 bytes are in them.</summary>
    private readonly record struct Site(string Step, int Rva, byte[] Bytes, int Value);

    private static readonly Site[] Sites =
    {
        // lea rdx, [rsi+0x1910]; mov byte [rbp+0x6D7], 1; mov dword [rsp+0x20], 0; lea rcx, [rbp-0x40]
        new("Character Edit 1", 0x2F3708, new byte[]
        {
            0x48, 0x8D, 0x96, 0x10, 0x19, 0x00, 0x00, 0xC6, 0x85, 0xD7, 0x06, 0x00, 0x00, 0x01,
            0xC7, 0x44, 0x24, 0x20, 0x00, 0x00, 0x00, 0x00, 0x48, 0x8D, 0x4D, 0xC0,
        }, 18),
        // lea rdx, [r13+0x5F0]; lea r8, [r13+0x790]; mov byte [rbp+0x6E7], 1; mov dword [rsp+0x20], 0; lea rcx, [rbp-0x40]
        new("Character Edit 2", 0x306A81, new byte[]
        {
            0x49, 0x8D, 0x95, 0xF0, 0x05, 0x00, 0x00, 0x4D, 0x8D, 0x85, 0x90, 0x07, 0x00, 0x00, 0xC6, 0x85, 0xE7, 0x06, 0x00,
            0x00, 0x01, 0xC7, 0x44, 0x24, 0x20, 0x00, 0x00, 0x00, 0x00, 0x48, 0x8D, 0x4D, 0xC0,
        }, 25),
    };

    private static readonly byte[] Zero = new byte[4];

    private readonly GameMemory _mem;
    private readonly nint[] _at = new nint[Sites.Length];
    private readonly CodePatch?[] _patch = new CodePatch?[Sites.Length];
    private bool _tried;
    private int _bits;

    /// <summary>What was found, for the settings page.</summary>
    public string Status { get; private set; } = "";

    public ModelTurn(GameMemory mem) => _mem = mem;

    /// <summary>At least one step's turn was found (so A / D are the turn's, not the game's).</summary>
    public bool Found
    {
        get
        {
            Find();
            return _at.Any(a => a != 0);
        }
    }

    /// <summary>The model's turn, in radians (0 = the game's own). Changes the game's code only when it differs.</summary>
    public void Set(float turn)
    {
        Find();
        var bits = BitConverter.SingleToInt32Bits(turn);
        if (bits == _bits)
            return;
        Span<byte> value = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(value, bits);
        var refused = 0;
        for (var i = 0; i < Sites.Length; i++)
        {
            if (_at[i] == 0)
                continue;
            _patch[i]?.Dispose();
            _patch[i] = null;
            if (bits == 0)
                continue;
            _patch[i] = _mem.PatchCode(_at[i], Zero, value);
            if (_patch[i] == null)
                refused++;
        }
        _bits = bits;
        if (refused > 0)
            Status = "ChaosGate refused the model turn (see the overlay log), so the model can't be turned";
    }

    private void Find()
    {
        if (_tried)
            return;
        _tried = true;
        var found = new List<string>();
        for (var i = 0; i < Sites.Length; i++)
        {
            var s = Sites[i];
            var at = _mem.ImageBase + s.Rva;
            var b = new byte[s.Bytes.Length];
            if (_mem.ReadBytes(at, b) == b.Length && b.AsSpan().SequenceEqual(s.Bytes))
            {
                _at[i] = at + s.Value;
                found.Add(s.Step);
            }
        }
        Status = found.Count == Sites.Length
            ? "found the model on both Character Edit steps: A / D turn it"
            : found.Count == 0
                ? "the model's turn wasn't where expected (a different client build), so it can't be turned"
                : $"found the model's turn on {found[0]} only (a different client build?)";
    }

    public void Dispose()
    {
        for (var i = 0; i < _patch.Length; i++)
        {
            _patch[i]?.Dispose();
            _patch[i] = null;
        }
        _bits = 0;
    }
}
