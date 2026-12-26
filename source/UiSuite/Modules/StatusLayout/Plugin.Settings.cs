using System.Numerics;
using ChaosGate;

namespace StatusLayout;

internal sealed partial class Plugin
{
    private static readonly string[] TimerModeNames = { "Numbers", "Bars", "Numbers and bars", "Neither" };
    private static readonly string[] TextPlaceNames = { "Under the icon", "Over the icon's lower half", "Centred on the icon" };

    private void StatusLines()
    {
        if (_data.Warn)
            Ui.TextColored(Colors.Warn, _data.Status);
        else if (_data.Status != "working")
            Ui.TextDisabled(_data.Status);
        else if (!HudUp)
            Ui.TextDisabled("Your status shows once you're in a town or field.");
        if (_icons.Failed)
            Ui.TextColored(Colors.Warn, "Icons: " + _icons.Status + ". Numbered boxes show instead.");
    }

    /// <summary>The settings' defaults, for each row's Reset.</summary>
    private static readonly Config Defaults = new();

    public void DrawSettings()
    {
        var d = Defaults;
        XeroMods.Kit.Card("Status", "Turn off \"Buffs and debuffs\" in Custom HUD's settings, so the icons don't show twice.");
        if (_data.Status == "working" && HudUp)
            XeroMods.Kit.Status("Reading your status effects.", Colors.Good);
        if (_data.Warn)
            XeroMods.Kit.Status(_data.Status, Colors.Warn);
        else if (_data.Status != "working")
            XeroMods.Kit.Note(_data.Status);
        else if (!HudUp)
            XeroMods.Kit.Note("Your status shows once you're in a town or field.");
        if (_icons.Failed)
            XeroMods.Kit.Status("Icons: " + _icons.Status + ". Numbered boxes show instead.", Colors.Warn);
        var on = _config.Enabled;
        if (XeroMods.Kit.Toggle("Show my status box", ref on, d.Enabled))
        {
            _config.Enabled = on;
            Changed();
        }
        var editing = _editing;
        if (XeroMods.Kit.Toggle("Edit on screen", ref editing, null,
                "While editing, every icon shows. Drag the box anywhere in the window, drag its corner or scroll over it to size it, and click an icon to move it earlier or later or hide it. Shift snaps."))
            SetEditing(editing);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Layout");
        var per = _config.PerLine;
        if (XeroMods.Kit.SliderInt(_config.FillColumns ? "Icons per column" : "Icons per row", ref per, 1, Places.Length, "%d", d.PerLine))
        {
            _config.PerLine = per;
            Changed();
        }
        var fill = _config.FillColumns ? 1 : 0;
        if (XeroMods.Kit.Choice("Fill", ref fill, new[] { "Rows", "Columns" }, d.FillColumns ? 1 : 0))
        {
            _config.FillColumns = fill == 1;
            Changed();
        }
        var up = _config.GrowUp ? 0 : 1;
        if (XeroMods.Kit.Choice("New lines grow", ref up, new[] { "Up", "Down" }, d.GrowUp ? 0 : 1,
                "Which way new rows and columns grow from the first icon."))
        {
            _config.GrowUp = up == 0;
            Changed();
        }
        var left = _config.GrowLeft ? 1 : 0;
        if (XeroMods.Kit.Choice("Icons run", ref left, new[] { "Right", "Left" }, d.GrowLeft ? 1 : 0,
                "Which way new rows and columns grow from the first icon."))
        {
            _config.GrowLeft = left == 1;
            Changed();
        }
        Slider("Icon size", () => _config.IconSize, v => _config.IconSize = v, 8, 128, "%.0f px", d.IconSize);
        Slider("Gap", () => _config.Gap, v => _config.Gap = v, -16, 48, "%.0f px", d.Gap);
        Slider("Across", () => _config.X * 100, v => _config.X = v / 100, 0, 100, "%.1f%%", d.X * 100);
        Slider("Down", () => _config.Y * 100, v => _config.Y = v / 100, 0, 100, "%.1f%%", d.Y * 100);
        Slider("Opacity", () => _config.Opacity, v => _config.Opacity = v, 0.1f, 1f, "%.2f", d.Opacity);
        if (XeroMods.Kit.Action("Layout", "Reset layout"))
            ResetLayout();
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Icon order", "Icons are numbered by the game's own order. Lit ones are on you now.");
        DrawOrderList();
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Timers");
        var mode = (int)_config.Timers;
        if (XeroMods.Kit.Choice("Show", ref mode, TimerModeNames, (int)d.Timers))
        {
            _config.Timers = (TimerMode)mode;
            Changed();
        }
        if (_config.Timers != TimerMode.Off)
        {
            XeroMods.Kit.Note("Timers need the game's own Buff Timers option on: the game only gets them then.");
            if (HudUp && !_data.TimersOn)
                XeroMods.Kit.Status("The game's Buff Timers option is off.", Colors.Warn);
        }
        if (_config.Timers is TimerMode.Numbers or TimerMode.Both)
        {
            XeroMods.Kit.Note("A number shows as a percentage until the buff has ticked twice; then it's seconds left.");
            var place = _config.TextPlace;
            if (XeroMods.Kit.Choice("Number place", ref place, TextPlaceNames, d.TextPlace))
            {
                _config.TextPlace = place;
                Changed();
            }
            Slider("Number size", () => _config.TextScale * 100, v => _config.TextScale = v / 100, 20, 150, "%.0f%% of the icon", d.TextScale * 100);
            Slider("Smallest number size", () => _config.MinTextSize, v => _config.MinTextSize = v, 6, 48, "%.0f px", d.MinTextSize);
            var ms = _config.MinutesSeconds;
            if (XeroMods.Kit.Toggle("Show 1:05 instead of 65", ref ms, d.MinutesSeconds))
            {
                _config.MinutesSeconds = ms;
                Changed();
            }
            var warn = _config.WarnSeconds;
            if (XeroMods.Kit.SliderInt("Warn colour in the last", ref warn, 0, 60, "%d s", d.WarnSeconds))
            {
                _config.WarnSeconds = warn;
                Changed();
            }
            Colour("Number colour", _config.TextColor);
            Colour("Warn colour", _config.WarnColor);
        }
        if (_config.Timers is TimerMode.Bars or TimerMode.Both)
            Colour("Bar colour", _config.BarColor);
        XeroMods.Kit.EndCard();
    }

    private void Slider(string label, Func<float> get, Action<float> set, float min, float max, string format, float def)
    {
        var v = get();
        if (XeroMods.Kit.Slider(label, ref v, min, max, format, def))
        {
            set(v);
            Changed();
        }
    }

    private void DrawOrderList()
    {
        var hidden = new HashSet<int>(_config.Hidden);
        var order = _config.Order;
        for (var i = 0; i < order.Length; i++)
        {
            var p = order[i];
            if (!XeroMods.Kit.Row($"#{p + 1}"))
                continue;
            Ui.PushId("o" + p);
            if (Ui.SmallButton("^") && i > 0) MovePlace(p, -1);
            Ui.SameLine();
            if (Ui.SmallButton("v") && i < order.Length - 1) MovePlace(p, 1);
            Ui.SameLine();
            if (Ui.SmallButton(hidden.Contains(p) ? "Show" : "Hide")) ToggleHidden(p);
            if (IsActive(p))
            {
                Ui.SameLine();
                Ui.TextColored(Colors.Accent, "on you now");
            }
            else if (hidden.Contains(p))
            {
                Ui.SameLine();
                Ui.TextDisabled("hidden");
            }
            Ui.PopId();
        }
    }

    private void Colour(string label, float[] rgb)
    {
        if (UiSuite.SettingsRows.Colour(label, rgb))
            Changed();
    }
}
