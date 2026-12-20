using System.Numerics;
using ChaosGate;

namespace SkillBar;

internal sealed partial class Plugin
{
    private static readonly string[] ColourStyleNames = { "Game menus (Menu Colours or vanilla)", "Neutral dark" };
    private static readonly string[] ButtonPositions = { "right", "top", "left", "bottom" };

    public void DrawSettings()
    {
        Ui.SeparatorText("Skill Bar");
        Check("Hide the game's button prompt", () => _config.HideGamePrompt, v => _config.HideGamePrompt = v,
            "Makes the game's A/B/X/Y prompt and its skill names invisible. The shortcuts still work as always.");
        Check("Show the skill bar", () => _config.ShowBar, v => _config.ShowBar = v, null);

        Ui.SeparatorText("Shortcut picker");
        if (Ui.Button(_pickerOpen ? "Close the shortcut picker" : "Open the shortcut picker"))
            _pickerOpen = !_pickerOpen;
        Ui.TextDisabled("A window to set each shortcut slot from a list of your skills and items.");
        Check("Show the picker button by the bar", () => _config.ShowPickerButton, v => _config.ShowPickerButton = v,
            "A small button next to the skill bar that opens and closes the picker. Drag it to move it.");
        Ui.SameLine();
        if (Ui.SmallButton("Reset button place"))
        {
            _config.ButtonMoved = false;
            Changed();
        }
        Check("Keyboard in the picker", () => _config.PickerKeys, v => _config.PickerKeys = v,
            "Arrows move, Enter or your Cross key confirms (picks up, then drops on a slot), Escape or your Circle key goes back, Delete or your Square key empties a slot, your L1/R1 keys switch skills and items, Tab switches between the slots and the list. A controller that sends the game's keys (Steam Deck) works the same way. The game sees the keys too.");
        Check("The game ignores keys while the picker is open", () => _config.PickerBlocksGame, v => _config.PickerBlocksGame = v,
            "Like the game's own menus: while the picker is open, the character doesn't walk and Enter doesn't open the map. The mouse and key releases still reach the game.");
        Check("Circle confirms in the picker (Cross goes back)", () => _config.PickerCircleConfirms, v => _config.PickerCircleConfirms = v,
            "Off: like the game's menus, your Cross key and controller A confirm, your Circle key and controller B go back. On: the other way round. Enter and Escape stay as they are.");
        Check("Use a controller in the picker", () => _config.PickerController, v => _config.PickerController = v,
            "For an XInput controller (on by default). D-pad or stick to move, A to pick up and drop, B to go back, Y to clear, X switches between slots and list, LT/RT skills or items, LB/RB set and page. The game sees the presses too.");

        Ui.SeparatorText("Look");
        Ui.SetNextItemWidth(220);
        var layout = _config.Layout;
        if (Ui.Combo("Layout", ref layout, LayoutNames))
        {
            _config.Layout = layout;
            Changed();
        }
        Ui.SetNextItemWidth(220);
        var style = _config.ColourStyle;
        if (Ui.Combo("Colours", ref style, ColourStyleNames))
        {
            _config.ColourStyle = style;
            Changed();
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("Game menus: the colours Menu Colours gives the game's menus, or the vanilla menus' teal when it is off. Neutral: the dark look of earlier versions.");
        if (_config.ColourStyle == 0)
            Ui.TextDisabled("Now: " + _colours.Status);
        DrawFrameSetting();
        Ui.SetNextItemWidth(220);
        var glyphs = _config.Glyphs;
        if (Ui.Combo("Buttons", ref glyphs, GlyphNames))
        {
            _config.Glyphs = glyphs;
            Changed();
        }
        Check("Keyboard keys when no controller is connected", () => _config.KeysWithoutController, v => _config.KeysWithoutController = v,
            "Shows the keyboard keys you use for the shortcuts instead of controller buttons while no controller is plugged in.");
        if (KeyboardGlyphs || _config.KeysWithoutController)
            DrawKeySettings();
        Check("Show every shoulder button's slots", () => _config.AllShoulders, v => _config.AllShoulders = v,
            "Four rows, one per shoulder button; the one the game is showing now is lit. Not in the cross layout.");
        Slider("Size", () => _config.Scale * 100f, v => _config.Scale = v / 100f, 40f, 400f, "%.0f%%");
        Slider("Slot width", () => _config.SlotWidth, v => _config.SlotWidth = v, 90f, 360f, "%.0f px");
        Slider("Gap", () => _config.Gap, v => _config.Gap = v, 0f, 40f, "%.0f px");
        Slider("Opacity", () => _config.Opacity * 100f, v => _config.Opacity = v / 100f, 10f, 100f, "%.0f%%");
        Check("Set and shoulder line on top", () => _config.ShowHeader, v => _config.ShowHeader = v, null);
        Check("SP cost and item count", () => _config.ShowCost, v => _config.ShowCost = v, null);
        Check("Text shadow", () => _config.TextShadow, v => _config.TextShadow = v, null);
        Check("Hide empty slots", () => _config.HideEmpty, v => _config.HideEmpty = v, null);

        if (_config.Layout != 2)
        {
            Ui.SeparatorText("Slot order");
            for (var k = 0; k < 4; k++)
            {
                var b = _config.Order[k];
                Ui.PushId($"order{k}");
                Ui.AlignTextToFramePadding();
                Ui.Text($"{k + 1}. {ButtonName(b)} ({ButtonPositions[b]} button)");
                Ui.SameLine(230);
                Ui.BeginDisabled(k == 0);
                if (Ui.SmallButton("Earlier"))
                    Swap(k, k - 1);
                Ui.EndDisabled();
                Ui.SameLine();
                Ui.BeginDisabled(k == 3);
                if (Ui.SmallButton("Later"))
                    Swap(k, k + 1);
                Ui.EndDisabled();
                Ui.PopId();
            }
        }

        Ui.SeparatorText("Position");
        Check("Move on screen (drag the bar)", () => _config.MoveOnScreen, v => _config.MoveOnScreen = v,
            "Shows the bar with an outline; drag it with the mouse. Untick when done.");
        if (Ui.Button("Reset position"))
        {
            _config.X = _config.Y = -1;
            Changed();
        }
        Ui.TextDisabled("With HUD Layout Editor 1.1.0 or later it also has a box there: \"UiSuite/Skill Bar\".");

        Ui.SeparatorText("Status");
        Ui.TextWrapped("Game: " + _hooks.Status);
        if (_hooks.Found is { Edit: null })
            Ui.TextWrapped("Picker: " + (_hooks.EditWhy ?? "not available on this game version"));
    }

    private void DrawKeySettings()
    {
        Ui.Indent();
        Ui.TextDisabled(ControllerConnected ? "A controller is connected, so the bar shows its buttons now."
            : "No controller: the bar shows keyboard keys. Until it learns yours (as you use your shortcuts) it shows the game's default keys; or type them here.");
        for (var b = 0; b < 4; b++)
        {
            var v = _config.FaceKeys[b];
            Ui.SetNextItemWidth(70);
            if (Ui.InputTextWithHint($"##face{b}", DefaultFaceKeys[b], ref v, 16))
            {
                _config.FaceKeys[b] = v.Trim();
                Changed();
            }
            Ui.SameLine();
            Ui.Text($"{XboxLetters[b]} / {new[] { "Circle", "Triangle", "Square", "Cross" }[b]} ({ButtonPositions[b]} button)");
        }
        for (var c = 0; c < 4; c++)
        {
            var v = _config.ShoulderKeys[c];
            Ui.SetNextItemWidth(70);
            if (Ui.InputTextWithHint($"##shoulder{c}", DefaultShoulderKeys[c], ref v, 16))
            {
                _config.ShoulderKeys[c] = v.Trim();
                Changed();
            }
            Ui.SameLine();
            Ui.Text($"{XboxShoulders[c]} / {PsShoulders[c]} row");
        }
        if (Ui.SmallButton("Back to the game's default keys"))
        {
            _config.FaceKeys = new[] { "", "", "", "" };
            _config.ShoulderKeys = new[] { "", "", "", "" };
            Changed();
        }
        Ui.Unindent();
    }

    private void Swap(int a, int b)
    {
        (_config.Order[a], _config.Order[b]) = (_config.Order[b], _config.Order[a]);
        Changed();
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
            set(Math.Clamp(v, min, max));
            Changed();
        }
    }
}
