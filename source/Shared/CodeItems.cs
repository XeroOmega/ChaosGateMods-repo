using System.Buffers.Binary;
using System.Text;

namespace XeroMods;

/// <summary>
/// Items the client defines in its code rather than in the JSON catalog in its exe: the Re-Fragmented additions
/// (Present, Torch, Golden Grunty, Fairy Codex, Treasure Bag, ...). Each one is a record the client fills in place:
/// its name and description as (pointer, length) pairs into the read-only data, then a 16-bit id and an 8-bit
/// category, which the scan reads from the instructions that write them:
/// <code>
/// lea rax, [rip+name]  ; mov [rbp+X], rax      ; mov qword [rbp+X+8], nameLen
/// lea rax, [rip+desc]  ; mov [rbp+X+16], rax   ; mov qword [rbp+X+24], descLen
/// mov word [rbp+X+32], id                      ; mov byte [rbp+X+34], category
/// </code>
/// Items the client builds by copying another (Santa Hat, from Cougar Bandana) can't be read that way; the few known
/// ones are listed, and used only while the exe still carries their text.
/// </summary>
internal static class CodeItems
{
    public readonly record struct Item(int Category, int Id, string Name, string? Description);

    /// <summary>Items made from another item's record in code: key, then the texts that must be in the exe.</summary>
    private static readonly Item[] Derived =
    {
        new(6, 64, "Santa Hat", "Lv. 11: Festive headwear for any class. Rare"),
    };

    private static readonly (string Name, string Text)[] DerivedProof =
    {
        ("Santa Hat", "Festive headwear for any class."),
    };

    /// <summary>All the items found; the code (.text) and read-only data (.rdata) sections with their RVAs.</summary>
    public static List<Item> Find(byte[] text, int textRva, byte[] rdata, int rdataRva)
    {
        var strs = new List<(int Start, int End, int Slot, string Value)>();
        var t = text.AsSpan();
        for (var p = 0; p + 25 <= t.Length; p++)
        {
            // lea r64, [rip+disp32]: 48 8D, ModRM mod=00 rm=101
            if (t[p] != 0x48 || t[p + 1] != 0x8D || (t[p + 2] & 0xC7) != 0x05)
                continue;
            var reg = (t[p + 2] >> 3) & 7;
            // mov [rbp+disp32], same r64: 48 89, ModRM mod=10 reg rm=101
            if (t[p + 7] != 0x48 || t[p + 8] != 0x89 || t[p + 9] != (0x85 | (reg << 3)))
                continue;
            // mov qword [rbp+disp32], imm32: 48 C7 85
            if (t[p + 14] != 0x48 || t[p + 15] != 0xC7 || t[p + 16] != 0x85)
                continue;
            var slot = BinaryPrimitives.ReadInt32LittleEndian(t[(p + 10)..]);
            if (BinaryPrimitives.ReadInt32LittleEndian(t[(p + 17)..]) != slot + 8)
                continue;
            var len = BinaryPrimitives.ReadInt32LittleEndian(t[(p + 21)..]);
            if (len <= 0 || len > 600)
                continue;
            var target = textRva + p + 7 + BinaryPrimitives.ReadInt32LittleEndian(t[(p + 3)..]) - rdataRva;
            if (target < 0 || target + len > rdata.Length)
                continue;
            string value;
            try { value = new UTF8Encoding(false, true).GetString(rdata, target, len); }
            catch (ArgumentException) { continue; }
            strs.Add((p, p + 25, slot, value));
        }

        var found = new List<Item>();
        var keys = new HashSet<(int, int)>();
        for (var i = 0; i + 1 < strs.Count; i++)
        {
            var (_, nameEnd, slot, name) = strs[i];
            var (descStart, descEnd, descSlot, desc) = strs[i + 1];
            if (descSlot != slot + 16 || descStart - nameEnd > 8 || descEnd + 15 >= t.Length)
                continue;
            // mov word [rbp+X+32], imm16: 66 C7 85 disp32 imm16 ; mov byte [rbp+X+34], imm8: C6 85 disp32 imm8
            var q = descEnd;
            if (t[q] != 0x66 || t[q + 1] != 0xC7 || t[q + 2] != 0x85 || t[q + 9] != 0xC6 || t[q + 10] != 0x85)
                continue;
            if (BinaryPrimitives.ReadInt32LittleEndian(t[(q + 3)..]) != slot + 32
                || BinaryPrimitives.ReadInt32LittleEndian(t[(q + 11)..]) != slot + 34)
                continue;
            int id = BinaryPrimitives.ReadUInt16LittleEndian(t[(q + 7)..]);
            int category = t[q + 15];
            if (category > 31 || !Plausible(name) || !keys.Add((category, id)))
                continue;
            found.Add(new Item(category, id, name.Trim(), Clean(desc)));
        }

        var data = rdata.AsSpan();
        for (var i = 0; i < Derived.Length; i++)
        {
            var (n, proof) = DerivedProof[i];
            if (data.IndexOf(Encoding.UTF8.GetBytes(n)) >= 0 && data.IndexOf(Encoding.UTF8.GetBytes(proof)) >= 0
                && keys.Add((Derived[i].Category, Derived[i].Id)))
                found.Add(Derived[i]);
        }
        return found;
    }

    // An item name: short, printable, starting with a letter.
    private static bool Plausible(string s) =>
        s.Length is > 0 and <= 48 && char.IsLetter(s[0]) && s.All(c => !char.IsControl(c));

    /// <summary>The description as the game shows it: its colour codes (#Y, #W...) taken out.</summary>
    private static string? Clean(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '#' && i + 1 < s.Length && char.IsAsciiLetterUpper(s[i + 1]))
            {
                i++;
                continue;
            }
            sb.Append(s[i]);
        }
        var r = sb.ToString().Trim();
        return r.Length == 0 ? null : r;
    }
}
