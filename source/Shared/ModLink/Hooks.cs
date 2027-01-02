using System.Buffers.Binary;
using ChaosGate;

namespace XeroMods.ModLink;

/// <summary>
/// Simple-ModLink's hooks (docs/ModLink.md, part 1): the one way Xero's mods change the game's code.
/// <para><b>Hook the calls, not the function</b> (<see cref="AtCalls"/>): the game's <c>call</c>s to a function are
/// re-aimed at a cave that ends with a jump to the function's own start, so the start stays as the game has it and
/// other mods can still find it and patch it. ChaosGate writes code only inside one aligned 8-byte block (so the game
/// never runs half a write): only the rel32 bytes that change are written, and a call whose changed bytes would cross a
/// block goes to a 5-byte stub in the game's int3 padding (never run, checked still int3) that jumps on to the cave.
/// Patches are taken out in reverse (the call, then its stub), so no call ever lands on an int3.</para>
/// <para>Every hook made here is published in the hook list (<see cref="HookList"/>), and a function another mod of ours
/// already hooks is refused with both names, instead of failing silently.</para>
/// </summary>
internal sealed class CallHooker
{
    private readonly GameMemory _mem;
    private readonly string _owner;
    private readonly Action<string>? _log;
    private byte[]? _text;
    private nint _textAt;

    public CallHooker(GameMemory mem, string owner, Action<string>? log = null) => (_mem, _owner, _log) = (mem, owner, log);

    /// <summary>The game's .text section, read once (dropped by <see cref="Forget"/> to free it).</summary>
    public bool LoadText()
    {
        if (_text != null)
            return true;
        var img = _mem.ImageBase;
        var hdr = new byte[0x1000];
        if (_mem.ReadBytes(img, hdr) != hdr.Length)
            return false;
        var nt = BinaryPrimitives.ReadInt32LittleEndian(hdr.AsSpan(0x3C));
        if (nt is <= 0 or > 0xE00)
            return false;
        int n = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(nt + 6)), opt = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(nt + 20));
        for (var i = 0; i < n && nt + 24 + opt + 40 * i + 40 <= hdr.Length; i++)
        {
            var sh = hdr.AsSpan(nt + 24 + opt + 40 * i);
            int vsize = BinaryPrimitives.ReadInt32LittleEndian(sh[8..]), va = BinaryPrimitives.ReadInt32LittleEndian(sh[12..]);
            if (!sh[..5].SequenceEqual(".text"u8) || vsize is <= 0 or > 0x8000000)
                continue;
            var buf = new byte[vsize];
            if (_mem.ReadBytes(img + va, buf) != buf.Length)
                return false;
            (_text, _textAt) = (buf, img + va);
            return true;
        }
        return false;
    }

    public byte[]? Text => LoadText() ? _text : null;
    public nint TextAt => LoadText() ? _textAt : 0;

    public void Forget() => _text = null;

    /// <summary>Every direct call (E8 rel32) to <paramref name="fn"/> in the game's code.</summary>
    public List<nint> CallsTo(nint fn)
    {
        var list = new List<nint>();
        if (!LoadText())
            return list;
        var code = _text!;
        for (var o = 0; o + 5 <= code.Length; o++)
            if (code[o] == 0xE8 && _textAt + o + 5 + BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(o + 1)) == fn)
                list.Add(_textAt + o);
        return list;
    }

    /// <summary>A jmp rel32 from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static byte[] Jump(nint from, nint to)
    {
        var j = new byte[5];
        j[0] = 0xE9;
        BinaryPrimitives.WriteInt32LittleEndian(j.AsSpan(1), (int)((long)to - ((long)from + 5)));
        return j;
    }

    /// <summary>Points each call in <paramref name="calls"/> (E8 rel32 to <paramref name="fn"/>) at <paramref name="cave"/>:
    /// all or none. Returns the patches (calls before their stubs: dispose them in that order), or null with
    /// <paramref name="why"/> when a call changed, ChaosGate refused one, there was no room for a stub, or another mod of
    /// ours already hooks <paramref name="fn"/>. <paramref name="name"/> is the hook's name in the hook list.</summary>
    public List<CodePatch>? AtCalls(string name, nint fn, IReadOnlyList<nint> calls, nint cave, out string why)
    {
        why = "";
        // Asked first: once another mod has re-aimed the calls, none point at the function any more.
        if (HookList.OwnerOf(fn, _owner) is { } other)
        {
            why = $"{other} already hooks this function ({(long)fn:X}); {_owner} leaves it";
            _log?.Invoke($"ModLink: {name}: {why}");
            return null;
        }
        if (calls.Count == 0 || cave == 0)
        {
            why = calls.Count == 0 ? "no calls to it were found" : "no cave";
            return null;
        }
        var done = new List<CodePatch>();
        List<CodePatch>? Fail()
        {
            foreach (var q in done)
                q.Dispose();
            return null;
        }
        var stubs = 0;
        foreach (var site in calls)
        {
            var rel = new byte[4];
            if (_mem.ReadBytes(site + 1, rel) != 4 || site + 5 + BinaryPrimitives.ReadInt32LittleEndian(rel) != fn)
                { why = "a call changed while hooking (another mod's hook?)"; return Fail(); }
            var to = cave;
            CodePatch? stubPatch = null;
            if (!OneBlock(site, rel, to, out _, out _, out _))
            {
                var stub = FindStub(site, rel, fn);
                if (stub == 0 || _mem.PatchCode(stub, new byte[] { 0xCC, 0xCC, 0xCC, 0xCC, 0xCC }, Jump(stub, cave)) is not { } sp)
                    { why = "no room for a call's stub"; return Fail(); }
                stubPatch = sp;
                stubs++;
                to = stub;
            }
            OneBlock(site, rel, to, out var from, out var count, out var nrel);
            var p = _mem.PatchCode(site + 1 + from, rel[from..(from + count)], nrel[from..(from + count)]);
            if (p == null)
            {
                stubPatch?.Dispose();
                { why = "ChaosGate refused a call's hook"; return Fail(); }
            }
            // The call first, then its stub: taken out in this order, a call never lands on an int3.
            done.Add(p);
            if (stubPatch != null)
                done.Add(stubPatch);
        }
        HookList.Add(_owner, new HookEntry(name, "calls", (long)fn, calls.Select(c => (long)c).ToArray(), (long)cave));
        _log?.Invoke($"ModLink: {name}: hooked at its {calls.Count} calls ({stubs} through a stub); the function's start stays the game's");
        return done;
    }

    /// <summary>Whether re-aiming the call at <paramref name="site"/> to <paramref name="to"/> changes only rel32 bytes
    /// inside one aligned 8-byte block; <paramref name="from"/> is the first changed byte.</summary>
    public static bool OneBlock(nint site, byte[] rel, nint to, out int from, out int count, out byte[] nrel)
    {
        nrel = new byte[4];
        from = count = 0;
        var d = (long)to - ((long)site + 5);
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
        (from, count) = (first, last - first + 1);
        return ((long)site + 1 + first) >> 3 == ((long)site + 1 + last) >> 3;
    }

    /// <summary>Five int3 bytes of padding (after another int3, in one aligned block) that the call at
    /// <paramref name="site"/> can be re-aimed at within one block, nearest the function first; 0 when none.</summary>
    public nint FindStub(nint site, byte[] rel, nint fn)
    {
        if (!LoadText())
            return 0;
        var code = _text!;
        var at = (int)(fn - _textAt);
        for (var dist = 16; dist < 0x1000000; dist++)
            foreach (var o in new[] { at - dist, at + dist })
            {
                if (o < 1 || o + 5 > code.Length || (o & 7) > 3 || code[o - 1] != 0xCC
                    || code[o] != 0xCC || code[o + 1] != 0xCC || code[o + 2] != 0xCC || code[o + 3] != 0xCC || code[o + 4] != 0xCC)
                    continue;
                var stub = _textAt + o;
                var b = new byte[5];
                if (OneBlock(site, rel, stub, out _, out _, out _) && _mem.ReadBytes(stub, b) == 5 && b.All(x => x == 0xCC))
                    return stub;
            }
        return 0;
    }
}

/// <summary>One hook in the hook list: its name, kind ("calls", "entry", "mid"), the function, the sites written, and
/// the cave they lead to (addresses as numbers).</summary>
internal readonly record struct HookEntry(string Name, string Kind, long Function, long[] Sites, long Cave);

/// <summary>
/// The hook list (<c>ModLink.Hooks.v1</c>): every hook each mod has in the game's code, for Mod Tools and for other
/// modders. Plain data only (docs/ModLink.md, "Decided" 2): per owner, <c>ModLink.Hooks.v1.&lt;Owner&gt;</c> is a string
/// array, one line per hook, <c>name|kind|function|site,site...|cave</c> (hex), and <c>ModLink.Hooks.v1.Owners</c> the
/// owners. Anyone may read; each mod writes only its own entry. An owner whose line ModLink hasn't seen refreshed for
/// 2 s by <see cref="Beat"/> (its mod unloaded) is ignored.
/// </summary>
internal static class HookList
{
    public const string Key = "ModLink.Hooks.v1";
    private const string OwnersKey = Key + ".Owners";
    // A lock every copy of this class shares: interned strings are one object per process, across plugin load contexts.
    private static readonly object Gate = string.Intern(Key);

    private static string OwnerKey(string owner) => Key + "." + owner;
    private static string TickKey(string owner) => Key + "." + owner + ".tick";

    public static void Add(string owner, HookEntry e)
    {
        var line = $"{e.Name}|{e.Kind}|{e.Function:X}|{string.Join(",", e.Sites.Select(s => s.ToString("X")))}|{e.Cave:X}";
        lock (Gate)
        {
            var d = AppDomain.CurrentDomain;
            var mine = (d.GetData(OwnerKey(owner)) as string[] ?? Array.Empty<string>()).Where(l => !l.StartsWith(e.Name + "|")).Append(line).ToArray();
            d.SetData(OwnerKey(owner), mine);
            var owners = d.GetData(OwnersKey) as string[] ?? Array.Empty<string>();
            if (!owners.Contains(owner))
                d.SetData(OwnersKey, owners.Append(owner).ToArray());
        }
        Beat(owner);
    }

    /// <summary>A hook taken out (by its name).</summary>
    public static void Remove(string owner, string name)
    {
        lock (Gate)
        {
            var d = AppDomain.CurrentDomain;
            if (d.GetData(OwnerKey(owner)) is string[] mine)
                d.SetData(OwnerKey(owner), mine.Where(l => !l.StartsWith(name + "|")).ToArray());
        }
    }

    /// <summary>Every hook of <paramref name="owner"/> taken out (the mod unloads).</summary>
    public static void Clear(string owner)
    {
        lock (Gate)
            AppDomain.CurrentDomain.SetData(OwnerKey(owner), Array.Empty<string>());
    }

    /// <summary>The mod is still running: call it every frame or so (it keeps the owner's hooks from counting as stale).</summary>
    public static void Beat(string owner)
    {
        var d = AppDomain.CurrentDomain;
        if (d.GetData(TickKey(owner)) is long[] { Length: 1 } t)
            Volatile.Write(ref t[0], Environment.TickCount64);
        else
            d.SetData(TickKey(owner), new[] { Environment.TickCount64 });
    }

    public static bool Live(string owner) =>
        AppDomain.CurrentDomain.GetData(TickKey(owner)) is long[] { Length: 1 } t && Environment.TickCount64 - Volatile.Read(ref t[0]) < 2000;

    /// <summary>Every live owner's hooks, as published.</summary>
    public static List<(string Owner, string Line)> All()
    {
        var all = new List<(string, string)>();
        var d = AppDomain.CurrentDomain;
        foreach (var o in d.GetData(OwnersKey) as string[] ?? Array.Empty<string>())
            if (Live(o))
                foreach (var l in d.GetData(OwnerKey(o)) as string[] ?? Array.Empty<string>())
                    all.Add((o, l));
        return all;
    }

    /// <summary>Another live owner that hooks <paramref name="fn"/> (its function or one of its sites), or null.</summary>
    public static string? OwnerOf(nint fn, string except)
    {
        var hex = ((long)fn).ToString("X");
        foreach (var (o, l) in All())
        {
            if (o == except)
                continue;
            var p = l.Split('|');
            if (p.Length >= 5 && (p[2] == hex || p[3].Split(',').Contains(hex)))
                return o;
        }
        return null;
    }
}
