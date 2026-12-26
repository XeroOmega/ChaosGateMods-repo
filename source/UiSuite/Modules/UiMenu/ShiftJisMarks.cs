using System.Text;

namespace UiMenu;

/// <summary>
/// The game's texts are mostly ASCII, with now and then a Shift-JIS mark: storage's extra items start with Δ (83 A2),
/// the Chaos Gate's words carry their rank. Read as UTF-8 those come out as U+FFFD ("??" on screen). This turns the
/// raw bytes back into text: ASCII as it is, the Greek letters (83 9F..B6, 83 BF..D6), Cyrillic (84 40..91), full-width ASCII (82 4F..9A) and the common
/// symbols (81 xx); anything else stays U+FFFD.
/// </summary>
internal static class ShiftJisMarks
{
    private static readonly Dictionary<byte, char> Symbols81 = new()
    {
        [0x40] = ' ', [0x41] = '、', [0x42] = '。', [0x43] = ',', [0x44] = '.', [0x45] = '·', [0x46] = ':', [0x47] = ';',
        [0x48] = '?', [0x49] = '!', [0x5B] = 'ー', [0x5C] = '—', [0x5D] = '-', [0x5E] = '/', [0x60] = '~', [0x7B] = '+',
        [0x7C] = '-', [0x7D] = '±', [0x7E] = '×', [0x80] = '÷', [0x81] = '=', [0x83] = '<', [0x84] = '>', [0x8B] = '°',
        [0x8C] = '\'', [0x8D] = '"', [0x90] = '$', [0x93] = '%', [0x94] = '#', [0x95] = '&', [0x96] = '*', [0x97] = '@',
        [0x98] = '§', [0x99] = '☆', [0x9A] = '★', [0x9B] = '○', [0x9C] = '●', [0x9D] = '◎', [0x9E] = '◇', [0x9F] = '◆',
        [0xA0] = '□', [0xA1] = '■', [0xA2] = '△', [0xA3] = '▲', [0xA4] = '▽', [0xA5] = '▼', [0xA6] = '※', [0xA8] = '→',
        [0xA9] = '←', [0xAA] = '↑', [0xAB] = '↓', [0xF4] = '♪',
    };

    private const string CyrillicUpper = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ";
    private const string CyrillicLower = "абвгдеёжзийклмнопрстуфхцчшщъыьэюя";

    /// <summary>The text of <paramref name="raw"/>, its marks decoded.</summary>
    public static string Decode(byte[] raw)
    {
        var sb = new StringBuilder(raw.Length);
        for (var i = 0; i < raw.Length; i++)
        {
            var b = raw[i];
            if (b < 0x80)
            {
                sb.Append((char)b);
                continue;
            }
            // Half-width katakana: one byte; not used by the English client's texts.
            if (b is >= 0xA1 and <= 0xDF || i + 1 >= raw.Length)
            {
                sb.Append('\uFFFD');
                continue;
            }
            var t = raw[++i];
            sb.Append(b switch
            {
                0x83 when t is >= 0x9F and <= 0xB6 => (char)(t <= 0xAF ? 0x391 + (t - 0x9F) : 0x3A3 + (t - 0xB0)),
                0x83 when t is >= 0xBF and <= 0xD6 => (char)(t <= 0xCF ? 0x3B1 + (t - 0xBF) : 0x3C3 + (t - 0xD0)),
                0x84 when t is >= 0x40 and <= 0x60 => CyrillicUpper[t - 0x40],
                0x84 when t is >= 0x70 and <= 0x7E => CyrillicLower[t - 0x70],
                0x84 when t is >= 0x80 and <= 0x91 => CyrillicLower[t - 0x80 + 15],
                0x82 when t is >= 0x4F and <= 0x58 => (char)('0' + (t - 0x4F)),
                0x82 when t is >= 0x60 and <= 0x79 => (char)('A' + (t - 0x60)),
                0x82 when t is >= 0x81 and <= 0x9A => (char)('a' + (t - 0x81)),
                0x81 when Symbols81.TryGetValue(t, out var c) => c,
                _ => '\uFFFD',
            });
        }
        return sb.ToString();
    }

    /// <summary>The shop's texts with their marks decoded (only those the game wrote as Shift-JIS).</summary>
    public static void DecodeAll(List<ScreenHook.Text> texts)
    {
        for (var i = 0; i < texts.Count; i++)
            if (texts[i].Raw is { } raw)
                texts[i] = texts[i] with { Value = Decode(raw).Trim() };
    }
}
