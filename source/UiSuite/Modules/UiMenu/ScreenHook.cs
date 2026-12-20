using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ChaosGate;

namespace UiMenu;

/// <summary>Where the game's menu screens are in this client. Code places are RVAs; the rest are offsets into the HUD
/// state the screens are drawn from.</summary>
public sealed record ScreenSites(int Screen, int Builder, int Busy, int ShortcutA, int ShortcutB, int Tab, int Text = 0, int Hint = 0)
{
    /// <summary>The index of the selected entry (in the game's list for the tab) and the first row in view.</summary>
    public int Index => Tab + 8;
    public int Scroll => Tab + 0x10;
}

/// <summary>
/// The game's list screens: Skills (2), Items (3), Key Items (4) and Discard (5). They are drawn by one function
/// (the screen draw, a switch on the screen id) that the HUD calls every frame while a screen is open. The hook is a
/// code cave at its start. For a screen UI Menu draws itself, it has the game build the screen's list the same way
/// its own drawing does (the list builder: the entries of the open tab, sorted the game's way, each a pointer to the
/// game's record of a skill or item), copies the pointers for UI Menu and frees the list as the game does. Then, while
/// UI Menu asks it to, it returns without drawing; otherwise it carries on into the function. The game keeps its
/// cursor, its tabs, its keys and every action: only its drawing of the list is skipped. If UI Menu stops asking, the
/// game's screen comes back within a few frames.
/// </summary>
internal sealed unsafe class ScreenHook : IDisposable
{
    public const int CaveSize = 1024, TextCaveSize = 256;

    // Slot: [0] hide budget (byte), [1] screens to copy (bit per screen id), [8] HUD state, [0x10] copy start count,
    // [0x14] copy end count, [0x18] entries copied, [0x1C] entries in all, [0x20] screen id, [0x24] hidden count,
    // [0x28] call count, [0x40 + i*8] entry i (pointer to the game's record).
    // [2] text capture on (set by the screen cave around the game's own call for Status and Equipment), [0x30] capture
    // start count, [0x34] capture end count, [0x38] texts captured, [0x2000 + i*0x60] text i: x, y, scale (floats),
    // colour (rgba), flags (u16 at +0x10), length (u32 at +0x14), up to 0x48 bytes of text at +0x18.
    private const int SlotSize = 0x8000;
    internal const int HideShortcut = 3;
    internal const int CapFlag = 2, CapStart = 0x30, CapEnd = 0x34, CapCount = 0x38, CapBase = 0x2000, CapSize = 0x60, CapText = 0x48;
    internal const int CapMax = (SlotSize - CapBase) / CapSize;
    internal const int SeqStart = 0x10, SeqEnd = 0x14, Count = 0x18, Total = 0x1C, ScreenId = 0x20, Hidden = 0x24, Calls = 0x28, Base = 0x40;
    internal const int MaxEntries = (CapBase - Base) / 8;
    public const int RecordSize = 0xA0;

    private readonly PluginContext? _ctx;
    private readonly IMemory _mem;
    private readonly MenuHook _menu;
    private readonly byte* _slot;
    private readonly List<CodePatch> _patches = new();
    private Task<ScreenSites?>? _find;
    private volatile string? _findError;
    private bool _started;

    public string Status { get; private set; } = "waiting for the menu to be found";
    public ScreenSites? Found { get; private set; }
    public bool Hooked => _patches.Count > 0 && _patches.All(p => p.Active);

    public ScreenHook(PluginContext? ctx, IMemory mem, MenuHook menu)
    {
        _ctx = ctx;
        _mem = mem;
        _menu = menu;
        const string key = "UiMenu.Slot4";
        if (AppDomain.CurrentDomain.GetData(key) is long existing && existing != 0)
            _slot = (byte*)existing;
        else
        {
            _slot = (byte*)NativeMemory.AllocZeroed(SlotSize);
            AppDomain.CurrentDomain.SetData(key, (long)_slot);
        }
        _slot[0] = 0;
        _slot[1] = 0;
        _slot[HideShortcut] = 0;
        _slot[MenuHook.CapReady] = 0;
    }

    /// <summary>Frames the game's drawing of a list screen may still be skipped. Set every frame while ours is drawn.</summary>
    public void HideFor(int frames) => Volatile.Write(ref _slot[0], (byte)Math.Clamp(frames, 0, 255));
    /// <summary>The screens (bit per id) whose list the cave copies and may hide.</summary>
    public void SetScreens(int mask) => Volatile.Write(ref _slot[1], (byte)(mask & 0xFC));
    /// <summary>The game's shortcut screen is drawn invisibly (UI Menu opens the Shortcut Picker in its place).</summary>
    public void HideShortcutScreen(bool hide) => Volatile.Write(ref _slot[HideShortcut], (byte)(hide ? 1 : 0));
    public uint CallCount => Volatile.Read(ref *(uint*)(_slot + Calls));
    public uint CopyCount => Volatile.Read(ref *(uint*)(_slot + SeqEnd));
    public uint HiddenCount => Volatile.Read(ref *(uint*)(_slot + Hidden));
    public int LastScreen => (int)Volatile.Read(ref *(uint*)(_slot + ScreenId));
    public nint State => (nint)(*(long*)(_slot + 8));

    // ---- Finding --------------------------------------------------------------------------------------------------

    // The screen draw's switch: movzx eax, byte [rbp+id]; lea ecx, [rax-2]; cmp ecx, 7; ja (screens 2..9).
    internal const string SigSwitch = "0F B6 85 ?? ?? 00 00 8D 48 FE 83 F9 07 0F 87";
    // The list builder's start: mov [rbp-1], r8b; cmp r8b, 3; jne; cmp qword [rdx+A], -1 (the shortcut editor's item
    // pick); then je; cmp byte [rdx+B], 0.
    internal const string SigBuilder = "44 88 45 ?? 41 80 F8 03 75 ?? 48 83 BA ?? ?? 00 00 FF 74 ?? 80 BA ?? ?? 00 00 00";
    // In the builder, the item lists are sorted for the open tab: mov r8, [rbx+tab]; add rbx, sort; mov rcx, rbx.
    internal const string SigTab = "4C 8B 83 ?? ?? 00 00 48 81 C3 ?? ?? 00 00 48 89 D9";
    // The Items case starts with cmp byte [reg+busy], 0: a count or target prompt is up, and the game draws that one.

    private static readonly byte[] Prologue = { 0x55, 0x41, 0x57, 0x41, 0x56 };
    private static readonly byte[] BuilderPrologue = { 0x55, 0x56, 0x57, 0x53 };

    internal static ScreenSites Find(byte[] code, int textRva)
    {
        int One(string name, string sig)
        {
            var hits = MenuHook.Scan(code, sig, 2);
            if (hits.Count != 1)
                throw new InvalidOperationException($"the screens' {name} was {(hits.Count == 0 ? "not found" : "found more than once")}");
            return hits[0];
        }
        int D(int at, int off) => BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(at + off));
        int Back(int from, byte[] prologue, int max)
        {
            for (var back = 0; back <= max && from - back > 0; back++)
            {
                var o = from - back;
                if (code.AsSpan(o, prologue.Length).SequenceEqual(prologue) && code[o - 1] is 0xCC or 0xC3 or 0x90 && (o & 0xF) == 0)
                    return o;
            }
            return -1;
        }

        var sw = One("switch", SigSwitch);
        var screen = Back(sw, Prologue, 0x100);
        if (screen < 0)
            throw new InvalidOperationException("the screen draw function was not found");
        var b = One("list builder", SigBuilder);
        var builder = Back(b, BuilderPrologue, 0x60);
        if (builder < 0)
            throw new InvalidOperationException("the list builder's start was not found");
        var shortA = D(b, 13);
        var shortB = D(b, 22);

        var window = code.AsSpan(builder, Math.Min(0x400, code.Length - builder)).ToArray();
        var tabHits = MenuHook.Scan(window, SigTab, 2);
        if (tabHits.Count != 1)
            throw new InvalidOperationException("the list's tab was not found");
        var tab = BinaryPrimitives.ReadInt32LittleEndian(window.AsSpan(tabHits[0] + 3));

        // The first cmp byte [reg+disp32], 0 after the switch (the register differs between clients).
        var busy = 0;
        for (var o = sw; o + 7 <= Math.Min(code.Length, sw + 0x80); o++)
        {
            if (code[o] == 0x80 && code[o + 1] is >= 0xB8 and <= 0xBF and not 0xBC && code[o + 4] == 0 && code[o + 5] == 0 && code[o + 6] == 0)
            {
                busy = D(o, 2);
                break;
            }
        }
        if (busy == 0)
            throw new InvalidOperationException("the Items screen's prompt test was not found");

        foreach (var v in new[] { shortA, shortB, tab, busy })
            if (v is <= 0 or > 0x10000)
                throw new InvalidOperationException("the screens' state offsets look wrong");
        return new ScreenSites(textRva + screen, textRva + builder, busy, shortA, shortB, tab, FindText(code, textRva), FindHint(code, textRva));
    }

    // The game's text drawing (every text of its menus and screens goes through it): a function that takes the draw
    // list, the font, a text layout (x at +0x38, y at +0x40, scale at +0x48, colour at +0x4C), flags, a style, and the
    // text as pointer and length (the 6th and 7th arguments). Found by its reads of those stack arguments.
    internal const string SigText = "4C 8B A5 C0 00 00 00 4C 8B 8D C8 00 00 00 48 8B 85 D0 00 00 00 48 8B 8D D8 00 00 00";
    // Its small helper sets x and y in the layout on its stack (movss [rbp+0x18], xmm6; movss [rbp+0x20], xmm0) and
    // passes it as lea r8, [rbp-0x20]: so x is at +0x38 and y at +0x40 of the layout.
    internal const string SigTextXy = "F3 0F 11 75 18 F3 0F 11 45 20";
    internal const int TextX = 0x38, TextY = 0x40, TextScale = 0x48, TextColour = 0x4C;

    /// <summary>The text function, or 0 when this client differs (Status and Equipment then stay the game's own).</summary>
    internal static int FindText(byte[] code, int textRva)
    {
        var hits = MenuHook.Scan(code, SigText, 2);
        if (hits.Count != 1)
            return 0;
        var f = -1;
        for (var back = 0; back <= 0x60 && hits[0] - back > 0; back++)
        {
            var o = hits[0] - back;
            if (code.AsSpan(o, Prologue.Length).SequenceEqual(Prologue) && code[o - 1] is 0xCC or 0xC3 or 0x90 && (o & 0xF) == 0)
            {
                f = o;
                break;
            }
        }
        if (f < 0)
            return 0;
        var xy = MenuHook.Scan(code, SigTextXy, 2);
        if (xy.Count != 1)
            return 0;
        // The helper's call: lea r8, [rbp-0x20] ... call text, within 0x100 bytes.
        for (var o = xy[0]; o + 5 <= Math.Min(code.Length, xy[0] + 0x100); o++)
        {
            if (code[o] != 0xE8 || o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1)) != f)
                continue;
            var lea = code.AsSpan(xy[0], o - xy[0]).IndexOf(new byte[] { 0x4C, 0x8D, 0x45, 0xE0 });
            return lea >= 0 ? textRva + f : 0;
        }
        return 0;
    }

    // The Equipment screen's hint box ("\u25B3 button: view status."): the game's screen help closes its help window
    // (state word = 7, a dword = 0), reads a cursor, and, on Equipment, ends with a jump to the function that draws
    // that box: mov word [rbx+state], 7; mov dword [rbx+aux], 0; mov esi, [rbx+..]; jne.
    internal const string SigHint = "66 C7 83 ?? ?? 00 00 07 00 C7 83 ?? ?? 00 00 00 00 00 00 8B B3 ?? ?? 00 00 75";
    // In the box's function: the triangle (3 bytes of text) and "button: view status." (20) as text lengths.
    private static readonly byte[] HintLen3 = { 0x48, 0xC7, 0x44, 0x24, 0x30, 0x03, 0x00, 0x00, 0x00 };
    private static readonly byte[] HintLen20 = { 0x48, 0xC7, 0x44, 0x24, 0x30, 0x14, 0x00, 0x00, 0x00 };

    /// <summary>The hint box's function, or 0 when this client differs (the box then keeps showing).</summary>
    internal static int FindHint(byte[] code, int textRva)
    {
        var found = new HashSet<int>();
        foreach (var h in MenuHook.Scan(code, SigHint, 16))
        {
            for (var o = h + 26; o + 5 <= Math.Min(code.Length, h + 0x60); o++)
            {
                if (code[o] != 0xE9)
                    continue;
                var f = o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1));
                if (f <= 0 || f + 0x400 > code.Length || (f & 0xF) != 0 || code[f - 1] != 0xCC
                    || !code.AsSpan(f, Prologue.Length).SequenceEqual(Prologue))
                    continue;
                var body = code.AsSpan(f, 0x400);
                var i3 = body.IndexOf(HintLen3);
                if (i3 >= 0 && body[i3..].IndexOf(HintLen20) >= 0)
                    found.Add(f);
            }
        }
        return found.Count == 1 ? textRva + found.First() : 0;
    }

    /// <summary>The cave at the start of the hint box's function: while one of UI Menu's screens is drawn in place of
    /// the game's (the hide budget is set), the box isn't drawn; otherwise it carries on.</summary>
    internal static byte[] BuildHintCave(long at, long slot, long hint)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0x80, 0x3B, 0x00);                     // cmp byte [r11], 0         (hide budget)
        a.Jcc(0x84, run);                                // je run
        a.B(0x41, 0x83, 0x7B, ScreenId, 0x07);           // cmp dword [r11+id], 7     (Equipment)
        a.Jcc(0x85, run);                                // jne run
        a.B(0x31, 0xC0);                                 // xor eax, eax
        a.B(0xC3);                                       // ret                       (no hint box)
        a.Mark(run);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(hint + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    public string HintStatus { get; private set; } = "";

    private void HookHint(ScreenSites s)
    {
        if (_ctx == null || s.Hint == 0)
        {
            HintStatus = "the Equipment hint box was not found in this client; it keeps showing";
            return;
        }
        var at = _mem.ImageBase + s.Hint;
        var head = new byte[MenuHook.Displaced.Length];
        if (((long)at & 7) > 8 - MenuHook.Displaced.Length || _mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
        {
            HintStatus = "the Equipment hint box can't be hooked here; it keeps showing";
            return;
        }
        var slot = (long)_slot;
        var cave = _ctx.Memory.WriteCodeCave("menuhint1", 64, c => BuildHintCave(c, slot, (long)at));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        if (p == null)
        {
            HintStatus = "ChaosGate refused the hint box hook; it keeps showing";
            return;
        }
        _patches.Add(p);
        HintStatus = "ready";
    }

    /// <summary>Starts looking once the menu is found (the screens use its heap places), and hooks when done.</summary>
    public void Poll()
    {
        if (!_started && _menu.Found != null)
        {
            _started = true;
            Status = "looking";
            _find = Task.Run(() =>
            {
                try
                {
                    var text = _menu.Sections().FirstOrDefault(s => s.Name == ".text");
                    if (text.Size == 0)
                        throw new InvalidOperationException("the client's code section was not found");
                    return Find(_menu.ReadSection(text), text.Rva);
                }
                catch (Exception ex)
                {
                    _findError = ex.Message;
                    return null;
                }
            });
        }
        if (_find is { IsCompleted: true })
        {
            var s = _find.Result;
            _find = null;
            if (s != null)
            {
                Found = s;
                Hook(s);
            }
            else
                Status = "not supported on this client: " + (_findError ?? "unknown");
        }
    }

    // ---- The hook -------------------------------------------------------------------------------------------------

    /// <summary>
    /// The cave at the start of the screen draw function. The screen id is its fifth argument ([rsp+0x28] on entry).
    /// </summary>
    internal static byte[] BuildCave(long at, long slot, long menuSlot, long screen, ScreenSites s, long builder, long heapGet, long heapFree)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        var game = a.NewLabel();
        var noShortcut = a.NewLabel();
        var callRunLabel = -1;
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0xFF, 0x43, Calls);                    // inc dword [r11+calls]
        a.B(0x49, 0x89, 0x4B, 0x08);                     // mov [r11+8], rcx          (the HUD state)
        a.B(0x0F, 0xB6, 0x44, 0x24, 0x28);               // movzx eax, byte [rsp+0x28] (screen id)
        a.B(0x41, 0x89, 0x43, ScreenId);                 // mov [r11+id], eax
        // The shortcut screen (8), while UI Menu swaps it for the Shortcut Picker: the game's own drawing runs with its
        // alpha at 0 and its texts held back (as for Status), so it never shows while UI Menu backs out of it.
        var notShortcut = a.NewLabel();
        a.B(0x83, 0xF8, 0x08);                           // cmp eax, 8
        a.Jcc(0x85, notShortcut);                        // jne notShortcut
        a.B(0x41, 0x80, 0x7B, HideShortcut, 0x00);       // cmp byte [r11+3], 0
        a.Jcc(0x84, game);                               // je game
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x01);            // mov byte [r11+2], 1       (texts held back)
        a.B(0x48, 0x83, 0xEC, 0x38);                     // sub rsp, 0x38
        a.B(0x48, 0x8B, 0x44, 0x24, 0x60);               // mov rax, [rsp+0x60]       (5th argument: the screen id)
        a.B(0x48, 0x89, 0x44, 0x24, 0x20);               // mov [rsp+0x20], rax
        a.B(0x48, 0x8B, 0x44, 0x24, 0x68);               // mov rax, [rsp+0x68]
        a.B(0x48, 0x89, 0x44, 0x24, 0x28);               // mov [rsp+0x28], rax
        a.B(0x45, 0x31, 0xC9);                           // xor r9d, r9d              (alpha 0)
        a.B(0xE8); a.Rel32(run);                         // call run
        a.B(0x48, 0x83, 0xC4, 0x38);                     // add rsp, 0x38
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x00);            // mov byte [r11+2], 0
        a.B(0xC3);                                       // ret
        a.Mark(notShortcut);
        a.B(0x44, 0x8D, 0x50, 0xFE);                     // lea r10d, [rax-2]
        a.B(0x41, 0x83, 0xFA, 0x05);                     // cmp r10d, 5
        a.Jcc(0x87, game);                               // ja game                   (only screens 2..7)
        a.B(0x45, 0x0F, 0xB6, 0x53, 0x01);               // movzx r10d, byte [r11+1]  (screens to copy)
        a.B(0x41, 0x0F, 0xA3, 0xC2);                     // bt r10d, eax
        a.Jcc(0x83, game);                               // jae game                  (bit clear: not ours)
        a.B(0x80, 0xB9).I32(s.Busy).B(0x00);             // cmp byte [rcx+busy], 0
        a.Jcc(0x85, game);                               // jne game                  (a prompt: the game draws it)
        a.B(0x83, 0xF8, 0x03);                           // cmp eax, 3
        a.Jcc(0x85, noShortcut);
        a.B(0x48, 0x83, 0xB9).I32(s.ShortcutA).B(0xFF);  // cmp qword [rcx+A], -1
        a.Jcc(0x84, noShortcut);
        a.B(0x80, 0xB9).I32(s.ShortcutB).B(0x00);        // cmp byte [rcx+B], 0
        a.Jcc(0x85, game);                               // jne game                  (the shortcut editor's pick)
        a.Mark(noShortcut);
        var list = a.NewLabel();
        a.B(0x83, 0xF8, 0x06);                           // cmp eax, 6
        a.Jcc(0x82, list);                               // jb list                   (screens 2..5)
        if (s.Text == 0)
            a.JmpTo(game);                               // no text hook: Status and Equipment stay the game's
        else
        {
            // Status and Equipment: while hiding, run the game's own drawing with its alpha at 0 and its texts captured
            // (the text cave copies them and skips drawing them), then return.
            a.B(0x41, 0x80, 0x3B, 0x00);                 // cmp byte [r11], 0
            a.Jcc(0x84, game);                           // je game                   (not hiding)
            a.B(0x41, 0xFF, 0x43, CapStart);             // inc dword [r11+capstart]
            a.B(0x41, 0xC7, 0x43, CapCount).I32(0);      // mov dword [r11+count], 0
            a.B(0x41, 0xC6, 0x43, CapFlag, 0x01);        // mov byte [r11+2], 1       (capture on)
            a.B(0x48, 0x83, 0xEC, 0x38);                 // sub rsp, 0x38             (16-aligned for the call)
            a.B(0x48, 0x8B, 0x44, 0x24, 0x60);           // mov rax, [rsp+0x60]       (5th argument: the screen id)
            a.B(0x48, 0x89, 0x44, 0x24, 0x20);           // mov [rsp+0x20], rax
            a.B(0x48, 0x8B, 0x44, 0x24, 0x68);           // mov rax, [rsp+0x68]       (and the slot after it)
            a.B(0x48, 0x89, 0x44, 0x24, 0x28);           // mov [rsp+0x28], rax
            a.B(0x45, 0x31, 0xC9);                       // xor r9d, r9d              (alpha 0: drawn invisible)
            var callRun = a.NewLabel();
            a.B(0xE8); a.Rel32(callRun);                 // call run                  (the game's function, returns here)
            a.B(0x48, 0x83, 0xC4, 0x38);                 // add rsp, 0x38
            a.B(0x49, 0xBB).I64(slot);                   // mov r11, slot
            a.B(0x41, 0xC6, 0x43, CapFlag, 0x00);        // mov byte [r11+2], 0       (capture off)
            a.B(0x45, 0x8B, 0x53, CapStart);             // mov r10d, [r11+capstart]
            a.B(0x45, 0x89, 0x53, CapEnd);               // mov [r11+capend], r10d
            a.B(0x41, 0xFE, 0x0B);                       // dec byte [r11]
            a.B(0x41, 0xFF, 0x43, Hidden);               // inc dword [r11+hidden]
            a.B(0x49, 0xBA).I64(menuSlot);               // mov r10, menu slot
            a.B(0x41, 0xC6, 0x42, 0x02, 0x02);           // mov byte [r10+2], 2       (help line: hide it too)
            a.B(0xC3);                                   // ret
            callRunLabel = callRun;
        }
        a.Mark(list);

        // Build the list, copy its pointers, free it. Keep the arguments for the game's own call.
        a.B(0x51, 0x52, 0x41, 0x50, 0x41, 0x51);         // push rcx; push rdx; push r8; push r9
        a.B(0x53, 0x56, 0x57, 0x55);                     // push rbx; push rsi; push rdi; push rbp
        a.B(0x48, 0x83, 0xEC, 0x48);                     // sub rsp, 0x48             (16-aligned, shadow space, out at +0x30)
        a.B(0x89, 0xC5);                                 // mov ebp, eax              (screen id)
        a.B(0x48, 0x89, 0xCA);                           // mov rdx, rcx              (HUD state)
        a.B(0x41, 0x89, 0xC0);                           // mov r8d, eax              (screen id)
        a.B(0x48, 0x8D, 0x4C, 0x24, 0x30);               // lea rcx, [rsp+0x30]       (out: Vec<&record>)
        a.B(0x48, 0xB8).I64(builder);                    // mov rax, builder
        a.B(0xFF, 0xD0);                                 // call rax
        a.B(0x48, 0xBB).I64(slot);                       // mov rbx, slot
        a.B(0xFF, 0x43, SeqStart);                       // inc dword [rbx+start]
        a.B(0x48, 0x8B, 0x74, 0x24, 0x38);               // mov rsi, [rsp+0x38]       (pointers)
        a.B(0x48, 0x8B, 0x7C, 0x24, 0x40);               // mov rdi, [rsp+0x40]       (count)
        a.B(0x89, 0x7B, Total);                          // mov [rbx+total], edi
        a.B(0x31, 0xC9);                                 // xor ecx, ecx
        var loop = a.Here();
        var done = a.NewLabel();
        a.B(0x48, 0x39, 0xF9);                           // cmp rcx, rdi
        a.Jcc(0x83, done);                               // jae done
        a.B(0x48, 0x81, 0xF9).I32(MaxEntries);           // cmp rcx, max
        a.Jcc(0x83, done);
        a.B(0x48, 0x8B, 0x04, 0xCE);                     // mov rax, [rsi+rcx*8]
        a.B(0x48, 0x89, 0x44, 0xCB, Base);               // mov [rbx+rcx*8+base], rax
        a.B(0x48, 0xFF, 0xC1);                           // inc rcx
        a.JmpTo(loop);
        a.Mark(done);
        a.B(0x89, 0x4B, Count);                          // mov [rbx+count], ecx
        a.B(0x8B, 0x43, SeqStart);                       // mov eax, [rbx+start]
        a.B(0x89, 0x43, SeqEnd);                         // mov [rbx+end], eax
        var noVec = a.NewLabel();
        a.B(0x48, 0x83, 0x7C, 0x24, 0x30, 0x00);         // cmp qword [rsp+0x30], 0   (capacity)
        a.Jcc(0x84, noVec);
        a.B(0x48, 0xB8).I64(heapGet);                    // mov rax, &GetProcessHeap
        a.B(0xFF, 0x10);                                 // call [rax]
        a.B(0x48, 0x89, 0xC1);                           // mov rcx, rax
        a.B(0x31, 0xD2);                                 // xor edx, edx
        a.B(0x49, 0x89, 0xF0);                           // mov r8, rsi
        a.B(0x48, 0xB8).I64(heapFree);                   // mov rax, &HeapFree
        a.B(0xFF, 0x10);                                 // call [rax]
        a.Mark(noVec);
        a.B(0x48, 0x83, 0xC4, 0x48);                     // add rsp, 0x48
        a.B(0x5D, 0x5F, 0x5E, 0x5B);                     // pop rbp; pop rdi; pop rsi; pop rbx
        a.B(0x41, 0x59, 0x41, 0x58, 0x5A, 0x59);         // pop r9; pop r8; pop rdx; pop rcx
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0x80, 0x3B, 0x00);                     // cmp byte [r11], 0
        a.Jcc(0x84, game);                               // je game                   (not hiding)
        a.B(0x41, 0xFE, 0x0B);                           // dec byte [r11]
        a.B(0x41, 0xFF, 0x43, Hidden);                   // inc dword [r11+hidden]
        a.B(0x49, 0xBA).I64(menuSlot);                   // mov r10, menu slot
        a.B(0x41, 0xC6, 0x42, 0x02, 0x02);               // mov byte [r10+2], 2       (help line: hide it too)
        a.B(0xC3);                                       // ret                       (not drawn this frame)

        a.Mark(game);
        a.B(0x49, 0xBA).I64(menuSlot);                   // mov r10, menu slot
        a.B(0x41, 0xC6, 0x42, 0x02, 0x00);               // mov byte [r10+2], 0       (the game draws its help line)
        a.Mark(run);
        if (callRunLabel >= 0)
            a.Mark(callRunLabel);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(screen + MenuHook.Displaced.Length);       // on into the function
        return a.ToArray();
    }

    /// <summary>
    /// The cave at the start of the game's text function. While the screen cave has capture on, it copies the text, its
    /// place, scale, colour and flags into the slot and returns without drawing it. Otherwise it carries on.
    /// </summary>
    internal static byte[] BuildTextCave(long at, long slot, long text)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        var skip = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0x80, 0x7B, CapFlag, 0x00);            // cmp byte [r11+2], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0x41, 0x8B, 0x43, CapCount);                 // mov eax, [r11+count]
        a.B(0x3D).I32(CapMax);                           // cmp eax, max
        a.Jcc(0x83, skip);                               // jae skip
        a.B(0x41, 0xFF, 0x43, CapCount);                 // inc dword [r11+count]
        a.B(0x69, 0xC0).I32(CapSize);                    // imul eax, eax, size
        a.B(0x4D, 0x8D, 0x94, 0x03).I32(CapBase);        // lea r10, [r11+rax+base]
        a.B(0x41, 0x8B, 0x40, TextX);                    // mov eax, [r8+x]
        a.B(0x41, 0x89, 0x02);                           // mov [r10], eax
        a.B(0x41, 0x8B, 0x40, TextY);                    // mov eax, [r8+y]
        a.B(0x41, 0x89, 0x42, 0x04);                     // mov [r10+4], eax
        a.B(0x41, 0x8B, 0x40, TextScale);                // mov eax, [r8+scale]
        a.B(0x41, 0x89, 0x42, 0x08);                     // mov [r10+8], eax
        a.B(0x41, 0x8B, 0x40, TextColour);               // mov eax, [r8+colour]
        a.B(0x41, 0x89, 0x42, 0x0C);                     // mov [r10+0xC], eax
        a.B(0x66, 0x45, 0x89, 0x4A, 0x10);               // mov [r10+0x10], r9w       (flags)
        a.B(0x48, 0x8B, 0x44, 0x24, 0x38);               // mov rax, [rsp+0x38]       (length)
        a.B(0x48, 0x83, 0xF8, CapText);                  // cmp rax, max text
        var fits = a.NewLabel();
        a.Jcc(0x86, fits);                               // jbe fits
        a.B(0xB8).I32(CapText);                          // mov eax, max text
        a.Mark(fits);
        a.B(0x41, 0x89, 0x42, 0x14);                     // mov [r10+0x14], eax
        a.B(0x48, 0x8B, 0x54, 0x24, 0x30);               // mov rdx, [rsp+0x30]       (text)
        a.B(0x31, 0xC9);                                 // xor ecx, ecx
        var loop = a.Here();
        a.B(0x39, 0xC1);                                 // cmp ecx, eax
        a.Jcc(0x83, skip);                               // jae skip
        a.B(0x44, 0x8A, 0x0C, 0x0A);                     // mov r9b, [rdx+rcx]
        a.B(0x45, 0x88, 0x4C, 0x0A, 0x18);               // mov [r10+rcx+0x18], r9b
        a.B(0xFF, 0xC1);                                 // inc ecx
        a.JmpTo(loop);
        a.Mark(skip);
        a.B(0xC3);                                       // ret                       (not drawn)
        a.Mark(run);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(text + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    public string TextStatus { get; private set; } = "";

    private void HookText(ScreenSites s)
    {
        if (_ctx == null || s.Text == 0)
        {
            TextStatus = "the game's text drawing was not found in this client; Status and Equipment stay the game's own";
            return;
        }
        var at = _mem.ImageBase + s.Text;
        var head = new byte[MenuHook.Displaced.Length];
        if (((long)at & 7) > 8 - MenuHook.Displaced.Length || _mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
        {
            TextStatus = "the game's text drawing can't be hooked here; Status and Equipment stay the game's own";
            return;
        }
        var slot = (long)_slot;
        var cave = _ctx.Memory.WriteCodeCave("menutext1", TextCaveSize, c => BuildTextCave(c, slot, (long)at));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        if (p == null)
        {
            TextStatus = "ChaosGate refused the text hook; Status and Equipment stay the game's own";
            return;
        }
        _patches.Add(p);
        TextStatus = "ready";
    }

    /// <summary>True when Status and Equipment can be drawn by UI Menu (the text hook is in).</summary>
    public bool CanCapture { get; private set; }

    private void Hook(ScreenSites s)
    {
        if (_ctx == null || _menu.Found is not { } m)
            return;
        var at = _mem.ImageBase + s.Screen;
        if (((long)at & 7) > 8 - MenuHook.Displaced.Length)
        {
            Status = "the screen draw function isn't aligned the way ChaosGate can patch; nothing was changed";
            return;
        }
        var head = new byte[MenuHook.Displaced.Length];
        if (_mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
        {
            Status = "the screen draw function is already changed (another plugin may hook it); nothing was changed";
            return;
        }
        var img = (long)_mem.ImageBase;
        var slot = (long)_slot;
        var menuSlot = _menu.SlotAddress;
        HookText(s);
        CanCapture = TextStatus == "ready";
        var cs = CanCapture ? s : s with { Text = 0 };
        var cave = _ctx.Memory.WriteCodeCave(CanCapture ? "menuscreen4" : "menuscreen4l", CaveSize,
            c => BuildCave(c, slot, menuSlot, (long)at, cs, img + s.Builder, img + m.HeapGet, img + m.HeapFree));
        if (cave == 0)
        {
            Status = "ChaosGate refused the code cave (see the overlay log)";
            return;
        }
        var p = _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        if (p == null)
        {
            Status = $"ChaosGate refused the hook at +0x{s.Screen:X} (see the overlay log)";
            return;
        }
        _patches.Add(p);
        Status = "ready";
        if (CanCapture)
            HookHint(s);
        Volatile.Write(ref _slot[MenuHook.CapReady], (byte)(CanCapture ? 1 : 0));
        _ctx.Log.Info($"menu screens at +0x{s.Screen:X}, list builder +0x{s.Builder:X}, tab +0x{s.Tab:X}");
    }

    public void Dispose()
    {
        Volatile.Write(ref _slot[MenuHook.CapReady], 0);
        HideFor(0);
        SetScreens(0);
        foreach (var p in _patches)
            p.Dispose();
        _patches.Clear();
    }

    // ---- Reading --------------------------------------------------------------------------------------------------

    public sealed class Screen
    {
        public int Id;
        public int Tab;
        public int Index;
        public int Scroll;
        /// <summary>The cursor the game keeps beside the tab and index (tab and index packed).</summary>
        public uint Packed;
        public int InAll;
        public readonly List<byte[]> Records = new();
        /// <summary>Status and Equipment: the texts the game drew last frame, in its order.</summary>
        public readonly List<Text> Texts = new();
    }

    public readonly record struct Text(float X, float Y, float Scale, uint Colour, int Flags, string Value);

    public uint CaptureCount => Volatile.Read(ref *(uint*)(_slot + CapEnd));
    /// <summary>Frames the menu cave has captured Member Address or a Card sub-screen.</summary>
    public uint PageCaptures => Volatile.Read(ref *(uint*)(_slot + MenuHook.CapPages));

    /// <summary>The texts the game drew last time capture was on (a menu page's, when the menu cave captured).</summary>
    public void ReadCaptured(List<Text> into)
    {
        ReadTexts();
        into.Clear();
        into.AddRange(_texts);
    }
    private uint _lastCap;
    private readonly List<Text> _texts = new();

    private void ReadTexts()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var start = Volatile.Read(ref *(uint*)(_slot + CapStart));
            var end = Volatile.Read(ref *(uint*)(_slot + CapEnd));
            if (start != end)
                continue;
            if (start == _lastCap)
                return;
            var n = (int)Math.Min(*(uint*)(_slot + CapCount), (uint)CapMax);
            var list = new List<Text>(n);
            for (var i = 0; i < n; i++)
            {
                var e = _slot + CapBase + i * CapSize;
                var len = (int)Math.Min(*(uint*)(e + 0x14), (uint)CapText);
                var x = *(float*)e;
                var y = *(float*)(e + 4);
                var sc = *(float*)(e + 8);
                if (!float.IsFinite(x) || !float.IsFinite(y) || len == 0)
                    continue;
                var t = System.Text.Encoding.UTF8.GetString(new ReadOnlySpan<byte>(e + 0x18, len)).Trim();
                if (t.Length > 0)
                    list.Add(new Text(x, y, float.IsFinite(sc) ? sc : 1f, *(uint*)(e + 0xC), *(ushort*)(e + 0x10), t));
            }
            if (Volatile.Read(ref *(uint*)(_slot + CapEnd)) != end)
                continue;
            _lastCap = start;
            _texts.Clear();
            _texts.AddRange(list);
            return;
        }
    }

    private uint _lastCopy;
    private readonly List<long> _ptrs = new();
    private readonly List<byte[]> _records = new();
    private double _readAt = -1;
    private int _inAll;

    /// <summary>Reads the list the cave copied last (re-reading the records when the list changes, or twice a
    /// second for counts), and the game's tab and cursor.</summary>
    public bool Read(Screen into, double now)
    {
        var s = Found;
        var h = State;
        if (s == null || h == 0)
            return false;
        var changed = false;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var start = Volatile.Read(ref *(uint*)(_slot + SeqStart));
            var end = Volatile.Read(ref *(uint*)(_slot + SeqEnd));
            if (start != end)
                continue;
            if (start == _lastCopy)
                break;
            var n = (int)Math.Min(*(uint*)(_slot + Count), (uint)MaxEntries);
            var list = new List<long>(n);
            for (var i = 0; i < n; i++)
                list.Add(*(long*)(_slot + Base + i * 8));
            var all = (int)*(uint*)(_slot + Total);
            if (Volatile.Read(ref *(uint*)(_slot + SeqEnd)) != end)
                continue;
            _lastCopy = start;
            if (!list.SequenceEqual(_ptrs))
            {
                _ptrs.Clear();
                _ptrs.AddRange(list);
                changed = true;
            }
            _inAll = all;
            break;
        }
        if (changed || now - _readAt > 0.5)
        {
            _readAt = now;
            _records.Clear();
            foreach (var p in _ptrs)
            {
                var r = new byte[RecordSize];
                if (p == 0 || _mem.ReadBytes((nint)p, r) != r.Length)
                    break;
                _records.Add(r);
            }
        }
        Span<byte> q = stackalloc byte[0x18];
        if (_mem.ReadBytes(h + s.Tab, q) != q.Length)
            return false;
        into.Id = LastScreen;
        into.Tab = (int)Math.Min(BinaryPrimitives.ReadUInt64LittleEndian(q), 64);
        into.Index = (int)Math.Min(BinaryPrimitives.ReadUInt64LittleEndian(q[8..]), 100000);
        into.Scroll = (int)Math.Min(BinaryPrimitives.ReadUInt64LittleEndian(q[16..]), 100000);
        into.Packed = _mem.ReadBytes(h + PackedCursor(s), q[..4]) == 4 ? BinaryPrimitives.ReadUInt32LittleEndian(q) : 0xFFFFFFFE;
        into.InAll = _inAll;
        into.Records.Clear();
        into.Records.AddRange(_records);
        into.Texts.Clear();
        if (into.Id is 6 or 7)
        {
            ReadTexts();
            into.Texts.AddRange(_texts);
        }
        return true;
    }

    // The packed cursor (tab and index) the game keeps for its list screens: 0x528 below the tab in every client so
    // far. Only written when it holds what we expect, so a client where it moved is left alone.
    private static int PackedCursor(ScreenSites s) => s.Tab - 0x528;

    /// <summary>The packed value for a tab and index on a screen, as the game keeps it.</summary>
    public static uint Pack(int screen, int tab, int index) => screen == 2 ? (uint)(tab * 0x28 + index) : (uint)((tab << 8) | index);

    /// <summary>Where the menu state keeps the player's character look: class, colour, face variant, model (one byte
    /// each). The game's Status screen reads the class from here (its "Class:" text) and builds its face picture's name
    /// from these four bytes (Epitaph.exe 6B24F224: Status draw 0x6bd168, face name 0xa70e20).</summary>
    private const int LookOffset = 0x51CA;

    /// <summary>The player's character look, read while a screen is open; false when it can't be read.</summary>
    public bool ReadLook(Span<byte> into)
    {
        var h = State;
        return h != 0 && into.Length >= 4 && _mem.ReadBytes(h + LookOffset, into[..4]) == 4;
    }

    /// <summary>Moves the game's selection to an entry of the open tab (index, packed cursor), when the game's values
    /// are the ones we read; nothing else.</summary>
    public bool Select(Screen st, int index)
    {
        var s = Found;
        var h = State;
        if (s == null || h == 0 || index < 0 || st.Packed != Pack(st.Id, st.Tab, st.Index))
            return false;
        if (!_mem.CompareExchange(h + s.Index, (uint)index, (uint)st.Index, out _))
            return false;
        _mem.CompareExchange(h + PackedCursor(s), Pack(st.Id, st.Tab, index), st.Packed, out _);
        return true;
    }

    /// <summary>Opens another tab (first entry, top of the list), the same way.</summary>
    public bool SelectTab(Screen st, int tab)
    {
        var s = Found;
        var h = State;
        if (s == null || h == 0 || tab < 0 || st.Packed != Pack(st.Id, st.Tab, st.Index))
            return false;
        if (!_mem.CompareExchange(h + s.Tab, (uint)tab, (uint)st.Tab, out _))
            return false;
        _mem.CompareExchange(h + s.Index, 0, (uint)st.Index, out _);
        _mem.CompareExchange(h + s.Scroll, 0, (uint)st.Scroll, out _);
        _mem.CompareExchange(h + PackedCursor(s), Pack(st.Id, tab, 0), st.Packed, out _);
        return true;
    }

    // ---- What the game calls each screen and its tabs (the texts its own screens draw) ------------------------------

    public static string Title(int id) => id switch
    {
        2 => "Skills",
        3 => "Items",
        4 => "Key Items",
        5 => "Discard Item",
        6 => "Status",
        7 => "Equipment",
        _ => "Screen " + id,
    };

    public static readonly string[] SkillTabs = { "Physical skills", "Magic skills", "Recovery skills", "Buff skills", "Debuff skills" };
    public static readonly string[] ItemTabs = { "Items", "Magic Scrolls", "Treasures", "Equipment", "Maps" };
    public static readonly string[] KeyTabs = { "Event Items", "Grunty Food", "Virus Cores" };

    public static string[] Tabs(int id) => id switch
    {
        2 => SkillTabs,
        3 or 5 => ItemTabs,
        4 => KeyTabs,
        _ => Array.Empty<string>(),
    };
}
