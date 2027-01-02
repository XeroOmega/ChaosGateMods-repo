using System.Numerics;
using ChaosGate;

namespace MouseLook;

public sealed partial class Plugin
{
    /// <summary>The action waiting for its next input (+ Add), or null.</summary>
    private volatile string? _listen;
    /// <summary>The click on + Add has been let go, so the next mouse button counts.</summary>
    private volatile bool _listenArmed;
    private double _listenSince;
    private string _bindNote = "";
    private string _importPath = "";
    private string _importNote = "";
    private int _pick;
    /// <summary>Inputs heard on the window thread, bound on the render thread.</summary>
    private readonly System.Collections.Concurrent.ConcurrentQueue<(string Action, string Input)> _heard = new();

    private static readonly string[] CameraModes = { "hold", "tap" };

    private void StartListen(string action)
    {
        _listen = action;
        _listenArmed = false;
        _listenSince = _ctx.Game.Time;
        _bindNote = "Press a key or click a mouse button (Escape cancels).";
    }

    /// <summary>A key heard while listening (window thread).</summary>
    private void Heard(int vk)
    {
        if (vk == 0x1B)
        {
            _listen = null;
            _bindNote = "Cancelled.";
            return;
        }
        // Read once: the render thread may cancel listening meanwhile.
        var action = _listen;
        if (action == null)
            return;
        if (Bindings.NameOf.TryGetValue(vk, out var name) && !Bindings.IsMouse(name))
            _heard.Enqueue((action, name));
        else
            _bindNote = $"That key (0x{vk:X2}) can't be bound.";
        _listen = null;
    }

    private void HeardMouse(int vk, bool down)
    {
        if (!_listenArmed)
        {
            // The click on + Add itself: wait for it to be let go.
            if (!down)
                _listenArmed = true;
            return;
        }
        if (!down || _listen is not { } action)
            return;
        _heard.Enqueue((action, Bindings.NameOf[vk]));
        _listen = null;
    }

    /// <summary>Puts input on action; an input another action had moves over (and says so).</summary>
    private void Bind(string action, string input)
    {
        var a = Bindings.Find(action)!;
        if (Bindings.Refuse(a, input) is { } why)
        {
            _bindNote = why + ".";
            return;
        }
        var b = _bindings.ToDictionary(kv => kv.Key, kv => kv.Value);
        string moved = "";
        foreach (var (other, inputs) in b.ToList())
            if (other != action && inputs.Contains(input))
            {
                var left = inputs.Where(i => i != input).ToArray();
                if (Bindings.Find(other)!.KeyboardOnly && left.Length == 0)
                {
                    _bindNote = $"{Bindings.Pretty(input)} is the only key of {Bindings.Find(other)!.Description}; give that one another key first.";
                    return;
                }
                b[other] = left;
                moved = $" (taken from {other})";
            }
        // A toggle has exactly one key; a button may have several.
        b[action] = a.KeyboardOnly ? new[] { input } : b[action].Append(input).Distinct().ToArray();
        _config.Bindings = Bindings.Changed(b);
        _bindNote = $"{Bindings.Pretty(input)} now does {a.Description}{moved}.";
        Changed();
    }

    private void Import(string path, bool quiet)
    {
        var warnings = new List<string>();
        try
        {
            var took = CompanionImport.Apply(path, _config, warnings);
            _config.ImportedFrom = $"{path} ({DateTime.Now:yyyy-MM-dd HH:mm})";
            _importNote = "Imported: " + string.Join(", ", took) + (warnings.Count > 0 ? ". " + string.Join("; ", warnings) : ".");
            _ctx.Log.Info(_importNote);
            if (!quiet)
                Note("Mouse Look", "Imported the Linux Companion's controls.");
            if (_engine != null)
                Changed();
        }
        catch (Exception ex)
        {
            _importNote = $"Could not read {path}: {ex.Message}";
            _ctx.Log.Info(_importNote);
        }
    }

    private XeroMods.SettingsWindow? _window;

    private XeroMods.SettingsWindow Window => _window ??= new XeroMods.SettingsWindow("Mouse Look & Buttons", "v" + _ctx.Manifest.Version, "MouseLook",
        ("Mouse look", "The mouse turns the camera and zooms through the game's own I/J/K/L keys."),
        ("Buttons & keys", "Which of your keys and mouse buttons press the game's buttons."),
        ("Linux Companion", "The same settings as the ReFragmented Linux Companion, and how the two share the work.")) { About = new[]
        {
            ("What it is", "Play with mouse and keyboard the way you would in a modern game. It only presses the game's own keys, one key for each thing you do, so nothing about the game itself is changed."),
            ("Mouse look", "Press F8 and moving the mouse turns the camera. Press F9 to zoom with the scroll wheel (Shift+F9 or Ctrl+F9 make it faster or slower)."),
            ("Buttons and keys", "Your mouse buttons and extra keys can press the controller buttons: Circle, Cross, Square, Triangle and L1 to R3. You choose which is which."),
            ("Linux Companion", "Uses the same settings as the ReFragmented Linux Companion and can import them, so on Linux the two share the work instead of doing it twice."),
        },
        ConfigDirectory = _ctx.ConfigDirectory };

    /// <summary>ChaosGate's own settings window for the plugin: opens the wide one, with a short summary.</summary>
    public void DrawSettings() => Window.DrawLauncher(() =>
    {
        XeroMods.Kit.Status(_capture ? (_engine.Looking ? "Mouse look: on" : "Mouse look: on, paused (chat, menu or focus)") : $"Mouse look: off (press {Bindings.Pretty(_bindings["capture"][0])} in game)",
            _capture ? Colors.Good : Colors.Dim);
        XeroMods.Kit.Status("Mouse: " + (_rawEver ? "raw input" : "raw input (no movement seen yet)"), _rawEver ? Colors.Good : Colors.Dim);
    });

    private void DrawWindow() => Window.Draw(_ctx.Game.OverlayMenuOpen, DrawPage);

    private void DrawPage(int page)
    {
        switch (page)
        {
            case 0: PageMouse(); break;
            case 1: PageButtons(); break;
            case 2: PageCompanion(); break;
        }
    }

    private static readonly string[] GrabItems = { "Auto", "Mouse Look", "Never" };

    private void GrabCard()
    {
        var other = OtherMouse(_ctx.Game.Time);
        XeroMods.Kit.Card("Mouse grab", "Who holds the mouse for looking around. Only one mod should: two at once fight over the pointer and the game stutters.");
        var g = Math.Clamp(_config.MouseGrab, 0, 2);
        if (XeroMods.Kit.Choice("Mouse grab", ref g, GrabItems, 0,
                "Auto: Mouse Look, unless another mouse mod is on (that one keeps the mouse). Mouse Look: always this mod. Never: this mod leaves the mouse alone."))
        {
            _config.MouseGrab = g;
            Save();
        }
        if (other != null && g == 0)
        {
            XeroMods.Kit.Status($"{other} is on, so it holds the mouse and Mouse Look leaves it alone.", Colors.Dim);
            XeroMods.Kit.Note($"Want to try Mouse Look instead? Set Mouse grab to Mouse Look, and switch {other} off in ChaosGate's plugin list (or its own look and menu mouse) so the two don't fight.", Colors.Good);
        }
        else if (other != null && g == 1)
            XeroMods.Kit.Status($"{other} is on too: if the game stutters, switch it off in ChaosGate's plugin list, or set Mouse grab back to Auto.", Colors.Warn);
        else if (g == 2)
            XeroMods.Kit.Status("Mouse Look doesn't hold the mouse.", Colors.Dim);
        else
            XeroMods.Kit.Status("Mouse Look holds the mouse.", Colors.Good);
        XeroMods.Kit.EndCard();
    }

    private void PageMouse()
    {
        var capName = Bindings.Pretty(_bindings["capture"][0]);
        var scrollName = Bindings.Pretty(_bindings["scroll_mode"][0]);
        GrabCard();
        XeroMods.Kit.Card("Now");
        XeroMods.Kit.Status(_capture ? (_engine.Looking ? "Mouse look is on" : "Mouse look is on, paused while chat, a menu or another window has the keyboard") : $"Mouse look is off: press {capName} in game",
            _capture ? Colors.Good : Colors.Dim);
        XeroMods.Kit.Status("Mouse read as " + (_rawEver ? "raw input" : "raw input (no movement seen yet; the cursor is used until it arrives)"), _rawEver ? Colors.Good : Colors.Dim);
        if (_status.Length > 0)
            XeroMods.Kit.Note(_status);
        XeroMods.Kit.EndCard();

        DirectSettings();

        XeroMods.Kit.Card("Mouse look", $"{capName} turns it on and off in game. The cursor is hidden and held in the middle of the window while it is on.");
        Toggle("On when the game starts", _config.StartOn, false, v => _config.StartOn = v, $"Off: press {capName} in game to turn it on.");
        Toggle("Show \"Mouse look\" at the top of the screen", _config.ShowIndicator, true, v => _config.ShowIndicator = v, "A small tag while mouse look is on (dim while it is paused).");
        Slider("Sensitivity", _config.Sensitivity, 0.05f, 10f, "%.2f", 1f, v => _config.Sensitivity = v,
            "How long the camera keys are held per pixel of mouse movement (the Companion's --sensitivity; 1 is its default). The game's own Camera rotation sensitivity (Controls menu) scales the turn speed too.");
        Toggle("Invert zoom", _config.InvertY, false, v => _config.InvertY = v, "Mouse up (and the wheel turned away from you) zooms the other way.");
        var mode = Math.Max(0, Array.IndexOf(CameraModes, _config.CameraKeys));
        if (XeroMods.Kit.Choice("Camera keys", ref mode, new[] { "Hold (smooth)", "Tap (older builds)" }, 0,
                "Hold: the key stays down while movement is pending, which the current game turns smoothly. Tap: 30 ms taps, for older game builds that turned once per key press."))
        {
            _config.CameraKeys = CameraModes[mode];
            Changed();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Scroll zoom", $"{scrollName} switches it in game; Shift+{scrollName} / Ctrl+{scrollName} make scrolling faster / slower.");
        Toggle("The wheel zooms, the mouse only turns", _config.ScrollZoom, false, v => _config.ScrollZoom = v, null);
        Slider("Scroll speed", _config.ScrollStep, 0.1f, 10f, "%.2f", 1f, v => _config.ScrollStep = v,
            "1 matches the mouse: spinning the wheel steadily turns about as fast as moving the mouse steadily. One notch is a short nudge.");
        XeroMods.Kit.EndCard();
    }

    private void PageButtons()
    {
        XeroMods.Kit.Card("When keys work");
        Toggle("Bound keys work while mouse look is off", _config.KeysWhenOff, true, v => _config.KeysWhenOff = v,
            "On: Tab, Space and your other bound keys press their button whenever the game has focus (the Companion's X11 way). Off: only while mouse look is on (its Wayland way). Mouse buttons work only while mouse look is on. Nothing is pressed while chat or the login box has the keyboard.");
        Toggle("A bound key reaches only its button", _config.SwallowBound, true, v => _config.SwallowBound = v,
            "On: the game doesn't also get the key itself (Tab only presses Triangle). Off: it gets both.");
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Bindings", "+ Add, then press a key or click a mouse button (Escape cancels), or List to pick one. Click an input to remove it. Keys the game uses can't be bound.");
        DrawBindings();
        XeroMods.Kit.EndCard();
    }

    private void PageCompanion()
    {
        XeroMods.Kit.Card("Import", "Under Wine or Proton the Companion's config.json is found by itself and was imported once at the first start. Sensitivity, invert, scroll zoom, scroll speed, camera keys and the bindings are taken.");
        var found = CompanionImport.Find();
        XeroMods.Kit.Status(found != null ? "Found: " + found : "No Companion settings found here (on Windows, give the path of a config.json below)",
            found != null ? Colors.Good : Colors.Dim);
        if (found != null && XeroMods.Kit.Action("The Companion's settings", "Import them again"))
            Import(found, quiet: true);
        if (XeroMods.Kit.Row("Another config.json"))
        {
            Ui.SetNextItemWidth(MathF.Max(160, Ui.ContentRegionAvail.X - 120 * XeroMods.Kit.K));
            Ui.InputText("##path", ref _importPath, 400);
            Ui.SameLine();
            Ui.BeginDisabled(_importPath.Trim().Length == 0);
            if (Ui.Button("Import"))
                Import(_importPath.Trim().Trim('"'), quiet: true);
            Ui.EndDisabled();
        }
        if (_config.ImportedFrom.Length > 0)
            XeroMods.Kit.Note("Last import: " + _config.ImportedFrom);
        if (_importNote.Length > 0)
            XeroMods.Kit.Note(_importNote, Colors.Text);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Sharing the work");
        XeroMods.Kit.Note("Companion 4.24.0 doesn't start its X11 helper or Wayland worker while the game starts through ChaosGate with this plugin on, so nothing is pressed twice and Wayland needs no worker or password (--helper-input starts it anyway). With an older Companion, turn its key and mouse bindings off (Keys tab, or --no-x11-input --no-wayland-input).");
        XeroMods.Kit.EndCard();
    }

    private void DrawBindings()
    {
        if (_listen != null && _ctx.Game.Time - _listenSince > 10)
        {
            _listen = null;
            _bindNote = "Nothing pressed; cancelled.";
        }
        foreach (var a in Bindings.Actions)
        {
            var inputs = _bindings[a.Name];
            if (!XeroMods.Kit.Row(a.Description, a.KeyboardOnly ? $"A toggle: one of {Bindings.ToggleKeysText}." : null))
                continue;
            Ui.PushId(a.Name);
            if (inputs.Length == 0)
            {
                Ui.AlignTextToFramePadding();
                Ui.TextDisabled("(none)");
                Ui.SameLine();
            }
            foreach (var n in inputs)
            {
                Ui.PushId(n);
                Ui.PushStyleColor(StyleColor.Button, XeroMods.Kit.Mix(XeroMods.Kit.Accent, XeroMods.Kit.Panel, 0.35f));
                if (Ui.Button(Bindings.Pretty(n)) && !a.KeyboardOnly)
                {
                    var b = _bindings.ToDictionary(kv => kv.Key, kv => kv.Value);
                    b[a.Name] = inputs.Where(i => i != n).ToArray();
                    _config.Bindings = Bindings.Changed(b);
                    _bindNote = $"{Bindings.Pretty(n)} removed from {a.Description}.";
                    Changed();
                }
                Ui.PopStyleColor();
                if (Ui.IsItemHovered() && !a.KeyboardOnly)
                    Ui.SetTooltip("Click to remove");
                Ui.PopId();
                Ui.SameLine();
            }
            var listening = _listen == a.Name;
            if (Ui.Button(listening ? "press..." : a.KeyboardOnly ? "Change" : "+ Add"))
            {
                if (listening)
                    _listen = null;
                else
                    StartListen(a.Name);
            }
            Ui.SameLine();
            if (Ui.Button("List"))
            {
                _pick = 0;
                Ui.OpenPopup("pick");
            }
            if (!inputs.SequenceEqual(a.Default))
            {
                Ui.SameLine();
                if (Ui.SmallButton("Reset"))
                {
                    var b = _bindings.ToDictionary(kv => kv.Key, kv => kv.Value);
                    b[a.Name] = a.Default;
                    var loaded = Bindings.Load(Bindings.Changed(b));
                    _config.Bindings = Bindings.Changed(loaded);
                    _bindNote = loaded[a.Name].SequenceEqual(a.Default) ? $"{a.Description}: default." : "A default input is bound elsewhere; reset everything instead.";
                    Changed();
                }
            }
            if (Ui.BeginPopup("pick"))
            {
                // For a Steam Deck or a controller with no keyboard at hand.
                var choices = Bindings.Inputs.Keys.Where(x => Bindings.Refuse(a, x) == null).OrderBy(x => Bindings.IsMouse(x) ? 0 : 1).ThenBy(x => x).ToList();
                Ui.SetNextItemWidth(200);
                Ui.Combo("##input", ref _pick, choices.Select(Bindings.Pretty).ToList());
                if (Ui.Button("Bind") && _pick < choices.Count)
                {
                    Bind(a.Name, choices[_pick]);
                    Ui.CloseCurrentPopup();
                }
                Ui.EndPopup();
            }
            Ui.PopId();
        }
        if (XeroMods.Kit.Action("Every binding", "Reset all to defaults"))
        {
            _config.Bindings = new();
            _bindNote = "Every binding is back to its default.";
            Changed();
        }
        if (_bindNote.Length > 0)
            XeroMods.Kit.Note(_bindNote, Colors.Text);
        XeroMods.Kit.Note("Keys the game uses (W A S D, I J K L, X Z F M, Q E 1 2 C V, the arrows, Backspace, Left Alt, F1, F2, F12, Enter) can't be bound. Keep ChaosGate's menu key (Insert) free.");
    }

    private void Toggle(string label, bool value, bool def, System.Action<bool> set, string? tip)
    {
        var v = value;
        if (XeroMods.Kit.Toggle(label, ref v, def, tip))
        {
            set(v);
            Changed();
        }
    }

    private void Slider(string label, float value, float min, float max, string format, float def, System.Action<float> set, string? tip)
    {
        var v = value;
        if (XeroMods.Kit.Slider(label, ref v, min, max, format, def, tip))
        {
            set(v);
            Changed();
        }
    }
}
