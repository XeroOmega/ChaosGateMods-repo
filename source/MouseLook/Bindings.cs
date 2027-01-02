namespace MouseLook;

/// <summary>One of the helper's actions: a game key it presses, or one of its own toggles (Output 0).</summary>
internal sealed record Action(string Name, int Output, string[] Default, bool KeyboardOnly, string Description);

/// <summary>The actions, inputs and rules of the ReFragmented Linux Companion's key bindings (refragmented-linux.py:
/// ACTIONS, RESERVED_KEYS, TOGGLE_KEYS, _input_table), with the same names, so its config.json bindings carry over
/// as they are.</summary>
internal static class Bindings
{
    // The game's own keys (its keymap, found with the Companion's --probe-keys on client v0.1.753a).
    public const int VkI = 0x49, VkJ = 0x4A, VkK = 0x4B, VkL = 0x4C;

    public static readonly Action[] Actions =
    {
        new("capture", 0, new[] { "r", "f8" }, true, "Toggle mouse look"),
        new("scroll_mode", 0, new[] { "f9" }, true, "Toggle scroll zoom; with Shift / Ctrl: faster / slower scrolling"),
        new("circle", 'X', new[] { "mouse_left" }, false, "Circle / confirm (sends X)"),
        new("cross", 'Z', new[] { "mouse_right", "space" }, false, "Cross / cancel (sends Z)"),
        new("square", 'F', new[] { "mouse_middle" }, false, "Square (sends F)"),
        new("triangle", 'M', new[] { "tab" }, false, "Triangle / menu (sends M)"),
        new("l1", 'Q', Array.Empty<string>(), false, "L1 (sends Q)"),
        new("r1", 'E', Array.Empty<string>(), false, "R1 (sends E)"),
        new("l2", '1', Array.Empty<string>(), false, "L2 / shortcut set (sends 1)"),
        new("r2", '2', Array.Empty<string>(), false, "R2 / shortcut set (sends 2)"),
        new("l3", 'C', Array.Empty<string>(), false, "L3 / centre camera (sends C)"),
        new("r3", 'V', Array.Empty<string>(), false, "R3 / map size (sends V)"),
    };

    public static Action? Find(string name) => Actions.FirstOrDefault(a => a.Name == name);

    /// <summary>Keys the game itself uses, which can never be bound: movement, camera, the buttons, Backspace, Left
    /// Alt, and the client's F1, F2, F12 and Enter.</summary>
    public static readonly HashSet<string> Reserved = new(
        "wasdijklxzfmqe12cv".Select(c => c.ToString())
            .Concat(new[] { "up", "down", "left", "right", "backspace", "alt_l", "f1", "f2", "f12", "enter" }));

    /// <summary>The toggles go on keys nobody types with (as in the Companion).</summary>
    public static readonly HashSet<string> ToggleKeys = new(
        Enumerable.Range(3, 9).Select(n => "f" + n).Concat(new[] { "insert", "delete", "home", "end", "pageup", "pagedown",
            // Left-hand keys the game doesn't use (toggles are ignored while chat or the login box has the keyboard).
            "r", "t", "g", "grave" }));
    public const string ToggleKeysText = "R, T, G, `, F3 to F11, Insert, Delete, Home, End, Page Up or Page Down";

    public static bool IsMouse(string name) => name.StartsWith("mouse_", StringComparison.Ordinal);

    /// <summary>Input name to Windows virtual-key code (mouse buttons: VK_LBUTTON and so on).</summary>
    public static readonly Dictionary<string, int> Inputs = BuildInputs();

    private static Dictionary<string, int> BuildInputs()
    {
        var t = new Dictionary<string, int>();
        for (var c = 'a'; c <= 'z'; c++)
            t[c.ToString()] = char.ToUpperInvariant(c);
        for (var d = 0; d <= 9; d++)
        {
            t[d.ToString()] = '0' + d;
            t["kp" + d] = 0x60 + d;
        }
        for (var n = 1; n <= 12; n++)
            t["f" + n] = 0x6F + n;
        foreach (var (name, vk) in new (string, int)[]
                 {
                     ("tab", 0x09), ("space", 0x20), ("enter", 0x0D), ("backspace", 0x08), ("capslock", 0x14),
                     ("grave", 0xC0), ("minus", 0xBD), ("equal", 0xBB), ("bracketleft", 0xDB), ("bracketright", 0xDD),
                     ("backslash", 0xDC), ("semicolon", 0xBA), ("apostrophe", 0xDE), ("comma", 0xBC), ("period", 0xBE),
                     ("slash", 0xBF), ("insert", 0x2D), ("delete", 0x2E), ("home", 0x24), ("end", 0x23),
                     ("pageup", 0x21), ("pagedown", 0x22), ("up", 0x26), ("down", 0x28), ("left", 0x25), ("right", 0x27),
                     ("alt_l", 0xA4), ("alt_r", 0xA5),
                     ("mouse_left", 0x01), ("mouse_right", 0x02), ("mouse_middle", 0x04), ("mouse_back", 0x05),
                     ("mouse_forward", 0x06),
                 })
            t[name] = vk;
        return t;
    }

    public static readonly Dictionary<int, string> NameOf = Inputs.GroupBy(kv => kv.Value).ToDictionary(g => g.Key, g => g.First().Key);

    public static string Pretty(string name) => name switch
    {
        "mouse_left" => "Left mouse", "mouse_right" => "Right mouse", "mouse_middle" => "Middle mouse",
        "mouse_back" => "Mouse back", "mouse_forward" => "Mouse forward", "alt_r" => "Right Alt", "pageup" => "Page Up",
        "pagedown" => "Page Down", "capslock" => "Caps Lock", "bracketleft" => "[", "bracketright" => "]", "grave" => "`",
        "minus" => "-", "equal" => "=", "backslash" => "\\", "semicolon" => ";", "apostrophe" => "'", "comma" => ",",
        "period" => ".", "slash" => "/",
        _ when name.Length == 1 => name.ToUpperInvariant(),
        _ when name.StartsWith("kp", StringComparison.Ordinal) => "Numpad " + name[2..],
        _ when name[0] == 'f' && name.Length <= 3 && char.IsDigit(name[1]) => name.ToUpperInvariant(),
        _ => char.ToUpperInvariant(name[0]) + name[1..],
    };

    /// <summary>Why an input can't go on an action, or null when it can.</summary>
    public static string? Refuse(Action a, string name)
    {
        if (Reserved.Contains(name))
            return $"{Pretty(name)} is one of the game's own keys";
        if (!Inputs.ContainsKey(name))
            return $"'{name}' is not an input this mod knows";
        if (a.KeyboardOnly && IsMouse(name))
            return $"{a.Description} must be a key, not a mouse button";
        if (a.KeyboardOnly && !ToggleKeys.Contains(name))
            return $"{a.Description} must be one of {ToggleKeysText}";
        return null;
    }

    /// <summary>The defaults with the valid saved overrides; conflicts reset everything to the defaults (as the
    /// Companion does). Problems are reported through warn.</summary>
    public static Dictionary<string, string[]> Load(Dictionary<string, string[]>? saved, System.Action<string>? warn = null)
    {
        var b = Actions.ToDictionary(a => a.Name, a => a.Default);
        if (saved == null)
            return b;
        foreach (var (action, inputs) in saved)
        {
            if (Find(action) is not { } a)
            {
                warn?.Invoke($"unknown action '{action}' ignored");
                continue;
            }
            var names = (inputs ?? Array.Empty<string>()).Where(i => i != null).Select(i => i.Trim().ToLowerInvariant()).Where(i => i.Length > 0).Distinct().ToArray();
            var bad = names.Select(n => Refuse(a, n)).FirstOrDefault(r => r != null);
            if (bad != null || (a.KeyboardOnly && names.Length == 0))
            {
                warn?.Invoke($"binding for {action} ignored: {bad ?? "it needs a key"}");
                continue;
            }
            b[action] = names;
        }
        var owner = new Dictionary<string, string>();
        foreach (var (action, names) in b)
            foreach (var n in names)
                if (!owner.TryAdd(n, action))
                {
                    warn?.Invoke($"{Pretty(n)} is bound to both {owner[n]} and {action}; using the defaults");
                    return Actions.ToDictionary(x => x.Name, x => x.Default);
                }
        return b;
    }

    /// <summary>Only the actions that differ from their defaults (what is saved).</summary>
    public static Dictionary<string, string[]> Changed(Dictionary<string, string[]> b) =>
        b.Where(kv => Find(kv.Key) is { } a && !kv.Value.SequenceEqual(a.Default)).ToDictionary(kv => kv.Key, kv => kv.Value);
}
