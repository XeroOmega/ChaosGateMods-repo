using System.Buffers.Binary;
using System.Runtime.InteropServices;
using ChaosGate;

namespace UiMenu;

/// <summary>Where the game's menu screens are in this client. Code places are RVAs; the rest are offsets into the HUD
/// state the screens are drawn from.</summary>
public sealed record ScreenSites(int Screen, int Builder, int Busy, int ShortcutA, int ShortcutB, int Tab, int Text = 0, int Hint = 0,
    int Help = 0, int HelpState = 0, int HelpAux = 0, int Shop = 0, int ShopState = 0, int ShopList = 0, int ShopCursor = 0, int Talk = 0,
    int Window = 0, int HelpWin = 0, int HelpRet = 0, int DialogWin = 0, int DialogRet = 0,
    int Panel = 0, int PanelRet1 = 0, int PanelRet2 = 0, int PanelRet3 = 0, int BarSite = 0, int Bar = 0,
    int Helper = 0, int HelperRet = 0, int HelperFrame = 0, int LoopRet = 0, int BarWin = 0, int BarRet = 0,
    int ConfR1 = 0, int ConfR2 = 0, int ConfR3 = 0, int ConfBarSite = 0, int ConfLoopRet = 0, int Gate = 0, int CharSelect = 0, int[]? Sharp = null,
    int WorldMenu = 0, int WorldCursor = 0, int GateCard = 0, int Town = 0)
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
internal sealed unsafe partial class ScreenHook : IDisposable
{
    public const int CaveSize = 1024, TextCaveSize = 640;

    // Slot: [0] hide budget (byte), [1] screens to copy (bit per screen id), [8] HUD state, [0x10] copy start count,
    // [0x14] copy end count, [0x18] entries copied, [0x1C] entries in all, [0x20] screen id, [0x24] hidden count,
    // [0x28] call count, [0x40 + i*8] entry i (pointer to the game's record).
    // [2] text capture on (set by the screen cave around the game's own call for Status and Equipment), [0x30] capture
    // start count, [0x34] capture end count, [0x38] texts captured, [0x2000 + i*0x60] text i: x, y, scale (floats),
    // colour (rgba), flags (u16 at +0x10), length (u32 at +0x14), up to 0x48 bytes of text at +0x18.
    private const int SlotSize = 0x8000;
    internal const int HideShortcut = 3;
    /// <summary>[5]: calls of the game's screen help left to skip (set by the screen cave each frame it hides a screen).</summary>
    internal const int HelpHide = 5;
    /// <summary>[6]: the text cave copies every text the game draws visibly into the sample buffer: a dormant tap for
    /// Mod Tools, which finds the block and the buffer under "UiMenu.Slot4" and "UiMenu.Samples.v2", sets this byte and
    /// empties the buffer itself.</summary>
    internal const int SampleOn = 6;
    /// <summary>[7]: frames the shop and talk caves may still capture (set every frame by UI Suite while it draws them;
    /// runs out by itself). [0x2C] shop captures, [0x2E] talk box captures (u16 counters).</summary>
    internal const int ShopBudget = 7, ShopCount = 0x2C, TalkCount = 0x2E;
    /// <summary>[0x1FF0]: calls of the game's text window draw (from the help box and the NPC dialog) left to skip; set
    /// every frame by UI Suite while it draws its own box (the free bytes after the list entries).</summary>
    internal const int BoxBudget = 0x1FF0;
    /// <summary>[0x1FF1], [0x1FF2]: counts of the description's and the dialog's windows drawn with lines (the game leaves a
    /// window's texts and fade behind when it stops drawing it; these tell UI Suite it still does).</summary>
    internal const int HelpDrawn = 0x1FF1, DialogDrawn = 0x1FF2;
    /// <summary>The shop's command list (Talk / Buy / Sell, Deposit / Withdraw, OK / Cancel...): [0x1FF3] frames UI Suite
    /// still draws it (byte; set every frame, taken one a frame by the panel cave), [0x1FF4] its texts this frame (u32),
    /// [0x1FF8] frames it was laid out (u32), texts at [ChoiceBase + i*CapSize] in the capture layout.</summary>
    internal const int ChoiceBudget = 0x1FF3, ChoiceCount = 0x1FF4, ChoiceSeq = 0x1FF8, ChoiceMax = 8;
    internal const int ChoiceBase = SlotSize - ChoiceMax * 0x60;
    /// <summary>[0x1FFC]: set by the shop and talk box capture caves around the game's call; the sprite cave skips the
    /// game's panels, bars, arrows and icons while it is (UI Suite draws its own).</summary>
    internal const int ShopSprites = 0x1FFC;
    /// <summary>[0x1FFD]: calls of the game's message bar draw left to skip (set every frame by UI Suite while it draws
    /// its own); [0x1FFE]: times it was drawn with lines while skipped (tells UI Suite the game still shows it).</summary>
    internal const int BarBudget = 0x1FFD, BarDrawn = 0x1FFE;
    /// <summary>[0x1FFF]: the two-entry list's cursor + 1, recorded by its cursor bar cave (0: the shop's list, whose
    /// cursor is in the HUD state); cleared by each list's first panel piece.</summary>
    internal const int ConfCursor = 0x1FFF;
    // Sample buffer, version 2 (key "UiMenu.Samples.v2"; Mod Tools reads the layout from its header): [0] texts in it
    // (u32; the diagnostic empties it each frame), [4] the entry size, [8] entries it holds, [0xC] where the stack copy
    // starts in an entry, [0x10] texts missed because it was full (u32), [0x14] stack qwords per entry. Entry i at
    // 0x40 + i*size: the call's return address (u64), length (u32 at +8), flags (r9w, u16 at +0xC), up to 0x40 bytes of
    // text at +0x10, x / y / scale / colour from the text layout at +0x50, and at +0x80 the 80 qwords above the call's
    // return on the stack (Mod Tools picks the return addresses out of them: who drew the text, up to the window).
    internal const int SampleBase = 0x40, SampleSize = 0x300, SampleText = 0x40, SampleStackAt = 0x80, SampleStack = 80;
    internal const int SampleMax = 400, SampleBytes = SampleBase + SampleMax * SampleSize;
    private readonly byte* _samples;
    internal const int CapFlag = 2, CapStart = 0x30, CapEnd = 0x34, CapCount = 0x38, CapBase = 0x2000, CapSize = 0x60, CapText = 0x48;
    /// <summary>The 0x100 bytes before the choice records: [GateBudget] frames the Chaos Gate cave may still capture
    /// (byte; set every frame by UI Suite while it draws the gate's texts), [GateCount] its captures (u16).</summary>
    internal const int Extra = ChoiceBase - 0x100, GateBudget = Extra, GateCount = Extra + 2;
    /// <summary>[CharBudget] frames the character select cave may still capture (byte), [CharCount] its captures (u16).</summary>
    internal const int CharBudget = Extra + 4, CharCount = Extra + 6;
    /// <summary>Character select's two lists (Start / Delete, and the Confirm / Cancel question), two bytes each: the
    /// cursor + 1 and whether it is shown, recorded by the cave at the start of their draw function.</summary>
    internal const int CharList = Extra + 8;
    /// <summary>The World screen's menu (LOBBY / GUILD / BBS / RANKING / QUIT): [WorldBudget] frames its cave may still
    /// capture (byte), [WorldCount] its captures (u16), [WorldObj] the menu's object (its rdx, u64; the cursor is a
    /// qword in it).</summary>
    internal const int WorldBudget = Extra + 0x10, WorldCount = Extra + 0x12, WorldObj = Extra + 0x18;
    /// <summary>[GateSprMode]: what the Chaos Gate's capture cave puts in [ShopSprites] around the game's call: bit 0 its
    /// sprites (panels, cursor bars, gems) are skipped, bit 1 each one is recorded in the sprite buffer. 0: drawn, not
    /// recorded. UI Suite sets 3 while it draws the gate's screens itself; Mod Tools may set 2 to record them.</summary>
    internal const int GateSprMode = Extra + 0x20;
    /// <summary>The Chaos Gate's own description box (its "Warp to this server?" at the bottom of the word screen: the
    /// game's description window, drawn from the gate's function): [GateBoxHide] calls of it left to skip (byte, set by
    /// UI Suite while it draws its own), [GateBoxDrawn] how many times the game drew it with lines (byte).</summary>
    internal const int GateBoxHide = Extra + 0x21, GateBoxDrawn = Extra + 0x22;
    /// <summary>[CharSprMode]: as [GateSprMode], for character select's capture (bit 0: its sprites skipped; UI Suite
    /// sets it while its question is set into the card, so the game's own INFO panel doesn't show over the model).</summary>
    internal const int CharSprMode = Extra + 0x23;
    /// <summary>The Chaos Gate's card (its "Chaos Gate: Investigate" prompt, and the "Chaos Gate" name tab over its open
    /// menu): [GateCardBudget] frames its capture cave may still capture (byte), [GateCardCount] its captures (u16),
    /// [GateCardSpr] what it does with its sprites (as [GateSprMode]; 1 while UI Suite draws the card itself).</summary>
    internal const int GateCardBudget = Extra + 0x24, GateCardCount = Extra + 0x26, GateCardSpr = Extra + 0x28;
    /// <summary>The town player card and its menu: [TownBudget] frames its capture cave may still capture (byte),
    /// [TownCount] its captures (u16), [TownSpr] what it does with its sprites (as [GateSprMode]: UI Suite sets 3 while it
    /// draws them itself; Mod Tools may set 2 to record them).</summary>
    /// <summary>A dormant tap for Mod Tools: while [OtherOn] is set (only by an unlocked Mod Tools, through the
    /// Vanilla probe), a call of the text window draw with lines from a place the box cave doesn't know leaves its return
    /// address at [OtherRet] (u64) and counts at [OtherCount] (u32); off, nothing is written.</summary>
    internal const int OtherOn = Extra + 0x40, OtherRet = Extra + 0x48, OtherCount = Extra + 0x50;
    /// <summary>Hungry Grunty's call of the text window draw, for the box cave: [GruntyRetAt] its return place (u64,
    /// absolute; 0 while not known) and [GruntySharpAt] the sharp buffer it counts and skips in (u64). Filled by
    /// FindGrunty, which runs after the box hook is in (the sharp hooks come last), so the cave reads them each call.</summary>
    internal const int GruntyRetAt = Extra + 0x58, GruntySharpAt = Extra + 0x60;
    /// <summary>The same for Mistral's call (the Treasure Dungeon exchange's window, FindMistral).</summary>
    internal const int MistralRetAt = Extra + 0x68, MistralSharpAt = Extra + 0x70;
    internal const int TownBudget = Extra + 0x29, TownCount = Extra + 0x2A, TownSpr = Extra + 0x2C;
    // Town texts, version 1 (key "UiMenu.TownTexts.v1"): the town card's capture copies its texts here when it ends,
    // because later captures in the same frame (sharp text, help box) reuse the shared text area. [0] copy start (u32,
    // its capture's number), [4] copy end (the same once done), [8] texts; text i at 0x20 + i*CapSize as in the area.
    internal const int TownTextMax = 32, TownTextBase = 0x20, TownTextBytes = TownTextBase + TownTextMax * CapSize;
    private readonly byte* _townTexts;
    // Sprite buffer, version 1 (key "UiMenu.Sprites.v1"): [0] records this capture (u32), [4] record size, [8] records it
    // holds, [0xC] missed because it was full (u32), [0x10] capture start count, [0x14] capture end count (u32 each).
    // Record i at 0x40 + i*0xA0: the draw list's state from +0x18 (0x60 bytes: its transform block, colours and flags),
    // the 24 bytes at the push's r8 (its image) at +0x60, dl at +0x78, r9b at +0x79; for a string of the game's sprite
    // font ("Lv.", "15": r8 is its length, characters, length) its first 32 bytes at +0x80.
    internal const int SprBase = 0x40, SprSize = 0xA0, SprMax = 384, SprBytes = SprBase + SprMax * SprSize;
    private readonly byte* _sprites;
    internal const int CapMax = (Extra - CapBase) / CapSize;
    internal const int SeqStart = 0x10, SeqEnd = 0x14, Count = 0x18, Total = 0x1C, ScreenId = 0x20, Hidden = 0x24, Calls = 0x28, Base = 0x40;
    internal const int MaxEntries = (BoxBudget - Base) / 8;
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
        // Shared with the plugin that may hold the game's menu (MenuHook.Holder): its values stay while it does.
        if (MenuHook.Holder == null)
        {
            _slot[0] = 0;
            _slot[1] = 0;
            _slot[HideShortcut] = 0;
            _slot[MenuHook.CapReady] = 0;
            _slot[HelpHide] = 0;
            _slot[SampleOn] = 0;
            _slot[ShopBudget] = 0;
            _slot[BoxBudget] = 0;
            _slot[ChoiceBudget] = 0;
            _slot[ShopSprites] = 0;
            _slot[BarBudget] = 0;
            _slot[GateBudget] = 0;
            _slot[CharBudget] = 0;
            _slot[GateSprMode] = 0;
            _slot[CharSprMode] = 0;
            _slot[GateCardBudget] = 0;
            _slot[GateCardSpr] = 0;
            _slot[TownBudget] = 0;
            _slot[TownSpr] = 0;
            _slot[GateBoxHide] = 0;
        }
        const string pkey = "UiMenu.Sprites.v1";
        if (AppDomain.CurrentDomain.GetData(pkey) is long px && px != 0)
            _sprites = (byte*)px;
        else
        {
            _sprites = (byte*)NativeMemory.AllocZeroed(SprBytes);
            *(uint*)(_sprites + 4) = SprSize;
            *(uint*)(_sprites + 8) = SprMax;
            AppDomain.CurrentDomain.SetData(pkey, (long)_sprites);
        }
        const string tkey = "UiMenu.TownTexts.v1";
        if (AppDomain.CurrentDomain.GetData(tkey) is long tx && tx != 0)
            _townTexts = (byte*)tx;
        else
        {
            _townTexts = (byte*)NativeMemory.AllocZeroed(TownTextBytes);
            AppDomain.CurrentDomain.SetData(tkey, (long)_townTexts);
        }
        // Kept across hot reloads (a call may still be in the cave); a new layout gets a new key, never an old buffer.
        const string skey = "UiMenu.Samples.v2";
        if (AppDomain.CurrentDomain.GetData(skey) is long sx && sx != 0)
            _samples = (byte*)sx;
        else
        {
            _samples = (byte*)NativeMemory.AllocZeroed(SampleBytes);
            *(uint*)(_samples + 4) = SampleSize;
            *(uint*)(_samples + 8) = SampleMax;
            *(uint*)(_samples + 0xC) = SampleStackAt;
            *(uint*)(_samples + 0x14) = SampleStack;
            AppDomain.CurrentDomain.SetData(skey, (long)_samples);
        }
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
    /// <summary>The HUD state: noted by the screen cave (a menu screen drawn) and the shop cave (the HUD's windows drawn,
    /// every frame the game reaches its shop window, open or not); before either ran, the top menu's (MenuHook).</summary>
    public nint State => *(long*)(_slot + 8) is var h and not 0 ? (nint)h : FallbackState;

    /// <summary>The HUD state the top menu was drawn from (UI Suite sets it every frame).</summary>
    public nint FallbackState { get; set; }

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

    /// <summary>Bump with any change to how <see cref="Find"/> (or the places it calls) finds a place: the places'
    /// cache (screen-sites.txt) is only used when written by the same version, so a fix is never hidden by an old cache.</summary>
    internal const int FindVersion = 1;

    internal static ScreenSites Find(byte[] code, int textRva, byte[]? rdata = null, int rdataRva = 0)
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
        var (help, helpState, helpAux) = FindHelp(code, textRva);
        var (shop, shopState, shopList, shopCursor, talk) = FindShop(code, textRva);
        var (textWin, helpWin, helpRet, dialogWin, dialogRet) = FindTextWindows(code, textRva, shop - textRva);
        var (barWin, barRet) = FindMessageBar(code, textRva, textWin - textRva, helpWin, dialogWin);
        var textFn = FindText(code, textRva);
        var c = FindChoices(code, textRva, shop - textRva, textFn - textRva);
        var conf = c.Panel != 0 ? FindConfirmList(code, textRva, c.Panel - textRva, c.Bar - textRva, c.Helper - textRva) : default;
        var gate = FindGate(code, screen);
        var chars = rdata != null ? FindCharSelect(code, rdata, rdataRva - textRva) : -1;
        var sharp = FindSharp(code, textRva, rdata, rdataRva);
        var (world, worldCursor) = FindWorldMenu(code);
        return new ScreenSites(textRva + screen, textRva + builder, busy, shortA, shortB, tab, textFn, FindHint(code, textRva),
            help, helpState, helpAux, shop, shopState, shopList, shopCursor, talk, textWin, helpWin, helpRet, dialogWin, dialogRet,
            c.Panel, c.R1, c.R2, c.R3, c.BarSite, c.Bar, c.Helper, c.HelperRet, c.Frame, c.LoopRet, barWin, barRet,
            conf.R1, conf.R2, conf.R3, conf.BarSite, conf.LoopRet, gate > 0 ? textRva + gate : 0, chars > 0 ? textRva + chars : 0, sharp,
            world > 0 ? textRva + world : 0, worldCursor, gate > 0 && FindGateCard(code, gate) is var card and > 0 ? textRva + card : 0,
            rdata != null && FindByText(code, rdata, rdataRva - textRva, TownText) is var town and > 0 ? textRva + town : 0);
    }

    // ---- The town player card and its menu ------------------------------------------------------------------------
    // Another player targeted in town: the game's card (their name, HP and SP, ": Interact") and, opened, its menu
    // (Receive Card / Party Invite / Inspect / Trade, or what each is now) are one function; it alone draws the card's
    // prompt ": Interact" (lea of it; its menu's "Inspect" and "Trade" are used by the menu's key code too): back from
    // that lea to its start.
    private static readonly byte[] TownText = ": Interact"u8.ToArray();


    // ---- Character select -------------------------------------------------------------------------------------------
    // The character select screen (the character's card, Start / Delete, "<name>: Start this character?", "Return to the
    // desktop?" with Confirm / Cancel) is one function that draws all its texts; it formats the question from the
    // template "\xC0\x17: Start this character?" (lea of it), so that lea is in it: back from there to its start.
    private static readonly byte[] CharSelectText = new byte[] { 0xC0, 0x17 }.Concat(": Start this character?"u8.ToArray()).ToArray();

    /// <summary>The character select function (offset in <paramref name="code"/>), or -1. <paramref name="rdataDelta"/>:
    /// the .rdata section's offset from the code section's start (its rva minus the code's).</summary>
    internal static int FindCharSelect(byte[] code, byte[] rdata, int rdataDelta)
    {
        var at = rdata.AsSpan().IndexOf(CharSelectText);
        if (at < 0 || rdata.AsSpan(at + 1).IndexOf(CharSelectText) >= 0)
            return -1;
        var target = rdataDelta + at;
        var found = -1;
        for (var o = 0; o + 7 <= code.Length; o++)
        {
            if (code[o] is not (0x48 or 0x4C) || code[o + 1] != 0x8D || (code[o + 2] & 0xC7) != 5
                || o + 7 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 3)) != target)
                continue;
            for (var f = o & ~0xF; f > 0 && o - f < 0x10000; f -= 0x10)
            {
                if (code[f - 1] == 0xCC && code.AsSpan(f, Prologue.Length).SequenceEqual(Prologue))
                {
                    if (found >= 0 && found != f)
                        return -1;
                    found = f;
                    break;
                }
            }
        }
        return found;
    }

    // ---- The World screen's menu ------------------------------------------------------------------------------------
    // After login, the World screen's menu (LOBBY / GUILD / BBS / RANKING / QUIT, all pictures) is one function that
    // reads its keys and draws it, with the menu's object in rdx. It moves the cursor with a modulo of 5 (movabs rdx,
    // 0xCCCCCCCCCCCCCCCD; mul; shr rdx, 2; lea rax, [rdx+rdx*4]; sub rcx, rax) and stores it: mov [rdi+disp32], rcx,
    // the cursor's place in the object (found with Mod Tools' write watch). Back from there to the function's start.
    private static readonly byte[] WorldMod5 =
    {
        0x48, 0xBA, 0xCD, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0x48, 0x89, 0xC8, 0x48, 0xF7, 0xE2,
        0x48, 0xC1, 0xEA, 0x02, 0x48, 0x8D, 0x04, 0x92, 0x48, 0x29, 0xC1, 0x48, 0x89, 0x8F,
    };

    /// <summary>The World menu's function (offset in <paramref name="code"/>) and its cursor's offset in the object, or
    /// (-1, 0).</summary>
    internal static (int Fn, int Cursor) FindWorldMenu(byte[] code)
    {
        var at = code.AsSpan().IndexOf(WorldMod5);
        if (at < 0 || code.AsSpan(at + 1).IndexOf(WorldMod5) >= 0 || at + WorldMod5.Length + 4 > code.Length)
            return (-1, 0);
        var cursor = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(at + WorldMod5.Length));
        if (cursor is <= 0 or > 0x10000 || (cursor & 7) != 0)
            return (-1, 0);
        // Its start: the prologue after int3 padding (a movabs of 0xCCCC... inside isn't padding: the byte before a
        // start is int3 and so is the one before that, or a ret).
        for (var f = at & ~0xF; f > 1 && at - f < 0x4000; f -= 0x10)
            if (code[f - 1] == 0xCC && code[f - 2] is 0xCC or 0xC3 && code.AsSpan(f, Prologue.Length).SequenceEqual(Prologue))
                return (f, cursor);
        return (-1, 0);
    }

    // ---- The Chaos Gate ----------------------------------------------------------------------------------------------
    // The screen draw ends in a jump (pop r15; pop rbp; jmp) to a function the game draws after it; the Chaos Gate's
    // function (its menu: Random Word / New Keyword / Word List / Warp History / Switch Server, the area server warp,
    // Investigate) ends in a jump to the same one (pop rbp; jmp), which draws its word screen. So the gate's function is
    // the other one that jumps there: the start (push rbp; push r15; push r14 after padding) before that jump.

    /// <summary>The Chaos Gate's card (its name tab, "Chaos Gate", over the menu; "Chaos Gate: Investigate" before it is
    /// open): the function both of the gate's callers call just before they ask whether its menu is open
    /// (call card; nop; cmp word [rdi+disp32], 0) and then call the gate. Offset in <paramref name="code"/>, or -1.</summary>
    internal static int FindGateCard(byte[] code, int gate)
    {
        int Rel(int o) => o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1));
        var found = -1;
        for (var o = 0x40; o + 5 < code.Length; o++)
        {
            if (code[o] != 0xE8 || Rel(o) != gate)
                continue;
            for (var c = o - 0x40; c < o - 9; c++)
            {
                if (code[c] != 0xE8 || code[c + 5] != 0x90 || code[c + 6] != 0x66 || code[c + 7] != 0x83 || code[c + 8] != 0xBF
                    || code[c + 13] != 0x00)
                    continue;
                var t = Rel(c);
                if (t <= 0 || t >= code.Length - Prologue.Length || (t & 0xF) != 0 || !code.AsSpan(t, Prologue.Length).SequenceEqual(Prologue))
                    continue;
                if (found >= 0 && found != t)
                    return -1;   // more than one: not the client this was made for
                found = t;
            }
        }
        return found;
    }

    /// <summary>The Chaos Gate's draw function (offset in <paramref name="code"/>), or -1.</summary>
    internal static int FindGate(byte[] code, int screen)
    {
        int Rel(int o) => o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1));
        var target = -1;
        for (var o = screen; o + 5 < Math.Min(code.Length, screen + 0x3000); o++)
        {
            if (code[o] == 0xE9 && code[o - 1] == 0x5D && code[o - 3] == 0x41 && code[o - 2] == 0x5F)
            {
                target = Rel(o);
                break;
            }
        }
        if (target <= 0 || target >= code.Length || (target & 0xF) != 0 || !code.AsSpan(target, Prologue.Length).SequenceEqual(Prologue))
            return -1;
        var found = -1;
        for (var o = 1; o + 5 < code.Length; o++)
        {
            if (code[o] != 0xE9 || code[o - 1] != 0x5D || Rel(o) != target || o > screen && o < screen + 0x3000)
                continue;
            // Back to its start: aligned, after int3 padding, push rbp; push r15; push r14.
            var start = -1;
            for (var f = o & ~0xF; f > 0 && o - f < 0x8000; f -= 0x10)
            {
                if (code[f - 1] == 0xCC && code.AsSpan(f, Prologue.Length).SequenceEqual(Prologue))
                {
                    start = f;
                    break;
                }
            }
            if (start < 0)
                continue;
            if (found >= 0 && found != start)
                return -1;   // more than one: not the client this was made for
            found = start;
        }
        return found;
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

    // The screens' help (the box under a screen: an item's text, Status and Equipment's "\u25B3 button: view status.", and
    // on those two, the text of the parameter or element the mouse is on): a function taking the HUD state and the screen
    // id (movzx eax, r9b; cmp al, 6 near its start) that writes the same help window as the menu's help line. The hint's
    // signature (closing that window) is in it.
    private static readonly byte[] HelpSwitch = { 0x41, 0x0F, 0xB6, 0xC1, 0x3C, 0x06 };

    /// <summary>The screen help function and its help window's state offsets, or zeros when this client differs (the
    /// game's box then keeps showing over UI Menu's screens).</summary>
    internal static (int Help, int State, int Aux) FindHelp(byte[] code, int textRva)
    {
        var found = new HashSet<(int, int, int)>();
        foreach (var h in MenuHook.Scan(code, SigHint, 16))
        {
            for (var back = 0; back <= 0x400 && h - back > 0; back++)
            {
                var o = h - back;
                if ((o & 0xF) != 0 || code[o - 1] != 0xCC || !code.AsSpan(o, Prologue.Length).SequenceEqual(Prologue))
                    continue;
                if (code.AsSpan(o, Math.Min(0x60, code.Length - o)).IndexOf(HelpSwitch) >= 0)
                    found.Add((o, BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(h + 3)), BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(h + 11))));
                break;
            }
        }
        if (found.Count != 1)
            return (0, 0, 0);
        var (f, state, aux) = found.First();
        return state is <= 0 or > 0x10000 || aux is <= 0 or > 0x10000 ? (0, 0, 0) : (textRva + f, state, aux);
    }

    /// <summary>The cave at the start of the screen help: while UI Menu draws a screen in place of the game's (the screen
    /// cave sets slot+5 each frame), the game's box is closed the way the game closes it, and nothing more is done.</summary>
    internal static byte[] BuildHelpCave(long at, long slot, long help, ScreenSites s)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0x80, 0x7B, HelpHide, 0x00);           // cmp byte [r11+5], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0x41, 0xFE, 0x4B, HelpHide);                 // dec byte [r11+5]          (runs out by itself)
        a.B(0x66, 0xC7, 0x81).I32(s.HelpState).B(0x07, 0x00);   // mov word [rcx+state], 7
        a.B(0xC7, 0x81).I32(s.HelpAux).I32(0);           // mov dword [rcx+aux], 0
        a.B(0x31, 0xC0);                                 // xor eax, eax
        a.B(0xC3);                                       // ret
        a.Mark(run);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(help + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    // ---- Shops and the talk box (the game's NPC windows) ----------------------------------------------------------
    // The shop (shop.rs: Buy / Sell lists, storage, junk) is drawn by one function the HUD calls each frame with its
    // state; near its start it skips everything when its state qword is 2 (closed), then reads the open list's length
    // and the cursor: mov rcx, [rbx+len]; mov r12, [rbx+cursor]; cmp r12, rcx (the list's pointer is the qword before
    // its length; entries are 0xA0-byte item records). The HUD calls it as: call shop; nop; test al, al; jne ...; then
    // the talk box's wrapper (lea rdx, [rbp-0x30]; mov rcx, rdi; mov r8, rsi; call), which ends by calling the talk box
    // (the NPC's words and its Talk / Buy / Sell or Store / Withdraw choices): call talk; nop; add rsp, 0x38; ret.
    private const string SigShopList = "48 8B 8B ?? ?? 00 00 4C 8B A3 ?? ?? 00 00 49 39 CC";
    private const string SigShopState = "48 8B B9 ?? ?? 00 00 48 83 FF 02";

    /// <summary>The shop function, its state, list and cursor offsets, and the talk box function; zeros when this
    /// client differs (the game's own windows then stay).</summary>
    internal static (int Shop, int State, int List, int Cursor, int Talk) FindShop(byte[] code, int textRva)
    {
        var found = new List<(int, int, int, int)>();
        foreach (var h in MenuHook.Scan(code, SigShopList, 8))
        {
            for (var back = 0; back <= 0x200 && h - back > 0; back++)
            {
                var o = h - back;
                if ((o & 0xF) != 0 || code[o - 1] != 0xCC || !code.AsSpan(o, MenuHook.Displaced.Length).SequenceEqual(MenuHook.Displaced))
                    continue;
                var st = MenuHook.Scan(code.AsSpan(o, h - o).ToArray(), SigShopState, 2);
                if (st.Count == 1)
                {
                    var len = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(h + 3));
                    var ptr = new byte[] { 0x4C, 0x8B, 0x83 }.Concat(BitConverter.GetBytes(len - 8)).ToArray();
                    if (code.AsSpan(h, 0x40).IndexOf(ptr) >= 0)
                        found.Add((o, BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + st[0] + 3)), len - 8,
                            BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(h + 10))));
                }
                break;
            }
        }
        if (found.Count != 1)
            return (0, 0, 0, 0, 0);
        var (shop, state, list, cursor) = found[0];
        if (state is <= 0 or > 0x10000 || list is <= 0 or > 0x10000 || cursor is <= 0 or > 0x10000)
            return (0, 0, 0, 0, 0);
        // The talk box, through the HUD's call of the shop.
        var talk = 0;
        for (var c = 0; c + 32 < code.Length && talk == 0; c++)
        {
            if (code[c] != 0xE8 || c + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(c + 1)) != shop)
                continue;
            if (!code.AsSpan(c + 5, 4).SequenceEqual(new byte[] { 0x90, 0x84, 0xC0, 0x0F }))
                continue;
            for (var w = c + 15; w < c + 40; w++)
            {
                if (code[w] != 0xE8)
                    continue;
                var wrap = w + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(w + 1));
                if (wrap <= 0 || wrap + 0x200 > code.Length)
                    break;
                for (var e = wrap; e < wrap + 0x200; e++)
                {
                    if (code[e] == 0xE8 && code.AsSpan(e + 5, 5).SequenceEqual(new byte[] { 0x90, 0x48, 0x83, 0xC4, 0x38 }))
                    {
                        var t = e + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(e + 1));
                        if (t > 0 && t + 8 < code.Length && (t & 7) + MenuHook.Displaced.Length <= 8
                            && code.AsSpan(t, MenuHook.Displaced.Length).SequenceEqual(MenuHook.Displaced))
                            talk = textRva + t;
                        break;
                    }
                }
                break;
            }
        }
        return (textRva + shop, state, list, cursor, talk);
    }

    /// <summary>The cave at the start of the shop or talk box function: while UI Suite draws them (the budget at slot+7),
    /// the game's own function is called with text capture on (its texts are kept for UI Suite instead of drawn), and
    /// the frame is counted; otherwise it carries on. <paramref name="stackArgs"/>: qwords the function takes on the
    /// stack after the four in registers. <paramref name="stateOff"/>: for the shop, its state qword (2 = closed: not
    /// captured). <paramref name="spriteFrom"/>: the mode byte put in [ShopSprites] around the call (bit 0 skip, bit 1
    /// record: only then is the sprite buffer started and ended, so a capture that only skips leaves the last recording
    /// alone). <paramref name="copyTo"/>: a texts buffer (as "UiMenu.TownTexts.v1") its texts are copied to when it
    /// ends, so later captures in the frame can't take them.</summary>
    internal static byte[] BuildCaptureCave(long at, long slot, long fn, int stackArgs, int stateOff, int counter,
        int budget = ShopBudget, bool sprites = true, int rdxAt = 0, int spriteFrom = 0, long spr = 0, long copyTo = 0)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        var call = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        if (rdxAt != 0)
            a.B(0x49, 0x89, 0x93).I32(rdxAt);            // mov [r11+rdxAt], rdx      (the World menu's object)
        if (stateOff != 0)
            a.B(0x49, 0x89, 0x4B, 0x08);                 // mov [r11+8], rcx          (the shop's rcx: the HUD state)
        a.B(0x41, 0x80, 0xBB).I32(budget).B(0x00);       // cmp byte [r11+budget], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0x41, 0x80, 0x7B, CapFlag, 0x00);            // cmp byte [r11+2], 0       (another capture under way)
        a.Jcc(0x85, run);                                // jne run
        if (stateOff != 0)
        {
            a.B(0x48, 0x83, 0xB9).I32(stateOff).B(0x02); // cmp qword [rcx+state], 2   (closed)
            a.Jcc(0x84, run);                            // je run
        }
        a.B(0x41, 0xFE, 0x8B).I32(budget);               // dec byte [r11+budget]     (runs out by itself)
        a.B(0x41, 0xFF, 0x43, CapStart);                 // inc dword [r11+capstart]
        a.B(0x41, 0xC7, 0x43, CapCount).I32(0);          // mov dword [r11+count], 0
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x01);            // mov byte [r11+2], 1       (texts held back)
        if (sprites)
            a.B(0x41, 0xC6, 0x83).I32(ShopSprites).B(0x01);  // mov byte [r11+sprites], 1 (its panels and icons too)
        if (spriteFrom != 0)
        {
            var noRec = a.NewLabel();
            a.B(0x41, 0x0F, 0xB6, 0x83).I32(spriteFrom);     // movzx eax, byte [r11+spriteFrom]
            a.B(0x41, 0x88, 0x83).I32(ShopSprites);          // mov [r11+sprites], al      (skip and / or record)
            a.B(0xA8, 0x02);                                 // test al, 2                 (recorded?)
            a.Jcc(0x84, noRec);                              // je noRec
            a.B(0x49, 0xBA).I64(spr);                        // mov r10, sprite buffer
            a.B(0x41, 0xC7, 0x02).I32(0);                    // mov dword [r10], 0         (this capture's records)
            a.B(0x41, 0xFF, 0x42, 0x10);                     // inc dword [r10+0x10]       (capture start)
            a.Mark(noRec);
        }
        a.B(0x48, 0x83, 0xEC, 0x38);                     // sub rsp, 0x38
        for (var i = 0; i < stackArgs; i++)
        {
            a.B(0x48, 0x8B, 0x44, 0x24, (byte)(0x60 + i * 8));   // mov rax, [rsp+0x60+i*8]
            a.B(0x48, 0x89, 0x44, 0x24, (byte)(0x20 + i * 8));   // mov [rsp+0x20+i*8], rax
        }
        a.B(0xE8); a.Rel32(call);                        // call the game's function
        a.B(0x48, 0x83, 0xC4, 0x38);                     // add rsp, 0x38
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot              (rax: its result, kept)
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x00);            // mov byte [r11+2], 0
        if (spriteFrom != 0)
        {
            // Ended only if it was started (recorded); rax, the game's result, is left alone (its callers read it).
            var noEnd = a.NewLabel();
            a.B(0x41, 0xF6, 0x83).I32(ShopSprites).B(0x02); // test byte [r11+sprites], 2
            a.Jcc(0x84, noEnd);                              // je noEnd
            a.B(0x49, 0xBA).I64(spr);                        // mov r10, sprite buffer
            a.B(0x45, 0x8B, 0x4A, 0x10);                     // mov r9d, [r10+0x10]
            a.B(0x45, 0x89, 0x4A, 0x14);                     // mov [r10+0x14], r9d        (capture end)
            a.Mark(noEnd);
        }
        if (sprites || spriteFrom != 0)
            a.B(0x41, 0xC6, 0x83).I32(ShopSprites).B(0x00);  // mov byte [r11+sprites], 0
        a.B(0x45, 0x8B, 0x53, CapStart);                 // mov r10d, [r11+capstart]
        a.B(0x45, 0x89, 0x53, CapEnd);                   // mov [r11+capend], r10d
        if (copyTo != 0)
        {
            // rax (the game's result) is left alone; rsi / rdi are the caller's, so kept.
            a.B(0x56, 0x57);                             // push rsi; push rdi
            a.B(0x49, 0xB9).I64(copyTo);                 // mov r9, copy buffer
            a.B(0x45, 0x89, 0x11);                       // mov [r9], r10d             (copy start)
            a.B(0x41, 0x8B, 0x4B, CapCount);             // mov ecx, [r11+count]
            a.B(0x41, 0xB8).I32(TownTextMax);            // mov r8d, max
            a.B(0x44, 0x39, 0xC1);                       // cmp ecx, r8d
            a.B(0x41, 0x0F, 0x47, 0xC8);                 // cmova ecx, r8d
            a.B(0x41, 0x89, 0x49, 0x08);                 // mov [r9+8], ecx            (texts)
            a.B(0x6B, 0xC9, (byte)CapSize);              // imul ecx, ecx, size
            a.B(0x49, 0x8D, 0xB3).I32(CapBase);          // lea rsi, [r11+base]
            a.B(0x49, 0x8D, 0x79, TownTextBase);         // lea rdi, [r9+0x20]
            a.B(0xF3, 0xA4);                             // rep movsb
            a.B(0x45, 0x89, 0x51, 0x04);                 // mov [r9+4], r10d           (copy end)
            a.B(0x5F, 0x5E);                             // pop rdi; pop rsi
        }
        a.B(0x66, 0x41, 0xFF, 0x83).I32(counter);        // inc word [r11+counter]
        a.B(0xC3);                                       // ret
        a.Mark(run);
        a.Mark(call);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(fn + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    // ---- The help box and the NPC dialog (the game's text windows) ------------------------------------------------
    // The big box at the bottom (an item's or screen's description, "How many will you buy?", an NPC's words) is a text
    // window in the HUD state: a title and up to three lines (Rust Strings: cap, ptr, len), its state at +0x84 and fade
    // at +0x92 (0..0x80). Each frame the game lays it out (movabs r9, 0x8080808080808080; mov r8d, 2; call layout) and
    // draws the lines with one function. The description's window is the one at add rdx, disp32; cmp al, 0xFC; the
    // dialog's is the one the shop passes (lea rdx, [rbx+disp32] just before).
    private const string SigHelpWin = "48 81 C2 ?? ?? 00 00 3C FC";
    private static readonly byte[] LayoutCall = { 0x49, 0xB9, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x41, 0xB8, 0x02, 0x00, 0x00, 0x00, 0xE8 };

    /// <summary>After a layout call at <paramref name="m"/>, the next call (the draw): its target and return place.</summary>
    private static (int Target, int Ret) NextCall(byte[] code, int m)
    {
        // A call lands on a function's start (16-byte aligned, after int3 padding); an E8 inside another instruction
        // (mov rsi, [rbp-0x18] is 48 8B 75 E8) doesn't.
        for (var o = m + LayoutCall.Length + 4; o + 5 < code.Length && o < m + 0x90; o++)
        {
            if (code[o] != 0xE8)
                continue;
            var t = o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1));
            if (t > 0 && t < code.Length && (t & 0xF) == 0 && code[t - 1] == 0xCC)
                return (t, o + 5);
        }
        return (0, 0);
    }

    /// <summary>The text window draw function, the description window's offset and its draw call's return place, and the
    /// NPC dialog's (through the shop); zeros when this client differs.</summary>
    internal static (int Window, int HelpWin, int HelpRet, int DialogWin, int DialogRet) FindTextWindows(byte[] code, int textRva, int shop)
    {
        var hits = MenuHook.Scan(code, SigHelpWin, 2);
        if (hits.Count != 1)
            return (0, 0, 0, 0, 0);
        var h = hits[0];
        var helpWin = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(h + 3));
        var m = code.AsSpan(h, 0x80).IndexOf(LayoutCall);
        if (m < 0 || helpWin is <= 0 or > 0x10000)
            return (0, 0, 0, 0, 0);
        var (draw, helpRet) = NextCall(code, h + m);
        if (draw <= 0 || draw + 8 > code.Length || (draw & 7) + MenuHook.Displaced.Length > 8
            || !code.AsSpan(draw, MenuHook.Displaced.Length).SequenceEqual(MenuHook.Displaced))
            return (0, 0, 0, 0, 0);
        int dialogWin = 0, dialogRet = 0;
        if (shop > 0)
        {
            for (var o = shop; o + 0x100 < code.Length && o < shop + 0x4000 && dialogRet == 0; o++)
            {
                if (code[o] != 0x49 || !code.AsSpan(o, LayoutCall.Length).SequenceEqual(LayoutCall))
                    continue;
                var (t, r) = NextCall(code, o);
                if (t != draw)
                    continue;
                // lea rdx, [reg+disp32] shortly before: the dialog's window.
                for (var b = o - 7; b > o - 0x30; b--)
                    if (code[b] == 0x48 && code[b + 1] == 0x8D && code[b + 2] is >= 0x90 and <= 0x97 and not 0x94)
                    {
                        var off = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(b + 3));
                        if (off is > 0 and < 0x10000)
                        {
                            dialogWin = off;
                            dialogRet = textRva + r;
                        }
                        break;
                    }
            }
        }
        return (textRva + draw, helpWin, textRva + helpRet, dialogWin, dialogRet);
    }

    /// <summary>The message bar across the middle of the screen ("Can't use this skill in town.", "Return to Town."): a
    /// text window of its own in the HUD state, just after the description's (0xA0 later in this client), drawn by
    /// the same function after the same layout call. Its window offset and its draw call's return place, or zeros.</summary>
    internal static (int Win, int Ret) FindMessageBar(byte[] code, int textRva, int draw, int helpWin, int dialogWin)
    {
        if (draw <= 0 || helpWin <= 0)
            return (0, 0);
        (int Win, int Ret) best = (0, 0);
        for (var o = code.AsSpan().IndexOf(LayoutCall); o >= 0;)
        {
            var (t, r) = NextCall(code, o);
            if (t == draw)
                for (var b = o - 7; b > o - 0x40 && b > 0; b--)
                    if (code[b] is 0x48 or 0x4C && code[b + 1] == 0x8D && (code[b + 2] & 0xC0) == 0x80 && (code[b + 2] & 7) != 4)
                    {
                        var off = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(b + 3));
                        // The closest window after the description's (not the dialog's).
                        if (off > helpWin && off <= helpWin + 0x400 && off != dialogWin && (best.Win == 0 || off < best.Win))
                            best = (off, textRva + r);
                        break;
                    }
            var next = code.AsSpan(o + 1).IndexOf(LayoutCall);
            o = next < 0 ? -1 : o + 1 + next;
        }
        return best;
    }

    /// <summary>The cave at the start of the text window draw: while UI Suite draws its own box (the budget at
    /// slot+BoxBudget), the calls from the description's and the dialog's windows return at once (their lines aren't
    /// drawn; the game still lays them out, opens, pages and closes them); every other call carries on.</summary>
    internal static byte[] BuildBoxCave(long at, long slot, long draw, long helpRet, long dialogRet, long barRet = 0,
        long gateRet = 0, long gateRet2 = 0)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        var skip = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        if (gateRet != 0)
        {
            // The Chaos Gate's own description box: skipped while UI Suite draws the gate's screens (its own budget).
            var notGate = a.NewLabel();
            var gateSkip = a.NewLabel();
            a.B(0x48, 0x8B, 0x04, 0x24);                 // mov rax, [rsp]            (who called)
            var isGate = a.NewLabel();
            a.B(0x49, 0xBA).I64(gateRet);                // mov r10, gate return
            a.B(0x4C, 0x39, 0xD0);                       // cmp rax, r10
            if (gateRet2 != 0)
            {
                a.Jcc(0x84, isGate);                     // je isGate
                a.B(0x49, 0xBA).I64(gateRet2);           // mov r10, its question's return ("Warp to this server?")
                a.B(0x4C, 0x39, 0xD0);                   // cmp rax, r10
            }
            a.Jcc(0x85, notGate);                        // jne notGate
            a.Mark(isGate);
            a.B(0x48, 0x85, 0xD2);                       // test rdx, rdx             (lines laid out)
            a.Jcc(0x84, gateSkip);                       // je gateSkip
            a.B(0x41, 0xFE, 0x83).I32(GateBoxDrawn);     // inc byte [r11+drawn]      (skipped or not)
            a.Mark(gateSkip);
            a.B(0x41, 0x80, 0xBB).I32(GateBoxHide).B(0x00); // cmp byte [r11+hide], 0
            a.Jcc(0x84, run);                            // je run
            a.B(0x41, 0xFE, 0x8B).I32(GateBoxHide);      // dec byte [r11+hide]
            a.B(0xC3);                                   // ret
            a.Mark(notGate);
        }
        // Hungry Grunty's words and question, and Mistral's (each its own text window): skipped while UI Suite draws
        // that NPC (its own budget in the sharp buffer), counted as drawn when laid out; untouched otherwise. Its return
        // place and the sharp buffer are read from the slot (found after this hook is written; 0 until then).
        void Npc(int retAt, int sharpAt, int box)
        {
            var not = a.NewLabel();
            var noLines = a.NewLabel();
            a.B(0x48, 0x8B, 0x04, 0x24);                 // mov rax, [rsp]            (who called)
            a.B(0x4D, 0x8B, 0x93).I32(retAt);            // mov r10, [r11+its ret]
            a.B(0x4D, 0x85, 0xD2);                       // test r10, r10             (not known yet)
            a.Jcc(0x84, not);                            // je not
            a.B(0x4C, 0x39, 0xD0);                       // cmp rax, r10
            a.Jcc(0x85, not);                            // jne not
            a.B(0x4D, 0x8B, 0x93).I32(sharpAt);          // mov r10, [r11+sharp]
            a.B(0x48, 0x85, 0xD2);                       // test rdx, rdx             (lines laid out)
            a.Jcc(0x84, noLines);                        // je noLines
            a.B(0x41, 0xFE, 0x82).I32(box + 1);          // inc byte [r10+drawn]      (skipped or not)
            a.Mark(noLines);
            a.B(0x41, 0x80, 0xBA).I32(box).B(0x00);      // cmp byte [r10+budget], 0
            a.Jcc(0x84, run);                            // je run
            a.B(0x41, 0xFE, 0x8A).I32(box);              // dec byte [r10+budget]
            a.B(0xC3);                                   // ret
            a.Mark(not);
        }
        Npc(GruntyRetAt, GruntySharpAt, SharpGruntyBox);
        Npc(MistralRetAt, MistralSharpAt, SharpMistralBox);
        if (barRet != 0)
        {
            // The message bar: skipped while UI Suite draws its own (its own budget at slot+BarBudget).
            var notBar = a.NewLabel();
            var barSkip = a.NewLabel();
            a.B(0x48, 0x8B, 0x04, 0x24);                 // mov rax, [rsp]            (who called)
            a.B(0x49, 0xBA).I64(barRet);                 // mov r10, bar return
            a.B(0x4C, 0x39, 0xD0);                       // cmp rax, r10
            a.Jcc(0x85, notBar);                         // jne notBar
            a.B(0x41, 0x80, 0xBB).I32(BarBudget).B(0x00); // cmp byte [r11+bar budget], 0
            a.Jcc(0x84, run);                            // je run
            a.B(0x48, 0x85, 0xD2);                       // test rdx, rdx             (lines laid out)
            a.Jcc(0x84, barSkip);                        // je barSkip
            a.B(0x41, 0xFE, 0x83).I32(BarDrawn);         // inc byte [r11+bar drawn]
            a.Mark(barSkip);
            a.B(0x41, 0xFE, 0x8B).I32(BarBudget);        // dec byte [r11+bar budget]
            a.B(0xC3);                                   // ret
            a.Mark(notBar);
        }
        a.B(0x41, 0x80, 0xBB).I32(BoxBudget).B(0x00);    // cmp byte [r11+budget], 0
        a.Jcc(0x84, run);                                // je run
        var notHelp = a.NewLabel();
        a.B(0x48, 0x8B, 0x04, 0x24);                     // mov rax, [rsp]            (who called)
        a.B(0x49, 0xBA).I64(helpRet);                    // mov r10, help return
        a.B(0x4C, 0x39, 0xD0);                           // cmp rax, r10
        a.Jcc(0x85, notHelp);                            // jne notHelp
        a.B(0x48, 0x85, 0xD2);                           // test rdx, rdx             (lines laid out)
        a.Jcc(0x84, skip);                               // je skip
        a.B(0x41, 0xFE, 0x83).I32(HelpDrawn);            // inc byte [r11+helpDrawn]
        a.JmpTo(skip);
        a.Mark(notHelp);
        var other = a.NewLabel();
        a.B(0x49, 0xBA).I64(dialogRet);                  // mov r10, dialog return
        a.B(0x4C, 0x39, 0xD0);                           // cmp rax, r10
        a.Jcc(0x85, other);                              // jne other
        a.B(0x48, 0x85, 0xD2);                           // test rdx, rdx
        a.Jcc(0x84, skip);                               // je skip
        a.B(0x41, 0xFE, 0x83).I32(DialogDrawn);          // inc byte [r11+dialogDrawn]
        a.Mark(skip);
        a.B(0x41, 0xFE, 0x8B).I32(BoxBudget);            // dec byte [r11+budget]     (runs out by itself)
        a.B(0xC3);                                       // ret
        // Another caller: noted for Mod Tools while its tap is on, then run as always.
        a.Mark(other);
        a.B(0x41, 0x80, 0xBB).I32(OtherOn).B(0x00);      // cmp byte [r11+other on], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0x48, 0x85, 0xD2);                           // test rdx, rdx             (lines laid out)
        a.Jcc(0x84, run);                                // je run
        a.B(0x49, 0x89, 0x83).I32(OtherRet);             // mov [r11+other ret], rax
        a.B(0x41, 0xFF, 0x83).I32(OtherCount);           // inc dword [r11+other count]
        a.Mark(run);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(draw + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    /// <summary>Where the call of the text window draw in the Chaos Gate's function returns to (rva), or 0: the first
    /// direct call of <paramref name="window"/> in <paramref name="fn"/> (the function's code from <paramref name="gate"/>).
    /// It draws the gate's description box ("Warp to this server?").</summary>
    internal static int FindGateBoxRet(byte[] fn, int gate, int window)
    {
        if (gate <= 0 || window <= 0)
            return 0;
        for (var o = 0; o + 5 <= fn.Length; o++)
            if (fn[o] == 0xE8 && gate + o + 5 + BinaryPrimitives.ReadInt32LittleEndian(fn.AsSpan(o + 1)) == window)
                return gate + o + 5;
        return 0;
    }

    // The text the gate's question is built from (its state code copies it, 16 bytes at a time, from just before it).
    private static readonly byte[] GateWarpText = " Warp to this server?"u8.ToArray();
    /// <summary>The gate's "Warp to this server?" box: where the window draw after the code that builds the question
    /// returns to (rva), or 0. In the gate's code from <paramref name="fnRva"/> (<paramref name="fn"/>): the code loads
    /// the question's first 16 bytes (movups xmm, [rip+...], checked with <paramref name="read"/>); the next direct call
    /// of <paramref name="window"/> within 0x400 bytes draws the box.</summary>
    internal static int FindGateWarpRet(byte[] fn, int fnRva, Func<int, int, byte[]?> read, int window)
    {
        if (fnRva <= 0 || window <= 0)
            return 0;
        var found = 0;
        for (var o = 0; o + 7 <= fn.Length; o++)
        {
            if (fn[o] != 0x0F || fn[o + 1] != 0x10 || (fn[o + 2] & 0xC7) != 5)
                continue;
            var target = fnRva + o + 7 + BinaryPrimitives.ReadInt32LittleEndian(fn.AsSpan(o + 3));
            if (target <= 0 || read(target, GateWarpText.Length) is not { } t || !t.AsSpan().SequenceEqual(GateWarpText))
                continue;
            for (var c = o + 7; c + 5 <= fn.Length && c < o + 0x400; c++)
                if (fn[c] == 0xE8 && fnRva + c + 5 + BinaryPrimitives.ReadInt32LittleEndian(fn.AsSpan(c + 1)) == window)
                {
                    if (found != 0 && found != fnRva + c + 5)
                        return 0;   // more than one: not the client this was made for
                    found = fnRva + c + 5;
                    break;
                }
        }
        return found;
    }

    public string BoxStatus { get; private set; } = "";
    public bool BoxHooked { get; private set; }
    public bool BarHooked { get; private set; }

    /// <summary>UI Suite draws the message bar itself this frame: the game's draws of it are skipped a few more times.</summary>
    public void HideBarFor(int calls) => Volatile.Write(ref _slot[BarBudget], (byte)Math.Clamp(calls, 0, 255));

    public byte BarDrawnCount => Volatile.Read(ref _slot[BarDrawn]);

    private void HookBox(ScreenSites s)
    {
        BoxHooked = false;
        if (_ctx == null || s.Window == 0 || s.HelpRet == 0)
        {
            BoxStatus = "the game's help box was not found in this client; it stays the game's";
            return;
        }
        var at = _mem.ImageBase + s.Window;
        var head = new byte[MenuHook.Displaced.Length];
        if (((long)at & 7) > 8 - MenuHook.Displaced.Length || _mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
        {
            BoxStatus = "the game's text window draw can't be hooked here; the help box stays the game's";
            return;
        }
        var slot = (long)_slot;
        long img = _mem.ImageBase;
        var dialogRet = s.DialogRet != 0 ? img + s.DialogRet : img + s.HelpRet;
        var barRet = s.BarRet != 0 && s.BarWin != 0 ? img + s.BarRet : 0;
        // The Chaos Gate's call of the window draw (its description box), from its function's code.
        long gateRet = 0, gateRet2 = 0;
        if (s.Gate != 0)
        {
            var fn = new byte[0x4000];
            if (_mem.ReadBytes((nint)(img + s.Gate), fn) == fn.Length && FindGateBoxRet(fn, s.Gate, s.Window) is var r and > 0)
                gateRet = img + r;
            // Its question, built and drawn by its state code after its draw function.
            var more = new byte[0x10000];
            if (gateRet != 0 && _mem.ReadBytes((nint)(img + s.Gate), more) == more.Length
                && FindGateWarpRet(more, s.Gate, (rva, n) => { var b = new byte[n]; return _mem.ReadBytes((nint)(img + rva), b) == n ? b : null; }, s.Window) is var w and > 0)
                gateRet2 = img + w;
        }
        GateBoxHooked = false;
        var cave = _ctx.Memory.WriteCodeCave("menubox6", 512, c => BuildBoxCave(c, slot, (long)at, img + s.HelpRet, dialogRet, barRet, gateRet, gateRet2));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        if (p == null)
        {
            BoxStatus = "ChaosGate refused the help box hook; it stays the game's";
            return;
        }
        _patches.Add(p);
        BoxHooked = true;
        BarHooked = barRet != 0;
        GateBoxHooked = gateRet != 0;
        GateWarpHooked = gateRet2 != 0;
        BoxStatus = $"ready (description window +0x{s.HelpWin:X}, dialog window +0x{s.DialogWin:X}"
            + (BarHooked ? $", message bar +0x{s.BarWin:X})" : "; the message bar was not found and stays the game's)");
    }

    /// <summary>Mod Tools' tap (dormant): note the text window draw's other callers while on.</summary>
    public void NoteOtherBoxCalls(bool on)
    {
        if (_slot != null)
            Volatile.Write(ref _slot[OtherOn], (byte)(on ? 1 : 0));
    }

    /// <summary>The last other caller of the text window draw (its return place, rva) and how many such calls, while the
    /// tap was on.</summary>
    public (long Rva, uint Count) OtherBoxCall => _slot == null ? (0, 0)
        : (Volatile.Read(ref *(long*)(_slot + OtherRet)) is var r and not 0 ? r - (long)_mem.ImageBase : 0, Volatile.Read(ref *(uint*)(_slot + OtherCount)));

    /// <summary>UI Suite draws its own help box this frame: the game's text window draws for it are skipped a few more
    /// times.</summary>
    public void HideBoxFor(int calls) => Volatile.Write(ref _slot[BoxBudget], (byte)Math.Clamp(calls, 0, 255));

    /// <summary>One of the game's text windows: its title, lines and fade (0..1); false when it isn't showing.</summary>
    /// <summary>How many times the game drew the description's or the dialog's window (with lines) so far.</summary>
    public byte Drawn(bool dialog) => Volatile.Read(ref _slot[dialog ? DialogDrawn : HelpDrawn]);

    public bool ReadTextWindow(bool dialog, out string title, List<string> lines, out float fade) =>
        ReadWindowAt(Found is { } f ? (dialog ? f.DialogWin : f.HelpWin) : 0, out title, lines, out fade);

    /// <summary>The raw bytes of a text window (for Mod Tools' trace: what changes between an NPC's pages).</summary>
    public bool ReadTextWindowRaw(bool dialog, byte[] into)
    {
        var off = Found is { } f ? (dialog ? f.DialogWin : f.HelpWin) : 0;
        var h = State;
        return h != 0 && off != 0 && _mem.ReadBytes(h + off, into) == into.Length;
    }

    /// <summary>The message bar's text window.</summary>
    public bool ReadMessageBar(out string title, List<string> lines, out float fade) =>
        ReadWindowAt(Found?.BarWin ?? 0, out title, lines, out fade);

    private bool ReadWindowAt(int off, out string title, List<string> lines, out float fade)
    {
        title = "";
        lines.Clear();
        fade = 0;
        var h = State;
        if (h == 0 || off == 0)
            return false;
        return ReadWindowAtAddress(h + off, out title, lines, out fade);
    }

    /// <summary>The game's colour marks in its texts (#Y yellow ... #W back to normal) are never shown as text.</summary>
    private static readonly System.Text.RegularExpressions.Regex ColourCodes = new("#[YRGBCPOW]",
        System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    internal static string StripColourCodes(string text) => text.IndexOf('#') < 0 ? text : ColourCodes.Replace(text, "");

    private bool ReadWindowAtAddress(nint at, out string title, List<string> lines, out float fade)
    {
        title = "";
        lines.Clear();
        fade = 0;
        var w = new byte[0xA0];
        if (_mem.ReadBytes(at, w) != w.Length)
            return false;
        fade = Math.Clamp(BinaryPrimitives.ReadUInt16LittleEndian(w.AsSpan(0x92)) / 128f, 0f, 1f);
        if (fade <= 0)
            return false;
        string? Str(int at)
        {
            var cap = BinaryPrimitives.ReadInt64LittleEndian(w.AsSpan(at));
            var ptr = BinaryPrimitives.ReadInt64LittleEndian(w.AsSpan(at + 8));
            var len = BinaryPrimitives.ReadInt64LittleEndian(w.AsSpan(at + 16));
            if (cap is <= 0 or > 0x10000 || len is <= 0 or > 1024 || len > cap || ptr == 0)
                return null;
            var b = new byte[len];
            if (_mem.ReadBytes((nint)ptr, b) != b.Length)
                return null;
            // Not UTF-8: a Shift-JIS mark in it (an extra item's Δ in its title).
            var text = System.Text.Encoding.UTF8.GetString(b);
            return StripColourCodes(text.Contains('\uFFFD') ? ShiftJisMarks.Decode(b) : text);
        }
        title = Str(0) ?? "";
        for (var i = 0; i < 3; i++)
            if (Str(0x18 + i * 0x18) is { } line)
                lines.Add(line);
        return title.Length > 0 || lines.Count > 0;
    }

    // ---- The shop's command list -----------------------------------------------------------------------------------
    // Talk / Buy / Sell, Deposit / Withdraw, OK / Cancel... are one small list in the shop's draw: its panel (a top, middle
    // and bottom piece: lea rcx, [rbp+d]; lea r9, [rbp+d]; mov edx, 1; xor r8d, r8d; call panel, then two more calls of
    // the panel function), the cursor bar (the next call) and its texts (a loop calling the game's text helper).

    private const string SigChoicePanel = "48 8D 8D ?? ?? 00 00 4C 8D 8D ?? ?? 00 00 BA 01 00 00 00 45 31 C0 E8";

    private static bool IsStart(byte[] code, int t) => t > 0 && t < code.Length && (t & 0xF) == 0 && code[t - 1] == 0xCC;

    private static bool Match(byte[] code, int o, string sig)
    {
        var parts = sig.Split(' ');
        if (o < 0 || o + parts.Length > code.Length)
            return false;
        for (var i = 0; i < parts.Length; i++)
            if (parts[i] != "??" && code[o + i] != Convert.ToByte(parts[i], 16))
                return false;
        return true;
    }

    /// <summary>The next call (E8 to a function start) at or after <paramref name="from"/>, within <paramref name="range"/>.</summary>
    private static (int Site, int Target) NextFnCall(byte[] code, int from, int range)
    {
        for (var o = from; o + 5 < code.Length && o < from + range; o++)
        {
            if (code[o] != 0xE8)
                continue;
            var t = o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1));
            if (IsStart(code, t))
                return (o, t);
        }
        return (0, 0);
    }

    internal readonly record struct ChoiceFind(int Panel, int R1, int R2, int R3, int BarSite, int Bar, int Helper, int HelperRet, int Frame, int LoopRet);

    /// <summary>The shop's command list sites (RVAs, the helper's frame in bytes); zeros when this client differs.</summary>
    internal static ChoiceFind FindChoices(byte[] code, int textRva, int shop, int textFn)
    {
        if (shop <= 0 || textFn <= 0)
            return default;
        var len = SigChoicePanel.Split(' ').Length;
        for (var o = shop; o < shop + 0x3000 && o + len + 4 < code.Length; o++)
        {
            if (!Match(code, o, SigChoicePanel))
                continue;
            var c1 = o + len - 1;
            var panel = c1 + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(c1 + 1));
            if (!IsStart(code, panel) || (panel & 7) + MenuHook.Displaced.Length > 8
                || !code.AsSpan(panel, MenuHook.Displaced.Length).SequenceEqual(MenuHook.Displaced))
                continue;
            var (c2, t2) = NextFnCall(code, c1 + 5, 0x80);
            if (t2 != panel)
                continue;
            var (c3, t3) = NextFnCall(code, c2 + 5, 0x80);
            if (t3 != panel)
                continue;
            var (bar, barFn) = NextFnCall(code, c3 + 5, 0x100);
            if (bar == 0 || barFn == panel || ((bar + 1) & 7) > 4)
                return default;
            // The bar's row: mov rax, [rbx+ChoiceCursor] between the bottom piece and the bar.
            var cur = code.AsSpan(c3 + 5, bar - c3 - 5).IndexOf(new byte[] { 0x48, 0x8B, 0x83 });
            if (cur < 0 || BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(c3 + 5 + cur + 3)) != ChoiceCursor)
                return default;
            var (loop, helper) = NextFnCall(code, bar + 5, 0x100);
            if (loop == 0 || helper == barFn)
                return default;
            // The helper: pushes, then sub rsp, imm; its call of the text function.
            int h = helper, pushes = 0;
            while (h < helper + 16)
            {
                if (code[h] is >= 0x50 and <= 0x57) { pushes++; h++; }
                else if (code[h] == 0x41 && code[h + 1] is >= 0x50 and <= 0x57) { pushes++; h += 2; }
                else break;
            }
            int alloc;
            if (code[h] == 0x48 && code[h + 1] == 0x81 && code[h + 2] == 0xEC)
                alloc = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(h + 3));
            else if (code[h] == 0x48 && code[h + 1] == 0x83 && code[h + 2] == 0xEC)
                alloc = code[h + 3];
            else
                return default;
            var helperRet = 0;
            for (var q = h; q + 5 < code.Length && q < helper + 0x200 && helperRet == 0; q++)
                if (code[q] == 0xE8 && q + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(q + 1)) == textFn)
                    helperRet = q + 5;
            if (helperRet == 0)
                return default;
            return new ChoiceFind(textRva + panel, textRva + c1 + 5, textRva + c2 + 5, textRva + c3 + 5, textRva + bar, textRva + barFn,
                textRva + helper, textRva + helperRet, 8 + pushes * 8 + alloc, textRva + loop + 5);
        }
        return default;
    }

    internal readonly record struct ConfirmFind(int R1, int R2, int R3, int BarSite, int LoopRet);

    private static int CallTo(byte[] code, int target, int from, int range)
    {
        for (var q = from; q + 5 < code.Length && q < from + range; q++)
            if (code[q] == 0xE8 && q + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(q + 1)) == target)
                return q;
        return 0;
    }

    /// <summary>The game's two-entry list (OK / Cancel, Yes / No: "Return to Town.", warps...): drawn like the shop's
    /// command list (the same panel, cursor bar and text helper), its texts from a loop over exactly two entries
    /// (cmp r13, 2). Its three panel returns, its bar call and its loop's helper return; zeros when not found.</summary>
    internal static ConfirmFind FindConfirmList(byte[] code, int textRva, int panel, int bar, int helper)
    {
        if (panel <= 0 || bar <= 0 || helper <= 0)
            return default;
        ReadOnlySpan<byte> first = new byte[] { 0xBA, 0x01, 0x00, 0x00, 0x00, 0x45, 0x31, 0xC0, 0xE8 };
        ReadOnlySpan<byte> two = new byte[] { 0x49, 0x83, 0xFD, 0x02 };
        var found = default(ConfirmFind);
        var hits = 0;
        for (var o = code.AsSpan().IndexOf(first); o >= 0;)
        {
            var c1 = o + first.Length - 1;
            if (c1 + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(c1 + 1)) == panel)
            {
                var c2 = CallTo(code, panel, c1 + 5, 0x80);
                var c3 = c2 == 0 ? 0 : CallTo(code, panel, c2 + 5, 0x80);
                var b = c3 == 0 ? 0 : CallTo(code, bar, c3 + 5, 0x180);
                var h = b == 0 ? 0 : CallTo(code, helper, b + 5, 0x200);
                if (h != 0 && ((b + 1) & 7) <= 4 && code.AsSpan(b, h - b + 0x20).IndexOf(two) >= 0)
                {
                    hits++;
                    found = new ConfirmFind(textRva + c1 + 5, textRva + c2 + 5, textRva + c3 + 5, textRva + b, textRva + h + 5);
                }
            }
            var next = code.AsSpan(o + 1).IndexOf(first);
            o = next < 0 ? -1 : o + 1 + next;
        }
        return hits == 1 ? found : default;
    }

    /// <summary>The cave at the start of the panel function: while UI Suite draws the command list, its three pieces
    /// aren't drawn (the first starts the frame's texts and takes a frame from the budget); other panels carry on.</summary>
    internal static byte[] BuildPanelCave(long at, long slot, long fn, long r1, long r2, long r3) =>
        BuildPanelCave(at, slot, fn, new[] { r1 }, new[] { r2, r3 });

    /// <summary>The same for several lists: the first pieces (<paramref name="firsts"/>) start the frame's texts, the
    /// others (<paramref name="others"/>) are only skipped.</summary>
    internal static byte[] BuildPanelCave(long at, long slot, long fn, long[] firsts, long[] others)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        var skip = a.NewLabel();
        var start = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0x80, 0xBB).I32(ChoiceBudget).B(0x00); // cmp byte [r11+budget], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0x48, 0x8B, 0x04, 0x24);                     // mov rax, [rsp]
        foreach (var r in firsts.Where(r => r != 0))
        {
            a.B(0x49, 0xBA).I64(r);                      // mov r10, first piece return
            a.B(0x4C, 0x39, 0xD0);                       // cmp rax, r10
            a.Jcc(0x84, start);                          // je start
        }
        foreach (var r in others.Where(r => r != 0))
        {
            a.B(0x49, 0xBA).I64(r);                      // mov r10, another piece's return
            a.B(0x4C, 0x39, 0xD0);                       // cmp rax, r10
            a.Jcc(0x84, skip);                           // je skip
        }
        a.JmpTo(run);
        a.Mark(start);
        a.B(0x41, 0xC7, 0x83).I32(ChoiceCount).I32(0);   // mov dword [r11+choices], 0
        a.B(0x41, 0xC6, 0x83).I32(ConfCursor).B(0x00);   // mov byte [r11+conf cursor], 0
        a.B(0x41, 0xFF, 0x83).I32(ChoiceSeq);            // inc dword [r11+seq]
        a.B(0x41, 0xFE, 0x8B).I32(ChoiceBudget);         // dec byte [r11+budget]     (runs out by itself)
        a.Mark(skip);
        a.B(0xC3);                                       // ret
        a.Mark(run);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(fn + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    /// <summary>The cave the two-entry list's cursor bar call goes to: skipped while UI Suite draws the list, keeping
    /// the cursor the game passes it (its sixth argument, [rsp+0x30] here) for UI Suite.</summary>
    internal static byte[] BuildConfirmBarCave(long at, long slot, long bar)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0x80, 0xBB).I32(ChoiceBudget).B(0x00); // cmp byte [r11+budget], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0x8B, 0x44, 0x24, 0x30);                     // mov eax, [rsp+0x30]       (the cursor)
        a.B(0xFF, 0xC0);                                 // inc eax
        a.B(0x41, 0x88, 0x83).I32(ConfCursor);           // mov [r11+conf cursor], al
        a.B(0xC3);                                       // ret
        a.Mark(run);
        a.Jmp(bar);
        return a.ToArray();
    }

    /// <summary>The cave the command list's cursor bar call goes to: skipped while UI Suite draws the list.</summary>
    internal static byte[] BuildBarCave(long at, long slot, long bar)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0x80, 0xBB).I32(ChoiceBudget).B(0x00); // cmp byte [r11+budget], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0xC3);                                       // ret
        a.Mark(run);
        a.Jmp(bar);
        return a.ToArray();
    }

    public bool ChoicesHooked { get; private set; }
    public bool ConfirmHooked { get; private set; }
    public string ChoiceStatus { get; private set; } = "";

    private void HookChoices(ScreenSites s)
    {
        ChoicesHooked = false;
        if (_ctx == null || s.Panel == 0 || s.BarSite == 0 || s.HelperRet == 0)
        {
            ChoiceStatus = "the shop's command list was not found in this client; it stays the game's";
            return;
        }
        if (TextStatus != "ready")
        {
            ChoiceStatus = "needs the text hook; the shop's command list stays the game's";
            return;
        }
        long img = _mem.ImageBase;
        var slot = (long)_slot;
        var at = _mem.ImageBase + s.Panel;
        var head = new byte[MenuHook.Displaced.Length];
        var site = _mem.ImageBase + s.BarSite;
        var rel = new byte[4];
        // The panel function's start is only needed stock when its calls can't be hooked (see HookCalls).
        var headOk = _mem.ReadBytes(at, head) == head.Length && head.AsSpan().SequenceEqual(MenuHook.Displaced);
        if (_mem.ReadBytes(site + 1, rel) != 4 || site + 5 + BinaryPrimitives.ReadInt32LittleEndian(rel) != img + s.Bar)
        {
            ChoiceStatus = "the shop's command list can't be hooked here; it stays the game's";
            return;
        }
        var barCave = _ctx.Memory.WriteCodeCave("menubar1", 48, c => BuildBarCave(c, slot, img + s.Bar));
        // The two-entry list (OK / Cancel) when found and its bar call is the bar function's.
        nint confSite = s.ConfBarSite != 0 ? (nint)(img + s.ConfBarSite) : 0;
        var confRel = new byte[4];
        if (confSite != 0 && (_mem.ReadBytes(confSite + 1, confRel) != 4 || confSite + 5 + BinaryPrimitives.ReadInt32LittleEndian(confRel) != img + s.Bar))
            confSite = 0;
        long Ret(int r) => confSite != 0 && r != 0 ? img + r : 0;
        byte[] Panel(nint c) => BuildPanelCave(c, slot, (long)at,
            new[] { img + s.PanelRet1, Ret(s.ConfR1) }, new[] { img + s.PanelRet2, img + s.PanelRet3, Ret(s.ConfR2), Ret(s.ConfR3) });
        if (barCave == 0)
        {
            ChoiceStatus = "ChaosGate gave no room for the command list's hooks; it stays the game's";
            return;
        }
        var newRel = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(newRel, (int)((long)barCave - ((long)site + 5)));
        var pb = _ctx.Memory.PatchCode(site + 1, rel, newRel);
        if (pb == null)
        {
            ChoiceStatus = "ChaosGate refused the command list's cursor hook; it stays the game's";
            return;
        }
        // The panel function draws nearly every panel of the game (about 220 calls); the cave acts only for the command
        // lists' pieces, so only their calls (the call before each return address) go to it.
        var pieceCalls = new[] { img + s.PanelRet1, img + s.PanelRet2, img + s.PanelRet3, Ret(s.ConfR1), Ret(s.ConfR2), Ret(s.ConfR3) }
            .Where(r => r > img + 5).Select(r => (nint)(r - 5)).Distinct().ToList();
        CodePatch? pp = null;
        var viaCalls = HookCalls("menupanel2", 256, at, pieceCalls, Panel);
        if (!viaCalls && headOk && _ctx.Memory.WriteCodeCave("menupanel2", 256, Panel) is var panelCave and not 0)
            pp = _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, panelCave));
        if (!viaCalls && pp == null)
        {
            pb.Dispose();
            ChoiceStatus = "ChaosGate refused the command list's panel hook; it stays the game's";
            return;
        }
        _patches.Add(pb);
        if (pp != null)
            _patches.Add(pp);
        ChoicesHooked = true;
        ChoiceStatus = $"ready (panel +0x{s.Panel:X}, cursor +0x{s.Bar:X}, texts from +0x{s.LoopRet:X})";
        ConfirmHooked = false;
        if (confSite != 0)
        {
            var confCave = _ctx.Memory.WriteCodeCave("menuconfbar1", 64, c => BuildConfirmBarCave(c, slot, img + s.Bar));
            var newConf = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(newConf, (int)((long)confCave - (confSite + 5)));
            if (confCave != 0 && _ctx.Memory.PatchCode(confSite + 1, confRel, newConf) is { } pc)
            {
                _patches.Add(pc);
                ConfirmHooked = true;
                ChoiceStatus += $"; OK / Cancel lists too (cursor +0x{s.ConfBarSite:X}, texts from +0x{s.ConfLoopRet:X})";
            }
        }
        if (!ConfirmHooked)
            ChoiceStatus += "; the OK / Cancel lists were not found and stay the game's";
    }

    /// <summary>UI Suite draws the shop's command list this frame (a few frames' grace).</summary>
    public void DrawChoicesFor(int frames) => Volatile.Write(ref _slot[ChoiceBudget], (byte)Math.Clamp(frames, 0, 255));

    /// <summary>Frames the command list was laid out so far.</summary>
    public uint ChoiceFrames => Volatile.Read(ref *(uint*)(_slot + ChoiceSeq));

    /// <summary>The command list's texts (last frame's) and the game's cursor on it.</summary>
    public bool ReadChoices(List<Text> into, out int cursor)
    {
        into.Clear();
        cursor = -1;
        var n = (int)Math.Min(Volatile.Read(ref *(uint*)(_slot + ChoiceCount)), (uint)ChoiceMax);
        for (var i = 0; i < n; i++)
        {
            var e = _slot + ChoiceBase + i * CapSize;
            var len = (int)Math.Min(*(uint*)(e + 0x14), (uint)CapText);
            into.Add(new Text(*(float*)e, *(float*)(e + 4), *(float*)(e + 8), *(uint*)(e + 0xC), *(ushort*)(e + 0x10),
                System.Text.Encoding.UTF8.GetString(e + 0x18, len)));
        }
        cursor = ChoiceCursorNow;
        return into.Count > 0;
    }

    /// <summary>The list up is a two-entry confirm (OK / Cancel, Yes / No), not a command list: its own cursor is kept.</summary>
    public bool ConfirmListUp => Volatile.Read(ref _slot[ConfCursor]) > 0;

    /// <summary>The game's cursor on the command list now (-1 when unreadable).</summary>
    public int ChoiceCursorNow
    {
        get
        {
            // The two-entry list's cursor, kept by its bar cave; else the shop's, in the HUD state.
            if (Volatile.Read(ref _slot[ConfCursor]) is var cc and > 0)
                return cc - 1;
            var h = State;
            Span<byte> c = stackalloc byte[8];
            return h != 0 && _mem.ReadBytes(h + ChoiceCursor, c) == 8 ? (int)Math.Clamp(BinaryPrimitives.ReadInt64LittleEndian(c), -1, 64) : -1;
        }
    }

    /// <summary>The command list's cursor in the HUD state (the bar's row: mov rax, [rbx+0x300] before the bar call).</summary>
    internal const int ChoiceCursor = 0x300;

    public string ShopStatus { get; private set; } = "";
    public bool ShopHooked { get; private set; }
    /// <summary>The game's sprite push is hooked: a captured window's panels, bars and icons can be skipped.</summary>
    public bool PanelsHidden { get; private set; }
    public bool TalkHooked { get; private set; }

    // ---- Hooks at the calls, not at the function ------------------------------------------------------------------
    // Other mods (Gear Specific Shortcuts, Word List Notes, Trade Tabs, Chaos KBM) find some of the same game functions
    // by their first bytes and patch the start themselves, checking it is still the game's. A jump over the start from
    // UI Suite would shut them out. So these hooks change the calls to the function instead (each call's rel32 goes to
    // the cave) and the cave goes on at the function's own start: the start stays the game's, and whatever another mod
    // puts there runs after UI Suite's cave. Used where the game calls the function only directly (no pointer to it).

    /// <summary>The game's direct calls (E8 rel32) to <paramref name="fn"/> in its code section.</summary>
    private List<nint> CallsTo(nint fn)
    {
        var list = new List<nint>();
        if (_text == null)
        {
            var img = _mem.ImageBase;
            var hdr = new byte[0x1000];
            if (_mem.ReadBytes(img, hdr) != hdr.Length)
                return list;
            var nt = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x3C));
            if (nt is <= 0 or > 0xE00)
                return list;
            int n = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(nt + 6)), opt = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(nt + 20));
            for (var i = 0; i < n && nt + 24 + opt + 40 * i + 40 <= hdr.Length; i++)
            {
                var sh = hdr.AsSpan(nt + 24 + opt + 40 * i);
                int vsize = BinaryPrimitives.ReadInt32LittleEndian(sh[8..]), va = BinaryPrimitives.ReadInt32LittleEndian(sh[12..]);
                if (!sh[..5].SequenceEqual(".text"u8) || vsize is <= 0 or > 0x8000000)
                    continue;
                var buf = new byte[vsize];
                if (_mem.ReadBytes(img + va, buf) == buf.Length)
                    (_text, _textAt) = (buf, img + va);
                break;
            }
            if (_text == null)
                return list;
        }
        var code = _text;
        for (var o = 0; o + 5 <= code.Length; o++)
            if (code[o] == 0xE8 && _textAt + o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1)) == fn)
                list.Add(_textAt + o);
        return list;
    }

    private byte[]? _text;
    private nint _textAt;

    /// <summary>A cave built for the function's start (it ends with the start's push rbp; push r15; push r14 and a jump
    /// past them) made to end with a jump to the start itself, for a cave reached from the calls.</summary>
    private static byte[] ViaCalls(byte[] cave, long caveAt, long fn)
    {
        var d = MenuHook.Displaced.Length;
        var tail = cave.Length - d - 5;
        if (tail < 0 || !cave.AsSpan(tail, d).SequenceEqual(MenuHook.Displaced) || cave[tail + d] != 0xE9
            || caveAt + tail + d + 5 + BinaryPrimitives.ReadInt32LittleEndian(cave.AsSpan(tail + d + 1)) != fn + d)
            throw new InvalidOperationException("cave doesn't end on the function's start");
        var j = MenuHook.Jump((nint)(caveAt + tail), (nint)fn);
        j.CopyTo(cave, tail);
        cave.AsSpan(tail + 5).Fill(0xCC);
        return cave;
    }

    /// <summary>Points each call in <paramref name="calls"/> (E8 rel32 to <paramref name="fn"/>) at a new cave: all or
    /// none. False (nothing changed) when there are none, the cave can't be made or ChaosGate refuses one.
    /// ChaosGate writes code only inside one aligned 8-byte block (so the game never runs half a write): only the bytes
    /// of the rel32 that change are written, and a call whose changed bytes would cross a block goes to a 5-byte
    /// stub in the game's int3 padding between functions (never run, checked still int3) close enough to the function
    /// that only bytes in one block change; the stub jumps on to the cave.</summary>
    private bool HookCalls(string name, int size, nint fn, IReadOnlyList<nint> calls, Func<nint, byte[]> build)
    {
        if (_ctx == null || calls.Count == 0)
            return false;
        var cave = _ctx.Memory.WriteCodeCave(name + "c", size, c => ViaCalls(build(c), c, fn));
        if (cave == 0)
            return false;
        var done = new List<CodePatch>();
        var stubs = 0;
        bool Fail()
        {
            foreach (var q in done)
                q.Dispose();
            _ctx.Log.Info($"{name}: its calls can't all be hooked; the function's start is hooked instead");
            return false;
        }
        foreach (var site in calls)
        {
            var rel = new byte[4];
            if (_mem.ReadBytes(site + 1, rel) != 4 || site + 5 + BinaryPrimitives.ReadInt32LittleEndian(rel) != fn)
                return Fail();
            var to = (nint)cave;
            CodePatch? stubPatch = null;
            if (!OneBlock(site, rel, to, out _, out _, out _))
            {
                var stub = FindStub(site, rel, fn);
                if (stub == 0 || _ctx.Memory.PatchCode(stub, new byte[] { 0xCC, 0xCC, 0xCC, 0xCC, 0xCC }, MenuHook.Jump(stub, cave)) is not { } sp)
                    return Fail();
                stubPatch = sp;
                stubs++;
                to = stub;
            }
            OneBlock(site, rel, to, out var from, out var count, out var nrel);
            var p = _ctx.Memory.PatchCode(site + 1 + from, rel[from..(from + count)], nrel[from..(from + count)]);
            if (p == null)
            {
                stubPatch?.Dispose();
                return Fail();
            }
            // The call first, then its stub: patches are taken out in this order, so a call never lands on an int3.
            done.Add(p);
            if (stubPatch != null)
                done.Add(stubPatch);
        }
        _patches.AddRange(done);
        _ctx.Log.Info($"{name}: hooked at its {calls.Count} calls ({stubs} through a stub); the function's start stays the game's");
        return true;
    }

    /// <summary>Whether re-aiming the call at <paramref name="site"/> to <paramref name="to"/> changes only rel32 bytes
    /// inside one aligned 8-byte block; <paramref name="from"/> is the first changed byte.</summary>
    private static bool OneBlock(nint site, byte[] rel, nint to, out int from, out int count, out byte[] nrel)
    {
        nrel = new byte[4];
        count = 0;
        var d = (long)to - ((long)site + 5);
        from = 0;
        if (d is < int.MinValue or > int.MaxValue)
            return false;
        BinaryPrimitives.WriteInt32LittleEndian(nrel, (int)d);
        int first = -1, last = -1;
        for (var i = 0; i < 4; i++)
            if (rel[i] != nrel[i])
            {
                if (first < 0)
                    first = i;
                last = i;
            }
        if (first < 0)
            return false;
        from = first;
        count = last - first + 1;
        return ((long)site + 1 + first) >> 3 == ((long)site + 1 + last) >> 3;
    }

    /// <summary>Five int3 bytes of padding (after another int3, in one aligned block) that the call at
    /// <paramref name="site"/> can be re-aimed at within one block, nearest the function first; 0 when none.</summary>
    private nint FindStub(nint site, byte[] rel, nint fn)
    {
        if (_text == null)
            CallsTo(fn);
        if (_text is not { } code)
            return 0;
        var at = (int)(fn - _textAt);
        for (var dist = 16; dist < 0x1000000; dist++)
            foreach (var o in new[] { at - dist, at + dist })
            {
                if (o < 1 || o + 5 > code.Length || (o & 7) > 3 || code[o - 1] != 0xCC)
                    continue;
                if (code[o] != 0xCC || code[o + 1] != 0xCC || code[o + 2] != 0xCC || code[o + 3] != 0xCC || code[o + 4] != 0xCC)
                    continue;
                var stub = _textAt + o;
                var b = new byte[5];
                if (OneBlock(site, rel, stub, out _, out _, out _) && _mem.ReadBytes(stub, b) == 5 && b.All(x => x == 0xCC))
                    return stub;
            }
        return 0;
    }

    private bool HookCapture(string name, int rva, int stackArgs, int stateOff, int counter, int budget = ShopBudget, bool sprites = true,
        int rdxAt = 0, int spriteFrom = 0, long copyTo = 0, bool viaCalls = false)
    {
        var at = _mem.ImageBase + rva;
        var spr0 = (long)_sprites;
        int Size() => copyTo != 0 ? 320 : rdxAt != 0 || spriteFrom != 0 ? 256 : 160;
        if (viaCalls && HookCalls(name, Size(), at, CallsTo(at),
                c => BuildCaptureCave(c, (long)_slot, (long)at, stackArgs, stateOff, counter, budget, sprites, rdxAt, spriteFrom, spr0, copyTo)))
            return true;
        var head = new byte[MenuHook.Displaced.Length];
        if (((long)at & 7) > 8 - MenuHook.Displaced.Length || _mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
            return false;
        var slot = (long)_slot;
        var spr = (long)_sprites;
        var cave = _ctx!.Memory.WriteCodeCave(name, copyTo != 0 ? 320 : rdxAt != 0 || spriteFrom != 0 ? 256 : 160,
            c => BuildCaptureCave(c, slot, (long)at, stackArgs, stateOff, counter, budget, sprites, rdxAt, spriteFrom, spr, copyTo));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        if (p == null)
            return false;
        _patches.Add(p);
        return true;
    }

    private void HookShop(ScreenSites s)
    {
        ShopHooked = TalkHooked = false;
        if (_ctx == null || s.Shop == 0)
        {
            ShopStatus = "the game's shop was not found in this client; its own windows stay";
            return;
        }
        ShopHooked = HookCapture("menushop2", s.Shop, 0, s.ShopState, ShopCount);
        TalkHooked = s.Talk != 0 && HookCapture("menutalk2", s.Talk, 2, 0, TalkCount);
        var sprites = (ShopHooked || TalkHooked) && HookSprites(s);
        PanelsHidden = sprites;
        ShopStatus = (ShopHooked ? "shop ready" : "shop not hooked") + ", " + (TalkHooked ? "talk box ready" : "talk box not hooked")
            + (sprites ? ", panels hidden with it" : ", its panels stay the game's")
            + $" (state +0x{s.ShopState:X}, list +0x{s.ShopList:X}, cursor +0x{s.ShopCursor:X})";
    }

    /// <summary>The game's sprite push (every panel, bar, arrow and icon of its menus goes through it): the function
    /// the panel draw calls that starts push rbp; push r15; push r14 and reads its draw list's colour flag
    /// (mov r14d, [rcx+0x5C]; lea rax, [rcx+0x18]; cmp byte [rcx+0x62], 1). 0 when not found.</summary>
    private nint FindSprite(ScreenSites s)
    {
        if (s.Panel == 0)
            return 0;
        var body = new byte[0x800];
        nint at = _mem.ImageBase + s.Panel;
        if (_mem.ReadBytes(at, body) != body.Length)
            return 0;
        byte[] sig = { 0x44, 0x8B, 0x71, 0x5C, 0x48, 0x8D, 0x41, 0x18, 0x80, 0x79, 0x62, 0x01 };
        // Client 0.1.825a_1: mov r9d, [rcx+0x5C] ... lea rax, [rcx+0x18]; test byte [rcx+0x62], 1 (a few more reads between).
        byte[] sigB = { 0x48, 0x8D, 0x41, 0x18, 0xF6, 0x41, 0x62, 0x01 };
        var head = new byte[0x80];   // client 0.1.825a_1 has its marker at +0x4A
        for (var o = 0; o + 5 < body.Length; o++)
        {
            if (body[o] != 0xE8)
                continue;
            nint t = at + o + 5 + BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(o + 1));
            if ((t & 0xF) != 0 || _mem.ReadBytes(t, head) != head.Length || !head.AsSpan(0, MenuHook.Displaced.Length).SequenceEqual(MenuHook.Displaced))
                continue;
            if (head.AsSpan().IndexOf(sig) > 0 || head.AsSpan().IndexOf(sigB) > 0)
                return t;
        }
        return 0;
    }

    /// <summary>The cave at the start of the sprite push, by [ShopSprites] (set only around a captured window's call):
    /// bit 1 records the sprite in the sprite buffer (the draw list's state from +0x18, the image at r8, dl, r9b), then
    /// bit 0 returns without adding it, so the window's panels, bars, gems and icons aren't drawn (UI Suite draws its
    /// own). The shop and talk box set 1; the Chaos Gate sets what UI Suite (or Mod Tools) asks.</summary>
    internal static byte[] BuildSpriteCave(long at, long slot, long fn, long spr = 0)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        var check = a.NewLabel();
        var full = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x41, 0x0F, 0xB6, 0x83).I32(ShopSprites);    // movzx eax, byte [r11+sprites]
        a.B(0x84, 0xC0);                                 // test al, al
        a.Jcc(0x84, run);                                // je run
        if (spr != 0)
        {
            a.B(0xA8, 0x02);                             // test al, 2
            a.Jcc(0x84, check);                          // je check
            a.B(0x49, 0xBA).I64(spr);                    // mov r10, sprite buffer
            a.B(0x41, 0x8B, 0x02);                       // mov eax, [r10]
            a.B(0x3D).I32(SprMax);                       // cmp eax, max
            a.Jcc(0x83, full);                           // jae full
            a.B(0x69, 0xC0).I32(SprSize);                // imul eax, eax, SprSize
            a.B(0x4D, 0x8D, 0x5C, 0x02, SprBase);        // lea r11, [r10+rax+0x40]
            for (var k = 0; k < 12; k++)
            {
                a.B(0x48, 0x8B, 0x41, (byte)(0x18 + k * 8));  // mov rax, [rcx+0x18+8k]
                a.B(0x49, 0x89, 0x43, (byte)(k * 8));         // mov [r11+8k], rax
            }
            for (var k = 0; k < 3; k++)
            {
                a.B(0x49, 0x8B, 0x40, (byte)(k * 8));         // mov rax, [r8+8k]
                a.B(0x49, 0x89, 0x43, (byte)(0x60 + k * 8));  // mov [r11+0x60+8k], rax
            }
            a.B(0x41, 0x88, 0x53, 0x78);                 // mov [r11+0x78], dl
            a.B(0x45, 0x88, 0x4B, 0x79);                 // mov [r11+0x79], r9b
            // A sprite-font string: its length 1..32 and a pointer to its characters; 32 bytes of them, when they don't
            // run past the end of their page.
            var noStr = a.NewLabel();
            a.B(0x49, 0x8B, 0x00);                       // mov rax, [r8]
            a.B(0x48, 0xFF, 0xC8);                       // dec rax
            a.B(0x48, 0x83, 0xF8, 0x1F);                 // cmp rax, 31
            a.Jcc(0x87, noStr);                          // ja noStr
            a.B(0x49, 0x8B, 0x40, 0x08);                 // mov rax, [r8+8]
            a.B(0x48, 0x3D).I32(0x10000);                // cmp rax, 0x10000
            a.Jcc(0x82, noStr);                          // jb noStr
            a.B(0x51);                                   // push rcx
            a.B(0x89, 0xC1);                             // mov ecx, eax
            a.B(0x81, 0xE1).I32(0xFFF);                  // and ecx, 0xFFF
            a.B(0x81, 0xF9).I32(0x1000 - 0x20);          // cmp ecx, 0xFE0
            a.B(0x59);                                   // pop rcx
            a.Jcc(0x87, noStr);                          // ja noStr
            a.B(0x0F, 0x10, 0x20);                       // movups xmm4, [rax]
            a.B(0x41, 0x0F, 0x11, 0xA3).I32(0x80);       // movups [r11+0x80], xmm4
            a.B(0x0F, 0x10, 0x60, 0x10);                 // movups xmm4, [rax+0x10]
            a.B(0x41, 0x0F, 0x11, 0xA3).I32(0x90);       // movups [r11+0x90], xmm4
            a.Mark(noStr);
            a.B(0x41, 0xFF, 0x02);                       // inc dword [r10]
            a.JmpTo(check);
            a.Mark(full);
            a.B(0x41, 0xFF, 0x42, 0x0C);                 // inc dword [r10+0xC]        (missed)
            a.Mark(check);
            a.B(0x49, 0xBB).I64(slot);                   // mov r11, slot
            a.B(0x41, 0xF6, 0x83).I32(ShopSprites).B(0x01);  // test byte [r11+sprites], 1
            a.Jcc(0x84, run);                            // je run                     (recorded, still drawn)
        }
        a.B(0xC3);                                       // ret                       (nothing reads its result)
        a.Mark(run);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(fn + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    private bool HookSprites(ScreenSites s)
    {
        var fn = FindSprite(s);
        if (fn == 0 || (fn & 7) > 8 - MenuHook.Displaced.Length)
            return false;
        var head = new byte[MenuHook.Displaced.Length];
        if (_mem.ReadBytes(fn, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
            return false;
        var slot = (long)_slot;
        var spr = (long)_sprites;
        var cave = _ctx!.Memory.WriteCodeCave("menusprite3", 384, c => BuildSpriteCave(c, slot, fn, spr));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(fn, head, MenuHook.Jump(fn, cave));
        if (p == null)
            return false;
        _patches.Add(p);
        _ctx.Log.Info($"shop sprites at +0x{fn - _mem.ImageBase:X}");
        return true;
    }

    /// <summary>UI Suite draws the shop and talk box this frame: the caves capture them for a few more frames.</summary>
    public void CaptureShopFor(int frames) => Volatile.Write(ref _slot[ShopBudget], (byte)Math.Clamp(frames, 0, 255));
    /// <summary>The Chaos Gate: its texts captured (drawn sharp by UI Suite over the game's own panels).</summary>
    public bool GateHooked { get; private set; }
    public string GateStatus { get; private set; } = "";

    private void HookGate(ScreenSites s)
    {
        GateHooked = s.Gate != 0 && HookCapture("menugate3", s.Gate, 0, 0, GateCount, GateBudget, sprites: false, spriteFrom: GateSprMode, viaCalls: true);
        GateCardHooked = GateHooked && HookGateCard(s);
        GateStatus = s.Gate == 0 ? "the Chaos Gate's window was not found in this client; the game draws its texts"
            : GateHooked ? $"Chaos Gate ready (+0x{s.Gate:X})" + (GateCardHooked ? $", its name tab too (+0x{s.GateCard:X})"
                : ", its name tab stays the game's")
            : $"the Chaos Gate's window (+0x{s.Gate:X}) could not be hooked";
    }

    /// <summary>The Chaos Gate's card (its prompt, and its name tab over the open menu) is captured while UI Suite asks:
    /// its texts kept for UI Suite, its sprites skipped while [GateCardSpr] says so.</summary>
    public bool GateCardHooked { get; private set; }

    // Its function takes rcx, rdx, r8 only (no stack arguments); another tool (Custom HUD's "Hide game target windows")
    // may have it already, then it stays theirs.
    private bool HookGateCard(ScreenSites s) =>
        s.GateCard != 0 && HookCapture("menugatecard3", s.GateCard, 0, 0, GateCardCount, GateCardBudget, sprites: false, spriteFrom: GateCardSpr);

    public void CaptureGateCardFor(int frames) => Volatile.Write(ref _slot[GateCardBudget], (byte)Math.Clamp(frames, 0, 255));
    public ushort GateCardCaptures => Volatile.Read(ref *(ushort*)(_slot + GateCardCount));
    /// <summary>What the gate card's capture does with its sprites: bit 0 skipped, bit 1 recorded.</summary>
    public void SetGateCardSprites(int mode) => Volatile.Write(ref _slot[GateCardSpr], (byte)(mode & 3));

    /// <summary>The town player card and its menu: captured (texts kept, sprites recorded and skipped while UI Suite
    /// draws them).</summary>
    public bool TownHooked { get; private set; }
    public string TownStatus { get; private set; } = "";

    private void HookTown(ScreenSites s)
    {
        // rcx, rdx, r8 only; its result (al: it drew the card) is kept for its callers.
        TownHooked = s.Town != 0 && HookCapture("menutown3", s.Town, 0, 0, TownCount, TownBudget, sprites: false, spriteFrom: TownSpr,
            copyTo: (long)_townTexts, viaCalls: true);
        TownStatus = s.Town == 0 ? "the town player card was not found in this client; it stays the game's"
            : TownHooked ? $"town player card ready (+0x{s.Town:X})"
            : $"the town player card (+0x{s.Town:X}) could not be hooked (another mod may hold it; see the overlay log)";
    }

    public void CaptureTownFor(int frames) => Volatile.Write(ref _slot[TownBudget], (byte)Math.Clamp(frames, 0, 255));
    public ushort TownCaptures => Volatile.Read(ref *(ushort*)(_slot + TownCount));
    private uint _townCopy;

    /// <summary>The town card's last capture's texts (its own copy). False while unchanged or being copied.</summary>
    public bool ReadTownTexts(List<Text> into)
    {
        var end = Volatile.Read(ref *(uint*)(_townTexts + 4));
        if (end == 0 || end == _townCopy || Volatile.Read(ref *(uint*)_townTexts) != end)
            return false;
        var list = new List<Text>();
        ParseTexts(_townTexts + TownTextBase, (int)Math.Min(*(uint*)(_townTexts + 8), (uint)TownTextMax), list);
        Interlocked.MemoryBarrier();
        if (Volatile.Read(ref *(uint*)_townTexts) != end)
            return false;
        _townCopy = end;
        into.Clear();
        into.AddRange(list);
        return true;
    }
    /// <summary>What the town card's capture does with its sprites: bit 0 skipped, bit 1 recorded (Mod Tools' bit kept).</summary>
    public void SetTownSprites(int mode) => Volatile.Write(ref _slot[TownSpr], (byte)((mode & 1) | (Volatile.Read(ref _slot[TownSpr]) & 2) | (mode & 2)));

    /// <summary>Character select: its texts captured (UI Suite draws its own windows for them).</summary>
    public bool CharHooked { get; private set; }
    public string CharStatus { get; private set; } = "";

    private void HookCharSelect(ScreenSites s)
    {
        // It takes three arguments on the stack (it reads the seventh).
        CharHooked = s.CharSelect != 0 && HookCapture("menuchars3", s.CharSelect, 3, 0, CharCount, CharBudget, sprites: false,
            spriteFrom: CharSprMode);
        CharListHooked = CharHooked && HookCharList(s);
        CharStatus = s.CharSelect == 0 ? "the character select screen was not found in this client; it stays the game's"
            : !CharHooked ? $"the character select screen (+0x{s.CharSelect:X}) could not be hooked"
            : $"character select ready (+0x{s.CharSelect:X})" + (CharListHooked ? ", its lists too" : ", its lists stay the game's");
    }

    public bool CharListHooked { get; private set; }

    /// <summary>The World screen's menu: hooked (its pictures and panels are skipped while UI Suite draws its own).</summary>
    public bool WorldHooked { get; private set; }
    public string WorldStatus { get; private set; } = "";
    private int _worldCursorOff;

    private void HookWorldMenu(ScreenSites s)
    {
        // Three stack arguments passed on, whether it reads them or not (the cave's frame has room for them).
        WorldHooked = s.WorldMenu != 0 && HookCapture("menuworld1", s.WorldMenu, 3, 0, WorldCount, WorldBudget, sprites: true, rdxAt: WorldObj);
        _worldCursorOff = s.WorldCursor;
        WorldStatus = s.WorldMenu == 0 ? "the World screen's menu was not found in this client; it stays the game's"
            : WorldHooked ? $"World menu ready (+0x{s.WorldMenu:X}, cursor +0x{s.WorldCursor:X})"
            : $"the World screen's menu (+0x{s.WorldMenu:X}) could not be hooked";
    }

    public ushort WorldCaptures => Volatile.Read(ref *(ushort*)(_slot + WorldCount));
    public void CaptureWorldFor(int frames) => Volatile.Write(ref _slot[WorldBudget], (byte)Math.Clamp(frames, 0, 255));

    /// <summary>The World menu's cursor (0 LOBBY .. 4 QUIT), or -1 when it can't be read.</summary>
    public int WorldCursor
    {
        get
        {
            var obj = (nint)Volatile.Read(ref *(long*)(_slot + WorldObj));
            Span<byte> b = stackalloc byte[8];
            if (!WorldHooked || obj == 0 || _mem.ReadBytes(obj + _worldCursorOff, b) != 8)
                return -1;
            var c = BinaryPrimitives.ReadInt64LittleEndian(b);
            return c is < 0 or > 4 ? -1 : (int)c;
        }
    }

    /// <summary>In character select: the function it calls twice, once after xor r8d, r8d and once after mov r8b, 1
    /// (its two lists: the panel with the CHOICE tag and the cursor bar; the entries' texts are drawn by the caller).
    /// Offset from the image base, or 0.</summary>
    internal static int FindCharList(byte[] body, int fnRva)
    {
        int Rel(int o) => o + 5 + BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(o + 1));
        var zero = new HashSet<int>();
        var one = new HashSet<int>();
        var calls = new Dictionary<int, int>();
        for (var o = 4; o + 5 <= body.Length; o++)
        {
            if (body[o] != 0xE8)
                continue;
            var t = Rel(o);
            calls[t] = calls.GetValueOrDefault(t) + 1;
            if (body[o - 3] == 0x45 && body[o - 2] == 0x31 && body[o - 1] == 0xC0)
                zero.Add(t);
            if (body[o - 3] == 0x41 && body[o - 2] == 0xB0 && body[o - 1] == 0x01)
                one.Add(t);
        }
        // Only those two calls of it (a helper called all over doesn't count).
        zero.IntersectWith(one);
        zero.RemoveWhere(t => calls[t] != 2);
        return zero.Count == 1 ? fnRva + zero.First() : 0;
    }

    /// <summary>The cave at the start of character select's list function: records the list's cursor + 1 and its shown
    /// flag (fifth argument) in slot CharList + 2 * (r8b &amp; 1); while UI Suite draws the screen (its capture on and its
    /// budget left) returns without drawing (UI Suite draws the list).</summary>
    internal static byte[] BuildCharListCave(long at, long slot, long fn)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x44, 0x89, 0xC0);                           // mov eax, r8d
        a.B(0x83, 0xE0, 0x01);                           // and eax, 1
        a.B(0x4D, 0x8D, 0x94, 0x43).I32(CharList);       // lea r10, [r11+rax*2+list]
        a.B(0x41, 0x8D, 0x41, 0x01);                     // lea eax, [r9+1]           (cursor + 1)
        a.B(0x41, 0x88, 0x02);                           // mov [r10], al
        a.B(0x8A, 0x44, 0x24, 0x28);                     // mov al, [rsp+0x28]        (shown)
        a.B(0x41, 0x88, 0x42, 0x01);                     // mov [r10+1], al
        a.B(0x41, 0x80, 0x7B, CapFlag, 0x00);            // cmp byte [r11+2], 0       (captured now?)
        a.Jcc(0x84, run);                                // je run
        a.B(0x41, 0x80, 0xBB).I32(CharBudget).B(0x00);   // cmp byte [r11+budget], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0xC3);                                       // ret                       (nothing reads its result)
        a.Mark(run);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(fn + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    private bool HookCharList(ScreenSites s)
    {
        var body = new byte[0x10000];
        if (_mem.ReadBytes(_mem.ImageBase + s.CharSelect, body) != body.Length)
            return false;
        var rva = FindCharList(body, s.CharSelect);
        if (rva == 0)
            return false;
        var at = _mem.ImageBase + rva;
        var head = new byte[MenuHook.Displaced.Length];
        if (((long)at & 7) > 8 - MenuHook.Displaced.Length || _mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
            return false;
        var slot = (long)_slot;
        var cave = _ctx!.Memory.WriteCodeCave("menucharlist1", 96, c => BuildCharListCave(c, slot, (long)at));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        if (p == null)
            return false;
        _patches.Add(p);
        _ctx.Log.Info($"character select lists at +0x{rva:X}");
        return true;
    }

    /// <summary>Character select's list <paramref name="i"/> (0 Start / Delete, 1 the question's): the game's cursor
    /// (-1 unknown) and whether it is shown.</summary>
    public (int Cursor, bool Shown) CharListNow(int i) =>
        (Volatile.Read(ref _slot[CharList + i * 2]) - 1, Volatile.Read(ref _slot[CharList + i * 2 + 1]) != 0);

    public void CaptureCharsFor(int frames) => Volatile.Write(ref _slot[CharBudget], (byte)Math.Clamp(frames, 0, 255));
    public ushort CharCaptures => Volatile.Read(ref *(ushort*)(_slot + CharCount));

    public void CaptureGateFor(int frames) => Volatile.Write(ref _slot[GateBudget], (byte)Math.Clamp(frames, 0, 255));
    public ushort GateCaptures => Volatile.Read(ref *(ushort*)(_slot + GateCount));
    /// <summary>What the gate's capture does with its sprites: bit 0 skipped, bit 1 recorded (see GateSprMode).</summary>
    public void SetGateSprites(int mode) => Volatile.Write(ref _slot[GateSprMode], (byte)(mode & 3));
    public int GateSpriteMode => Volatile.Read(ref _slot[GateSprMode]);
    /// <summary>What character select's capture does with its sprites (bit 0 skipped, bit 1 recorded).</summary>
    public void SetCharSprites(int mode) => Volatile.Write(ref _slot[CharSprMode], (byte)(mode & 3));
    /// <summary>The gate's own description box: hooked (its call found in the gate's function), skipped for the next
    /// calls, and how many times the game drew it.</summary>
    public bool GateBoxHooked { get; private set; }
    /// <summary>The gate's "Warp to this server?" box (drawn by its state code) is skipped with it too.</summary>
    public bool GateWarpHooked { get; private set; }
    public void HideGateBoxFor(int calls) => Volatile.Write(ref _slot[GateBoxHide], (byte)Math.Clamp(calls, 0, 255));
    public byte GateBoxDrawnCount => Volatile.Read(ref _slot[GateBoxDrawn]);

    /// <summary>One sprite the game pushed while the gate was captured: its draw-list state block (0x60 bytes from +0x18),
    /// its image (24 bytes at r8) and the two small arguments.</summary>
    public readonly record struct Sprite(byte[] State, byte[] Image, byte Dl, byte R9, byte[] Chars)
    {
        public float X => BitConverter.ToSingle(State, 0x10);
        public float Y => BitConverter.ToSingle(State, 0x14);
        public float W => BitConverter.ToSingle(State, 0x18);
        public float H => BitConverter.ToSingle(State, 0x1C);
        /// <summary>Its alpha (0x80 full).</summary>
        public byte Alpha => State[0x44];
        /// <summary>Its tint, rgb (0x80 full).</summary>
        public (byte R, byte G, byte B) Tint => (State[0x57], State[0x58], State[0x59]);
        public ulong Image0 => BitConverter.ToUInt64(Image, 0);
        public ulong Image1 => BitConverter.ToUInt64(Image, 8);
        public ulong Image2 => BitConverter.ToUInt64(Image, 16);
        /// <summary>A string of the game's sprite font ("Lv.", "15"), or null.</summary>
        public string? Str => Image0 is >= 1 and <= 32 && Image1 >= 0x10000
            ? System.Text.Encoding.ASCII.GetString(Chars, 0, (int)Image0).TrimEnd('\0') : null;
    }

    /// <summary>The sprites recorded in the last whole capture (false while one is being written, or none).</summary>
    public bool ReadSprites(List<Sprite> into)
    {
        into.Clear();
        var start = Volatile.Read(ref *(uint*)(_sprites + 0x10));
        if (start == 0 || Volatile.Read(ref *(uint*)(_sprites + 0x14)) != start)
            return false;
        var n = (int)Math.Min(Volatile.Read(ref *(uint*)_sprites), (uint)SprMax);
        for (var i = 0; i < n; i++)
        {
            var e = _sprites + SprBase + i * SprSize;
            into.Add(new Sprite(new ReadOnlySpan<byte>(e, 0x60).ToArray(), new ReadOnlySpan<byte>(e + 0x60, 0x18).ToArray(), e[0x78], e[0x79],
                new ReadOnlySpan<byte>(e + 0x80, 0x20).ToArray()));
        }
        return Volatile.Read(ref *(uint*)(_sprites + 0x10)) == start;
    }

    public ushort ShopCaptures => Volatile.Read(ref *(ushort*)(_slot + ShopCount));
    public ushort TalkCaptures => Volatile.Read(ref *(ushort*)(_slot + TalkCount));

    /// <summary>The shop's open list and cursor (entries are 0xA0-byte item records), when it is open.</summary>
    public bool ReadShop(out long cursor, out long count, out nint list)
    {
        cursor = count = 0;
        list = 0;
        var h = State;
        if (Found is not { Shop: not 0 } s || h == 0)
            return false;
        Span<byte> b = stackalloc byte[16];
        Span<byte> c = stackalloc byte[8];
        Span<byte> st = stackalloc byte[8];
        if (_mem.ReadBytes(h + s.ShopState, st) != 8 || BinaryPrimitives.ReadInt64LittleEndian(st) == 2)
            return false;
        if (_mem.ReadBytes(h + s.ShopList, b) != 16 || _mem.ReadBytes(h + s.ShopCursor, c) != 8)
            return false;
        list = (nint)BinaryPrimitives.ReadInt64LittleEndian(b);
        count = BinaryPrimitives.ReadInt64LittleEndian(b[8..]);
        cursor = BinaryPrimitives.ReadInt64LittleEndian(c);
        return true;
    }

    /// <summary>Moves the shop list's cursor from <paramref name="from"/> to <paramref name="to"/> (the value its Up / Down
    /// keys change, for Windows+' clicks); nothing else. False when it isn't there or was moved meanwhile.</summary>
    public bool SetShopCursor(long from, long to)
    {
        var h = State;
        if (Found is not { Shop: not 0, ShopCursor: not 0 } s || h == 0 || from < 0 || to < 0 || from > 4096 || to > 4096)
            return false;
        return _mem.CompareExchange(h + s.ShopCursor, (uint)to, (uint)from, out _);
    }

    /// <summary>[State + ShopQuantity]: the count in the shop's "How many?" step (int32; Up / Down change it by one,
    /// Left / Right by ten; 1 up to 99 less what you carry). Found in game on 0.1.825a by comparing dumps of the state
    /// block (Mod Tools' StateDump) between key presses.</summary>
    internal const int ShopQuantity = 0x514;

    /// <summary>The shop's count in its "How many?" step, or -1 (not a shop client, or no sane value there).</summary>
    public int ReadShopQuantity()
    {
        var h = State;
        if (Found is not { Shop: not 0 } || h == 0)
            return -1;
        Span<byte> b = stackalloc byte[4];
        if (_mem.ReadBytes(h + ShopQuantity, b) != 4)
            return -1;
        var v = BinaryPrimitives.ReadInt32LittleEndian(b);
        return v is >= 1 and <= 999 ? v : -1;
    }

    /// <summary>The item (category, id) of a shop list entry.</summary>
    public bool ReadShopItem(nint list, long index, out int category, out int id)
    {
        category = id = -1;
        if (list == 0 || index < 0 || index > 4096)
            return false;
        Span<byte> r = stackalloc byte[RecordSize];
        if (_mem.ReadBytes(list + (nint)(index * RecordSize), r) != RecordSize)
            return false;
        category = r[0x99];
        id = BinaryPrimitives.ReadUInt16LittleEndian(r[0x86..]);
        return true;
    }

    public string HelpStatus { get; private set; } = "";
    private Task<string[]?>? _paramHelp;

    /// <summary>The game's help texts for the Parameters block (see FindParameterHelp), once read; null until then or
    /// when this client differs.</summary>
    public string[]? ParameterHelp => _paramHelp is { IsCompletedSuccessfully: true } t ? t.Result : null;

    private void HookHelp(ScreenSites s)
    {
        if (_ctx == null || s.Help == 0)
        {
            HelpStatus = "the game's screen help was not found in this client; its box keeps showing";
            return;
        }
        var at = _mem.ImageBase + s.Help;
        var head = new byte[MenuHook.Displaced.Length];
        if (((long)at & 7) > 8 - MenuHook.Displaced.Length || _mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
        {
            HelpStatus = "the game's screen help can't be hooked here; its box keeps showing";
            return;
        }
        var slot = (long)_slot;
        var cave = _ctx.Memory.WriteCodeCave("menuhelp1", 64, c => BuildHelpCave(c, slot, (long)at, s));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        if (p == null)
        {
            HelpStatus = "ChaosGate refused the screen help hook; its box keeps showing";
            return;
        }
        _patches.Add(p);
        HelpStatus = "ready (hidden while UI Suite draws a screen; hover a parameter or element for its text)";
    }

    /// <summary>The game's texts for Status and Equipment's Parameters block, as its help box shows them on mouse-over:
    /// 16 entries, four per column (P. Atk/Def/Acc/Eva, M. the same, then the two element columns), from the table of
    /// (pointer, length) pairs the game picks them from (it follows the texts, "Attack power." first). Null when this
    /// client differs.</summary>
    internal static string[]? FindParameterHelp(byte[] rdata, int rdataRva, long imageBase)
    {
        var first = "Attack power."u8;
        var at = rdata.AsSpan().IndexOf(first);
        if (at < 0)
            return null;
        var va = imageBase + rdataRva + at;
        for (var o = (at + 7) & ~7; o + 16 * 16 <= rdata.Length && o < at + 0x1000; o += 8)
        {
            if (BinaryPrimitives.ReadInt64LittleEndian(rdata.AsSpan(o)) != va || BinaryPrimitives.ReadInt64LittleEndian(rdata.AsSpan(o + 8)) != first.Length)
                continue;
            var texts = new string[16];
            for (var i = 0; i < 16; i++)
            {
                var ptr = BinaryPrimitives.ReadInt64LittleEndian(rdata.AsSpan(o + i * 16)) - imageBase - rdataRva;
                var len = BinaryPrimitives.ReadInt64LittleEndian(rdata.AsSpan(o + i * 16 + 8));
                if (ptr < 0 || len is <= 0 or > 200 || ptr + len > rdata.Length)
                    return null;
                texts[i] = System.Text.Encoding.UTF8.GetString(rdata, (int)ptr, (int)len);
            }
            return texts;
        }
        return null;
    }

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
            _key = _menu.ImageKey();
            var shared = Shared(_key);
            // The places found at an earlier start of this same client (its build stamp and size): taken as another
            // plugin's shared list is, so the whole-code scan (about a second) isn't done again each start.
            if (shared == null && LoadCache(_key) is { } cachedSites)
            {
                AppDomain.CurrentDomain.SetData(SitesKey, new object[] { _key, cachedSites });
                shared = Shared(_key);
                if (shared == null)
                    AppDomain.CurrentDomain.SetData(SitesKey, null);
                else
                    _ctx?.Log.Info("menu screens: places from the cache of an earlier start (this client)");
            }
            _paramHelp = Task.Run(() =>
            {
                try
                {
                    var rdata = _menu.Sections().FirstOrDefault(x => x.Name == ".rdata");
                    return rdata.Size == 0 ? null : FindParameterHelp(_menu.ReadSection(rdata), rdata.Rva, _mem.ImageBase);
                }
                catch (Exception) { return null; }
            });
            _find = Task.Run(() =>
            {
                try
                {
                    if (shared != null)
                    {
                        // From a plugin with an older, shorter window catalog: the windows it lacks found here by their
                        // strings (functions no older plugin hooks, so their code is the game's). Windows it didn't find
                        // are looked for again too (a newer UI Suite may find more; nothing hooks them).
                        if (shared.Sharp is { } sh && Enumerable.Range(0, SharpWindows.Length).Any(w => sh[w] is SharpUnknown or 0))
                        {
                            var tx = _menu.Sections().FirstOrDefault(x => x.Name == ".text");
                            var rdt = _menu.Sections().FirstOrDefault(x => x.Name == ".rdata");
                            var code = tx.Size > 0 ? _menu.ReadSection(tx) : null;
                            var rdBytes = rdt.Size > 0 ? _menu.ReadSection(rdt) : null;
                            for (var w = 0; w < SharpWindows.Length; w++)
                            {
                                if (sh[w] is not (SharpUnknown or 0))
                                    continue;
                                var f = code != null && rdBytes != null
                                    ? FindByText(code, rdBytes, rdt.Rva - tx.Rva, System.Text.Encoding.ASCII.GetBytes(SharpWindows[w].Key)) : -1;
                                sh[w] = f > 0 ? tx.Rva + f : 0;
                            }
                        }
                        return shared;
                    }
                    var text = _menu.Sections().FirstOrDefault(s => s.Name == ".text");
                    if (text.Size == 0)
                        throw new InvalidOperationException("the client's code section was not found");
                    var rd = _menu.Sections().FirstOrDefault(s => s.Name == ".rdata");
                    return Find(_menu.ReadSection(text), text.Rva, rd.Size > 0 ? _menu.ReadSection(rd) : null, rd.Rva);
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
                AppDomain.CurrentDomain.SetData(SitesKey, new object[] { _key, _sitesArray = 
                    new[] { s.Screen, s.Builder, s.Busy, s.ShortcutA, s.ShortcutB, s.Tab, s.Text, s.Hint, s.Help, s.HelpState, s.HelpAux,
                        s.Shop, s.ShopState, s.ShopList, s.ShopCursor, s.Talk, s.Window, s.HelpWin, s.HelpRet, s.DialogWin, s.DialogRet,
                        s.Panel, s.PanelRet1, s.PanelRet2, s.PanelRet3, s.BarSite, s.Bar, s.Helper, s.HelperRet, s.HelperFrame, s.LoopRet,
                        s.BarWin, s.BarRet, s.ConfR1, s.ConfR2, s.ConfR3, s.ConfBarSite, s.ConfLoopRet, s.Gate, s.CharSelect }.Concat(s.Sharp ?? new int[SharpSites]).Concat(new[] { s.WorldMenu, s.WorldCursor, s.GateCard, s.Town }).ToArray() });
            }
            else
            {
                _findFailed = true;
                Status = "not supported on this client: " + (_findError ?? "unknown");
            }
        }
        // Scanned while another plugin's hook was in: take the places it found (MenuHook does the same).
        if (Found == null && _findFailed && _find == null && Shared(_key) is { } late)
        {
            Found = late;
            _findFailed = false;
            Status = "found (from the plugin that hooked it first)";
        }
        // The screens are hooked with the menu: by whichever plugin holds it (MenuHook's hand-off).
        if (Hooked && !_menu.Hooked)
        {
            Unhook();
            Status = "the game's menu is read by another plugin";
            return;
        }
        if (Found is not { } found || Hooked || !_menu.Hooked || !_retry || Environment.TickCount64 < _nextTry)
            return;
        _nextTry = Environment.TickCount64 + 1000;
        _retry = false;
        Hook(found);
        if (Hooked && _sitesArray != null)
        {
            var (key, arr) = (_key, _sitesArray);
            Task.Run(() => SaveCache(key, arr));
        }
    }

    private int[]? _sitesArray;

    // ---- The places' cache: data\pluginConfigs\screen-sites.txt (the client's key, then the shared list) ----------

    private string? CachePath => _ctx == null ? null
        : Path.GetFullPath(Path.Combine(_ctx.ConfigDirectory, "..", "screen-sites.txt"));

    private int[]? LoadCache(string key)
    {
        try
        {
            if (key.Length == 0 || CachePath is not { } path || !File.Exists(path))
                return null;
            var lines = File.ReadAllLines(path);
            if (lines.Length < 3 || lines[0] != key || lines[2] != $"find {FindVersion}")
                return null;
            var a = lines[1].Split(',').Select(int.Parse).ToArray();
            // Every place inside the client's image (anything else: the file is not trusted).
            var size = long.Parse(key.Split('-')[1], System.Globalization.NumberStyles.HexNumber);
            return a.All(v => v >= -1 && v < size) ? a : null;
        }
        catch (Exception) { return null; }
    }

    private void SaveCache(string key, int[] a)
    {
        try
        {
            if (key.Length == 0 || CachePath is not { } path)
                return;
            var text = key + "\n" + string.Join(",", a) + "\n" + $"find {FindVersion}" + "\n";
            if (File.Exists(path) && File.ReadAllText(path) == text)
                return;
            File.WriteAllText(path + ".tmp", text);
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (Exception) { }
    }

    private bool _retry = true;
    private long _nextTry;
    private const string SitesKey = "UiMenu.ScreenSites";
    private string _key = "";
    private bool _findFailed;

    /// <summary>In a shared list's sharp sites: a window the sharing plugin's catalog doesn't have (looked up here).</summary>
    private const int SharpUnknown = -1;

    private static ScreenSites? Shared(string key)
    {
        if (key.Length == 0 || AppDomain.CurrentDomain.GetData(SitesKey) is not object[] { Length: 2 } o || o[0] as string != key
            || o[1] is not int[] a)
            return null;
        // The World menu's two, the gate's card and the town player card at the end (a plugin from before them shares a
        // shorter list: found again here). The sharp windows only grow at the end of their catalog, so a plugin with
        // fewer of them shares the ones it has (the rest marked unknown, looked up by the caller), then the same stack
        // text routines.
        var oldWindows = a.Length - 44 - StackTexts.Length;
        if (oldWindows < 1 || oldWindows > SharpWindows.Length)
            return null;
        var sharp = new int[SharpSites];
        Array.Fill(sharp, SharpUnknown, 0, SharpWindows.Length);
        Array.Copy(a, 40, sharp, 0, oldWindows);
        Array.Copy(a, 40 + oldWindows, sharp, SharpWindows.Length, StackTexts.Length);
        return new ScreenSites(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8], a[9], a[10],
            a[11], a[12], a[13], a[14], a[15], a[16], a[17], a[18], a[19], a[20],
            a[21], a[22], a[23], a[24], a[25], a[26], a[27], a[28], a[29], a[30], a[31], a[32],
            a[33], a[34], a[35], a[36], a[37], a[38], a[39], sharp, a[^4], a[^3], a[^2], a[^1]);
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
            a.B(0x41, 0xC6, 0x43, HelpHide, 0x03);       // mov byte [r11+5], 3       (and the screen help's box)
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
        a.B(0x41, 0xC6, 0x43, HelpHide, 0x03);           // mov byte [r11+5], 3       (and the screen help's box)
        a.B(0xC3);                                       // ret                       (not drawn this frame)

        a.Mark(game);
        a.B(0x49, 0xBA).I64(menuSlot);                   // mov r10, menu slot
        a.B(0x41, 0xC6, 0x42, 0x02, 0x00);               // mov byte [r10+2], 0       (the game draws its help line)
        a.B(0x49, 0xBA).I64(slot);                       // mov r10, slot
        a.B(0x41, 0xC6, 0x42, HelpHide, 0x00);           // mov byte [r10+5], 0       (and its screen help)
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
    internal static byte[] BuildTextCave(long at, long slot, long text, long samples, long helperRet = 0, int helperFrame = 0, long loopRet = 0, long loopRet2 = 0)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        var skip = a.NewLabel();
        var record = a.NewLabel();
        var normal = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        if (helperRet != 0 && loopRet != 0 && helperFrame is > 8 and < 0x1000)
        {
            // The shop's command list: a text from the game's text helper (its return at [rsp]) called from the list's
            // loop (its return at [rsp+frame], the helper's frame being fixed) goes to the choices while UI Suite draws them.
            a.B(0x41, 0x80, 0xBB).I32(ChoiceBudget).B(0x00); // cmp byte [r11+budget], 0
            a.Jcc(0x84, normal);                         // je normal
            a.B(0x48, 0x8B, 0x04, 0x24);                 // mov rax, [rsp]
            a.B(0x49, 0xBA).I64(helperRet);              // mov r10, helper return
            a.B(0x4C, 0x39, 0xD0);                       // cmp rax, r10
            a.Jcc(0x85, normal);                         // jne normal
            a.B(0x48, 0x8B, 0x84, 0x24).I32(helperFrame); // mov rax, [rsp+frame]
            var ours = a.NewLabel();
            if (loopRet2 != 0)
            {
                a.B(0x49, 0xBA).I64(loopRet2);           // mov r10, the two-entry list's loop return
                a.B(0x4C, 0x39, 0xD0);                   // cmp rax, r10
                a.Jcc(0x84, ours);                       // je ours
            }
            a.B(0x49, 0xBA).I64(loopRet);                // mov r10, loop return
            a.B(0x4C, 0x39, 0xD0);                       // cmp rax, r10
            a.Jcc(0x85, normal);                         // jne normal
            a.Mark(ours);
            a.B(0x41, 0x8B, 0x83).I32(ChoiceCount);      // mov eax, [r11+choices]
            a.B(0x3D).I32(ChoiceMax);                    // cmp eax, max
            a.Jcc(0x83, skip);                           // jae skip
            a.B(0x41, 0xFF, 0x83).I32(ChoiceCount);      // inc dword [r11+choices]
            a.B(0x69, 0xC0).I32(CapSize);                // imul eax, eax, size
            a.B(0x4D, 0x8D, 0x94, 0x03).I32(ChoiceBase); // lea r10, [r11+rax+choice base]
            a.JmpTo(record);
        }
        a.Mark(normal);
        a.B(0x41, 0x80, 0x7B, CapFlag, 0x00);            // cmp byte [r11+2], 0
        a.Jcc(0x84, run);                                // je run
        a.B(0x41, 0x8B, 0x43, CapCount);                 // mov eax, [r11+count]
        a.B(0x3D).I32(CapMax);                           // cmp eax, max
        a.Jcc(0x83, skip);                               // jae skip
        a.B(0x41, 0xFF, 0x43, CapCount);                 // inc dword [r11+count]
        a.B(0x69, 0xC0).I32(CapSize);                    // imul eax, eax, size
        a.B(0x4D, 0x8D, 0x94, 0x03).I32(CapBase);        // lea r10, [r11+rax+base]
        a.Mark(record);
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
        // Drawn by the game for real: copied to the sample buffer while the diagnostic asks (slot+6), then drawn.
        var go = a.NewLabel();
        a.B(0x41, 0x80, 0x7B, SampleOn, 0x00);           // cmp byte [r11+6], 0
        a.Jcc(0x84, go);                                 // je go
        a.B(0x49, 0xBA).I64(samples);                    // mov r10, samples
        a.B(0x41, 0x8B, 0x02);                           // mov eax, [r10]
        a.B(0x3D).I32(SampleMax);                        // cmp eax, max
        var take = a.NewLabel();
        a.Jcc(0x82, take);                               // jb take
        a.B(0x41, 0xFF, 0x42, 0x10);                     // inc dword [r10+0x10]      (missed: full)
        a.JmpTo(go);
        a.Mark(take);
        a.B(0x41, 0xFF, 0x02);                           // inc dword [r10]
        a.B(0x69, 0xC0).I32(SampleSize);                 // imul eax, eax, size
        a.B(0x4D, 0x8D, 0x54, 0x02, SampleBase);         // lea r10, [r10+rax+base]
        a.B(0x48, 0x8B, 0x04, 0x24);                     // mov rax, [rsp]            (who called)
        a.B(0x49, 0x89, 0x02);                           // mov [r10], rax
        a.B(0x48, 0x8B, 0x44, 0x24, 0x38);               // mov rax, [rsp+0x38]       (length)
        a.B(0x48, 0x83, 0xF8, SampleText);               // cmp rax, max text
        var sfits = a.NewLabel();
        a.Jcc(0x86, sfits);                              // jbe fits
        a.B(0xB8).I32(SampleText);                       // mov eax, max text
        a.Mark(sfits);
        a.B(0x41, 0x89, 0x42, 0x08);                     // mov [r10+8], eax
        a.B(0x4C, 0x8B, 0x5C, 0x24, 0x30);               // mov r11, [rsp+0x30]       (text)
        a.B(0x51, 0x52);                                 // push rcx; push rdx        (the game's arguments)
        a.B(0x31, 0xC9);                                 // xor ecx, ecx
        var sloop = a.Here();
        var sdone = a.NewLabel();
        a.B(0x39, 0xC1);                                 // cmp ecx, eax
        a.Jcc(0x83, sdone);                              // jae done
        a.B(0x41, 0x8A, 0x14, 0x0B);                     // mov dl, [r11+rcx]
        a.B(0x41, 0x88, 0x54, 0x0A, 0x10);               // mov [r10+rcx+0x10], dl
        a.B(0xFF, 0xC1);                                 // inc ecx
        a.JmpTo(sloop);
        a.Mark(sdone);
        a.B(0x66, 0x45, 0x89, 0x4A, 0x0C);               // mov [r10+0xC], r9w        (flags)
        a.B(0x41, 0x8B, 0x40, TextX);                    // mov eax, [r8+x]
        a.B(0x41, 0x89, 0x42, 0x50);                     // mov [r10+0x50], eax
        a.B(0x41, 0x8B, 0x40, TextY);                    // mov eax, [r8+y]
        a.B(0x41, 0x89, 0x42, 0x54);                     // mov [r10+0x54], eax
        a.B(0x41, 0x8B, 0x40, TextScale);                // mov eax, [r8+scale]
        a.B(0x41, 0x89, 0x42, 0x58);                     // mov [r10+0x58], eax
        a.B(0x41, 0x8B, 0x40, TextColour);               // mov eax, [r8+colour]
        a.B(0x41, 0x89, 0x42, 0x5C);                     // mov [r10+0x5C], eax
        // The stack above the call's return (the two pushes are 0x10 more): qwords [rsp+0x18 + i*8].
        a.B(0x31, 0xC9);                                 // xor ecx, ecx
        var kloop = a.Here();
        var kdone = a.NewLabel();
        a.B(0x83, 0xF9, SampleStack);                    // cmp ecx, qwords
        a.Jcc(0x83, kdone);                              // jae done
        a.B(0x48, 0x8B, 0x54, 0xCC, 0x18);               // mov rdx, [rsp+rcx*8+0x18]
        a.B(0x49, 0x89, 0x94, 0xCA).I32(SampleStackAt);  // mov [r10+rcx*8+stack], rdx
        a.B(0xFF, 0xC1);                                 // inc ecx
        a.JmpTo(kloop);
        a.Mark(kdone);
        a.B(0x5A, 0x59);                                 // pop rdx; pop rcx
        a.Mark(go);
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
        var samples = (long)_samples;
        long img = _mem.ImageBase;
        long helperRet = s.HelperRet != 0 ? img + s.HelperRet : 0, loopRet = s.LoopRet != 0 ? img + s.LoopRet : 0;
        long loopRet2 = s.ConfLoopRet != 0 && s.ConfBarSite != 0 ? img + s.ConfLoopRet : 0;
        var cave = _ctx.Memory.WriteCodeCave("menutext4", TextCaveSize, c => BuildTextCave(c, slot, (long)at, samples, helperRet, s.HelperFrame, loopRet, loopRet2));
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
        var screenCalls = CallsTo(at);
        if (screenCalls.Count == 0 && (_mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced)))
        {
            _retry = true;   // another plugin may be letting go of it
            Status = "the screen draw function is already changed (another plugin may hook it); nothing was changed";
            return;
        }
        var img = (long)_mem.ImageBase;
        var slot = (long)_slot;
        var menuSlot = _menu.SlotAddress;
        HookText(s);
        CanCapture = TextStatus == "ready";
        var cs = CanCapture ? s : s with { Text = 0 };
        byte[] Screen(nint c) => BuildCave(c, slot, menuSlot, (long)at, cs, img + s.Builder, img + m.HeapGet, img + m.HeapFree);
        var name = CanCapture ? "menuscreen4" : "menuscreen4l";
        CodePatch? p = null;
        nint cave = 1;
        var viaCalls = HookCalls(name, CaveSize, at, screenCalls, Screen);
        if (!viaCalls && _mem.ReadBytes(at, head) == head.Length && head.AsSpan().SequenceEqual(MenuHook.Displaced))
        {
            cave = _ctx.Memory.WriteCodeCave(name, CaveSize, Screen);
            p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        }
        if (!viaCalls && p == null)
        {
            // The text hook goes too: without the screen hook nothing reads it, and "hooked" must say so.
            foreach (var q in _patches)
                q.Dispose();
            _patches.Clear();
            CanCapture = false;
            Status = cave == 0 ? "ChaosGate refused the code cave (see the overlay log)" : $"ChaosGate refused the hook at +0x{s.Screen:X} (see the overlay log)";
            return;
        }
        if (p != null)
            _patches.Add(p);
        Status = "ready";
        if (CanCapture)
            HookHint(s);
        HookHelp(s);
        if (CanCapture)
            HookShop(s);
        if (CanCapture)
            HookGate(s);
        if (CanCapture)
            HookTown(s);
        if (CanCapture)
            HookCharSelect(s);
        if (CanCapture)
            HookWorldMenu(s);
        HookBox(s);
        HookChoices(s);
        // Last: one patch per window, and only for the windows switched on (ChaosGate's live patches are shared by all
        // plugins, 128 in all), so the shop, talk and command hooks above get theirs first.
        if (CanCapture)
            HookSharp(s);
        Volatile.Write(ref _slot[MenuHook.CapReady], (byte)(CanCapture ? 1 : 0));
        _ctx.Log.Info($"menu screens at +0x{s.Screen:X}, list builder +0x{s.Builder:X}, tab +0x{s.Tab:X}");
        _text = null;   // the code copy for CallsTo
    }

    public void Dispose() => Unhook();

    /// <summary>Takes the hooks out; the shared block's values only when they were ours.</summary>
    private void Unhook()
    {
        if (_patches.Count == 0 && _sharpPatch.All(p => p == null))
            return;
        Volatile.Write(ref _slot[MenuHook.CapReady], 0);
        Volatile.Write(ref _slot[HelpHide], 0);
        Volatile.Write(ref _slot[SampleOn], 0);
        Volatile.Write(ref _slot[ShopBudget], 0);
        Volatile.Write(ref _slot[BoxBudget], 0);
        Volatile.Write(ref _slot[ChoiceBudget], 0);
        Volatile.Write(ref _slot[ShopSprites], 0);
        Volatile.Write(ref _slot[BarBudget], 0);
        Volatile.Write(ref _slot[GateBudget], 0);
        Volatile.Write(ref _slot[GateSprMode], 0);
        Volatile.Write(ref _slot[GateBoxHide], 0);
        Volatile.Write(ref _slot[CharBudget], 0);
        Volatile.Write(ref _slot[WorldBudget], 0);
        SharpOff();
        HideFor(0);
        SetScreens(0);
        foreach (var p in _patches)
            p.Dispose();
        _patches.Clear();
        for (var w = 0; w < _sharpPatch.Length; w++)
        {
            _sharpPatch[w]?.Dispose();
            _sharpPatch[w] = null;
        }
        UnfenceLoginPassword();
        // Nothing is hooked any more: the windows stop asking for captures another plugin's hooks would fill.
        CanCapture = BoxHooked = BarHooked = ChoicesHooked = ConfirmHooked = ShopHooked = TalkHooked = false;
        GateHooked = GateCardHooked = TownHooked = GateBoxHooked = GateWarpHooked = CharHooked = CharListHooked = WorldHooked = false;
        Array.Clear(_sharpHooked);
        Array.Clear(_stackHooked);
        _retry = true;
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

    public readonly record struct Text(float X, float Y, float Scale, uint Colour, int Flags, string Value)
    {
        /// <summary>The game's bytes, for a text that isn't UTF-8 (the Chaos Gate's marks), else null.</summary>
        public byte[]? Raw { get; init; }
    }

    public uint CaptureCount => Volatile.Read(ref *(uint*)(_slot + CapEnd));
    /// <summary>For Mod Tools' session recorder: the shared capture block's raw counters and budgets (one line).</summary>
    public string CaptureRaw => $"start {*(uint*)(_slot + CapStart)}, end {*(uint*)(_slot + CapEnd)}, count {*(uint*)(_slot + CapCount)}, "
        + $"held back {_slot[CapFlag]}, shop budget {_slot[ShopBudget]}, choice budget {_slot[ChoiceBudget]}, choice frames {*(uint*)(_slot + ChoiceSeq)}, "
        + $"shop {*(ushort*)(_slot + ShopCount)}, talk {*(ushort*)(_slot + TalkCount)}, menu holder {MenuHook.Holder ?? "none"}";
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
            var list = new List<Text>();
            ParseTexts(_slot + CapBase, (int)Math.Min(*(uint*)(_slot + CapCount), (uint)CapMax), list);
            // A capture that began meanwhile has moved the start counter (the end follows only when it's done).
            Interlocked.MemoryBarrier();
            if (Volatile.Read(ref *(uint*)(_slot + CapStart)) != start)
                continue;
            _lastCap = start;
            _texts.Clear();
            _texts.AddRange(list);
            return;
        }
    }

    private static void ParseTexts(byte* at, int n, List<Text> list)
    {
            for (var i = 0; i < n; i++)
            {
                var e = at + i * CapSize;
                var len = (int)Math.Min(*(uint*)(e + 0x14), (uint)CapText);
                var x = *(float*)e;
                var y = *(float*)(e + 4);
                var sc = *(float*)(e + 8);
                if (!float.IsFinite(x) || !float.IsFinite(y) || len == 0)
                    continue;
                var t = System.Text.Encoding.UTF8.GetString(new ReadOnlySpan<byte>(e + 0x18, len)).Trim();
                if (t.Length > 0)
                    list.Add(new Text(x, y, float.IsFinite(sc) ? sc : 1f, *(uint*)(e + 0xC), *(ushort*)(e + 0x10), t)
                    {
                        Raw = t.Contains('\uFFFD') ? new ReadOnlySpan<byte>(e + 0x18, len).ToArray() : null,
                    });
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
            Interlocked.MemoryBarrier();
            if (Volatile.Read(ref *(uint*)(_slot + SeqStart)) != start)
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
    /// <summary>The game's help window (the box under its menu and screens): its state word, 7 when closed; -1 when it
    /// can't be read (no screen opened yet, or this client differs).</summary>
    public int HelpBoxState()
    {
        var h = State;
        Span<byte> w = stackalloc byte[2];
        return Found is { HelpState: > 0 } s && h != 0 && _mem.ReadBytes(h + s.HelpState, w) == 2 ? BinaryPrimitives.ReadUInt16LittleEndian(w) : -1;
    }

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
        8 => "Shortcut",
        9 => "Chaos Gate (words, warp history, server)",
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

// ---- Sharp game text ----------------------------------------------------------------------------------------------

/// <summary>
/// Sharp game text: windows of the game UI Suite doesn't redraw (discard count, trade, treasure windows, the target box,
/// the login and character creation screens...) keep their own panels, cursor and colours; only their texts are drawn
/// again by UI Suite, sharp in the HD font, at the same places. Each window's draw function gets a cave at its start that
/// calls it with text capture on, then moves the texts it captured out of the shared capture area into the sharp buffer
/// (the shared area's count put back), so a shop, a menu page or a screen captured in the same frame keeps its own.
/// Each window is found by a string only its function uses, so on another client it is found again or not at all.
/// </summary>
internal sealed unsafe partial class ScreenHook
{
    /// <summary>A window: its name, the text its function (alone) points at, its stack arguments, and where its texts
    /// are on screen (the HUD, centred with Fragment Ultrawide, or the title screens' picture).</summary>
    /// <param name="GameSpace">Placed in the game's own title-screen space (512 x 448 over a 4:3 box of the full picture
/// height) rather than over Title Bars' picture frame: the BBS's and RANKING's own text routines use it.</param>
    /// <param name="Scale">In the game's space: the texts drawn this much bigger than they're captured (the window's
    /// own routine scales them).</param>
    /// <param name="ShiftY">In the game's space: the texts drawn this many units lower than they're captured.</param>
    /// <param name="Centred">In the game's space: each line centred where the game's (its font fixed-width, 8 units a
    /// character times the scale) is, as the HD font's lines are narrower.</param>
    internal readonly record struct SharpWindow(string Name, string Key, int StackArgs, bool Title, bool GameSpace = false,
        float Scale = 1f, float ShiftY = 0f, bool Centred = false);

    /// <summary>The bits of SharpOffMask for the screens before login (Login, keyboard, character creation, BBS...).</summary>
    internal static int TitleSharpMask => SharpWindows.Select((w, i) => w.Title ? 1 << i : 0).Aggregate(0, (a, b) => a | b);

    internal static readonly SharpWindow[] SharpWindows =
    {
        new("Discard quantity", "Choose how many to d", 0, false),
        new("Trade", "Trade OKOffer OKRevi", 0, false),
        new("Treasure Dungeon exchange", "Exchange:ItemQuantit", 0, false),
        new("Hungry Grunty", "KEY ITEMSHUNGRY GRUN", 0, false),
        new("Treasure maps list", "No revealed Treasure", 0, false),
        new("Treasure map", "Element:EarthWaterFi", 2, false),
        new("Notification", "No recent items.", 0, false),
        new("Target box (name, HP / SP, Interact)", "Physical Tol.Magic T", 1, false),
        new("Login", "Username:Password:Ne", 3, true),
        new("On-screen keyboard", "OKCancelxskeybo0TEX_", 0, true),
        // The name step: placed over the game's full-height 4:3 title space too (measured: its hint 34 px too low at
        // 1920 x 1080 over Title Bars' picture).
        new("Character creation", "Character name:Is th", 0, true, true),
        // Placed by the game over its full-height 4:3 title space (its rows 20 units apart line up with their bars).
        new("Point allocation", "PointsP. Atk   Def  ", 0, true, true),
        // The title menu's BBS (every page: boards, thread list, a thread) and RANKING. Their own texts go through their
        // own text routines (StackTexts below), which feed the capture while it is on.
        new("BBS", "Select a board.Selec", 0, true, true),
        new("RANKING", "RefreshBack", 0, true, true),
        // Character creation's first step (the class hexagons): its description bar's lines are its own strings (a table
        // of them, which its function points at). Last in the list, so the settings' bits of the windows before it stay.
        // Its bar draws them 1.2 times their size and 52.5 units below where they're captured (measured at 1920 x 1080).
        new("Class selection", "Twin Blade: Swift, v", 0, true, true, 1.2f, 52.5f, true),
    };

    /// <summary>A screen's own text routine that takes its place on the stack (not the layout the shared text function
    /// gets): found by its start (whose frame fixes where the arguments are), hooked so its texts join the capture.
    /// Offsets are of the stack on entry. <paramref name="LenAt"/> 0: the length is in r9; the drawn length is the
    /// smaller of it and the maximum at <paramref name="MaxAt"/>. <paramref name="RgbAt"/> 0: the game's grey 0x808080;
    /// <paramref name="AlphaAt"/> 0: the alpha is r8b.</summary>
    internal readonly record struct StackText(string Name, string Sig, bool TextInR8, int LenAt, int MaxAt, int XAt, int YAt, int RgbAt, int AlphaAt);

    internal static readonly StackText[] StackTexts =
    {
        // BBS (+0x7667B0 in 0.1.825a, called only by the BBS's draw functions): r9 text, r8b alpha.
        new("BBS texts", "55 41 57 41 56 41 54 56 57 53 48 81 EC 10 01 00 00 48 8D AC 24 80 00 00 00 48 C7 85 88 00 00 00 FE FF FF FF "
            + "4D 89 CC 45 89 C6 48 89 D6 48 89 CF 41 B8 00 10 00 00 BA 08 00 00 00 E8 ?? ?? ?? ?? 48 85 C0 0F 84 ?? ?? ?? ?? "
            + "8B 9D 20 01 00 00 4C 8B BD 10 01 00 00 48 8B 95 08 01 00 00 F3 0F 10 85 00 01 00 00 F3 0F 10 8D F8 00 00 00 "
            + "48 8B 8D F0 00 00 00", false, 0x28, 0x40, 0x30, 0x38, 0x58, 0),
        // RANKING (+0x7BF670, called only by RANKING's draw function): r8 text, r9 length.
        new("RANKING texts", "55 41 57 41 56 56 57 53 48 81 EC 08 01 00 00 48 8D AC 24 80 00 00 00 48 C7 85 80 00 00 00 FE FF FF FF "
            + "4D 89 CE 4C 89 C3 48 89 D6 48 89 CF 41 B8 00 10 00 00 BA 08 00 00 00 E8 ?? ?? ?? ?? 48 85 C0 0F 84 ?? ?? ?? ?? "
            + "4C 8B BD 08 01 00 00 48 8B 8D F8 00 00 00 8B 95 F0 00 00 00 F3 0F 10 85 E8 00 00 00 F3 0F 10 8D E0 00 00 00",
            true, 0, 0x40, 0x28, 0x30, 0, 0x38),
    };

    /// <summary>The cave at the start of a <see cref="StackText"/> routine: while a capture is on (slot+2), the text, its
    /// place and colour are added to the capture area (as the text cave does) and it returns without drawing (its
    /// callers read no result); otherwise the routine runs as it was.</summary>
    internal static byte[] BuildStackTextCave(long at, long slot, long fn, StackText t)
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
        a.B(0x8B, 0x44, 0x24, (byte)t.XAt);              // mov eax, [rsp+x]
        a.B(0x41, 0x89, 0x02);                           // mov [r10], eax
        a.B(0x8B, 0x44, 0x24, (byte)t.YAt);              // mov eax, [rsp+y]
        a.B(0x41, 0x89, 0x42, 0x04);                     // mov [r10+4], eax
        a.B(0x41, 0xC7, 0x42, 0x08).I32(0x3F800000);     // mov dword [r10+8], 1.0f   (scale)
        if (t.RgbAt != 0)
        {
            a.B(0x8B, 0x44, 0x24, (byte)t.RgbAt);        // mov eax, [rsp+rgb]
            a.B(0x25).I32(0xFFFFFF);                     // and eax, 0xFFFFFF
        }
        else
            a.B(0xB8).I32(0x808080);                     // mov eax, 0x808080
        if (t.AlphaAt != 0)
            a.B(0x44, 0x0F, 0xB6, 0x5C, 0x24, (byte)t.AlphaAt);  // movzx r11d, byte [rsp+alpha]
        else
            a.B(0x45, 0x0F, 0xB6, 0xD8);                 // movzx r11d, r8b
        a.B(0x41, 0xC1, 0xE3, 0x18);                     // shl r11d, 24
        a.B(0x44, 0x09, 0xD8);                           // or eax, r11d
        a.B(0x41, 0x89, 0x42, 0x0C);                     // mov [r10+0xC], eax        (colour, rgba)
        a.B(0x66, 0x41, 0xC7, 0x42, 0x10, 0x00, 0x00);   // mov word [r10+0x10], 0    (flags)
        if (t.LenAt != 0)
            a.B(0x48, 0x8B, 0x44, 0x24, (byte)t.LenAt);  // mov rax, [rsp+len]
        else
            a.B(0x4C, 0x89, 0xC8);                       // mov rax, r9
        a.B(0x4C, 0x8B, 0x5C, 0x24, (byte)t.MaxAt);      // mov r11, [rsp+max]
        var below = a.NewLabel();
        a.B(0x4C, 0x39, 0xD8);                           // cmp rax, r11
        a.Jcc(0x86, below);                              // jbe below
        a.B(0x4C, 0x89, 0xD8);                           // mov rax, r11
        a.Mark(below);
        a.B(0x48, 0x83, 0xF8, CapText);                  // cmp rax, max text
        var fits = a.NewLabel();
        a.Jcc(0x86, fits);                               // jbe fits
        a.B(0xB8).I32(CapText);                          // mov eax, max text
        a.Mark(fits);
        a.B(0x41, 0x89, 0x42, 0x14);                     // mov [r10+0x14], eax
        if (t.TextInR8)
            a.B(0x4C, 0x89, 0xC2);                       // mov rdx, r8
        else
            a.B(0x4C, 0x89, 0xCA);                       // mov rdx, r9
        a.B(0x31, 0xC9);                                 // xor ecx, ecx
        var loop = a.Here();
        a.B(0x39, 0xC1);                                 // cmp ecx, eax
        a.Jcc(0x83, skip);                               // jae skip
        a.B(0x44, 0x8A, 0x1C, 0x0A);                     // mov r11b, [rdx+rcx]
        a.B(0x45, 0x88, 0x5C, 0x0A, 0x18);               // mov [r10+rcx+0x18], r11b
        a.B(0xFF, 0xC1);                                 // inc ecx
        a.JmpTo(loop);
        a.Mark(skip);
        a.B(0xC3);                                       // ret                       (not drawn)
        a.Mark(run);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(fn + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    // The sharp buffer: [0] frame tag the caves saw, [1] UI Suite's frame tag (one a frame), [2] calls left (set each
    // frame by UI Suite; each capture takes one), [4] capture start count, [8] end count, [0xC] texts in it,
    // [0x10 + w*4] window w's texts this frame (u16 first, u16 end), [0x100 + w*2] its captures (u16),
    // [0x180 + w] window w on, [0x1C0 + w] the frame tag of window w's range, records at [0x200 + i*CapSize] in the
    // capture layout.
    internal const int SharpBytes = 0x8000, SharpRange = 0x10, SharpCount = 0x100, SharpOn = 0x180, SharpTag = 0x1C0, SharpBase = 0x200;
    /// <summary>[SharpRcx + w*8]: window w's rcx (its state) the last time the game called it; [SharpHide + w]: its panels,
    /// bars and labels are skipped too while it is captured (a window UI Suite draws whole, like Hungry Grunty's).</summary>
    internal const int SharpRcx = 0x60, SharpHide = 0x1E0;
    /// <summary>[SharpGruntyBox]: calls of Hungry Grunty's text window (its words, its question) left to skip while UI
    /// Suite draws Grunty; [SharpGruntyBox + 1]: times the game drew it with lines (skipped or not; its texts are only
    /// good while this moves, the game leaves them behind).</summary>
    internal const int SharpGruntyBox = 0x1F0;
    /// <summary>The same for Mistral's text window (its words).</summary>
    internal const int SharpMistralBox = 0x1F2;
    /// <summary>[SharpRdx + w*8]: window w's rdx the last time the game called it (character creation's CLASS takes its
    /// state there), in the buffer's last 0x100 bytes, past the records.</summary>
    internal const int SharpRdx = SharpBytes - 0x100;
    internal const int SharpMax = (SharpRdx - SharpBase) / CapSize;
    private byte* _sharp;
    private int[] _sharpSites = Array.Empty<int>();
    private readonly bool[] _sharpHooked = new bool[SharpWindows.Length];
    private readonly CodePatch?[] _sharpPatch = new CodePatch?[SharpWindows.Length];
    private readonly bool[] _sharpFound = new bool[SharpWindows.Length];
    private readonly bool[] _sharpRefused = new bool[SharpWindows.Length];
    private readonly long[] _sharpUnwantedSince = new long[SharpWindows.Length];
    private long _sharpSyncAt, _sharpRetryAt;
    private ScreenSites? _sharpFrom;

    /// <summary>Whether window w's sharp text (or what else reads it, Hungry Grunty's) is wanted now: only those are
    /// hooked, and one switched off is let go after a few seconds, so its live patch goes back to ChaosGate's shared
    /// pool. Null: all of them.</summary>
    public Func<int, bool>? SharpWanted;
    public string SharpStatus { get; private set; } = "";

    private void SharpBuffer()
    {
        if (_sharp != null)
            return;
        const string key = "UiMenu.Sharp";
        if (AppDomain.CurrentDomain.GetData(key) is long x && x != 0)
            _sharp = (byte*)x;
        else
        {
            _sharp = (byte*)NativeMemory.AllocZeroed(SharpBytes);
            AppDomain.CurrentDomain.SetData(key, (long)_sharp);
        }
    }

    /// <summary>The function that points at <paramref name="text"/> (found once in .rdata), back to its start (int3
    /// padding, then push rbp; push r15; push r14); -1 when not exactly one. When no code points at the text itself but
    /// one table in .rdata does (character creation's class descriptions: { text, length } pairs, the key the first),
    /// the function that points at that table.</summary>
    internal static int FindByText(byte[] code, byte[] rdata, int rdataDelta, byte[] text)
    {
        var at = rdata.AsSpan().IndexOf(text);
        if (at < 0 || rdata.AsSpan(at + 1).IndexOf(text) >= 0)
            return -1;
        var found = FindByRef(code, rdataDelta + at);
        if (found >= 0 || RdataVa(code, rdataDelta) is not { } rdataVa)
            return found;
        // The table: the text's address (the client's own, as it is in memory) once in .rdata, 8-byte aligned.
        Span<byte> ptr = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(ptr, rdataVa + at);
        var t = rdata.AsSpan().IndexOf(ptr);
        if (t < 0 || (t & 7) != 0 || rdata.AsSpan(t + 1).IndexOf(ptr) >= 0)
            return -1;
        return FindByRef(code, rdataDelta + t);
    }

    /// <summary>Where .rdata is in memory (the client's base plus its rva): the code is read from the running client
    /// (the main module), so its pointers are where it was loaded.</summary>
    private static long? RdataVa(byte[] code, int rdataDelta)
    {
        try
        {
            using var p = System.Diagnostics.Process.GetCurrentProcess();
            var m = p.MainModule;
            if (m == null)
                return null;
            Span<byte> head = stackalloc byte[0x400];
            if (!ReadOwn(m.BaseAddress, head))
                return null;
            var pe = BinaryPrimitives.ReadInt32LittleEndian(head[0x3C..]);
            int sections = BinaryPrimitives.ReadUInt16LittleEndian(head[(pe + 6)..]), opt = BinaryPrimitives.ReadUInt16LittleEndian(head[(pe + 20)..]);
            for (var i = 0; i < sections; i++)
            {
                var s = pe + 24 + opt + 40 * i;
                if (s + 40 > head.Length)
                    break;
                if (head.Slice(s, 6).SequenceEqual(".text\0"u8))
                {
                    var textRva = BinaryPrimitives.ReadInt32LittleEndian(head[(s + 12)..]);
                    return (long)m.BaseAddress + textRva + rdataDelta;
                }
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static unsafe bool ReadOwn(nint at, Span<byte> into)
    {
        new ReadOnlySpan<byte>((void*)at, into.Length).CopyTo(into);
        return true;
    }

    /// <summary>The function (its start, as <see cref="FindByText"/>) with a rip-relative lea of <paramref name="target"/>
    /// (an offset from .text's start); -1 when none or more than one.</summary>
    private static int FindByRef(byte[] code, int target)
    {
        var found = -1;
        for (var o = 0; o + 7 <= code.Length; o++)
        {
            if (code[o] is not (0x48 or 0x4C) || code[o + 1] != 0x8D || (code[o + 2] & 0xC7) != 5
                || o + 7 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 3)) != target)
                continue;
            for (var f = o & ~0xF; f > 0 && o - f < 0x10000; f -= 0x10)
            {
                if (code[f - 1] == 0xCC && code.AsSpan(f, Prologue.Length).SequenceEqual(Prologue))
                {
                    if (found >= 0 && found != f)
                        return -1;
                    found = f;
                    break;
                }
            }
        }
        return found;
    }

    /// <summary>Sharp sites: every sharp window's function, then every <see cref="StackTexts"/> routine (rva, 0 when not
    /// found), in catalog order.</summary>
    internal static int[] FindSharp(byte[] code, int textRva, byte[]? rdata, int rdataRva)
    {
        var r = new int[SharpSites];
        if (rdata != null)
            for (var i = 0; i < SharpWindows.Length; i++)
            {
                var f = FindByText(code, rdata, rdataRva - textRva, System.Text.Encoding.ASCII.GetBytes(SharpWindows[i].Key));
                r[i] = f > 0 ? textRva + f : 0;
            }
        for (var i = 0; i < StackTexts.Length; i++)
        {
            var hits = MenuHook.Scan(code, StackTexts[i].Sig, 2);
            r[SharpWindows.Length + i] = hits.Count == 1 ? textRva + hits[0] : 0;
        }
        return r;
    }

    internal static int SharpSites => SharpWindows.Length + StackTexts.Length;

    /// <summary>The cave at the start of sharp window <paramref name="w"/>'s function. While UI Suite asks for sharp
    /// text (calls left), the window is on and no other capture is under way: the game's function is called with text
    /// capture on; then the texts it added to the shared capture area are copied to the sharp buffer (after this
    /// frame's others; the first capture of a new frame empties it) and the shared count is put back. Otherwise the
    /// game's function runs as it was.</summary>
    internal static byte[] BuildSharpCave(long at, long slot, long sharp, long fn, int w, int stackArgs)
    {
        var a = new Asm(at);
        var run = a.NewLabel();
        var call = a.NewLabel();
        var keep = a.NewLabel();
        var none = a.NewLabel();
        var fits = a.NewLabel();
        var frame = 0x30 + 8 * stackArgs;                // args, saved count, saved result
        if (frame % 16 != 8)
            frame += 8;
        var savedCount = 0x20 + 8 * stackArgs;
        var savedResult = savedCount + 8;
        var shown = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x49, 0xBA).I64(sharp);                      // mov r10, sharp
        a.B(0x49, 0x89, 0x8A).I32(SharpRcx + w * 8);     // mov [r10+rcx+w*8], rcx    (its state, always)
        a.B(0x49, 0x89, 0x92).I32(SharpRdx + w * 8);     // mov [r10+rdx+w*8], rdx    (its second argument, always)
        if (w == LoginWindow)
        {
            // The login box: its fields (r8), its focused row (r9), Reset Password and Confirm (its 6th and 7th
            // arguments), and a count of its calls (always, captured or not).
            a.B(0x4D, 0x89, 0x82).I32(LoginR8);          // mov [r10+r8], r8
            a.B(0x4D, 0x89, 0x8A).I32(LoginR9);          // mov [r10+r9], r9
            a.B(0x48, 0x8B, 0x44, 0x24, 0x30);           // mov rax, [rsp+0x30]
            a.B(0x49, 0x89, 0x82).I32(LoginArg6);        // mov [r10+arg6], rax
            a.B(0x48, 0x8B, 0x44, 0x24, 0x38);           // mov rax, [rsp+0x38]
            a.B(0x49, 0x89, 0x82).I32(LoginArg7);        // mov [r10+arg7], rax
            a.B(0x41, 0xFF, 0x82).I32(LoginCalls);       // inc dword [r10+calls]
        }
        a.B(0x41, 0x80, 0x7A, 0x02, 0x00);               // cmp byte [r10+2], 0       (calls left)
        a.Jcc(0x84, run);
        a.B(0x41, 0x80, 0xBA).I32(SharpOn + w).B(0x00);  // cmp byte [r10+on+w], 0
        a.Jcc(0x84, run);
        a.B(0x41, 0x80, 0x7B, CapFlag, 0x00);            // cmp byte [r11+2], 0       (another capture under way)
        a.Jcc(0x85, run);
        a.B(0x41, 0xFE, 0x4A, 0x02);                     // dec byte [r10+2]
        a.B(0x41, 0xFF, 0x42, 0x04);                     // inc dword [r10+4]         (sharp capture start, before any change)
        a.B(0x41, 0x8A, 0x42, 0x01);                     // mov al, [r10+1]           (UI Suite's frame)
        a.B(0x41, 0x3A, 0x02);                           // cmp al, [r10]
        a.Jcc(0x84, keep);
        a.B(0x41, 0x88, 0x02);                           // mov [r10], al             (a new frame: empty it)
        a.B(0x41, 0xC7, 0x42, 0x0C).I32(0);              // mov dword [r10+0xC], 0
        a.Mark(keep);
        a.B(0x41, 0x88, 0x82).I32(SharpTag + w);         // mov [r10+tag+w], al       (this window's texts are this frame's)
        a.B(0x41, 0x8B, 0x42, 0x0C);                     // mov eax, [r10+0xC]
        a.B(0x66, 0x41, 0x89, 0x42, (byte)(SharpRange + w * 4));      // mov [r10+range], ax
        a.B(0x41, 0xFF, 0x43, CapStart);                 // inc dword [r11+capstart]  (the shared area is in use)
        a.B(0x41, 0x8B, 0x43, CapCount);                 // mov eax, [r11+count]
        a.B(0x48, 0x81, 0xEC).I32(frame);                // sub rsp, frame
        a.B(0x48, 0x89, 0x84, 0x24).I32(savedCount);     // mov [rsp+saved], rax
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x01);            // mov byte [r11+2], 1       (texts held back)
        a.B(0x41, 0x80, 0xBA).I32(SharpHide + w).B(0x00); // cmp byte [r10+hide+w], 0
        a.Jcc(0x84, shown);
        a.B(0x41, 0xC6, 0x83).I32(ShopSprites).B(0x01);  // mov byte [r11+sprites], 1 (its panels too)
        a.Mark(shown);
        for (var i = 0; i < stackArgs; i++)
        {
            a.B(0x48, 0x8B, 0x84, 0x24).I32(frame + 0x28 + i * 8);   // mov rax, [rsp+frame+0x28+i*8]
            a.B(0x48, 0x89, 0x84, 0x24).I32(0x20 + i * 8);           // mov [rsp+0x20+i*8], rax
        }
        a.B(0xE8); a.Rel32(call);                        // call the game's function
        a.B(0x48, 0x89, 0x84, 0x24).I32(savedResult);    // mov [rsp+result], rax
        a.B(0x49, 0xBB).I64(slot);                       // mov r11, slot
        a.B(0x49, 0xBA).I64(sharp);                      // mov r10, sharp
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x00);            // mov byte [r11+2], 0
        a.B(0x41, 0xC6, 0x83).I32(ShopSprites).B(0x00);  // mov byte [r11+sprites], 0 (no other capture was under way)
        a.B(0x56, 0x57);                                 // push rsi; push rdi
        a.B(0x41, 0x8B, 0x4B, CapCount);                 // mov ecx, [r11+count]      (after)
        a.B(0x8B, 0x84, 0x24).I32(savedCount + 16);      // mov eax, [rsp+saved+16]   (before)
        a.B(0x29, 0xC1);                                 // sub ecx, eax              (texts it added)
        a.Jcc(0x8E, none);                               // jle none
        a.B(0x41, 0x89, 0x43, CapCount);                 // mov [r11+count], eax      (the shared count put back)
        a.B(0x41, 0x8B, 0x52, 0x0C);                     // mov edx, [r10+0xC]
        a.B(0x41, 0xB8).I32(SharpMax);                   // mov r8d, max
        a.B(0x41, 0x29, 0xD0);                           // sub r8d, edx              (room left)
        a.B(0x44, 0x39, 0xC1);                           // cmp ecx, r8d
        a.Jcc(0x8E, fits);                               // jle fits
        a.B(0x44, 0x89, 0xC1);                           // mov ecx, r8d
        a.Mark(fits);
        a.B(0x85, 0xC9);                                 // test ecx, ecx
        a.Jcc(0x8E, none);                               // jle none
        a.B(0x41, 0x01, 0x4A, 0x0C);                     // add [r10+0xC], ecx
        a.B(0x6B, 0xC0, CapSize);                        // imul eax, eax, size
        a.B(0x49, 0x8D, 0xB4, 0x03).I32(CapBase);        // lea rsi, [r11+rax+base]
        a.B(0x6B, 0xD2, CapSize);                        // imul edx, edx, size
        a.B(0x49, 0x8D, 0xBC, 0x12).I32(SharpBase);      // lea rdi, [r10+rdx+sharpbase]
        a.B(0x6B, 0xC9, CapSize);                        // imul ecx, ecx, size
        a.B(0xF3, 0xA4);                                 // rep movsb
        a.Mark(none);
        a.B(0x5F, 0x5E);                                 // pop rdi; pop rsi
        a.B(0x41, 0x8B, 0x42, 0x0C);                     // mov eax, [r10+0xC]
        a.B(0x66, 0x41, 0x89, 0x42, (byte)(SharpRange + w * 4 + 2));  // mov [r10+range+2], ax
        a.B(0x41, 0x8B, 0x42, 0x04);                     // mov eax, [r10+4]
        a.B(0x41, 0x89, 0x42, 0x08);                     // mov [r10+8], eax          (sharp capture end)
        a.B(0x45, 0x8B, 0x53, CapStart);                 // mov r10d, [r11+capstart]
        a.B(0x45, 0x89, 0x53, CapEnd);                   // mov [r11+capend], r10d
        a.B(0x49, 0xBA).I64(sharp);                      // mov r10, sharp
        a.B(0x66, 0x41, 0xFF, 0x82).I32(SharpCount + w * 2);          // inc word [r10+count+w]
        a.B(0x48, 0x8B, 0x84, 0x24).I32(savedResult);    // mov rax, [rsp+result]
        a.B(0x48, 0x81, 0xC4).I32(frame);                // add rsp, frame
        a.B(0xC3);                                       // ret
        a.Mark(run);
        a.Mark(call);
        a.B(MenuHook.Displaced);                         // push rbp; push r15; push r14
        a.Jmp(fn + MenuHook.Displaced.Length);
        return a.ToArray();
    }

    private void HookSharp(ScreenSites s)
    {
        SharpBuffer();
        var sites = s.Sharp ?? Array.Empty<int>();
        _sharpSites = sites;
        _sharpFrom = s;
        for (var w = 0; w < SharpWindows.Length; w++)
        {
            // 0: not found; SharpUnknown: shared by a plugin without this window and not looked up (late hand-off).
            _sharpFound[w] = w < sites.Length && sites[w] > 0;
            _sharpRefused[w] = false;
            _sharpUnwantedSince[w] = 0;
            if (_sharpFound[w] && (SharpWanted?.Invoke(w) ?? true))
                HookSharpWindow(w);
        }
        // The screens' own text routines: without one, its screen's texts stay the game's (drawn as before).
        var missing = new List<string>();
        for (var i = 0; i < StackTexts.Length; i++)
        {
            var rva = SharpWindows.Length + i < sites.Length ? sites[SharpWindows.Length + i] : 0;
            _stackHooked[i] = rva != 0 && HookStackText(i, rva);
            if (!_stackHooked[i])
                missing.Add(StackTexts[i].Name + (rva == 0 ? " not found" : " not hooked"));
        }
        _stackMissing = missing.Count > 0 ? "; " + string.Join(", ", missing) + " (those stay the game's)" : "";
        SharpStatusNow();
        _ctx?.Log.Info("sharp game text: " + SharpStatus);
        FindGrunty(s);
        FindMistral(s);
        FindCreate();
    }

    private string _stackMissing = "";

    /// <summary>Hooks window w's text draw; false when its code isn't as expected or ChaosGate refused (the overlay's
    /// live patches used up by other plugins, most likely).</summary>
    private bool HookSharpWindow(int w)
    {
        if (_ctx == null || _sharpHooked[w] || !_sharpFound[w])
            return _sharpHooked[w];
        var at = _mem.ImageBase + _sharpSites[w];
        var head = new byte[MenuHook.Displaced.Length];
        if (((long)at & 7) > 8 - MenuHook.Displaced.Length || _mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
        {
            _sharpRefused[w] = true;
            return false;
        }
        long slot = (long)_slot, sharp = (long)_sharp;
        // The login box: its password row is fenced off first, or the window isn't hooked at all.
        if (w == LoginWindow && (!LoginRoom || !FenceLoginPassword(at)))
        {
            _sharpRefused[w] = true;
            return false;
        }
        var win = w;
        var cave = _ctx.Memory.WriteCodeCave("menusharp" + w, 512, c => BuildSharpCave(c, slot, sharp, (long)at, win, SharpWindows[win].StackArgs));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        _sharpRefused[w] = p == null;
        if (p == null)
        {
            if (w == LoginWindow)
                UnfenceLoginPassword();
            return false;
        }
        _sharpPatch[w] = p;
        _sharpHooked[w] = true;
        return true;
    }

    private void UnhookSharpWindow(int w)
    {
        if (!_sharpHooked[w])
            return;
        SharpHidePanels(w, false);
        _sharpPatch[w]?.Dispose();
        _sharpPatch[w] = null;
        _sharpHooked[w] = false;
        if (w == LoginWindow)
            UnfenceLoginPassword();
    }

    // ---- The login box's password row ----------------------------------------------------------------------------

    /// <summary>The sharp window that is the login box.</summary>
    internal static readonly int LoginWindow = Array.FindIndex(SharpWindows, x => x.Name == "Login");

    /// <summary>
    /// The login box draws its two rows (Username, then Password; in Reset Password "New pass" / "Confirm") in one loop,
    /// each with two calls of one routine: the row's label, then the field's text (the password as '*'s). Its loop keeps
    /// the row's number + 1 in its frame. Offsets are from the login function's start (client 0.1.825a); each is checked
    /// before anything is changed, so another client is refused rather than guessed.
    /// </summary>
    internal readonly record struct LoginLayout(string Client, (int At, byte[] Code)[] Checks, int[] RowCalls, int RowAt);

    /// <summary>The known layouts, each checked whole (the first that fits is used): Checks, the row's label and field
    /// text calls (call rel32, both of the same routine), and where the loop keeps the row's number + 1 (rbp-relative).</summary>
    internal static readonly LoginLayout[] LoginLayouts =
    {
        new("0.1.825a", new (int, byte[])[]
        {
            (0x466, new byte[] { 0xC6, 0x85, 0xD8, 0x06, 0x00, 0x00, 0x01 }),   // mov byte [rbp+0x6D8], 1   (row 1 is the password row)
            (0x503, new byte[] { 0x48, 0x83, 0xF8, 0x02 }),                     // cmp rax, 2                (two rows)
            (0x50D, new byte[] { 0x48, 0x8D, 0x48, 0x01 }),                     // lea rcx, [rax+1]
            (0x511, new byte[] { 0x48, 0x89, 0x8D, 0x70, 0x06, 0x00, 0x00 }),   // mov [rbp+0x670], rcx      (row + 1)
        }, new[] { 0x593, 0x608 }, 0x670),
        new("0.1.825a_1", new (int, byte[])[]
        {
            (0x382, new byte[] { 0xC6, 0x85, 0xB8, 0x06, 0x00, 0x00, 0x01 }),   // mov byte [rbp+0x6B8], 1
            (0x410, new byte[] { 0x48, 0x83, 0xF8, 0x02 }),                     // cmp rax, 2
            (0x41A, new byte[] { 0x48, 0x8D, 0x58, 0x01 }),                     // lea rbx, [rax+1]
            (0x41E, new byte[] { 0x48, 0x89, 0x9D, 0x50, 0x06, 0x00, 0x00 }),   // mov [rbp+0x650], rbx      (row + 1)
        }, new[] { 0x494, 0x4FC }, 0x650),
    };

    /// <summary>The password row's value at the layout's RowAt.</summary>
    internal const int LoginPasswordRow = 2;

    /// <summary>The login box's arguments, saved in the sharp buffer by its cave each call: [LoginR8] its fields,
    /// [LoginR9] its focused row (low byte), [LoginArg6] / [LoginArg7] Reset Password / its Confirm (low byte),
    /// [LoginCalls] its calls (u32).</summary>
    internal const int LoginR8 = 0xE0, LoginR9 = 0xE8, LoginArg6 = 0xF0, LoginArg7 = 0xF8, LoginCalls = 0x170;
    /// <summary>Those places are free only while there are at most 16 sharp windows (window states end at 0x60 + 16*8,
    /// capture counts at 0x100 + 16*2).</summary>
    internal static bool LoginRoom => SharpWindows.Length <= 16;

    /// <summary>The login box's fields (its 3rd argument; client 0.1.825a): the username (text, length), the password's
    /// length (only that: the count of '*'s the game shows), the status line (text, length), whether the player count is
    /// known and the count, and its busy flag (no caret while set). Nothing else in it is read: not the password.</summary>
    internal const int LoginUserPtr = 0x08, LoginUserLen = 0x10, LoginStarCount = 0x28, LoginStatusPtr = 0x38,
        LoginStatusLen = 0x40, LoginPlayersKnown = 0x48, LoginPlayers = 0x4C, LoginBusy = 0x50;

    /// <summary>What the login box shows, as read from its fields (see <see cref="ReadLogin"/>).</summary>
    internal readonly record struct LoginView(string User, int Stars, string Status, int Players, bool Busy, int Focus,
        bool Reset, bool Confirm, uint Calls);

    /// <summary>The login box's calls so far (0 while it isn't hooked or hasn't been drawn).</summary>
    public uint LoginCallCount => _sharp == null ? 0 : Volatile.Read(ref *(uint*)(_sharp + LoginCalls));

    /// <summary>Reads what the login box shows: the username, the number of '*'s (the password's length, never its
    /// characters), the status line, the player count, the focused row. False when it hasn't been drawn or a field
    /// can't be read.</summary>
    public bool ReadLogin(out LoginView v)
    {
        v = default;
        if (_sharp == null || LoginWindow < 0 || !_sharpHooked[LoginWindow])
            return false;
        var calls = LoginCallCount;
        var box = (nint)(*(long*)(_sharp + LoginR8));
        if (calls == 0 || box == 0)
            return false;
        var q = new byte[8];
        long Q(int off) => _mem.ReadBytes(box + off, q) == 8 ? BinaryPrimitives.ReadInt64LittleEndian(q) : -1;
        string Str(long ptr, long len, int max)
        {
            if (ptr <= 0 || len <= 0)
                return "";
            var b = new byte[Math.Min(len, max)];
            return _mem.ReadBytes((nint)ptr, b) == b.Length ? System.Text.Encoding.UTF8.GetString(b) : "";
        }
        long userPtr = Q(LoginUserPtr), userLen = Q(LoginUserLen), stars = Q(LoginStarCount);
        long statusPtr = Q(LoginStatusPtr), statusLen = Q(LoginStatusLen), known = Q(LoginPlayersKnown), busy = Q(LoginBusy);
        if (userLen is < 0 or > 256 || stars is < 0 or > 256 || statusLen is < 0 or > 1024 || known < 0 || busy < 0)
            return false;
        v = new LoginView(Str(userPtr, userLen, 64), (int)stars, Str(statusPtr, statusLen, 160),
            (known & 0xFFFFFFFF) == 1 ? (int)(known >> 32) : -1, (busy & 0xFF) != 0,
            _sharp[LoginR9], _sharp[LoginArg6] != 0, _sharp[LoginArg7] != 0, calls);
        return true;
    }

    /// <summary>[LoginRet]: the password row stub's saved return address (u64; the login box is drawn on one thread).</summary>
    internal const int LoginRet = Extra + 0x78;

    private readonly List<CodePatch> _loginFence = new();

    /// <summary>Why the login box's sharp text is off, when its password row couldn't be fenced off ("" otherwise).</summary>
    public string LoginFenceWhy { get; private set; } = "";

    /// <summary>
    /// The password row's two calls go through a stub: on that row, while a capture is under way, the capture is
    /// switched off for the call and back on after it, so nothing the call draws (its label, the '*'s, at any depth)
    /// ever reaches UI Suite: the game draws that row itself, as always. Other rows, and every call with no capture
    /// under way, go straight to the game's routine. False (and nothing changed) when the code isn't as expected or
    /// ChaosGate refused a patch.
    /// </summary>
    private bool FenceLoginPassword(nint fn)
    {
        if (_ctx == null)
            return false;
        if (_loginFence.Count > 0)
            return true;
        bool Fits(LoginLayout l) => l.Checks.All(c =>
        {
            var got = new byte[c.Code.Length];
            return _mem.ReadBytes(fn + c.At, got) == got.Length && got.AsSpan().SequenceEqual(c.Code);
        });
        var layout = LoginLayouts.FirstOrDefault(Fits);
        if (layout.Checks == null)
        {
            LoginFenceWhy = "the login box's code is not one UI Suite knows (its password row can't be kept out, so it stays the game's)";
            return false;
        }
        long slot = (long)_slot;
        var rowAt = layout.RowAt;
        // Calls a 5-byte patch can't be swapped at in one write (client 0.1.825a_1): the routine's start instead.
        if (layout.RowCalls.Any(off => ((long)(fn + off) & 7) > 3))
            return FenceLoginAtRoutine(fn, layout, slot);
        foreach (var off in layout.RowCalls)
        {
            var at = fn + off;
            var call = new byte[5];
            if (_mem.ReadBytes(at, call) != 5 || call[0] != 0xE8 || ((long)at & 7) > 3)
            {
                LoginFenceWhy = $"the login box's row call at +0x{off:X} isn't as expected (it stays the game's)";
                UnfenceLoginPassword();
                return false;
            }
            var target = (long)at + 5 + BinaryPrimitives.ReadInt32LittleEndian(call.AsSpan(1));
            var cave = _ctx.Memory.WriteCodeCave("loginrow" + off.ToString("X"), 128, c => BuildLoginRowStub(c, slot, target, rowAt));
            var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, call, MenuHook.Call(at, cave));
            if (p == null)
            {
                LoginFenceWhy = "ChaosGate refused the login box's password row patch (its live patches may be used up; see the overlay log)";
                UnfenceLoginPassword();
                return false;
            }
            _loginFence.Add(p);
        }
        LoginFenceWhy = "";
        return true;
    }

    /// <summary>
    /// The fence at the start of the routine both row calls go to, for a client whose call sites can't be patched: its
    /// cave checks the return address (one of the two row calls), the loop's row (the password row) and a capture under
    /// way, and only then runs the routine with the capture off, as <see cref="BuildLoginRowStub"/> does. Every other
    /// call of the routine runs on at once.
    /// </summary>
    private bool FenceLoginAtRoutine(nint fn, LoginLayout layout, long slot)
    {
        long target = 0;
        var rets = new List<long>();
        foreach (var off in layout.RowCalls)
        {
            var call = new byte[5];
            if (_mem.ReadBytes(fn + off, call) != 5 || call[0] != 0xE8)
            {
                LoginFenceWhy = $"the login box's row call at +0x{off:X} isn't as expected (it stays the game's)";
                return false;
            }
            var t = (long)fn + off + 5 + BinaryPrimitives.ReadInt32LittleEndian(call.AsSpan(1));
            if (target != 0 && t != target)
            {
                LoginFenceWhy = "the login box's two row calls go to different routines (it stays the game's)";
                return false;
            }
            target = t;
            rets.Add((long)fn + off + 5);
        }
        var head = new byte[MenuHook.Displaced.Length];
        if ((target & 7) > 8 - MenuHook.Displaced.Length || _mem.ReadBytes((nint)target, head) != head.Length
            || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
        {
            LoginFenceWhy = $"the login box's row routine (+0x{target - _mem.ImageBase:X}) doesn't start as expected (it stays the game's)";
            return false;
        }
        var run = _ctx!.Memory.WriteCodeCave("loginrun1", 32, c =>
        {
            var a = new Asm(c);
            a.B(MenuHook.Displaced);                             // push rbp; push r15; push r14
            a.Jmp(target + MenuHook.Displaced.Length);           // on with the routine
            return a.ToArray();
        });
        var cave = run == 0 ? 0 : _ctx.Memory.WriteCodeCave("loginentry1", 160, c => BuildLoginEntryStub(c, slot, run, layout.RowAt, rets[0], rets[1]));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode((nint)target, head, MenuHook.Jump((nint)target, cave));
        if (p == null)
        {
            LoginFenceWhy = "ChaosGate refused the login box's password row patch (its live patches may be used up, or another plugin has the routine; see the overlay log)";
            return false;
        }
        _loginFence.Add(p);
        _ctx.Log.Info($"login box: password row kept out at its row routine +0x{target - _mem.ImageBase:X}");
        LoginFenceWhy = "";
        return true;
    }

    /// <summary>The cave at the row routine's start (see <see cref="FenceLoginAtRoutine"/>); <paramref name="run"/> runs
    /// the routine (its moved pushes, then on).</summary>
    internal static byte[] BuildLoginEntryStub(long at, long slot, long run, int rowAt, long ret1, long ret2)
    {
        var a = new Asm(at);
        var check = a.NewLabel();
        var direct = a.NewLabel();
        a.B(0x49, 0xBA).I64(ret1);                               // mov r10, the label call's return
        a.B(0x4C, 0x39, 0x14, 0x24);                             // cmp [rsp], r10
        a.Jcc(0x84, check);                                      // je check
        a.B(0x49, 0xBA).I64(ret2);                               // mov r10, the field call's return
        a.B(0x4C, 0x39, 0x14, 0x24);                             // cmp [rsp], r10
        a.Jcc(0x85, direct);                                     // jne direct               (not a login row call)
        a.Mark(check);
        a.B(0x49, 0xBB).I64(slot);                               // mov r11, slot
        a.B(0x48, 0x83, 0xBD).I32(rowAt).B(LoginPasswordRow);    // cmp qword [rbp+row], 2   (rbp: the login function's)
        a.Jcc(0x85, direct);                                     // jne direct
        a.B(0x41, 0x80, 0x7B, CapFlag, 0x00);                    // cmp byte [r11+2], 0       (a capture under way?)
        a.Jcc(0x84, direct);                                     // je direct
        a.B(0x41, 0x5A);                                         // pop r10                   (the login function's return)
        a.B(0x4D, 0x89, 0x93).I32(LoginRet);                     // mov [r11+ret], r10
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x00);                    // mov byte [r11+2], 0       (capture off)
        var rel = run - (at + a.Count + 5);
        if (rel is < int.MinValue or > int.MaxValue)
            throw new InvalidOperationException("cave too far from the code");
        a.B(0xE8).I32((int)rel);                                 // call the routine          (the stack as the game left it)
        a.B(0x49, 0xBB).I64(slot);                               // mov r11, slot
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x01);                    // mov byte [r11+2], 1       (capture back on)
        a.B(0x41, 0xFF, 0xB3).I32(LoginRet);                     // push qword [r11+ret]
        a.B(0xC3);                                               // ret
        a.Mark(direct);
        a.Jmp(run);                                              // the routine as the game called it
        return a.ToArray();
    }

    private void UnfenceLoginPassword()
    {
        foreach (var p in _loginFence)
            p.Dispose();
        _loginFence.Clear();
    }

    /// <summary>The stub a password row call goes through (see <see cref="FenceLoginPassword"/>). Called in place of the
    /// game's routine: the arguments, the stack and rbp are the login function's.</summary>
    internal static byte[] BuildLoginRowStub(long at, long slot, long target, int rowAt)
    {
        var a = new Asm(at);
        var direct = a.NewLabel();
        a.B(0x49, 0xBB).I64(slot);                               // mov r11, slot
        a.B(0x48, 0x83, 0xBD).I32(rowAt).B(LoginPasswordRow); // cmp qword [rbp+row], 2   (the password row?)
        a.Jcc(0x85, direct);                                     // jne direct
        a.B(0x41, 0x80, 0x7B, CapFlag, 0x00);                    // cmp byte [r11+2], 0       (a capture under way?)
        a.Jcc(0x84, direct);                                     // je direct
        a.B(0x41, 0x5A);                                         // pop r10                   (the login function's return)
        a.B(0x4D, 0x89, 0x93).I32(LoginRet);                     // mov [r11+ret], r10
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x00);                    // mov byte [r11+2], 0       (capture off)
        var rel = target - (at + a.Count + 5);
        if (rel is < int.MinValue or > int.MaxValue)
            throw new InvalidOperationException("cave too far from the code");
        a.B(0xE8).I32((int)rel);                                 // call the game's routine   (the stack as the game left it)
        a.B(0x49, 0xBB).I64(slot);                               // mov r11, slot
        a.B(0x41, 0xC6, 0x43, CapFlag, 0x01);                    // mov byte [r11+2], 1       (capture back on)
        a.B(0x41, 0xFF, 0xB3).I32(LoginRet);                     // push qword [r11+ret]
        a.B(0xC3);                                               // ret
        a.Mark(direct);
        a.Jmp(target);                                           // jmp the game's routine
        return a.ToArray();
    }

    private void SharpStatusNow()
    {
        int found = 0, hooked = 0, refused = 0, off = 0;
        for (var w = 0; w < SharpWindows.Length; w++)
        {
            if (!_sharpFound[w])
                continue;
            found++;
            if (_sharpHooked[w])
                hooked++;
            else if (w == LoginWindow && LoginFenceWhy.Length > 0)
                continue;   // not ChaosGate's refusal: its own note ("; Login: ...") says why
            else if (_sharpRefused[w])
                refused++;
            else
                off++;
        }
        SharpStatus = $"{hooked} of {SharpWindows.Length} windows ready"
            + (off > 0 ? $", {off} switched off (not hooked, so they take none of ChaosGate's live patches)" : "")
            + (refused > 0 ? $", {refused} could not be hooked (ChaosGate's live patches, 128 for all plugins together, may be used up by other mods; see the overlay log)" : "")
            + (found < SharpWindows.Length ? $", {SharpWindows.Length - found} not found in this client" : "")
            + _stackMissing
            + (LoginFenceWhy.Length > 0 ? "; Login: " + LoginFenceWhy : "");
    }

    /// <summary>Twice a second: hooks the windows switched on since, lets go of the ones switched off for 3 s (their
    /// live patch goes back to the pool), and tries the refused ones again every 10 s.</summary>
    public void SyncSharp()
    {
        if (_ctx == null || !CanCapture || _sharpFrom is not { } from || SharpWanted is not { } wanted)
            return;
        var now = Environment.TickCount64;
        if (now < _sharpSyncAt)
            return;
        _sharpSyncAt = now + 500;
        var retry = now >= _sharpRetryAt;
        if (retry)
            _sharpRetryAt = now + 10_000;
        var changed = false;
        var gruntyWas = SharpHooked(GruntyWindow);
        var mistralWas = SharpHooked(ExchangeWindow);
        for (var w = 0; w < SharpWindows.Length; w++)
        {
            if (!_sharpFound[w])
                continue;
            if (wanted(w))
            {
                _sharpUnwantedSince[w] = 0;
                if (!_sharpHooked[w] && (!_sharpRefused[w] || retry))
                {
                    var was = _sharpRefused[w];
                    changed |= HookSharpWindow(w) || was != _sharpRefused[w];
                }
            }
            else if (_sharpHooked[w])
            {
                if (_sharpUnwantedSince[w] == 0)
                    _sharpUnwantedSince[w] = now;
                else if (now - _sharpUnwantedSince[w] > 3000)
                {
                    UnhookSharpWindow(w);
                    _sharpUnwantedSince[w] = 0;
                    changed = true;
                }
            }
            else if (_sharpRefused[w])
            {
                _sharpRefused[w] = false;
                changed = true;
            }
        }
        if (!changed)
            return;
        SharpStatusNow();
        _ctx.Log.Info("sharp game text: " + SharpStatus);
        if (gruntyWas != SharpHooked(GruntyWindow))
            FindGrunty(from);
        if (mistralWas != SharpHooked(ExchangeWindow))
            FindMistral(from);
        if (_create == null && _createFind == null || CreateWindows.Any(w => !SharpHooked(w)))
            FindCreate();
    }

    public bool SharpFound(int w) => w >= 0 && w < _sharpFound.Length && _sharpFound[w];

    public bool SharpHooked(int w) => w >= 0 && w < _sharpHooked.Length && _sharpHooked[w];

    /// <summary>Window <paramref name="w"/>'s panels skipped too while it is captured (see SharpHide).</summary>
    public void SharpHidePanels(int w, bool hide)
    {
        if (_sharp != null && w >= 0 && w < SharpWindows.Length)
            Volatile.Write(ref _sharp[SharpHide + w], (byte)(hide ? 1 : 0));
    }

    // ---- Hungry Grunty (its Talk / Feed list, the feed list, Yes / No) ----------------------------------------------
    // Its window function takes its state in rcx: the step at a byte (0 Talk / Feed, 2 the feed list, 3 Yes / No), the
    // cursor, the feed list's first row in view and the Yes / No cursor (qwords), the feed list's length after its
    // pointer. Read from its bar's row: movzx eax, byte [rbx+step]; cmp al, 3; jne; mov r15, [rbx+yesno]; jmp;
    // mov r15, [rbx+cursor]; cmp al, 2; jne; xor eax, eax; sub r15, [rbx+top]; and the list's colours:
    // mov rcx, [rbx+top]; add rcx, r13; mov rdx, [rbx+count].

    internal static readonly int GruntyWindow = Array.FindIndex(SharpWindows, w => w.Name == "Hungry Grunty");
    /// <summary>Character creation's screens with texts of their own (class selection, point allocation, the name).</summary>
    internal static readonly int[] CreateWindows = new[] { "Class selection", "Point allocation", "Character creation" }
        .Select(n => Array.FindIndex(SharpWindows, w => w.Name == n)).ToArray();
    internal static readonly int RankingWindow = Array.FindIndex(SharpWindows, w => w.Name == "RANKING");

    /// <summary>RANKING's list (the categories, or a category's Top 100): its draw function's rdx is the list, with the
    /// cursor at +0x8, the count at +0x78 and the first row in view at +0xA8 (both pages; read from its row loop:
    /// mov rax, [r13+0xa8]; add rax, rsi; cmp rax, [r13+0x78]).</summary>
    public bool ReadRanking(out long cursor, out long top, out long count)
    {
        cursor = top = count = 0;
        var st = SharpArg2(RankingWindow);
        if (st == 0)
            return false;
        Span<byte> q = stackalloc byte[0xB0];
        if (_mem.ReadBytes(st, q) != q.Length)
            return false;
        cursor = BinaryPrimitives.ReadInt64LittleEndian(q[0x8..]);
        count = BinaryPrimitives.ReadInt64LittleEndian(q[0x78..]);
        top = BinaryPrimitives.ReadInt64LittleEndian(q[0xA8..]);
        return count is > 0 and <= 1000 && cursor >= 0 && cursor < count && top >= 0 && top <= cursor;
    }

    /// <summary>The title menu's BBS and RANKING (their own windows' texts), in that order.</summary>
    internal static readonly int[] BoardWindows = new[] { "BBS", "RANKING" }
        .Select(n => Array.FindIndex(SharpWindows, w => w.Name == n)).ToArray();
    private const string SigGruntyBar = "0F B6 83 ?? ?? 00 00 3C 03 75 ?? 4C 8B BB ?? ?? 00 00 EB ?? 4C 8B BB ?? ?? 00 00 3C 02 75 ?? 31 C0 4C 2B BB ?? ?? 00 00";
    private const string SigGruntyCount = "48 8B 8B ?? ?? 00 00 4C 01 E9 48 8B 53 ?? 48 39 D1";
    // Its text window (the Grunty's words, its question) in its state, laid out before it is drawn with the shared text
    // window draw: add rbx, window; mov dword [rsp+0x20], 14.0f (then lea rcx; movabs r9, 0x80..; mov rdx, rbx).
    private const string SigGruntyText = "48 83 C3 ?? C7 44 24 20 00 00 60 41";
    private (int Step, int Cursor, int YesNo, int Top, int Count)? _grunty;
    /// <summary>Its text window's offset in its state, and the return place of its draw call (rva); 0 when not found.</summary>
    private int _gruntyText, _gruntyRet;
    public string GruntyStatus { get; private set; } = "";
    public bool GruntyFound => _grunty != null && SharpHooked(GruntyWindow) && PanelsHidden;

    /// <summary>Tells the box cave where Grunty's words are drawn from (the sharp buffer first, then the return place,
    /// which switches its branch on); 0 switches it off.</summary>
    private void GruntyToBoxCave()
    {
        if (_slot == null)
            return;
        var on = _gruntyRet != 0 && _sharp != null;
        if (!on)
            Volatile.Write(ref *(long*)(_slot + GruntyRetAt), 0L);
        Volatile.Write(ref *(long*)(_slot + GruntySharpAt), on ? (long)_sharp : 0L);
        if (on)
            Volatile.Write(ref *(long*)(_slot + GruntyRetAt), (long)_mem.ImageBase + _gruntyRet);
    }

    private void FindGrunty(ScreenSites s)
    {
        _grunty = null;
        _gruntyText = _gruntyRet = 0;
        GruntyToBoxCave();
        var rva = GruntyWindow >= 0 && GruntyWindow < _sharpSites.Length ? _sharpSites[GruntyWindow] : 0;
        if (rva == 0 || !SharpHooked(GruntyWindow))
        {
            GruntyStatus = "Hungry Grunty's window was not found in this client; it stays the game's (sharp text only)";
            return;
        }
        var code = new byte[0x2000];
        if (_mem.ReadBytes(_mem.ImageBase + rva, code) != code.Length)
        {
            GruntyStatus = "Hungry Grunty's window could not be read; it stays the game's";
            return;
        }
        // The hook's jump is at its start; the patterns are further in.
        var bar = MenuHook.Scan(code, SigGruntyBar, 2);
        var count = MenuHook.Scan(code, SigGruntyCount, 2);
        if (bar.Count != 1 || count.Count != 1)
        {
            GruntyStatus = $"Hungry Grunty's cursor was not found in this client (+0x{rva:X}); it stays the game's (sharp text only)";
            return;
        }
        int I(int at) => BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(at));
        // Its words: the text window and the call of the shared draw after it.
        var text = MenuHook.Scan(code, SigGruntyText, 2);
        if (text.Count == 1 && s.Window != 0)
            for (var o = text[0]; o + 5 < code.Length && o < text[0] + 0x100; o++)
                if (code[o] == 0xE8 && rva + o + 5 + I(o + 1) == s.Window)
                {
                    _gruntyText = code[text[0] + 3];
                    _gruntyRet = rva + o + 5;
                    break;
                }
        var b = bar[0];
        _grunty = (I(b + 3), I(b + 23), I(b + 14), I(b + 36), code[count[0] + 13]);
        GruntyToBoxCave();
        GruntyStatus = $"Hungry Grunty ready (+0x{rva:X}, step +0x{_grunty.Value.Step:X}, cursor +0x{_grunty.Value.Cursor:X}, top +0x{_grunty.Value.Top:X}, "
            + $"yes / no +0x{_grunty.Value.YesNo:X}" + (_gruntyRet != 0 ? $", words +0x{_gruntyText:X} drawn from +0x{_gruntyRet:X})" : "; its words stay the game's)")
            + (PanelsHidden ? "" : ", but the game's panels can't be hidden in this client, so it stays the game's");
        _ctx?.Log.Info(GruntyStatus);
    }

    /// <summary>Hungry Grunty's state the last time the game drew its window: step (0 Talk / Feed, 2 feed list, 3 Yes /
    /// No), cursor, the list's first row in view, the Yes / No cursor and the list's length.</summary>
    /// <summary>Hungry Grunty's words or question (its text window) as the game has them now; false when not showing.</summary>
    public bool ReadGruntyText(out string title, List<string> lines, out float fade)
    {
        title = "";
        lines.Clear();
        fade = 0;
        if (_gruntyText == 0 || _sharp == null)
            return false;
        var st = (nint)Volatile.Read(ref *(long*)(_sharp + SharpRcx + GruntyWindow * 8));
        if (st == 0 || !ReadWindowAtAddress(st + _gruntyText, out title, lines, out fade) || !NpcWindowShowing(st + _gruntyText))
        {
            title = "";
            lines.Clear();
            return false;
        }
        // Old texts left behind (freed and written over) read as broken characters: not its words.
        static bool Bad(string t) => t.Any(c => c == '\uFFFD' || c < ' ');
        if (Bad(title) || lines.Any(Bad))
        {
            title = "";
            lines.Clear();
            return false;
        }
        return true;
    }

    /// <summary>Its words are skipped while UI Suite draws Grunty (calls left; set every frame).</summary>
    public void HideGruntyTextFor(int calls)
    {
        if (_sharp != null && _gruntyRet != 0)
            Volatile.Write(ref _sharp[SharpGruntyBox], (byte)Math.Clamp(calls, 0, 255));
    }

    /// <summary>Times the game drew its words with lines (skipped or not).</summary>
    public byte GruntyTextDrawn => _sharp == null ? (byte)0 : Volatile.Read(ref _sharp[SharpGruntyBox + 1]);
    public bool GruntyTextFound => _gruntyRet != 0;

    /// <summary>The state sharp window <paramref name="w"/>'s function was last called with (its rcx), 0 when none.</summary>
    public nint SharpState(int w) => _sharp == null || w < 0 || w >= SharpWindows.Length ? 0
        : (nint)Volatile.Read(ref *(long*)(_sharp + SharpRcx + w * 8));

    /// <summary>The rdx sharp window <paramref name="w"/>'s function was last called with, 0 when none.</summary>
    public nint SharpArg2(int w) => _sharp == null || w < 0 || w >= SharpWindows.Length ? 0
        : (nint)Volatile.Read(ref *(long*)(_sharp + SharpRdx + w * 8));

    /// <summary>A byte of that state (-1 when it can't be read).</summary>
    public int SharpStateByte(int w, int off)
    {
        var st = SharpState(w);
        Span<byte> one = stackalloc byte[1];
        return st != 0 && _mem.ReadBytes(st + off, one) == 1 ? one[0] : -1;
    }

    internal static readonly int ExchangeWindow = Array.FindIndex(SharpWindows, w => w.Name == "Treasure Dungeon exchange");

    public bool ReadGrunty(out int step, out long cursor, out long top, out long yesNo, out long count)
    {
        step = -1;
        cursor = top = yesNo = count = 0;
        if (_grunty is not { } g || _sharp == null)
            return false;
        var st = (nint)Volatile.Read(ref *(long*)(_sharp + SharpRcx + GruntyWindow * 8));
        if (st == 0)
            return false;
        long Q(int off)
        {
            Span<byte> q = stackalloc byte[8];
            return _mem.ReadBytes(st + off, q) == 8 ? BinaryPrimitives.ReadInt64LittleEndian(q) : long.MinValue;
        }
        Span<byte> one = stackalloc byte[1];
        if (_mem.ReadBytes(st + g.Step, one) != 1)
            return false;
        step = one[0];
        cursor = Q(g.Cursor);
        top = Q(g.Top);
        yesNo = Q(g.YesNo);
        count = Q(g.Count);
        return cursor != long.MinValue && top != long.MinValue && yesNo != long.MinValue && count is >= 0 and < 4096;
    }

    private readonly bool[] _stackHooked = new bool[StackTexts.Length];

    private bool HookStackText(int i, int rva)
    {
        var at = _mem.ImageBase + rva;
        var head = new byte[MenuHook.Displaced.Length];
        if (((long)at & 7) > 8 - MenuHook.Displaced.Length || _mem.ReadBytes(at, head) != head.Length || !head.AsSpan().SequenceEqual(MenuHook.Displaced))
            return false;
        var slot = (long)_slot;
        var t = StackTexts[i];
        var cave = _ctx!.Memory.WriteCodeCave("menustacktext" + i, 192, c => BuildStackTextCave(c, slot, (long)at, t));
        var p = cave == 0 ? null : _ctx.Memory.PatchCode(at, head, MenuHook.Jump(at, cave));
        if (p == null)
            return false;
        _patches.Add(p);
        return true;
    }

    /// <summary>Each frame while UI Suite draws sharp text: a new frame tag, the calls the caves may take, and which
    /// windows are on.</summary>
    public void SharpFrame(Func<int, bool> on)
    {
        if (_sharp == null)
            return;
        for (var w = 0; w < SharpWindows.Length; w++)
            _sharp[SharpOn + w] = (byte)(on(w) ? 1 : 0);
        Volatile.Write(ref _sharp[1], (byte)(_sharp[1] + 1));
        Volatile.Write(ref _sharp[2], 24);
    }

    public void SharpOff()
    {
        if (_sharp != null)
            Volatile.Write(ref _sharp[2], 0);
    }

    public ushort SharpCaptures(int w) => _sharp == null ? (ushort)0 : Volatile.Read(ref *(ushort*)(_sharp + SharpCount + w * 2));

    /// <summary>Window <paramref name="w"/>'s texts from the frame the buffer holds; false (and <paramref name="into"/>
    /// untouched) when they can't be read now: being written, or the buffer has moved on to a frame the window wasn't
    /// drawn in yet. Keep the last good texts then.</summary>
    public bool ReadSharp(int w, List<Text> into)
    {
        if (_sharp == null)
            return false;
        var got = _sharpRead;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var start = Volatile.Read(ref *(uint*)(_sharp + 4));
            if (start != Volatile.Read(ref *(uint*)(_sharp + 8)))
                continue;
            if (Volatile.Read(ref _sharp[SharpTag + w]) != Volatile.Read(ref _sharp[0]))
                return false;
            int first = *(ushort*)(_sharp + SharpRange + w * 4), end = *(ushort*)(_sharp + SharpRange + w * 4 + 2);
            var n = (int)Math.Min(*(uint*)(_sharp + 0xC), (uint)SharpMax);
            got.Clear();
            for (var i = first; i < Math.Min(end, n); i++)
            {
                var e = _sharp + SharpBase + i * CapSize;
                var len = (int)Math.Min(*(uint*)(e + 0x14), (uint)CapText);
                float x = *(float*)e, y = *(float*)(e + 4), sc = *(float*)(e + 8);
                if (!float.IsFinite(x) || !float.IsFinite(y) || len == 0)
                    continue;
                var raw = System.Text.Encoding.UTF8.GetString(new ReadOnlySpan<byte>(e + 0x18, len));
                var t = raw.Trim();
                if (t.Length == 0)
                    continue;
                var scale = float.IsFinite(sc) ? sc : 1f;
                // The game indents with leading spaces (point allocation's "   Def" under "P. Atk"): they become the x
                // they push the text by, at the game font's space advance, since the HD font's spaces are narrower.
                var lead = raw.Length - raw.TrimStart(' ').Length;
                got.Add(new Text(x + lead * GameSpaceAdvance * scale, y, scale, *(uint*)(e + 0xC), *(ushort*)(e + 0x10), t));
            }
            Interlocked.MemoryBarrier();
            if (Volatile.Read(ref *(uint*)(_sharp + 4)) == start)
            {
                into.Clear();
                into.AddRange(got);
                return true;
            }
        }
        return false;
    }

    private readonly List<Text> _sharpRead = new();

    /// <summary>A space in the game's text font, in its 512 x 448 units at scale 1 (measured on point allocation:
    /// "   Def" starts 24 units right of "P. Atk", under its "Atk").</summary>
    internal const float GameSpaceAdvance = 8f;
}
