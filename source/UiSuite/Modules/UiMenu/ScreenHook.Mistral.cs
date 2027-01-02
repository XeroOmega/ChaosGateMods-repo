using System.Buffers.Binary;

namespace UiMenu;

/// <summary>
/// Mistral (by the canal; the Treasure Dungeon exchange's window function, ExchangeWindow): its step, the cursor of its
/// Talk / Shop / Identify list and its own text window (its words), found in its function's code as Hungry Grunty's
/// are (FindGrunty), read from the state the sharp hook records for it.
/// </summary>
internal sealed unsafe partial class ScreenHook
{
    // Its step: mov [rbp+..], rdi; movzx r15d, byte [rdi+step]; cmp r15, 10 (its jump table of 11 steps).
    private const string SigMistralStep = "48 89 BD ?? ?? 00 00 44 0F B6 BF ?? ?? 00 00 49 83 FF 0A";
    // Client 0.1.825a_1: movzx ecx, byte [rdi+step]; mov [rbp+..], rcx; cmp rcx, 10 (the step 3 bytes in, not 11).
    private const string SigMistralStepB = "0F B6 8F ?? ?? 00 00 48 89 8D ?? ?? 00 00 48 83 F9 0A";
    // Its cursor bar: lea rcx, [rax+..]; addss xmm7, [rip+..]; mov rax, [rax+cursor]; test rax, rax.
    private const string SigMistralCursor = "48 8D 88 ?? ?? 00 00 F3 0F 58 3D ?? ?? ?? ?? 48 8B 80 ?? ?? 00 00 48 85 C0";
    // Its exchange list's cursor bar: lea rcx, [rax+..]; mov rax, [rax+cursor]; mov rdx, rax; sub rdx, [rbp+top].
    private const string SigMistralList = "48 8D 88 ?? ?? 00 00 48 8B 80 ?? ?? 00 00 48 89 C2 48 2B 95";
    // Its text window, laid out before the shared text window draw: add rdx, window; mov dword [rsp+0x20], 14.0f.
    private const string SigMistralText = "48 83 C2 ?? C7 44 24 20 00 00 60 41";

    private (int Step, int Cursor)? _mistral;
    /// <summary>Its text window's offset in its state, and the return place of its draw call (rva); 0 when not found.</summary>
    private int _mistralText, _mistralRet;
    /// <summary>Its exchange list's cursor in its state; 0 when not found (that list stays the game's).</summary>
    private int _mistralList;
    public bool MistralListFound => _mistralList != 0;
    public string MistralStatus { get; private set; } = "";
    public bool MistralFound => _mistral != null && SharpHooked(ExchangeWindow) && PanelsHidden;
    public bool MistralTextFound => _mistralRet != 0;

    /// <summary>Tells the box cave where Mistral's words are drawn from (as GruntyToBoxCave).</summary>
    private void MistralToBoxCave()
    {
        if (_slot == null)
            return;
        var on = _mistralRet != 0 && _sharp != null;
        if (!on)
            Volatile.Write(ref *(long*)(_slot + MistralRetAt), 0L);
        Volatile.Write(ref *(long*)(_slot + MistralSharpAt), on ? (long)_sharp : 0L);
        if (on)
            Volatile.Write(ref *(long*)(_slot + MistralRetAt), (long)_mem.ImageBase + _mistralRet);
    }

    private void FindMistral(ScreenSites s)
    {
        _mistral = null;
        _mistralText = _mistralRet = _mistralList = 0;
        MistralToBoxCave();
        var rva = ExchangeWindow >= 0 && ExchangeWindow < _sharpSites.Length ? _sharpSites[ExchangeWindow] : 0;
        if (rva == 0 || !SharpHooked(ExchangeWindow))
        {
            MistralStatus = "Mistral's window was not found in this client; it stays the game's (sharp text only)";
            return;
        }
        var code = new byte[0x3000];
        if (_mem.ReadBytes(_mem.ImageBase + rva, code) != code.Length)
        {
            MistralStatus = "Mistral's window could not be read; it stays the game's";
            return;
        }
        var step = MistralFind(code, SigMistralStep);
        var stepDisp = 11;
        if (step < 0 && MistralFind(code, SigMistralStepB) is var stepB and >= 0)
            (step, stepDisp) = (stepB, 3);
        var cursor = MistralFind(code, SigMistralCursor);
        if (step < 0 || cursor < 0)
        {
            MistralStatus = $"Mistral's step or cursor was not found in this client (+0x{rva:X}); it stays the game's (sharp text only)";
            return;
        }
        int I(int at) => BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(at));
        var text = MistralFind(code, SigMistralText);
        if (text >= 0 && s.Window != 0)
            for (var o = text; o + 5 < code.Length && o < text + 0x100; o++)
                if (code[o] == 0xE8 && rva + o + 5 + I(o + 1) == s.Window)
                {
                    _mistralText = code[text + 3];
                    _mistralRet = rva + o + 5;
                    break;
                }
        _mistral = (I(step + stepDisp), I(cursor + 18));
        if (MistralFind(code, SigMistralList) is var list and >= 0)
            _mistralList = I(list + 10);
        MistralToBoxCave();
        MistralStatus = $"Mistral ready (+0x{rva:X}, step +0x{_mistral.Value.Step:X}, cursor +0x{_mistral.Value.Cursor:X}"
            + (_mistralList != 0 ? $", exchange list cursor +0x{_mistralList:X}" : ", its exchange list's cursor not found (that list stays the game's)")
            + (_mistralRet != 0 ? $", words +0x{_mistralText:X} drawn from +0x{_mistralRet:X})" : "; its words stay the game's)")
            + (PanelsHidden ? "" : ", but the game's panels can't be hidden in this client, so it stays the game's");
        _ctx?.Log.Info(MistralStatus);
    }

    /// <summary>The one place of a pattern in its code (-1: none, or more than one).</summary>
    private static int MistralFind(byte[] code, string sig) => MenuHook.Scan(code, sig, 2) is { Count: 1 } l ? l[0] : -1;

    /// <summary>Its step (0: Talk / Shop / Identify; 6: its talk) and the cursor of its list.</summary>
    public bool ReadMistral(out int step, out long cursor)
    {
        step = -1;
        cursor = 0;
        if (_mistral is not { } m || _sharp == null)
            return false;
        var st = SharpState(ExchangeWindow);
        if (st == 0)
            return false;
        Span<byte> b = stackalloc byte[8];
        if (_mem.ReadBytes(st + m.Step, b[..1]) != 1)
            return false;
        step = b[0];
        if (_mem.ReadBytes(st + m.Cursor, b) != 8)
            return false;
        cursor = BinaryPrimitives.ReadInt64LittleEndian(b);
        return true;
    }

    /// <summary>The cursor of its exchange list (Shop), -1 when it can't be read.</summary>
    public long ReadMistralList()
    {
        var st = _mistralList == 0 || _sharp == null ? 0 : SharpState(ExchangeWindow);
        Span<byte> b = stackalloc byte[8];
        return st != 0 && _mem.ReadBytes(st + _mistralList, b) == 8 ? BinaryPrimitives.ReadInt64LittleEndian(b) : -1;
    }

    /// <summary>Its words (its text window), when they read whole.</summary>
    public bool ReadMistralText(out string title, List<string> lines, out float fade)
    {
        title = "";
        lines.Clear();
        fade = 0;
        if (_mistralText == 0 || _sharp == null)
            return false;
        var st = SharpState(ExchangeWindow);
        if (st == 0 || !ReadWindowAtAddress(st + _mistralText, out title, lines, out fade) || !NpcWindowShowing(st + _mistralText))
        {
            title = "";
            lines.Clear();
            return false;
        }
        static bool Bad(string t) => t.Any(c => c == '\uFFFD' || c < ' ');
        if (Bad(title) || lines.Any(Bad))
        {
            title = "";
            lines.Clear();
            return false;
        }
        return true;
    }

    /// <summary>An NPC's text window shows lines: its u16 at +0x84 (seen as the lines shown: 2 for a two-line page, 0
    /// once the talk is over, while its texts and fade stay behind).</summary>
    private bool NpcWindowShowing(nint window)
    {
        Span<byte> b = stackalloc byte[2];
        return _mem.ReadBytes(window + 0x84, b) == 2 && BinaryPrimitives.ReadUInt16LittleEndian(b) > 0;
    }

    /// <summary>Its words are skipped while UI Suite draws Mistral (calls left; set every frame).</summary>
    public void HideMistralTextFor(int calls)
    {
        if (_sharp != null && _mistralRet != 0)
            Volatile.Write(ref _sharp[SharpMistralBox], (byte)Math.Clamp(calls, 0, 255));
    }

    public byte MistralTextDrawn => _sharp == null ? (byte)0 : Volatile.Read(ref _sharp[SharpMistralBox + 1]);
}
