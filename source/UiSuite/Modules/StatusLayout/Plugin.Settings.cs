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

    public void DrawSettings()
    {
        Ui.SeparatorText("Status");
        if (_data.Status == "working" && HudUp)
            Ui.TextColored(Colors.Good, "Reading your status effects.");
        StatusLines();
        Ui.TextDisabled("Turn off \"Buffs and debuffs\" in Custom HUD's settings, so the icons don't show twice.");

        var on = _config.Enabled;
        if (Ui.Checkbox("Show my status box", ref on))
        {
            _config.Enabled = on;
            Changed();
        }
        var editing = _editing;
        if (Ui.Checkbox("Edit on screen", ref editing))
            SetEditing(editing);
        Ui.TextDisabled("While editing, every icon shows. Drag the box anywhere in the window, drag its corner or scroll");
        Ui.TextDisabled("over it to size it, and click an icon to move it earlier or later or hide it. Shift snaps.");

        Ui.SeparatorText("Layout");
        DrawLayoutControls(compact: false);
        Ui.SetNextItemWidth(200);
        var x = _config.X * 100;
        if (Ui.SliderFloat("Across", ref x, 0, 100, "%.1f%%"))
        {
            _config.X = x / 100;
            Changed();
        }
        Ui.SetNextItemWidth(200);
        var y = _config.Y * 100;
        if (Ui.SliderFloat("Down", ref y, 0, 100, "%.1f%%"))
        {
            _config.Y = y / 100;
            Changed();
        }
        Ui.SetNextItemWidth(200);
        var op = _config.Opacity;
        if (Ui.SliderFloat("Opacity", ref op, 0.1f, 1f, "%.2f"))
        {
            _config.Opacity = op;
            Changed();
        }
        if (Ui.Button("Reset layout"))
            ResetLayout();

        if (Ui.CollapsingHeader("Icon order"))
            DrawOrderList();

        Ui.SeparatorText("Timers");
        Ui.SetNextItemWidth(220);
        var mode = (int)_config.Timers;
        if (Ui.Combo("Show", ref mode, TimerModeNames))
        {
            _config.Timers = (TimerMode)mode;
            Changed();
        }
        if (_config.Timers != TimerMode.Off)
        {
            Ui.TextDisabled("Timers need the game's own Buff Timers option on: the game only gets them then.");
            if (HudUp && !_data.TimersOn)
                Ui.TextColored(Colors.Warn, "The game's Buff Timers option is off.");
        }
        if (_config.Timers is TimerMode.Numbers or TimerMode.Both)
        {
            Ui.TextDisabled("A number shows as a percentage until the buff has ticked twice; then it's seconds left.");
            Ui.SetNextItemWidth(220);
            var place = _config.TextPlace;
            if (Ui.Combo("Number place", ref place, TextPlaceNames))
            {
                _config.TextPlace = place;
                Changed();
            }
            Ui.SetNextItemWidth(200);
            var ts = _config.TextScale * 100;
            if (Ui.SliderFloat("Number size", ref ts, 20, 150, "%.0f%% of the icon"))
            {
                _config.TextScale = ts / 100;
                Changed();
            }
            Ui.SetNextItemWidth(200);
            var min = _config.MinTextSize;
            if (Ui.SliderFloat("Smallest number size", ref min, 6, 48, "%.0f px"))
            {
                _config.MinTextSize = min;
                Changed();
            }
            var ms = _config.MinutesSeconds;
            if (Ui.Checkbox("Show 1:05 instead of 65", ref ms))
            {
                _config.MinutesSeconds = ms;
                Changed();
            }
            Ui.SetNextItemWidth(200);
            var warn = _config.WarnSeconds;
            if (Ui.SliderInt("Warn colour in the last", ref warn, 0, 60, "%d s"))
            {
                _config.WarnSeconds = warn;
                Changed();
            }
            Colour("Number colour", _config.TextColor);
            Colour("Warn colour", _config.WarnColor);
        }
        if (_config.Timers is TimerMode.Bars or TimerMode.Both)
            Colour("Bar colour", _config.BarColor);

        if (Ui.CollapsingHeader("Details (for bug reports)"))
        {
            Ui.TextDisabled($"Client {_ctx.Game.ClientVersion}   reader: {_data.Status} ({_data.Hooks} hooks)   icons: {_icons.Status}");
            Ui.TextDisabled($"Conditions 0x{_data.Conditions:X}   timers {(_data.TimersOn ? "on" : "off")}: {Convert.ToHexString(_data.Timers)}");
        }
    }

    private void DrawOrderList()
    {
        Ui.TextDisabled("Icons are numbered by the game's own order. Lit ones are on you now.");
        var hidden = new HashSet<int>(_config.Hidden);
        var order = _config.Order;
        for (var i = 0; i < order.Length; i++)
        {
            var p = order[i];
            Ui.PushId("o" + p);
            if (Ui.SmallButton("^") && i > 0) MovePlace(p, -1);
            Ui.SameLine();
            if (Ui.SmallButton("v") && i < order.Length - 1) MovePlace(p, 1);
            Ui.SameLine();
            if (Ui.SmallButton(hidden.Contains(p) ? "Show" : "Hide")) ToggleHidden(p);
            Ui.SameLine();
            var label = $"#{p + 1}" + (hidden.Contains(p) ? "  (hidden)" : "");
            if (IsActive(p))
                Ui.TextColored(Colors.Accent, label + "  - on you now");
            else if (hidden.Contains(p))
                Ui.TextDisabled(label);
            else
                Ui.Text(label);
            Ui.PopId();
        }
    }

    private void Colour(string label, float[] rgb)
    {
        var c = new Vector4(rgb[0], rgb[1], rgb[2], 1);
        if (Ui.ColorEdit(label, ref c))
        {
            rgb[0] = c.X;
            rgb[1] = c.Y;
            rgb[2] = c.Z;
            Changed();
        }
    }
}
