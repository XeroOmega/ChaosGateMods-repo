using System.Numerics;
using ChaosGate;

namespace SkillBar;

internal sealed partial class Plugin
{
    private static readonly string[] ColourStyleNames = { "Game menus (Menu Colours or vanilla)", "Neutral dark" };
    private static readonly string[] ButtonPositions = { "right", "top", "left", "bottom" };

    public void DrawSettings()
    {
        var d = Defaults;
        XeroMods.Kit.Card("Skill Bar");
        Check("Hide the game's button prompt", () => _config.HideGamePrompt, v => _config.HideGamePrompt = v, d.HideGamePrompt,
            "Makes the game's A/B/X/Y prompt and its skill names invisible. The shortcuts still work as always.");
        Check("Show the skill bar", () => _config.ShowBar, v => _config.ShowBar = v, d.ShowBar, null);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Shortcut picker", "A window to set each shortcut slot from a list of your skills and items.");
        if (XeroMods.Kit.Action("Shortcut picker", _pickerOpen ? "Close the shortcut picker" : "Open the shortcut picker"))
            _pickerOpen = !_pickerOpen;
        Check("Show the picker button by the bar", () => _config.ShowPickerButton, v => _config.ShowPickerButton = v, d.ShowPickerButton,
            "A small button next to the skill bar that opens and closes the picker. Drag it to move it.");
        if (XeroMods.Kit.Action("Picker button place", "Reset button place"))
        {
            _config.ButtonMoved = false;
            Changed();
        }
        Check("Keyboard in the picker", () => _config.PickerKeys, v => _config.PickerKeys = v, d.PickerKeys,
            "Arrows move, Enter or your Cross key confirms (picks up, then drops on a slot), Escape or your Circle key goes back, Delete or your Square key empties a slot, your L1/R1 keys switch skills and items, Tab switches between the slots and the list. A controller that sends the game's keys (Steam Deck) works the same way. The game sees the keys too.");
        Check("The game ignores keys while the picker is open", () => _config.PickerBlocksGame, v => _config.PickerBlocksGame = v, d.PickerBlocksGame,
            "Like the game's own menus: while the picker is open, the character doesn't walk and Enter doesn't open the map. The mouse and key releases still reach the game.");
        Check("Circle confirms in the picker (Cross goes back)", () => _config.PickerCircleConfirms, v => _config.PickerCircleConfirms = v, d.PickerCircleConfirms,
            "Off: like the game's menus, your Cross key and controller A confirm, your Circle key and controller B go back. On: the other way round. Enter and Escape stay as they are.");
        Check("Use a controller in the picker", () => _config.PickerController, v => _config.PickerController = v, d.PickerController,
            "For an XInput controller (on by default). D-pad or stick to move, A to pick up and drop, B to go back, Y to clear, X switches between slots and list, LT/RT skills or items, LB/RB set and page. The game sees the presses too.");
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Look");
        var layout = _config.Layout;
        if (XeroMods.Kit.Choice("Layout", ref layout, LayoutNames, d.Layout))
        {
            _config.Layout = layout;
            Changed();
        }
        Check("Break apart (each button on its own)", () => _config.BreakApart, v => _config.BreakApart = v, d.BreakApart,
            "Splits the bar into four buttons you place one by one: drag each with Move on screen, or move and size each in the HUD Layout Editor (\"Skill Button Right\", \"Top\", \"Left\", \"Bottom\"). Until moved, each sits where it is in the bar's layout. No set and shoulder line on top.");
        var style = _config.ColourStyle;
        if (XeroMods.Kit.Choice("Colours", ref style, ColourStyleNames, d.ColourStyle,
                "Game menus: the colours Menu Colours gives the game's menus, or the vanilla menus' teal when it is off. Neutral: the dark look of earlier versions."))
        {
            _config.ColourStyle = style;
            Changed();
        }
        if (_config.ColourStyle == 0)
            XeroMods.Kit.Note("Now: " + _colours.Status);
        var glyphs = _config.Glyphs;
        if (XeroMods.Kit.Choice("Buttons", ref glyphs, GlyphNames, d.Glyphs))
        {
            _config.Glyphs = glyphs;
            Changed();
        }
        Check("Show every shoulder button's slots", () => _config.AllShoulders, v => _config.AllShoulders = v, d.AllShoulders,
            "Four rows, one per shoulder button; the one the game is showing now is lit. Not in the cross layout.");
        Slider("Size", () => _config.Scale * 100f, v => _config.Scale = v / 100f, 40f, 400f, "%.0f%%", d.Scale * 100f);
        Slider("Slot width", () => _config.SlotWidth, v => _config.SlotWidth = v, 90f, 360f, "%.0f px", d.SlotWidth);
        Slider("Gap", () => _config.Gap, v => _config.Gap = v, 0f, 40f, "%.0f px", d.Gap);
        Slider("Opacity", () => _config.Opacity * 100f, v => _config.Opacity = v / 100f, 10f, 100f, "%.0f%%", d.Opacity * 100f);
        Check("Set and shoulder line on top", () => _config.ShowHeader, v => _config.ShowHeader = v, d.ShowHeader, null);
        Check("SP cost and item count", () => _config.ShowCost, v => _config.ShowCost = v, d.ShowCost, null);
        Check("Text shadow", () => _config.TextShadow, v => _config.TextShadow = v, d.TextShadow, null);
        Check("Hide empty slots", () => _config.HideEmpty, v => _config.HideEmpty = v, d.HideEmpty, null);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Slot border");
        DrawFrameSetting();
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Keyboard keys");
        Check("Keyboard keys when no controller is connected", () => _config.KeysWithoutController, v => _config.KeysWithoutController = v, d.KeysWithoutController,
            "Shows the keyboard keys you use for the shortcuts instead of controller buttons while no controller is plugged in.");
        if (KeyboardGlyphs || _config.KeysWithoutController)
            DrawKeySettings();
        XeroMods.Kit.EndCard();

        if (_config.Layout != 2)
        {
            XeroMods.Kit.Card("Slot order");
            for (var k = 0; k < 4; k++)
            {
                var b = _config.Order[k];
                if (!XeroMods.Kit.Row($"{k + 1}. {ButtonName(b)} ({ButtonPositions[b]} button)"))
                    continue;
                Ui.PushId($"order{k}");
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
            XeroMods.Kit.EndCard();
        }

        XeroMods.Kit.Card("Position");
        Check("Move on screen (drag the bar)", () => _config.MoveOnScreen, v => _config.MoveOnScreen = v, d.MoveOnScreen,
            "Shows the bar (or each button, broken apart) with an outline; drag it with the mouse. Untick when done.");
        if (XeroMods.Kit.Action("Position", "Reset position"))
        {
            _config.X = _config.Y = -1;
            _config.PieceX = new[] { -1f, -1f, -1f, -1f };
            _config.PieceY = new[] { -1f, -1f, -1f, -1f };
            Changed();
        }
        XeroMods.Kit.Note(_config.BreakApart
            ? "Broken apart, the buttons go back into the bar's layout. In the HUD Layout Editor each has a box: \"UiSuite: Skill Button Right\", \"Top\", \"Left\", \"Bottom\"."
            : "With HUD Layout Editor 1.1.0 or later it also has a box there: \"UiSuite/Skill Bar\".");
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Status");
        XeroMods.Kit.Note("Game: " + _hooks.Status, Colors.Text);
        ModuleContext.WindowControlStatus(("prompt", "SkillBar", "Button prompt"));
        if (_hooks.Found is { Edit: null })
            XeroMods.Kit.Note("Picker: " + (_hooks.EditWhy ?? "not available on this game version"), Colors.Text);
        XeroMods.Kit.EndCard();
    }

    /// <summary>The settings' defaults, for each row's Reset.</summary>
    private static readonly Config Defaults = new();

    private void DrawKeySettings()
    {
        XeroMods.Kit.Note(ControllerConnected ? "A controller is connected, so the bar shows its buttons now."
            : "No controller: the bar shows keyboard keys. Until it learns yours (as you use your shortcuts) it shows the game's default keys; or type them here.");
        var k = XeroMods.Kit.K;
        for (var b = 0; b < 4; b++)
        {
            if (!XeroMods.Kit.Row($"{XboxLetters[b]} / {new[] { "Circle", "Triangle", "Square", "Cross" }[b]} ({ButtonPositions[b]} button)"))
                continue;
            var v = _config.FaceKeys[b];
            Ui.SetNextItemWidth(90 * k);
            if (Ui.InputTextWithHint($"##face{b}", DefaultFaceKeys[b], ref v, 16))
            {
                _config.FaceKeys[b] = v.Trim();
                Changed();
            }
        }
        for (var c = 0; c < 4; c++)
        {
            if (!XeroMods.Kit.Row($"{XboxShoulders[c]} / {PsShoulders[c]} row"))
                continue;
            var v = _config.ShoulderKeys[c];
            Ui.SetNextItemWidth(90 * k);
            if (Ui.InputTextWithHint($"##shoulder{c}", DefaultShoulderKeys[c], ref v, 16))
            {
                _config.ShoulderKeys[c] = v.Trim();
                Changed();
            }
        }
        if (XeroMods.Kit.Action("Typed keys", "Back to the game's default keys"))
        {
            _config.FaceKeys = new[] { "", "", "", "" };
            _config.ShoulderKeys = new[] { "", "", "", "" };
            Changed();
        }
    }

    private void Swap(int a, int b)
    {
        (_config.Order[a], _config.Order[b]) = (_config.Order[b], _config.Order[a]);
        Changed();
    }

    private void Check(string label, Func<bool> get, Action<bool> set, bool def, string? tip)
    {
        var v = get();
        if (XeroMods.Kit.Toggle(label, ref v, def, tip))
        {
            set(v);
            Changed();
        }
    }

    private void Slider(string label, Func<float> get, Action<float> set, float min, float max, string format, float def, string? tip = null)
    {
        var v = get();
        if (XeroMods.Kit.Slider(label, ref v, min, max, format, def, tip))
        {
            set(Math.Clamp(v, min, max));
            Changed();
        }
    }
}
