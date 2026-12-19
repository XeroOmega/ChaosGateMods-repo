using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;

namespace UiSuite;

/// <summary>
/// The game's equipment, from the data catalog the client carries in its own exe (JSON objects with
/// "canonical_key": "equipment:&lt;category&gt;:&lt;id&gt;"): name, required level, which classes may wear it, and its
/// eight combat stats. Categories 0 to 5 are the six classes' weapons; 6 head, 7 body, 8 hands, 9 legs.
/// </summary>
public sealed class EquipCatalog
{
    public sealed record Piece(int Category, int Id, string Name, int Level, bool Rare, string[] Banned, int[] Stats, int[] Tolerances, string Description)
    {
        public int Attack => Stats[0] + Stats[2] + Stats[4] + Stats[6];
        public int Defence => Stats[1] + Stats[3] + Stats[5] + Stats[7];
    }

    public static readonly string[] Classes = { "Twin Blade", "Blademaster", "Heavy Blade", "Heavy Axeman", "Long Arm", "Wavemaster" };
    public static readonly string[] Slots = { "Weapon", "Head", "Body", "Hands", "Legs" };

    private readonly Dictionary<(int, int), Piece> _pieces = new();
    public int Count => _pieces.Count;
    public Piece? Find(int category, int id) => _pieces.TryGetValue((category, id), out var p) ? p : null;

    private static readonly byte[] KeyField = Encoding.ASCII.GetBytes("\"canonical_key\": \"equipment:");
    private static readonly Regex LevelRx = new(@"^Lv\.\s*(\d+)", RegexOptions.Compiled);
    private static readonly Regex BanRx = new(@"BAN\s*:\s*([^\n]+)", RegexOptions.Compiled);

    /// <summary>Reads every equipment object in the given bytes (the exe's read-only data).</summary>
    public static EquipCatalog Parse(byte[] data)
    {
        var c = new EquipCatalog();
        var span = data.AsSpan();
        var from = 0;
        while (true)
        {
            var i = span[from..].IndexOf(KeyField);
            if (i < 0)
                break;
            var at = from + i + KeyField.Length;
            from = at;
            var keyEnd = span[at..].IndexOf((byte)'"');
            if (keyEnd <= 0 || keyEnd > 16)
                continue;
            var parts = Encoding.ASCII.GetString(span.Slice(at, keyEnd)).Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[0], out var cat) || !int.TryParse(parts[1], out var id) || cat is < 0 or > 9)
                continue;
            // The object's fields are sorted by name, so some come before the key: look a little way back too.
            var objStart = span[..at].LastIndexOf("\n    {"u8);
            if (objStart < 0 || at - objStart > 4096)
                continue;
            var rest = span[objStart..Math.Min(span.Length, objStart + 8192)];
            var end = rest.IndexOf("\n    }"u8);
            var obj = end < 0 ? rest : rest[..end];
            var name = Field(obj, "\"english_name\": \"");
            if (string.IsNullOrWhiteSpace(name))
                continue;
            var stats = Ints(obj, "\"combat_stats\": [", 8);
            if (stats == null)
                continue;
            var tol = Ints(obj, "\"tolerances\": [", 2) ?? new int[2];
            var desc = (Field(obj, "\"english_description\": \"") ?? "").Replace("#Y", "").Replace("#W", "");
            var lm = LevelRx.Match(desc);
            var level = lm.Success && int.TryParse(lm.Groups[1].Value, out var lv) ? lv : 1;
            var bm = BanRx.Match(desc);
            var banned = bm.Success ? bm.Groups[1].Value.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : Array.Empty<string>();
            var rare = desc.Contains("Rare", StringComparison.Ordinal);
            c._pieces.TryAdd((cat, id), new Piece(cat, id, name.Trim(), level, rare, banned, stats, tol, desc.Trim()));
        }
        return c;
    }

    private static string? Field(ReadOnlySpan<byte> obj, string field)
    {
        var f = Encoding.ASCII.GetBytes(field);
        var i = obj.IndexOf(f);
        if (i < 0)
            return null;
        var s = obj[(i + f.Length)..];
        var bytes = new List<byte>();
        for (var k = 0; k < s.Length && k < 512; k++)
        {
            var ch = s[k];
            if (ch == (byte)'"')
                break;
            if (ch == (byte)'\\' && k + 1 < s.Length)
            {
                k++;
                bytes.Add(s[k] == (byte)'n' ? (byte)'\n' : s[k]);
                continue;
            }
            bytes.Add(ch);
        }
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private static int[]? Ints(ReadOnlySpan<byte> obj, string field, int count)
    {
        var f = Encoding.ASCII.GetBytes(field);
        var i = obj.IndexOf(f);
        if (i < 0)
            return null;
        var s = obj[(i + f.Length)..];
        var close = s.IndexOf((byte)']');
        if (close < 0)
            return null;
        var text = Encoding.ASCII.GetString(s[..close]);
        var vals = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (vals.Length != count)
            return null;
        var r = new int[count];
        for (var k = 0; k < count; k++)
            if (!int.TryParse(vals[k], out r[k]))
                return null;
        return r;
    }

    // ---- The bags -------------------------------------------------------------------------------------------------

    /// <summary>The equipment in the bags Skill Bar shares (0xA0-byte entries: category at +0x99, id at +0x86).</summary>
    public static List<(int Category, int Id)> EquipmentIn(byte[][] bags)
    {
        var list = new List<(int, int)>();
        foreach (var bag in bags)
        {
            if (bag == null)
                continue;
            for (var o = 0; o + 0xA0 <= bag.Length; o += 0xA0)
            {
                int cat = bag[o + 0x99];
                int id = BinaryPrimitives.ReadUInt16LittleEndian(bag.AsSpan(o + 0x86));
                // Skill Bar's test from the game's shortcut code: an entry of the uncounted kinds (equipment) is in
                // use when its byte at +0x40 is below 2.
                var counted = bag[o + 0x84] == 1;
                if (cat <= 9 && !counted && bag[o + 0x40] < 2)
                    list.Add((cat, id));
            }
        }
        return list;
    }
}

/// <summary>Picks, for one class, the best piece the player carries for each slot.</summary>
public static class Optimizer
{
    /// <summary>0 balanced, 1 attack, 2 defence.</summary>
    public static readonly string[] Focus = { "Balanced", "Attack", "Defence" };

    public sealed record Pick(int Slot, EquipCatalog.Piece? Best, double Score, EquipCatalog.Piece? RunnerUp, double RunnerUpScore, int Candidates);

    public static bool Wearable(EquipCatalog.Piece p, int cls, int level)
    {
        if (level > 0 && p.Level > level)
            return false;
        if (p.Category <= 5)
            return p.Category == cls;
        var name = EquipCatalog.Classes[cls];
        return !p.Banned.Any(b => string.Equals(b, name, StringComparison.OrdinalIgnoreCase));
    }

    public static int SlotOf(int category) => category <= 5 ? 0 : category - 5;

    /// <summary>
    /// A piece's worth for a class. The eight combat stats come in pairs; weapons carry the even ones and armour mostly
    /// the odd ones. Physical classes weigh the first two pairs most, Wavemasters the last two. Tolerances count a
    /// little. The weights are a judgement, shown in the window so the player can see why a piece won.
    /// </summary>
    public static double Score(EquipCatalog.Piece p, int cls, int focus)
    {
        var s = p.Stats;
        var mage = cls == 5;
        double physW = mage ? 0.35 : 1.0, magW = mage ? 1.0 : 0.35;
        double atkW = focus == 1 ? 1.5 : focus == 2 ? 0.5 : 1.0;
        double defW = focus == 2 ? 1.5 : focus == 1 ? 0.5 : 1.0;
        var atk = physW * (s[0] + 0.8 * s[2]) + magW * (s[4] + 0.8 * s[6]);
        var def = s[1] + s[3] + s[5] + s[7];
        var tol = 0.25 * (p.Tolerances[0] + p.Tolerances[1]);
        return atkW * atk + defW * def + tol;
    }

    public static List<Pick> Run(EquipCatalog cat, IEnumerable<(int Category, int Id)> owned, int cls, int level, int focus)
    {
        var bySlot = new List<(EquipCatalog.Piece P, double S)>[5];
        for (var i = 0; i < 5; i++)
            bySlot[i] = new();
        foreach (var (c, id) in owned.Distinct())
        {
            var p = cat.Find(c, id);
            if (p == null || !Wearable(p, cls, level))
                continue;
            bySlot[SlotOf(c)].Add((p, Score(p, cls, focus)));
        }
        var picks = new List<Pick>();
        for (var i = 0; i < 5; i++)
        {
            var sorted = bySlot[i].OrderByDescending(x => x.S).ThenByDescending(x => x.P.Level).ToList();
            var best = sorted.Count > 0 ? sorted[0] : default;
            var next = sorted.Count > 1 ? sorted[1] : default;
            picks.Add(new Pick(i, best.P, best.S, next.P, next.S, sorted.Count));
        }
        return picks;
    }
}
