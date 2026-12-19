using System.Numerics;
using ChaosGate;

namespace UiMenu;

public sealed partial class Plugin
{
    private static readonly string[] ColourStyleNames = { "Follow Menu Colours (vanilla when off)", "Always vanilla" };
    private static readonly string[] ClickModeNames = { "Click picks the entry", "Click only moves the cursor" };

    // Keys offered for the game's confirm, back and menu keys; "Learn" takes any other.
    private static readonly (int Vk, string Name)[] KeyChoices =
    {
        (0x0D, "Enter"), (0x20, "Space"), (0x1B, "Escape"), (0x08, "Backspace"), (0x4D, "M"), (0x5A, "Z"), (0x58, "X"),
        (0x43, "C"), (0x45, "E"), (0x46, "F"), (0x51, "Q"), (0x09, "Tab"),
    };

    private int _learning = -1;
    private double _learnStart;
    private readonly bool[] _learnWasDown = new bool[256];

    internal static string KeyName(int vk)
    {
        foreach (var (v, n) in KeyChoices)
            if (v == vk)
                return n;
        if (vk is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A)
            return ((char)vk).ToString();
        if (vk is >= 0x70 and <= 0x87)
            return "F" + (vk - 0x6F);
        return vk switch { 0x25 => "Left", 0x26 => "Up", 0x27 => "Right", 0x28 => "Down", _ => $"key 0x{vk:X2}" };
    }

    public void DrawSettings()
    {
        Ui.SeparatorText("Menu");
        Check("Replace the game's menu (M)", () => _config.ReplaceMenu, v => _config.ReplaceMenu = v,
            "Draws UI Menu's menu in place of the game's top-level M menu. The game's sub-menus and pages still show as they are.");
        Check("Help on mouse-over", () => _config.HelpTooltips, v => _config.HelpTooltips = v,
            "Hold the mouse over an entry to see the game's help for it. The game's own help line under the menu is hidden while UI Menu draws the menu.");
        Check("Show the menu button", () => _config.ShowMenuButton, v => _config.ShowMenuButton = v,
            "A small button on screen that opens the menu (it presses the game's menu key). Move it with the HUD Layout Editor.");
        Ui.SameLine();
        if (Ui.SmallButton("Reset button place"))
        {
            _config.ButtonMoved = false;
            Changed();
        }
        if (Ui.SmallButton("Reset menu place"))
        {
            _config.X = _config.Y = -1;
            Changed();
        }
        Ui.TextDisabled("Move and size the menu and its button with the HUD Layout Editor (UiMenu / Menu, UiMenu / Menu Button).");

        Ui.SeparatorText("Screens (testing)");
        Check("Replace the game's list screens", () => _config.ReplaceScreens, v => _config.ReplaceScreens = v,
            "Draws UI Menu's own Skills, Items, Key Items, Discard, Status and Equipment screens over the game's. The game's screen stays open underneath: its keys, tabs, prompts and actions all work as always.");
        Ui.Indent();
        Ui.BeginDisabled(!_config.ReplaceScreens);
        foreach (var (id, name) in new[] { (2, "Skills"), (3, "Items"), (4, "Key Items"), (5, "Discard"), (6, "Status"), (7, "Equipment") })
        {
            if (id != 2)
                Ui.SameLine();
            var on = (_config.ScreenMask & (1 << id)) != 0;
            if (Ui.Checkbox(name + "##scr" + id, ref on))
            {
                _config.ScreenMask = on ? _config.ScreenMask | (1 << id) : _config.ScreenMask & ~(1 << id);
                Changed();
            }
        }
        Check("Show the selected entry's help under the list", () => _config.SelectedHelp, v => _config.SelectedHelp = v,
            "For a controller: the help of the entry the game's cursor is on, under the list. Mouse-over help works either way.");
        Slider("Screen width", () => _config.ScreenWidth, v => _config.ScreenWidth = v, 360f, 1000f, "%.0f px");
        Slider("Screen height", () => _config.ScreenHeight, v => _config.ScreenHeight = v, 260f, 800f, "%.0f px");
        Ui.EndDisabled();
        Ui.Unindent();
        Ui.TextDisabled("Move and size the screens with the HUD Layout Editor (UiMenu / Screens).");

        Ui.SeparatorText("Look");
        Ui.SetNextItemWidth(260);
        var style = _config.ColourStyle;
        if (Ui.Combo("Colours", ref style, ColourStyleNames))
        {
            _config.ColourStyle = style;
            Changed();
        }
        Ui.TextDisabled("Now: " + (_config.ColourStyle == 1 ? "vanilla" : _colours.Status));
        Slider("Size", () => _config.Scale * 100f, v => _config.Scale = v / 100f, 50f, 300f, "%.0f%%");
        Slider("Width", () => _config.Width, v => _config.Width = v, 160f, 600f, "%.0f px");
        Slider("Opacity", () => _config.Opacity * 100f, v => _config.Opacity = v / 100f, 20f, 100f, "%.0f%%");

        Ui.SeparatorText("Clicks and keys");
        Ui.SetNextItemWidth(260);
        var mode = _config.ClickMode;
        if (Ui.Combo("Clicking an entry", ref mode, ClickModeNames))
        {
            _config.ClickMode = mode;
            Changed();
        }
        Ui.TextDisabled("A click moves the game's own cursor to the entry, then presses the game's confirm key once.");
        Ui.TextDisabled("Set these to the keys you use in the game:");
        KeyRow(0, "Confirm", () => _config.ConfirmKey, v => _config.ConfirmKey = v);
        KeyRow(1, "Back", () => _config.BackKey, v => _config.BackKey = v);
        KeyRow(2, "Open menu", () => _config.MenuKey, v => _config.MenuKey = v);
        PollLearn();


        if (Ui.CollapsingHeader("Screen report (helps build the Items, Skills, Status and other screens)"))
            DrawReport();
        if (Ui.CollapsingHeader("Status and diagnostics"))
            DrawDiagnostics();
    }

    private void KeyRow(int which, string label, Func<int> get, Action<int> set)
    {
        Ui.PushId("key" + which);
        Ui.AlignTextToFramePadding();
        Ui.Text(label + ":");
        Ui.SameLine(110);
        var names = KeyChoices.Select(k => k.Name).ToList();
        var cur = Array.FindIndex(KeyChoices, k => k.Vk == get());
        if (cur < 0)
        {
            names.Add(KeyName(get()));
            cur = names.Count - 1;
        }
        Ui.SetNextItemWidth(140);
        if (Ui.Combo("##k", ref cur, names) && cur < KeyChoices.Length)
        {
            set(KeyChoices[cur].Vk);
            Changed();
        }
        Ui.SameLine();
        if (_learning == which)
        {
            Ui.TextColored(Colors.Accent, "press a key...");
            Ui.SameLine();
            if (Ui.SmallButton("Stop"))
                _learning = -1;
        }
        else if (Ui.SmallButton("Learn"))
        {
            _learning = which;
            _learnStart = _ctx.Game.Time;
            for (var k = 0; k < 256; k++)
                _learnWasDown[k] = GetAsyncKeyState(k) < 0;
        }
        Ui.PopId();
    }

    private void PollLearn()
    {
        if (_learning < 0)
            return;
        if (_ctx.Game.Time - _learnStart > 10)
        {
            _learning = -1;
            return;
        }
        for (var k = 0x08; k < 0xFF; k++)
        {
            if (k is 0x10 or 0x11 or 0x12 or >= 0x01 and <= 0x06)
                continue; // mouse buttons and the generic shift/ctrl/alt
            var down = GetAsyncKeyState(k) < 0;
            if (down && !_learnWasDown[k])
            {
                switch (_learning)
                {
                    case 0: _config.ConfirmKey = k; break;
                    case 1: _config.BackKey = k; break;
                    default: _config.MenuKey = k; break;
                }
                _learning = -1;
                Changed();
                return;
            }
            _learnWasDown[k] = down;
        }
    }

    private void DrawDiagnostics()
    {
        Ui.TextWrapped("Hook: " + _hook.Status);
        if (_hook.DescriptionStatus.Length > 0)
            Ui.TextWrapped("Help line: " + _hook.DescriptionStatus);
        if (_hook.Found is { } f)
        {
            Ui.TextDisabled($"draw +0x{f.Draw:X}, calls {string.Join(", ", f.Calls.Select(c => "+0x" + c.ToString("X")))}");
            Ui.TextDisabled($"popup +0x{f.Popup:X}, cursor +0x{f.Cursor:X}, page +0x{f.Page:X}, list +0x{f.EntriesPtr:X}");
        }
        Ui.TextDisabled($"menu drawn {_hook.Sequence} times, hidden {_hook.HiddenCount}; up now: {(_menuVisible ? "yes" : "no")}");
        if (_haveMenu)
        {
            var popup = _menu.Popup == -1 ? "none" : $"0x{_menu.Popup:X}";
            Ui.TextDisabled($"page {_menu.Page}, popup {popup}, cursor {_menu.Cursor}, popup cursor {_menu.PopupCursor}, options {_menu.Options.Count}, entries {string.Join(" ", _menu.Entries)}");
        }
        Ui.TextWrapped("Screens: " + _screens.Status);
        if (_screens.Found is { } sf)
            Ui.TextDisabled($"screen draw +0x{sf.Screen:X}, list builder +0x{sf.Builder:X}, tab +0x{sf.Tab:X}, prompt +0x{sf.Busy:X}");
        Ui.TextDisabled($"screens drawn {_screens.CallCount} times, lists copied {_screens.CopyCount}, hidden {_screens.HiddenCount}; open now: {(_screenOpen ? "screen " + _screens.LastScreen : "no")}");
        if (_haveScreen)
            Ui.TextDisabled($"tab {_scr.Tab}, index {_scr.Index}, scroll {_scr.Scroll}, cursor 0x{_scr.Packed:X}, entries {_scr.Records.Count}/{_scr.InAll}"
                + (_scr.Packed == ScreenHook.Pack(_scr.Id, _scr.Tab, _scr.Index) ? "" : " (clicks off: cursor differs)"));
        if (_screens.TextStatus.Length > 0)
            Ui.TextDisabled("Status and Equipment: " + _screens.TextStatus + $" (texts captured {_screens.CaptureCount} times, {_scr.Texts.Count} now)");
        Ui.TextDisabled("Names: " + _catalogStatus);
        Ui.TextDisabled("Colours: " + _colours.Status);
    }

    private void Check(string label, Func<bool> get, Action<bool> set, string? tip)
    {
        var v = get();
        if (Ui.Checkbox(label, ref v))
        {
            set(v);
            Changed();
        }
        if (tip != null && Ui.IsItemHovered())
            Ui.SetTooltip(tip);
    }

    private void Slider(string label, Func<float> get, Action<float> set, float min, float max, string format)
    {
        var v = get();
        Ui.SetNextItemWidth(220);
        if (Ui.SliderFloat(label, ref v, min, max, format))
        {
            set(v);
            Changed();
        }
    }

    private string _reportSaved = "";

    private void DrawReport()
    {
        Ui.TextWrapped("UI Menu doesn't draw the game's Items, Key Items, Skills, Status, Equipment, Shortcut, Area Info, Card and "
            + "Party screens yet. To help build them: press Start, then (controller or keyboard) open the menu, go into each of "
            + "those screens, move up and down a few rows, open an item's choices, and back out (Escape). Then press Save and "
            + "send the file. It notes only which navigation keys or controller buttons you pressed and which of the menu's numbers changed; it "
            + "changes nothing in the game.");
        if (!_report.Recording)
        {
            if (Ui.Button("Start"))
                _report.Start();
        }
        else if (Ui.Button("Stop"))
            _report.Stop();
        Ui.SameLine();
        if (Ui.Button("Save"))
        {
            try { _reportSaved = "Saved: " + _report.Save(_ctx.ConfigDirectory); }
            catch (Exception ex) { _reportSaved = "Not saved: " + ex.Message; }
        }
        Ui.TextDisabled(_report.Status);
        if (_reportSaved.Length > 0)
            Ui.TextWrapped(_reportSaved);
    }
}
