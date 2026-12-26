using System.Text;

namespace UiMenu;

/// <summary>
/// Skill and item names and the game's own descriptions of them, from the game data catalog the client carries in its
/// own exe (JSON objects with "canonical_key": "skill:normal:125", "english_name", "english_description"). The list
/// screens show these for the entries the game lists; nothing the game doesn't show is used.
/// </summary>
internal sealed class Catalog
{
    /// <summary>A skill: its name, SP cost, and the group the picker lists it under (the weapon or the kind of spell,
    /// from the first line of its description, "Lv. 1 P: S: None: 2H Spear"), with Rank ordering weapon arts first,
    /// then spells, then support.</summary>
    public readonly record struct Skill(string Name, int Sp, string Group = "Other", int Rank = 3);

    private readonly Dictionary<int, Skill> _skills = new();
    private readonly Dictionary<(int Category, int Id), string> _items = new();
    private readonly Dictionary<int, string> _skillText = new();
    private readonly Dictionary<(int Category, int Id), string> _itemText = new();

    /// <summary>The game's own description of a skill, item or piece of equipment, or null.</summary>
    public string? SkillDescription(int id) => _skillText.TryGetValue(id, out var d) ? d : null;
    public string? ItemDescription(int category, int id) => _itemText.TryGetValue((category, id), out var d) ? d : null;

    private Dictionary<string, string>? _textByName;

    /// <summary>The game's description of the skill, item or piece of equipment with this English name (as the game's
    /// screens show it), or null. Skills win over items of the same name.</summary>
    public string? DescriptionOf(string name)
    {
        if (_textByName == null)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (id, skill) in _skills)
                if (_skillText.TryGetValue(id, out var t))
                    d.TryAdd(skill.Name.Trim(), t);
            foreach (var (key, n) in _items)
                if (_itemText.TryGetValue(key, out var t))
                    d.TryAdd(n.Trim(), t);
            _textByName = d;
        }
        return _textByName.TryGetValue(name.Trim(), out var r) ? r : null;
    }

    public int SkillCount => _skills.Count;
    public int ItemCount => _items.Count;

    private readonly Dictionary<string, int> _categoryByName = new(StringComparer.Ordinal);

    /// <summary>The category of the item or equipment with this English name (the game's texts), or -1.</summary>
    public int CategoryOf(string name) => _categoryByName.TryGetValue(name.Trim(), out var c) ? c : -1;

    public Skill? FindSkill(int id) => _skills.TryGetValue(id, out var s) ? s : null;
    public string? FindItem(int category, int id) => _items.TryGetValue((category, id), out var n) ? n : null;

    /// <summary>Items the JSON catalog doesn't have (the client defines them in its code); the catalog's own entries win.</summary>
    public Catalog AddItems(IEnumerable<(int Category, int Id, string Name, string? Description)> items)
    {
        foreach (var (category, id, name, description) in items)
        {
            if (!_items.TryAdd((category, id), name))
                continue;
            _textByName = null;
            _categoryByName.TryAdd(name, category);
            if (!string.IsNullOrWhiteSpace(description))
                _itemText.TryAdd((category, id), description);
        }
        return this;
    }

    private static readonly byte[] KeyField = Encoding.ASCII.GetBytes("\"canonical_key\": \"");

    /// <summary>Reads every catalog object in the given bytes (the exe's read-only data).</summary>
    public static Catalog Parse(byte[] data)
    {
        var c = new Catalog();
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
            if (keyEnd <= 0 || keyEnd > 64)
                continue;
            var key = Encoding.ASCII.GetString(span.Slice(at, keyEnd));
            // The object runs to the next closing brace at the start of a line.
            var rest = span[at..Math.Min(span.Length, at + 8192)];
            var end = rest.IndexOf("\n    }"u8);
            if (end < 0)
                end = rest.Length;
            var obj = rest[..end];
            var name = StringField(obj, "\"english_name\": \"");
            if (string.IsNullOrEmpty(name))
                continue;
            var parts = key.Split(':');
            if (parts.Length != 3 || !int.TryParse(parts[2], out var id))
                continue;
            if (parts[0] == "skill" && parts[1] == "normal")
            {
                var sp = IntField(obj, "\"sp_cost\": ") ?? 0;
                var desc = StringFieldRaw(obj, "\"english_description\": \"");
                var (group, rank) = GroupOf(desc);
                c._skills.TryAdd(id, new Skill(name, sp, group, rank));
                if (!string.IsNullOrWhiteSpace(desc))
                    c._skillText.TryAdd(id, desc.Trim());
            }
            else if ((parts[0] == "item" || parts[0] == "equipment") && int.TryParse(parts[1], out var cat))
            {
                c._items.TryAdd((cat, id), name);
                c._categoryByName.TryAdd(name, cat);
                var desc = StringFieldRaw(obj, "\"english_description\": \"");
                if (!string.IsNullOrWhiteSpace(desc))
                    c._itemText.TryAdd((cat, id), desc.Trim());
            }
        }
        return c;
    }

    /// <summary>The group a skill belongs to, from its description's first line.</summary>
    internal static (string Group, int Rank) GroupOf(string? description)
    {
        var first = (description ?? "").Split('\n')[0].Trim();
        var parts = first.Split(':');
        if (parts.Length >= 4 && first.StartsWith("Lv.", StringComparison.Ordinal))
        {
            var group = parts[^1].Trim();
            var kind = parts[0].Trim();
            var magic = kind.EndsWith(" M", StringComparison.Ordinal);
            if (group.Length > 0)
                return magic ? (group + " spells", 1) : (group, 0);
        }
        if (first.StartsWith("Restore", StringComparison.OrdinalIgnoreCase) || first.StartsWith("Recover", StringComparison.OrdinalIgnoreCase)
            || first.StartsWith("Revive", StringComparison.OrdinalIgnoreCase))
            return ("Healing", 2);
        if (first.Contains("Drain", StringComparison.OrdinalIgnoreCase))
            return ("Data Drain", 2);
        if (first.Length > 0)
            return ("Support", 2);
        return ("Other", 3);
    }

    // Like StringField, but keeps \n as a line break.
    private static string? StringFieldRaw(ReadOnlySpan<byte> obj, string field)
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

    private static string? StringField(ReadOnlySpan<byte> obj, string field)
    {
        var f = Encoding.ASCII.GetBytes(field);
        var i = obj.IndexOf(f);
        if (i < 0)
            return null;
        var s = obj[(i + f.Length)..];
        var sb = new StringBuilder();
        var bytes = new List<byte>();
        for (var k = 0; k < s.Length && k < 256; k++)
        {
            var ch = s[k];
            if (ch == (byte)'"')
                break;
            if (ch == (byte)'\\' && k + 1 < s.Length)
            {
                k++;
                bytes.Add(s[k] switch { (byte)'n' => (byte)' ', (byte)'t' => (byte)' ', var o => o });
                continue;
            }
            bytes.Add(ch);
        }
        return Encoding.UTF8.GetString(bytes.ToArray()).Trim();
    }

    private static int? IntField(ReadOnlySpan<byte> obj, string field)
    {
        var f = Encoding.ASCII.GetBytes(field);
        var i = obj.IndexOf(f);
        if (i < 0)
            return null;
        var s = obj[(i + f.Length)..];
        var v = 0;
        var neg = false;
        var k = 0;
        if (k < s.Length && s[k] == (byte)'-')
        {
            neg = true;
            k++;
        }
        var any = false;
        for (; k < s.Length && s[k] is >= (byte)'0' and <= (byte)'9' && k < 10; k++)
        {
            v = v * 10 + (s[k] - '0');
            any = true;
        }
        return any ? (neg ? -v : v) : null;
    }
}
