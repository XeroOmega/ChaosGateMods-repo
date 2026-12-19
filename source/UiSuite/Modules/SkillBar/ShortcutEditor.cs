using System.Buffers.Binary;

namespace SkillBar;

/// <summary>
/// Reads what the character can put on a shortcut, and stores a shortcut the way the game's own shortcut menu does:
/// it writes the 22-byte table entry and sets the menu's "shortcuts changed" flags, and the game then writes its
/// shortcut file itself, as it does after a change in its menu. Nothing else in the game is touched.
///
/// The game's menu only accepts skills from the skill list and these items: categories 10 to 12 (consumables), and a
/// few ids in categories 13 and 14. The picker offers exactly those.
/// </summary>
internal sealed class ShortcutEditor
{
    public const int EntryStride = 0xA0, MaxEntries = 4096;
    public const int KindEmpty = 0, KindMessage = 1, KindSkill = 2, KindItem = 3;

    private readonly IMemory _mem;
    public ShortcutEditor(IMemory mem) => _mem = mem;

    public readonly record struct ItemOption(int Category, int Id, int Count);

    public sealed class Inventory
    {
        public readonly List<int> Skills = new();
        public readonly List<ItemOption> Items = new();
    }

    /// <summary>The items the game's shortcut menu lets you drop on a slot.</summary>
    public static bool ItemAllowed(int category, int id) => category switch
    {
        >= 10 and <= 12 => true,
        13 => id is 31 or 32 or 34 or 35,
        14 => id is 42 or 44 or 45,
        _ => false,
    };

    public static byte[] SkillEntry(int id)
    {
        var e = new byte[GameHooks.EntrySize];
        e[0] = KindSkill;
        BinaryPrimitives.WriteUInt16LittleEndian(e.AsSpan(2), (ushort)id);
        return e;
    }

    public static byte[] ItemEntry(int category, int id)
    {
        var e = new byte[GameHooks.EntrySize];
        e[0] = KindItem;
        BinaryPrimitives.WriteUInt16LittleEndian(e.AsSpan(2), (ushort)id);
        e[4] = (byte)category;
        return e;
    }

    public static byte[] EmptyEntry() => new byte[GameHooks.EntrySize];

    /// <summary>True when a character is in the world (the game's own test before it treats a shortcut as usable).</summary>
    public bool Ready(nint state, EditSites e)
    {
        Span<byte> q = stackalloc byte[8];
        return state != 0 && _mem.ReadBytes(state + e.Ready, q) == 8 && BinaryPrimitives.ReadInt64LittleEndian(q) != -1;
    }

    public bool ReadInventory(nint state, EditSites e, Inventory inv)
    {
        inv.Skills.Clear();
        inv.Items.Clear();
        if (!Ready(state, e))
            return false;
        var skills = ReadVec(state, e.SkillPtr, e.SkillLen);
        if (skills == null)
            return false;
        var seenSkill = new HashSet<int>();
        for (var o = 0; o + EntryStride <= skills.Length; o += EntryStride)
        {
            if (skills[o + 0x40] != 3)
                continue;
            int id = BinaryPrimitives.ReadUInt16LittleEndian(skills.AsSpan(o + 0x42));
            if (seenSkill.Add(id))
                inv.Skills.Add(id);
        }
        var counts = new Dictionary<(int, int), int>();
        var order = new List<(int, int)>();
        foreach (var (p, l) in new[] { (e.BagPtr, e.BagLen), (e.Bag2Ptr, e.Bag2Len) })
        {
            var bag = ReadVec(state, p, l);
            if (bag == null)
                continue;
            for (var o = 0; o + EntryStride <= bag.Length; o += EntryStride)
            {
                int cat = bag[o + 0x99];
                int id = BinaryPrimitives.ReadUInt16LittleEndian(bag.AsSpan(o + 0x86));
                if (!ItemAllowed(cat, id))
                    continue;
                // The game's test: a counted entry with some left, or an entry of the uncounted kinds.
                var counted = bag[o + 0x84] == 1;
                var count = counted ? bag[o + 0x85] : 0;
                if (!(counted && count > 0) && bag[o + 0x40] >= 2)
                    continue;
                var key = (cat, id);
                if (!counts.TryGetValue(key, out var had))
                {
                    order.Add(key);
                    had = counted ? 0 : -1;
                }
                counts[key] = had < 0 || !counted ? -1 : had + count;
            }
        }
        foreach (var k in order)
            inv.Items.Add(new ItemOption(k.Item1, k.Item2, counts[k]));
        return true;
    }

    /// <summary>Both bags as the game holds them (0xA0-byte entries), or null when no character is in the world.</summary>
    public byte[][]? ReadBags(nint state, EditSites e)
    {
        if (!Ready(state, e))
            return null;
        var a = ReadVec(state, e.BagPtr, e.BagLen);
        var b = ReadVec(state, e.Bag2Ptr, e.Bag2Len);
        return a == null || b == null ? null : new[] { a, b };
    }

    private byte[]? ReadVec(nint state, int ptrOff, int lenOff)
    {
        Span<byte> q = stackalloc byte[8];
        if (_mem.ReadBytes(state + ptrOff, q) != 8)
            return null;
        var ptr = (nint)BinaryPrimitives.ReadInt64LittleEndian(q);
        if (_mem.ReadBytes(state + lenOff, q) != 8)
            return null;
        var len = BinaryPrimitives.ReadInt64LittleEndian(q);
        if (len == 0)
            return Array.Empty<byte>();
        if (len is < 0 or > MaxEntries || ptr == 0)
            return null;
        var buf = new byte[len * EntryStride];
        return _mem.ReadBytes(ptr, buf) == buf.Length ? buf : null;
    }

    /// <summary>Stores one shortcut. The entry is written with interlocked 32-bit writes: first its kind is cleared
    /// (so the game never sees the old kind with a new id), then the rest, then the new kind. Then the change flags,
    /// which make the game save its shortcut file.</summary>
    public bool Write(nint state, EditSites e, int index, ReadOnlySpan<byte> entry, out string why)
    {
        why = "";
        if (index is < 0 or >= GameHooks.EntryCount || entry.Length != GameHooks.EntrySize)
        {
            why = "that slot does not exist";
            return false;
        }
        if (!Ready(state, e))
        {
            why = "no character is in the world";
            return false;
        }
        var addr = state + e.Table + index * GameHooks.EntrySize;
        var lo = addr & ~(nint)3;
        var hi = (addr + GameHooks.EntrySize + 3) & ~(nint)3;
        var off = (int)(addr - lo);
        var cur = new byte[(int)(hi - lo)];
        if (_mem.ReadBytes(lo, cur) != cur.Length)
        {
            why = "the shortcut table could not be read";
            return false;
        }
        var want = (byte[])cur.Clone();
        entry.CopyTo(want.AsSpan(off));
        var words = cur.Length / 4;

        if (!cur.AsSpan().SequenceEqual(want))
        {
            if (cur[off] != 0)
            {
                var blank = (byte[])cur.Clone();
                blank[off] = 0;
                if (!Store(lo, 0, cur, blank, off, off + 1))
                {
                    why = "the game would not take the change (the slot could not be written)";
                    return false;
                }
            }
            for (var w = words - 1; w >= 0; w--)
            {
                if (!Store(lo, w, cur, want, off, off + GameHooks.EntrySize))
                {
                    why = "the game would not take the change (the slot could not be written)";
                    return false;
                }
            }
        }

        var check = new byte[GameHooks.EntrySize];
        if (_mem.ReadBytes(addr, check) != check.Length || !check.AsSpan().SequenceEqual(entry))
        {
            why = "the slot changed again while it was being written; try once more";
            return false;
        }
        if (!MarkChanged(state + e.Dirty))
        {
            why = "the slot was set, but the game was not told to save it";
            return false;
        }
        return true;
    }

    // Writes the bytes of word w that fall in [from, to) from want; the rest of the word stays as the game has it.
    // cur holds what was last seen and is updated.
    private bool Store(nint lo, int w, byte[] cur, byte[] want, int from, int to)
    {
        var at = lo + w * 4;
        var expected = BinaryPrimitives.ReadUInt32LittleEndian(cur.AsSpan(w * 4));
        for (var attempt = 0; attempt < 4; attempt++)
        {
            Span<byte> v = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(v, expected);
            for (var k = 0; k < 4; k++)
            {
                var j = w * 4 + k;
                if (j >= from && j < to)
                    v[k] = want[j];
            }
            var value = BinaryPrimitives.ReadUInt32LittleEndian(v);
            if (value == expected)
                return true;
            if (!_mem.CompareExchange(at, value, expected, out var observed))
            {
                if (observed == expected)
                    return false;
                expected = observed;
                BinaryPrimitives.WriteUInt32LittleEndian(cur.AsSpan(w * 4), observed);
                continue;
            }
            if (observed != expected)
            {
                expected = observed;
                BinaryPrimitives.WriteUInt32LittleEndian(cur.AsSpan(w * 4), observed);
                continue;
            }
            BinaryPrimitives.WriteUInt32LittleEndian(cur.AsSpan(w * 4), value);
            return true;
        }
        return false;
    }

    // The game's menu sets the 16-bit flag word to 0x0101 after storing a shortcut; the save step writes the file
    // when the second byte is set and then clears it.
    private bool MarkChanged(nint at)
    {
        if ((at & 3) != 0)
            return false;
        Span<byte> b = stackalloc byte[4];
        if (_mem.ReadBytes(at, b) != 4)
            return false;
        var expected = BinaryPrimitives.ReadUInt32LittleEndian(b);
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var value = (expected & 0xFFFF0000u) | 0x0101u;
            if (value == expected)
                return true;
            if (_mem.CompareExchange(at, value, expected, out var observed) && observed == expected)
                return true;
            if (observed == expected)
                return false;
            expected = observed;
        }
        return false;
    }
}
