using System.Text.Json;

namespace MouseLook;

// Saved to data\pluginConfigs\MouseLook\config.json. The control settings have the Companion's names and meanings.
public sealed class Config
{
    public int Version { get; set; } = 1;

    /// <summary>Mouse movement turns the camera at this speed (the Companion's --sensitivity, 0.05 to 100).</summary>
    public float Sensitivity { get; set; } = 1f;
    /// <summary>Moving the mouse up zooms the other way (--invert-y).</summary>
    public bool InvertY { get; set; }
    /// <summary>Zoom on the scroll wheel instead of up/down movement (--scroll-zoom, F9).</summary>
    public bool ScrollZoom { get; set; }
    /// <summary>Scroll speed relative to the mouse (--scroll-step, Shift/Ctrl+F9; 0.1 to 10).</summary>
    public float ScrollStep { get; set; } = 1f;
    /// <summary>"hold" (default): the camera key is held while movement is pending; "tap": 30 ms taps (--camera-keys).</summary>
    public string CameraKeys { get; set; } = "hold";
    /// <summary>Only the actions changed from their defaults, input names as in the Companion (--bind).</summary>
    public Dictionary<string, string[]> Bindings { get; set; } = new();

    /// <summary>Mouse look is on when the game starts (otherwise press the capture key).</summary>
    public bool StartOn { get; set; }
    /// <summary>A small "Mouse look" tag at the top of the screen while it is on.</summary>
    public bool ShowIndicator { get; set; } = true;
    /// <summary>The bound keyboard keys (Tab, Space...) work while mouse look is off too, as on the Companion's X11
    /// backend; off: only while it is on, as on its Wayland worker.</summary>
    public bool KeysWhenOff { get; set; } = true;
    /// <summary>The inputs bound to an action reach only the action, not the game too.</summary>
    public bool SwallowBound { get; set; } = true;

    /// <summary>Where the settings were imported from, and when (shown in the settings).</summary>
    public string ImportedFrom { get; set; } = "";
    /// <summary>The first start looked for the Companion's config.json (so it is imported once by itself).</summary>
    public bool ImportChecked { get; set; }
    /// <summary>2.0: R added once to a mouse look toggle that was F8 alone.</summary>
    public bool ToggleRAdded { get; set; }

    // ---- Mouse Look 2.0 (the camera moved directly; testers with a developer key until approved) ------------------
    /// <summary>Move the game's camera directly (turn, tilt and zoom) instead of pressing the camera keys.</summary>
    public bool DirectCamera { get; set; } = true;
    /// <summary>With the direct camera: the mouse looks whenever no game menu is up (F8 still turns it off and on).
    /// The game's menus are known from UI Suite 2.6.1 or later; without it, F8 only.</summary>
    public bool AutoLook { get; set; } = true;
    /// <summary>Who holds the mouse: 0 Auto (Mouse Look, unless another mouse mod is on: that one keeps it),
    /// 1 Mouse Look (even with another mouse mod on), 2 never (Mouse Look only does its keys and settings).</summary>
    public int MouseGrab { get; set; }
    /// <summary>Degrees the camera turns for 100 pixels of mouse movement (times Sensitivity).</summary>
    public float TurnSpeed { get; set; } = 15f;
    /// <summary>Degrees it tilts for 100 pixels up or down (times Sensitivity).</summary>
    public float TiltSpeed { get; set; } = 10f;
    /// <summary>Game units the camera zooms for one wheel notch.</summary>
    public float ZoomStep { get; set; } = 120f;
    /// <summary>Seconds the camera takes to catch up with the mouse (an exponential ease; 0: at once).</summary>
    public float Smoothing { get; set; } = 0.06f;
}

/// <summary>Reads the ReFragmented Linux Companion's config.json: under Wine or Proton from the Linux home (drive Z:),
/// or from any path given.</summary>
internal static class CompanionImport
{
    /// <summary>Where the Companion keeps config.json, as Windows paths this process can open: under Wine, the Unix
    /// $XDG_CONFIG_HOME or $HOME/.config through drive Z:. Nothing on plain Windows.</summary>
    public static IEnumerable<string> Candidates()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dir in new[]
                 {
                     Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"),
                     Environment.GetEnvironmentVariable("HOME") is { Length: > 0 } h ? h.TrimEnd('/') + "/.config" : null,
                 })
        {
            if (string.IsNullOrEmpty(dir) || !dir.StartsWith('/'))
                continue;
            var path = "Z:" + dir.Replace('/', '\\') + "\\refragmented-linux\\config.json";
            if (seen.Add(path))
                yield return path;
        }
    }

    public static string? Find() => Candidates().FirstOrDefault(p =>
    {
        try { return File.Exists(p); }
        catch (Exception) { return false; }
    });

    /// <summary>Copies the control settings and bindings from a Companion config.json into config. Returns what
    /// was taken, or throws with why it couldn't be read.</summary>
    public static List<string> Apply(string path, Config config, List<string> warnings)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("not a settings file");
        var took = new List<string>();
        if (root.TryGetProperty("sensitivity", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetDouble(out var sv) && sv > 0)
        {
            config.Sensitivity = (float)Math.Clamp(sv, 0.05, 100);
            took.Add($"sensitivity {config.Sensitivity:0.##}");
        }
        if (root.TryGetProperty("invert_y", out var iy) && iy.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            config.InvertY = iy.GetBoolean();
            took.Add("invert " + (config.InvertY ? "on" : "off"));
        }
        if (root.TryGetProperty("scroll_zoom", out var sz) && sz.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            config.ScrollZoom = sz.GetBoolean();
            took.Add("scroll zoom " + (config.ScrollZoom ? "on" : "off"));
        }
        if (root.TryGetProperty("scroll_step", out var st) && st.ValueKind == JsonValueKind.Number && st.TryGetDouble(out var stv) && stv > 0)
        {
            config.ScrollStep = (float)Math.Clamp(stv, 0.1, 10);
            took.Add($"scroll speed {config.ScrollStep:0.##}");
        }
        if (root.TryGetProperty("camera_keys", out var ck) && ck.ValueKind == JsonValueKind.String && ck.GetString() is "hold" or "tap")
        {
            config.CameraKeys = ck.GetString()!;
            took.Add("camera keys " + config.CameraKeys);
        }
        if (root.TryGetProperty("bindings", out var b) && b.ValueKind == JsonValueKind.Object)
        {
            var raw = new Dictionary<string, string[]>();
            foreach (var p in b.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.Array)
                    raw[p.Name] = p.Value.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToArray();
            var loaded = MouseLook.Bindings.Load(raw, warnings.Add);
            config.Bindings = MouseLook.Bindings.Changed(loaded);
            took.Add(config.Bindings.Count == 0 ? "bindings (all default)" : $"{config.Bindings.Count} changed binding(s)");
        }
        else
        {
            config.Bindings = new();
            took.Add("bindings (all default)");
        }
        foreach (var other in new[] { "camera_feel", "block_real_keys" })
            if (root.TryGetProperty(other, out var o) && o.ValueKind == JsonValueKind.String && o.GetString() is { } v && v != "off" && v != "follow")
                warnings.Add($"{other} = {v} is a Companion-only setting and was not taken");
        return took;
    }
}
