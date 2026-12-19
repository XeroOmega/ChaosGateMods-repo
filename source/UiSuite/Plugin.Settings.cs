using System.Numerics;
using ChaosGate;

namespace UiSuite;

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
    private string _diagNote = "";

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
            "Draws UI Suite's menu in place of the game's top-level M menu. The game's sub-menus and pages still show as they are.");
        Check("Show the menu button", () => _config.ShowMenuButton, v => _config.ShowMenuButton = v,
            "A small button on screen that opens the menu (it presses the game's menu key). Drag it to move it.");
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
        Ui.TextDisabled("Drag the menu's title to move it, or place both in the HUD Layout Editor (UiSuite).");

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

        Ui.SeparatorText("Optimize Equipment");
        if (Ui.Button(_optOpen ? "Close Optimize Equipment" : "Open Optimize Equipment"))
            _optOpen = !_optOpen;
        Ui.TextDisabled("Equipment list: " + _catalogStatus);
        Ui.TextDisabled(AppDomain.CurrentDomain.GetData(SkillBarBags) is Func<byte[][]?>
            ? "Bags: shared by Skill Bar" : "Bags: needs Skill Bar 1.3.1 or later");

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
        if (_hook.Found is { } f)
        {
            Ui.TextDisabled($"draw +0x{f.Draw:X}, calls {string.Join(", ", f.Calls.Select(c => "+0x" + c.ToString("X")))}");
            Ui.TextDisabled($"popup +0x{f.Popup:X}, cursor +0x{f.Cursor:X}, page +0x{f.Page:X}, list +0x{f.EntriesPtr:X}");
        }
        Ui.TextDisabled($"menu drawn {_hook.Sequence} times, hidden {_hook.HiddenCount}; up now: {(_menuVisible ? "yes" : "no")}");
        if (_haveMenu)
        {
            var popup = _menu.Popup == -1 ? "none" : $"0x{_menu.Popup:X}";
            Ui.TextDisabled($"page {_menu.Page}, popup {popup}, cursor {_menu.Cursor}, entries {string.Join(" ", _menu.Entries)}");
        }
        Ui.TextDisabled("Colours: " + _colours.Status);
        if (Ui.Button("Save a copy of my bags (for bug reports)"))
            SaveBags();
        if (_diagNote.Length > 0)
            Ui.TextWrapped(_diagNote);
    }

    private void SaveBags()
    {
        try
        {
            if (AppDomain.CurrentDomain.GetData(SkillBarBags) is not Func<byte[][]?> f || f() is not { } bags)
            {
                _diagNote = "Bags not available (needs Skill Bar 1.3.1, in a town or field).";
                return;
            }
            Directory.CreateDirectory(_ctx.ConfigDirectory);
            var path = Path.Combine(_ctx.ConfigDirectory, $"bags-{DateTime.Now:yyyyMMdd-HHmmss}.bin");
            using var fs = File.Create(path);
            foreach (var b in bags)
            {
                fs.Write(BitConverter.GetBytes(b.Length));
                fs.Write(b);
            }
            _diagNote = "Saved " + path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _diagNote = "Could not save: " + ex.Message;
        }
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
}
