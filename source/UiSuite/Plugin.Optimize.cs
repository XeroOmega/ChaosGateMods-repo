using System.Numerics;
using ChaosGate;

namespace UiSuite;

public sealed partial class Plugin
{
    private bool _optOpen;
    private List<Optimizer.Pick>? _picks;
    private bool _optArmed, _optConfirmed;
    private string _optMessage = "";
    private bool _equipPending;
    private double _equipPendingAt;

    /// <summary>Runs from <see cref="OnUpdate"/>: after "Confirm" opened the menu, pick Equipment once it is up.</summary>
    private void StepEquipOpen(double now)
    {
        if (!_equipPending)
            return;
        if (now - _equipPendingAt > 2.0)
        {
            _equipPending = false;
            _optMessage = "The menu didn't open; open Equipment yourself (M, then Equipment).";
            return;
        }
        if (_step == Step.None && _haveMenu && _menu.TopLevel)
        {
            _equipPending = false;
            OpenEquipmentPage();
        }
    }

    private void OpenEquipmentPage()
    {
        var idx = _menu.Entries.IndexOf(7);
        if (idx < 0)
        {
            _optMessage = "This menu has no Equipment entry here.";
            return;
        }
        Pick(idx);
    }

    private void RunOptimizer()
    {
        _picks = null;
        _optArmed = _optConfirmed = false;
        if (_catalog == null || _catalog.Count == 0)
        {
            _optMessage = "The equipment list isn't ready (" + _catalogStatus + ").";
            return;
        }
        if (AppDomain.CurrentDomain.GetData(SkillBarBags) is not Func<byte[][]?> bags)
        {
            _optMessage = "Needs Skill Bar 1.3.1 or later, which shares what is in your bags.";
            return;
        }
        byte[][]? b;
        try { b = bags(); }
        catch (Exception) { b = null; }
        if (b == null)
        {
            _optMessage = "Your bags can't be read yet. Be in a town or field with the skill bar showing, then try again.";
            return;
        }
        var owned = EquipCatalog.EquipmentIn(b);
        _picks = Optimizer.Run(_catalog, owned, _config.OptClass, _config.OptLevel, _config.OptFocus);
        var found = _picks.Count(p => p.Best != null);
        _optArmed = found > 0;
        _optMessage = found == 0
            ? $"No equipment for a {EquipCatalog.Classes[_config.OptClass]} in your bags ({owned.Count} pieces carried)."
            : $"Best of {owned.Count} pieces you carry. Press Confirm to open Equipment and put these on.";
    }

    private void DrawOptimizer()
    {
        if (!_optOpen)
            return;
        var pal = Scheme;
        var s = _config.Scale;
        Ui.SetNextWindowSize(new Vector2(560, 420) * s, Cond.FirstUseEver);
        if (_menuShown)
            Ui.SetNextWindowPos(_menuPos + new Vector2(_menuSize.X + 10, 0), Cond.FirstUseEver);
        Ui.PushStyleColor(StyleColor.WindowBg, pal.Plate with { W = pal.PlateAlpha });
        Ui.PushStyleColor(StyleColor.ChildBg, pal.Edge with { W = 0.5f });
        Ui.PushStyleColor(StyleColor.FrameBg, pal.Track with { W = 0.9f });
        Ui.PushStyleColor(StyleColor.Button, pal.Tab);
        Ui.PushStyleColor(StyleColor.ButtonHovered, pal.Highlight);
        Ui.PushStyleColor(StyleColor.ButtonActive, pal.TrimBright);
        Ui.PushStyleColor(StyleColor.Header, pal.Tab);
        Ui.PushStyleColor(StyleColor.HeaderHovered, pal.Highlight);
        Ui.PushStyleColor(StyleColor.HeaderActive, pal.Highlight);
        Ui.PushStyleColor(StyleColor.CheckMark, pal.TrimBright);
        Ui.PushStyleColor(StyleColor.Text, pal.Text);
        var open = true;
        if (Ui.Begin("Optimize Equipment##UiSuite", ref open, WindowFlags.NoCollapse))
            DrawOptimizerBody(pal);
        Ui.End();
        Ui.PopStyleColor(11);
        if (!open)
            _optOpen = false;
    }

    private void DrawOptimizerBody(MenuColors.Palette pal)
    {
        Ui.TextColored(pal.TrimBright, "Class");
        for (var c = 0; c < EquipCatalog.Classes.Length; c++)
        {
            if (c % 3 != 0)
                Ui.SameLine();
            if (Ui.RadioButton(EquipCatalog.Classes[c] + "##cls", _config.OptClass == c) && _config.OptClass != c)
            {
                _config.OptClass = c;
                Disarm();
            }
        }
        Ui.Spacing();
        var lv = _config.OptLevel;
        Ui.SetNextItemWidth(120);
        if (Ui.InputInt("Your level (0 = any)##lv", ref lv))
        {
            _config.OptLevel = Math.Clamp(lv, 0, 99);
            Disarm();
        }
        Ui.SameLine(0, 24);
        var focus = _config.OptFocus;
        Ui.SetNextItemWidth(140);
        if (Ui.Combo("Focus##focus", ref focus, Optimizer.Focus))
        {
            _config.OptFocus = focus;
            Disarm();
        }
        Ui.Spacing();

        // Press once to see the picks; press again to go and put them on.
        if (!_optArmed)
        {
            if (Ui.Button(_picks == null ? "Optimize" : "Optimize again", new Vector2(160, 0)))
                RunOptimizer();
        }
        else
        {
            Ui.PushStyleColor(StyleColor.Button, pal.Highlight);
            if (Ui.Button("Confirm: open Equipment", new Vector2(220, 0)))
            {
                _optArmed = false;
                _optConfirmed = true;
                if (_haveMenu && _menu.TopLevel)
                    OpenEquipmentPage();
                else if (!_menuVisible)
                {
                    Press(_config.MenuKey);
                    _equipPending = true;
                    _equipPendingAt = _ctx.Game.Time;
                }
                _optMessage = "Put on the pieces below in the game's Equipment page. UI Suite never changes your gear itself.";
            }
            Ui.PopStyleColor();
            Ui.SameLine();
            if (Ui.Button("Cancel"))
                Disarm();
        }
        if (_optMessage.Length > 0)
            Ui.TextWrapped(_optMessage);
        Ui.Separator();

        if (_picks == null)
        {
            Ui.TextDisabled("Pick a class and press Optimize. Nothing changes until you confirm, and then only the");
            Ui.TextDisabled("Equipment page opens: you put the gear on yourself.");
            return;
        }
        if (Ui.BeginTable("picks", 5, TableFlags.None))
        {
            Ui.TableSetupColumn("Slot", TableColumnFlags.None, 60);
            Ui.TableSetupColumn(_optConfirmed ? "Put on" : "Best you carry");
            Ui.TableSetupColumn("Lv", TableColumnFlags.None, 30);
            Ui.TableSetupColumn("Atk / Def", TableColumnFlags.None, 80);
            Ui.TableSetupColumn("Next best");
            Ui.TableHeadersRow();
            foreach (var p in _picks)
            {
                Ui.TableNextRow();
                Ui.TableNextColumn();
                Ui.TextColored(pal.TrimBright, EquipCatalog.Slots[p.Slot]);
                Ui.TableNextColumn();
                if (p.Best == null)
                {
                    Ui.TextDisabled("nothing wearable");
                    Ui.TableNextColumn();
                    Ui.TableNextColumn();
                    Ui.TableNextColumn();
                    continue;
                }
                Ui.Text(p.Best.Name + (p.Best.Rare ? "  \u2605" : ""));
                if (Ui.IsItemHovered())
                    Ui.SetTooltip(PieceTip(p.Best, p.Score));
                Ui.TableNextColumn();
                Ui.Text(p.Best.Level.ToString());
                Ui.TableNextColumn();
                Ui.Text($"{p.Best.Attack} / {p.Best.Defence}");
                Ui.TableNextColumn();
                if (p.RunnerUp != null)
                {
                    Ui.TextDisabled(p.RunnerUp.Name);
                    if (Ui.IsItemHovered())
                        Ui.SetTooltip(PieceTip(p.RunnerUp, p.RunnerUpScore));
                }
                else
                    Ui.TextDisabled("-");
            }
            Ui.EndTable();
        }
        Ui.Spacing();
        Ui.TextDisabled("UI Suite can't see what you are wearing yet, only what is in your bags: check the picks");
        Ui.TextDisabled("against your worn gear in the Equipment page. Hover a piece for its stats.");
    }

    private void Disarm()
    {
        _picks = null;
        _optArmed = _optConfirmed = false;
        _optMessage = "";
        Changed();
    }

    private static string PieceTip(EquipCatalog.Piece p, double score)
    {
        var st = p.Stats;
        var tip = $"{p.Name}\n{p.Description}\n\nStats: {string.Join(" ", st)}";
        if (p.Tolerances[0] != 0 || p.Tolerances[1] != 0)
            tip += $"\nTolerances: {p.Tolerances[0]} {p.Tolerances[1]}";
        return tip + $"\nScore for this class: {score:0}";
    }
}
