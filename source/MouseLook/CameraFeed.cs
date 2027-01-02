using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ChaosGate;

namespace MouseLook;

/// <summary>Feeds mouse turns and tilts into the game's camera INSIDE its own update: a small cave before each call
/// to the camera update takes what is pending (atomically) and adds it to the camera's angles. Every game frame gets
/// exactly what arrived, nothing is lost to a write racing the game's own, and the game draws it in step.
/// The calls are hooked, not the function's start, so other mods that look for or patch the start still work
/// (the cave goes on at the start itself). ChaosGate writes code only inside one aligned 8-byte block: only the
/// rel32 bytes that change are written, and a call whose changed bytes would cross a block goes through a 5-byte
/// stub in the game's int3 padding (never run; checked still int3 before writing).</summary>
internal sealed unsafe class CameraFeed : IDisposable
{
    // Slot: [0] camera address (the cave adds only for it), [8] pending turn (int32), [12] pending tilt (int32).
    private const int CamAt = 0, TurnAt = 8, TiltAt = 12;
    private readonly GameMemory _mem;
    private readonly XeroMods.ModLink.CallHooker _hooker;
    private readonly byte* _slot;
    private readonly List<CodePatch> _patches = new();
    private readonly int _angles, _tiltMin, _tiltMax;

    public bool Active => _patches.Count > 0 && _patches.All(p => p.Active);
    public string Status { get; private set; } = "not installed";

    public CameraFeed(GameMemory mem, int angles, int tiltMin, int tiltMax)
    {
        _mem = mem;
        _hooker = new XeroMods.ModLink.CallHooker(mem, "MouseLook");
        (_angles, _tiltMin, _tiltMax) = (angles, tiltMin, tiltMax);
        _slot = (byte*)NativeMemory.AllocZeroed(64);
    }

    public void SetCamera(nint cam) => Volatile.Write(ref *(long*)(_slot + CamAt), cam);

    /// <summary>Adds to what the next camera update takes.</summary>
    public void Add(int turn, int tilt)
    {
        if (turn != 0)
            Interlocked.Add(ref *(int*)(_slot + TurnAt), turn);
        if (tilt != 0)
            Interlocked.Add(ref *(int*)(_slot + TiltAt), tilt);
    }

    /// <summary>Drops what is still pending (mouse look stopped).</summary>
    public void Clear()
    {
        Interlocked.Exchange(ref *(int*)(_slot + TurnAt), 0);
        Interlocked.Exchange(ref *(int*)(_slot + TiltAt), 0);
    }

    public bool Install(nint fn)
    {
        if (Active)
            return true;
        var calls = _hooker.CallsTo(fn);
        if (calls.Count == 0)
        {
            Status = "the camera update's calls were not found";
            return false;
        }
        var cave = _mem.WriteCodeCave("mouselook-camera-feed", 128, c => BuildCave(c, fn));
        if (cave == 0)
        {
            Status = "ChaosGate gave no room for the camera feed";
            return false;
        }
        // Simple-ModLink: only the rel32 bytes that change, stubs where a write would cross an 8-byte block, the hook
        // published in the hook list (and refused, naming the other mod, if one of ours hooks the camera update).
        var done = _hooker.AtCalls("mouselook-camera-feed", fn, calls, cave, out var why);
        _hooker.Forget();
        if (done == null)
        {
            Status = "the camera calls can't be hooked: " + why;
            return false;
        }
        _patches.AddRange(done);
        Status = $"in the game's camera update ({calls.Count} calls)";
        return true;
    }

    private byte[] BuildCave(nint at, nint fn)
    {
        var b = new List<byte>();
        void B(params byte[] x) => b.AddRange(x);
        void I32(int v) { var t = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(t, v); b.AddRange(t); }
        void I64(long v) { var t = new byte[8]; BinaryPrimitives.WriteInt64LittleEndian(t, v); b.AddRange(t); }
        // rcx = the camera (this). rax, r10, r11 and the flags are free at a call.
        B(0x49, 0xBB); I64((long)_slot);                       // mov r11, slot
        B(0x49, 0x3B, 0x0B);                                   // cmp rcx, [r11]
        B(0x75, 0x00); var skip = b.Count - 1;                 // jne go
        B(0x31, 0xC0);                                         // xor eax, eax
        B(0x41, 0x87, 0x43, TurnAt);                           // xchg [r11+8], eax     (locked by itself)
        B(0x66, 0x01, 0x81); I32(_angles);                     // add word [rcx+angles], ax   (turn wraps)
        B(0x31, 0xC0);                                         // xor eax, eax
        B(0x41, 0x87, 0x43, TiltAt);                           // xchg [r11+12], eax
        B(0x85, 0xC0);                                         // test eax, eax
        B(0x74, 0x00); var noTilt = b.Count - 1;               // jz go
        B(0x44, 0x0F, 0xBF, 0x91); I32(_angles + 2);           // movsx r10d, word [rcx+angles+2]
        B(0x41, 0x01, 0xC2);                                   // add r10d, eax
        B(0xB8); I32(_tiltMin);                                // mov eax, min
        B(0x44, 0x39, 0xD0);                                   // cmp eax, r10d
        B(0x44, 0x0F, 0x4F, 0xD0);                             // cmovg r10d, eax
        B(0xB8); I32(_tiltMax);                                // mov eax, max
        B(0x44, 0x39, 0xD0);                                   // cmp eax, r10d
        B(0x44, 0x0F, 0x4C, 0xD0);                             // cmovl r10d, eax
        B(0x66, 0x44, 0x89, 0x91); I32(_angles + 2);           // mov word [rcx+angles+2], r10w
        var go = b.Count;
        b[skip] = (byte)(go - (skip + 1));
        b[noTilt] = (byte)(go - (noTilt + 1));
        B(Jump(at + go, fn));                                  // jmp the camera update's start
        return b.ToArray();
    }

    private static byte[] Jump(nint from, nint to) => XeroMods.ModLink.CallHooker.Jump(from, to);

    public void Dispose()
    {
        foreach (var p in _patches)
            p.Dispose();
        _patches.Clear();
        XeroMods.ModLink.HookList.Remove("MouseLook", "mouselook-camera-feed");
        // The slot stays allocated: a game thread may still be inside the cave reading it.
    }
}
