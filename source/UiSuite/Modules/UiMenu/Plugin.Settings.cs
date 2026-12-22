using System.Numerics;
using ChaosGate;

namespace UiMenu;

internal sealed partial class Plugin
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
            "Draws UI Suite's menu in place of the game's top-level M menu. The game's sub-menus and pages still show as they are.");
        Check("Help on mouse-over", () => _config.HelpTooltips, v => _config.HelpTooltips = v,
            "Hold the mouse over an entry to see the game's help for it. The game's own help line under the menu is hidden while UI Suite draws the menu.");
        Check("Shortcut opens the Shortcut Picker", () => _config.ShortcutOpensPicker, v => _config.ShortcutOpensPicker = v,
            "Clicking Shortcut in the menu closes the menu and opens UI Suite's Shortcut Picker instead of the game's shortcut screen. Needs the Skill bar part on.");
        Check("Social, Card and Member Address too", () => _config.ReplaceSocial, v => _config.ReplaceSocial = v,
            "UI Suite draws the Social, Card and Party pages, Member Address and the Card's Send, Edit and Requests screens. Off: the game's own.");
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
        Ui.TextDisabled("Move and size the menu and its button with the HUD Layout Editor (UiSuite / Main Menu, UiSuite / Main Menu Button).");

        Ui.SeparatorText("Screens (testing)");
        Check("Replace the game's list screens", () => _config.ReplaceScreens, v => _config.ReplaceScreens = v,
            "Draws UI Suite's own Skills, Items, Key Items, Discard, Status and Equipment screens over the game's. The game's screen stays open underneath: its keys, tabs, prompts and actions all work as always.");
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
        Check("Status and Equipment fit their content", () => _config.FitCaptured, v => _config.FitCaptured = v,
            "Status and Equipment get a window the size of the game's texts on them, no bigger than the screen size above.");
        Ui.EndDisabled();
        Ui.Unindent();
        Ui.TextDisabled("Move and size the screens with the HUD Layout Editor (UiSuite / Screens).");
        DrawVanillaBoxSettings();
        DrawPortraitSettings();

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

    private void DrawPortraitSettings()
    {
        Ui.SeparatorText("Status face picture");
        Check("Show the face picture on Status", () => _config.ShowPortrait, v => _config.ShowPortrait = v,
            "Your character's face, the same picture the game's own Status screen shows, left of your name.");
        if (_portraits.Status.Length > 0)
            Ui.TextDisabled(_portraits.Status);
    }
}
