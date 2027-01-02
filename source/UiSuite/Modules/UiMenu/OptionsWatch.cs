using System.Runtime.InteropServices;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// Knows when the game's Options window (F1: Display, Graphics, Interface, ...) is up, so UI Suite's title art and
/// videos can step aside: they are drawn over the game's picture and would cover it. The window is drawn each frame by
/// one client function (the one holding "Reset defaults", found by that text; +0x40EBE0 before client 0.1.825a_1,
/// +0x219BE0 in it; its only caller is the Options screen). A 5-byte
/// jump at its start goes to a cave that adds one to a counter and runs the moved pushes; <see cref="Open"/> is true
/// while the counter keeps moving. Nothing else changes in the game.
/// </summary>
internal sealed unsafe class OptionsWatch
{
    private static readonly byte[] Text = "Reset defaults"u8.ToArray();
    // push rbp; push r15; push r14 | push r13; push r12; push rsi; push rdi; push rbx; sub rsp, .. (its frame size varies)
    private static readonly byte[] Head =
    {
        0x55, 0x41, 0x57, 0x41, 0x56, 0x41, 0x55, 0x41, 0x54, 0x56, 0x57, 0x53, 0x48, 0x81, 0xEC,
    };
    private Task<int>? _find;

    private readonly GameMemory _mem;
    private readonly int* _count;
    private CodePatch? _patch;
    private bool _tried;
    private int _seen;
    private double _movedAt = double.NegativeInfinity;

    public string Status { get; private set; } = "";

    public OptionsWatch(GameMemory mem)
    {
        _mem = mem;
        // The same counter across hot reloads, so the cave's bytes stay the same and the overlay reuses the cave.
        const string key = "UiMenu.OptionsCount1";
        if (AppDomain.CurrentDomain.GetData(key) is long existing && existing != 0)
            _count = (int*)existing;
        else
        {
            _count = (int*)NativeMemory.AllocZeroed(16);
            AppDomain.CurrentDomain.SetData(key, (long)_count);
        }
    }

    /// <summary>The Options window was drawn within the last few frames.</summary>
    public bool Open(double now)
    {
        Hook();
        var c = Volatile.Read(ref *_count);
        if (c != _seen)
        {
            _seen = c;
            _movedAt = now;
        }
        return now - _movedAt < 0.15;
    }

    private void Hook()
    {
        if (_tried)
            return;
        // The text's one function, found off the draw thread (the code section is read whole once).
        _find ??= Task.Run(() =>
        {
            try
            {
                var all = MenuHook.Sections(new GameMemoryAdapter(_mem));
                var tx = all.FirstOrDefault(x => x.Name == ".text");
                var rd = all.FirstOrDefault(x => x.Name == ".rdata");
                if (tx.Size == 0 || rd.Size == 0)
                    return 0;
                var f = ScreenHook.FindByText(MenuHook.ReadSection(new GameMemoryAdapter(_mem), tx), MenuHook.ReadSection(new GameMemoryAdapter(_mem), rd), rd.Rva - tx.Rva, Text);
                return f > 0 && IsHead(tx.Rva + f) ? tx.Rva + f : 0;
            }
            catch (Exception) { return 0; }
        });
        if (!_find.IsCompleted)
            return;
        _tried = true;
        var rva = _find.IsCompletedSuccessfully ? _find.Result : 0;
        if (rva == 0)
        {
            Status = "the game's Options window (F1) was not found in this client, so the title art may cover it";
            return;
        }
        var at = _mem.ImageBase + rva;
        var count = (long)_count;
        var back = (long)at + 5;
        var cave = _mem.WriteCodeCave("optionsdraw1", 64, c =>
        {
            var a = new Asm(c);
            a.B(0x49, 0xBB).I64(count);          // mov r11, count   (r11: scratch at a call, holds no argument)
            a.B(0xF0, 0x41, 0xFF, 0x03);         // lock inc dword [r11]
            a.B(0x55, 0x41, 0x57, 0x41, 0x56);   // the moved pushes: push rbp; push r15; push r14
            a.Jmp(back);                         // on with the function
            return a.ToArray();
        });
        if (cave == 0)
        {
            Status = "ChaosGate refused the code cave for the Options window (see the overlay log), so the title art may cover it";
            return;
        }
        _patch = _mem.PatchCode(at, Head.AsSpan(0, 5), MenuHook.Jump(at, cave));
        Status = _patch == null
            ? $"ChaosGate refused the hook on the Options window (+0x{rva:X}), so the title art may cover it"
            : $"found the game's Options window (F1) at +0x{rva:X}: the title art steps aside while it's open";
    }

    private bool IsHead(int rva)
    {
        var head = new byte[Head.Length];
        return _mem.ReadBytes(_mem.ImageBase + rva, head) == head.Length && head.AsSpan().SequenceEqual(Head);
    }

    public void Dispose()
    {
        _patch?.Dispose();
        _patch = null;
    }
}
