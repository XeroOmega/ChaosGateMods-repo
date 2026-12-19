namespace SkillBar;

/// <summary>
/// Which keyboard keys the player uses for the shortcut buttons. The game has no key settings file to read, so this
/// learns them: at the moment the game itself starts a shortcut button's press animation (or switches the shoulder row),
/// it looks at which keys are down, and when that is one key, that key is the button's. It only looks at those moments,
/// only while the game window has focus, and keeps nothing but the key's name.
/// </summary>
internal static partial class KeyLearner
{
    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    /// <summary>Virtual keys down right now, leaving out mouse buttons and the generic Shift/Ctrl/Alt codes (their left
    /// and right versions are reported instead).</summary>
    public static List<int> KeysDown()
    {
        var list = new List<int>();
        for (var vk = 0x08; vk <= 0xFE; vk++)
        {
            if (vk is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or 0xFF)
                continue;
            if (GetAsyncKeyState(vk) < 0)
                list.Add(vk);
        }
        return list;
    }

    /// <summary>The one key in keys that isn't in exclude, or 0.</summary>
    public static int Single(List<int> keys, IEnumerable<string> exclude)
    {
        var ex = exclude.Where(e => e.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var left = keys.Where(k => !ex.Contains(Name(k))).ToList();
        return left.Count == 1 ? left[0] : 0;
    }

    public static string Name(int vk) => vk switch
    {
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x60 and <= 0x69 => "Num" + (vk - 0x60),
        >= 0x70 and <= 0x87 => "F" + (vk - 0x6F),
        0x08 => "Bksp", 0x09 => "Tab", 0x0D => "Enter", 0x13 => "Pause", 0x14 => "Caps", 0x1B => "Esc", 0x20 => "Space",
        0x21 => "PgUp", 0x22 => "PgDn", 0x23 => "End", 0x24 => "Home", 0x25 => "Left", 0x26 => "Up", 0x27 => "Right", 0x28 => "Down",
        0x2D => "Ins", 0x2E => "Del", 0x6A => "Num*", 0x6B => "Num+", 0x6D => "Num-", 0x6E => "Num.", 0x6F => "Num/",
        0xA0 => "LShift", 0xA1 => "RShift", 0xA2 => "LCtrl", 0xA3 => "RCtrl", 0xA4 => "LAlt", 0xA5 => "RAlt",
        0xBA => ";", 0xBB => "=", 0xBC => ",", 0xBD => "-", 0xBE => ".", 0xBF => "/", 0xC0 => "`",
        0xDB => "[", 0xDC => "\\", 0xDD => "]", 0xDE => "'",
        _ => $"Key {vk:X2}",
    };
}
