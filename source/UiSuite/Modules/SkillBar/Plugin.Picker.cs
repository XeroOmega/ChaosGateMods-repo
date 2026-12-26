using System.Numerics;
using ChaosGate;

namespace SkillBar;

/// <summary>
/// The shortcut picker: a window, opened by the small button by the bar or from the settings, with every shortcut slot of a set
/// and page on the left and what can go on the chosen slot on the right: the character's skills and the items the
/// game's own shortcut menu accepts, with a search box. Mouse: click a slot then an entry, or drag an entry (or a
/// slot) onto a slot, right-click a slot to clear it. Controller (off by default): D-pad or left stick, A, B, Y, LB/RB,
/// LT/RT. A change is stored the way the game's
/// menu stores it, and the game saves its shortcut file as usual.
/// </summary>
internal sealed partial class Plugin
{
    private ShortcutEditor? _editor;
    private volatile bool _pickerOpen;
    private bool _pickerWasOpen;
    private double _pickerOpenedAt;
    /// <summary>Opened by another plugin (UI Menu's Shortcut): it presses the game's Back key once or twice right after,
    /// which must not close the picker.</summary>
    internal volatile bool OpenedByApi;
    private bool _pickFollow = true;
    private int _pickSet, _pickPage, _pickCombo, _pickButton = 3;
    private int _pickTab; // 0 skills, 1 items
    private string _pickFilter = "";
    private string _pickMessage = "";
    private bool _pickMessageBad;
    private readonly ShortcutEditor.Inventory _inv = new();
    private bool _invOk;
    private double _invAt = -100;

    // Controller.
    private readonly Gamepad _pad = new();
    private bool _padMode;          // the controller was used last (the list then follows its cursor)
    private bool _padInList;        // the controller is in the list on the right, not the slot grid
    private int _padIndex, _padTop;
    private Vector2 _lastMouse;

    // Mouse drag: what was pressed, where, and whether it became a drag.
    private Option? _pressOption;
    private int _pressCell = -1;    // combo * 4 + button
    private Vector2 _pressAt;
    private bool _dragOn;
    private readonly List<(Vector2 Min, Vector2 Max, int Combo, int Button)> _cellRects = new();

    private sealed record Option(string Key, string Name, string Right, byte[] Entry, bool Current, bool Dim, string Group = "", int Rank = 0, string? Description = null);

    private void DrawPicker()
    {
        if (!_pickerOpen)
        {
            _pickerWasOpen = false;
            _pressOption = null;
            _pressCell = -1;
            _dragOn = false;
            return;
        }
        Ui.SetNextWindowSize(new Vector2(920, 560), Cond.FirstUseEver);
        Ui.SetNextWindowSizeConstraints(new Vector2(760, 420), new Vector2(4000, 4000));
        if (!_pickerWasOpen)
        {
            _pickerOpenedAt = _ctx.Game.Time;
            // Keyboard and controller start in the list: one confirm picks a skill or item up; Back closes.
            _padInList = true;
            _listFromSlots = false;
            _carry = null;
            _carryCell = -1;
        }
        if (!_pickerWasOpen)
            Ui.SetNextWindowPos((Ui.DisplaySize - new Vector2(920, 560)) / 2, Cond.Always);
        _pickerWasOpen = true;
        var open = true;
        var styled = PushSchemeColours();
        Ui.PushStyleVar(StyleVar.WindowPadding, new Vector2(14, 12));
        Ui.PushStyleVar(StyleVar.FrameRounding, 4f);
        Ui.PushStyleVar(StyleVar.ItemSpacing, new Vector2(8, 7));
        var began = Ui.Begin("Shortcuts###ShortcutPicker", ref open, WindowFlags.NoCollapse);
        Ui.PopStyleVar(3);
        if (began)
        {
            XeroMods.XeroInput.Window("UiSuite/Shortcuts###ShortcutPicker", Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);
            // The window's own text size (UI Suite's window looks), from the size the overlay draws it at.
            var ts = WindowLooks.Text("picker");
            var sized = ts != 1f;
            if (sized)
                SuiteText.PushFont(Font.Body, SuiteText.Calc("Ag").Y * ts);
            DrawPickerBody();
            if (sized)
                SuiteText.PopFont();
            // Over the title bar and the window's own border, which the window's draw area leaves out.
            WindowFrames.Draw("picker", Ui.WindowPos, Ui.WindowPos + Ui.WindowSize, 1f, foreground: true);
            WindowLooks.LookButton("picker", 40f);
        }
        Ui.End();
        if (styled > 0)
            Ui.PopStyleColor(styled);
        if (!open)
            _pickerOpen = false;
    }

    private void DrawPickerBody()
    {
        if (_hooks.Found is { } found && found.Edit == null)
        {
            Ui.TextWrapped("The shortcut picker doesn't work with this game version: " + (_hooks.EditWhy ?? "its shortcut menu was not recognised") + ".");
            return;
        }
        if (_hooks.Found?.Edit is not { } edit || !_haveSnap)
        {
            Ui.TextWrapped("Waiting for the game's shortcuts. In a town or field, hold a shoulder button once so the shortcut prompt shows; the picker fills in then.");
            Ui.TextDisabled("Game: " + _hooks.Status);
            return;
        }
        _editor ??= new ShortcutEditor(new GameMemoryAdapter(_ctx.Memory));
        var now = _ctx.Game.Time;
        if (now - _invAt > 0.5)
        {
            _invAt = now;
            _invOk = _editor.ReadInventory(_hooks.State, edit, _inv);
        }
        if (_pickFollow)
        {
            _pickSet = _snap.Set;
            _pickPage = _snap.Page;
        }

        var mouse = Ui.MousePos;
        if (Vector2.DistanceSquared(mouse, _lastMouse) > 4)
            _padMode = false;
        _lastMouse = mouse;
        var options = BuildOptions();
        if (_config.PickerKeys && _ctx.Game.IsFocused && !_ctx.Game.TextInputOpen)
        {
            HandleNav(edit, options, now);
            options = BuildOptions();
        }

        DrawTopBar(edit);
        Ui.Spacing();

        var avail = Ui.ContentRegionAvail;
        var gridWidth = MathF.Max(380f, avail.X * 0.56f);
        var listHeight = avail.Y - Ui.FrameHeight - 8;
        _cellRects.Clear();
        _clearCell = -1;
        if (Ui.BeginChild("##slots", new Vector2(gridWidth, listHeight), ChildFlags.Borders))
            DrawSlotGrid();
        Ui.EndChild();
        if (_clearCell >= 0)
            Assign(edit, _clearCell / 4, _clearCell % 4, ShortcutEditor.EmptyEntry(), "");
        Ui.SameLine();
        if (Ui.BeginChild("##choices", new Vector2(0, listHeight), ChildFlags.Borders))
            DrawChoices(edit, options);
        Ui.EndChild();

        HandleDrag(edit, mouse);

        // One line under the panels: the last result, else how to use it.
        if (_pickMessage.Length > 0)
            Ui.TextColored(_pickMessageBad ? Colors.Bad : Colors.Good, _pickMessage);
        else if (_config.PickerKeys && _padMode)
            Ui.TextDisabled(_padInList
                ? "Up/down choose · confirm picks it up · right: skills/items · left or back: to the slots"
                : "Arrows pick a slot · confirm: on a filled slot picks it up, on an empty one opens the list · right from the last column: the list · back closes");
        else
            Ui.TextDisabled("1. Pick a slot on the left.   2. Click a skill or item on the right.   Drag works too; right-click a slot to empty it.");
    }

    /// <summary>A button that reads as one choice of a row: lit when it is the chosen one.</summary>
    private bool Segment(string label, bool on, float width = 0)
    {
        var sc = Scheme;
        if (on)
        {
            Ui.PushStyleColor(StyleColor.Button, sc.Highlight);
            Ui.PushStyleColor(StyleColor.ButtonHovered, sc.Highlight);
            Ui.PushStyleColor(StyleColor.Text, sc.Heading);
        }
        var clicked = Ui.Button(label, new Vector2(width, 0));
        if (on)
            Ui.PopStyleColor(3);
        return clicked;
    }

    /// <summary>The row above the panels: set and page as buttons, following the game, the game's state, presets.</summary>
    private void DrawTopBar(EditSites edit)
    {
        Ui.AlignTextToFramePadding();
        Ui.TextDisabled("Set");
        for (var s = 0; s < 3; s++)
        {
            Ui.SameLine(0, s == 0 ? 8 : 3);
            if (Segment($" {s + 1} ##set{s}", _pickSet == s, 34))
            {
                _pickSet = s;
                _pickFollow = false;
            }
        }
        Ui.SameLine(0, 22);
        Ui.TextDisabled("Page");
        for (var p = 0; p < 2; p++)
        {
            Ui.SameLine(0, p == 0 ? 8 : 3);
            if (Segment($" {p + 1} ##page{p}", _pickPage == p, 34))
            {
                _pickPage = p;
                _pickFollow = false;
            }
        }
        Ui.SameLine(0, 22);
        if (Segment(_pickFollow ? "Following the game##follow" : "Follow the game##follow", _pickFollow))
        {
            _pickFollow = !_pickFollow;
            if (_pickFollow)
            {
                _pickSet = _snap.Set;
                _pickPage = _snap.Page;
            }
        }
        if (Ui.IsItemHovered())
            XeroMods.Tips.Set($"Show the set and page the game is on (now set {_snap.Set + 1}, page {_snap.Page + 1}).");
        Ui.SameLine(0, 22);
        Ui.TextDisabled($"SP {_snap.Sp}");
        // Presets at the right end, in their own small window.
        var w = SuiteText.Calc("Presets...").X + 20;
        Ui.SameLine(MathF.Max(Ui.CursorScreenPos.X - Ui.WindowPos.X + 8, Ui.WindowSize.X - w - 14));
        if (Ui.Button("Presets...##presets"))
            Ui.OpenPopup("##presetpopup");
        if (Ui.IsItemHovered())
            XeroMods.Tips.Set("Save all your shortcuts under a name, or load a saved set of them.");
        if (Ui.BeginPopup("##presetpopup"))
        {
            DrawPresets(edit);
            Ui.EndPopup();
        }
    }

    // ---- Presets ---------------------------------------------------------------------------------------------------

    private int _presetSel = -1;
    private string _presetName = "";
    private bool _presetOnlyShown;
    private int _presetConfirmDelete = -1;

    private void DrawPresets(EditSites edit)
    {
        var presets = _config.Presets;
        if (_presetSel >= presets.Count)
            _presetSel = presets.Count - 1;
        Ui.TextColored(Scheme.Heading, "Saved presets");
        Ui.SetNextItemWidth(220);
        var names = presets.Count == 0 ? new[] { "(none saved yet)" } : presets.Select(p => p.Name).ToArray();
        var sel = Math.Max(0, _presetSel);
        if (Ui.Combo("##preset", ref sel, names) && presets.Count > 0)
        {
            _presetSel = sel;
            _presetName = presets[sel].Name;
            _presetConfirmDelete = -1;
        }
        if (presets.Count > 0 && _presetSel < 0)
            _presetSel = 0;
        var has = _presetSel >= 0 && _presetSel < presets.Count;
        Ui.SameLine();
        Ui.BeginDisabled(!has);
        if (Ui.Button("Load"))
            LoadPreset(edit, presets[_presetSel]);
        if (has && Ui.IsItemHovered())
            XeroMods.Tips.Set(_presetOnlyShown
                ? $"Puts \"{presets[_presetSel].Name}\" on set {_pickSet + 1}, page {_pickPage + 1} only"
                : $"Puts \"{presets[_presetSel].Name}\" on every set and page");
        Ui.SameLine();
        if (Ui.Button(_presetConfirmDelete == _presetSel && has ? "Really delete?" : "Delete"))
        {
            if (_presetConfirmDelete == _presetSel)
            {
                _pickMessage = $"Deleted the preset \"{presets[_presetSel].Name}\".";
                _pickMessageBad = false;
                presets.RemoveAt(_presetSel);
                _presetSel = Math.Min(_presetSel, presets.Count - 1);
                _presetConfirmDelete = -1;
                Changed();
            }
            else
                _presetConfirmDelete = _presetSel;
        }
        Ui.EndDisabled();
        Ui.Checkbox("Load only the shown set and page", ref _presetOnlyShown);
        if (Ui.IsItemHovered())
            XeroMods.Tips.Set("Load puts only the shown set and page's 16 slots from the preset; the rest stay as they are.");
        Ui.Separator();
        Ui.TextColored(Scheme.Heading, "Save your shortcuts");
        Ui.SetNextItemWidth(220);
        Ui.InputTextWithHint("##presetname", "Preset name", ref _presetName, 40);
        Ui.SameLine();
        var name = _presetName.Trim();
        var overwrite = presets.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        Ui.BeginDisabled(name.Length == 0);
        if (Ui.Button(overwrite >= 0 ? "Save over" : "Save"))
            SavePreset(name, overwrite);
        Ui.EndDisabled();
        if (Ui.IsItemHovered())
            XeroMods.Tips.Set("Saves all your shortcuts (every set and page) under this name.");
    }

    private void SavePreset(string name, int overwrite)
    {
        var p = new ShortcutPreset { Name = name, Table = Convert.ToHexString(_snap.Table), Saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
        if (overwrite >= 0)
        {
            _config.Presets[overwrite] = p;
            _presetSel = overwrite;
        }
        else
        {
            _config.Presets.Add(p);
            _presetSel = _config.Presets.Count - 1;
        }
        _presetConfirmDelete = -1;
        Changed();
        _pickMessage = $"Saved your shortcuts as \"{name}\".";
        _pickMessageBad = false;
    }

    private void LoadPreset(EditSites edit, ShortcutPreset p)
    {
        byte[] table;
        try { table = Convert.FromHexString(p.Table); }
        catch (FormatException) { table = Array.Empty<byte>(); }
        if (table.Length != GameHooks.EntrySize * GameHooks.EntryCount)
        {
            _pickMessage = $"The preset \"{p.Name}\" is damaged.";
            _pickMessageBad = true;
            return;
        }
        int changed = 0, failed = 0;
        var why = "";
        for (var idx = 0; idx < GameHooks.EntryCount; idx++)
        {
            if (_presetOnlyShown && idx / 16 != _pickSet * 2 + _pickPage)
                continue;
            var want = table.AsSpan(idx * GameHooks.EntrySize, GameHooks.EntrySize).ToArray();
            if (_snap.Table.AsSpan(idx * GameHooks.EntrySize, GameHooks.EntrySize).SequenceEqual(want))
                continue;
            if (Store(edit, idx, want, out var w))
                changed++;
            else
            {
                failed++;
                why = w;
            }
        }
        _pickMessageBad = failed > 0;
        _pickMessage = failed > 0
            ? $"Loaded \"{p.Name}\" partly: {changed} slots set, {failed} not ({why})."
            : changed == 0 ? $"Your shortcuts already match \"{p.Name}\"." : $"Loaded \"{p.Name}\": {changed} slots changed.";
    }

    // The picker window in the game's menu colours (Menu Colours or vanilla); with the neutral style it keeps the
    // ChaosGate theme. Returns how many colours to pop.
    private int PushSchemeColours()
    {
        if (_config.ColourStyle == 1)
            return 0;
        var sc = Scheme;
        Vector4 A(Vector4 c, float a) => c with { W = a };
        Ui.PushStyleColor(StyleColor.WindowBg, A(sc.Plate, 0.96f));
        Ui.PushStyleColor(StyleColor.ChildBg, A(sc.Edge, 0.55f));
        Ui.PushStyleColor(StyleColor.FrameBg, A(sc.Track, 0.9f));
        Ui.PushStyleColor(StyleColor.Button, A(sc.Tab, 0.9f));
        Ui.PushStyleColor(StyleColor.ButtonHovered, A(sc.Highlight, 0.9f));
        Ui.PushStyleColor(StyleColor.ButtonActive, A(sc.Line, 1f));
        Ui.PushStyleColor(StyleColor.Header, A(sc.Highlight, 0.75f));
        Ui.PushStyleColor(StyleColor.HeaderHovered, A(sc.Tab, 0.85f));
        Ui.PushStyleColor(StyleColor.HeaderActive, A(sc.Line, 0.9f));
        Ui.PushStyleColor(StyleColor.CheckMark, A(sc.TrimBright, 1f));
        Ui.PushStyleColor(StyleColor.Text, A(sc.Text, 1f));
        Ui.PushStyleColor(StyleColor.TextDisabled, A(sc.TextDim, 1f));
        return 12;
    }

    private int PickIndex(int combo, int button) => GameHooks.Index(_pickSet, _pickPage, combo, GameHooks.SlotOf(button, _swap));
    private string Where(int combo, int button) => $"{ShoulderName(combo)} + {ButtonName(button)} (set {_pickSet + 1}, page {_pickPage + 1})";

    private bool _prevRight;
    private int _clearCell = -1;

    private void DrawSlotGrid()
    {
        var flags = TableFlags.BordersInnerV | TableFlags.BordersInnerH | TableFlags.RowBg | TableFlags.SizingStretchSame;
        if (!Ui.BeginTable("##grid", 5, flags))
            return;
        Ui.TableSetupColumn("", TableColumnFlags.WidthFixed, 44);
        for (var k = 0; k < 4; k++)
            Ui.TableSetupColumn(ButtonName(_config.Order[k]), TableColumnFlags.WidthStretch);
        Ui.TableHeadersRow();
        var lineH = SuiteText.Calc("Ag").Y;
        var right = GetAsyncKeyState(0x02) < 0;
        var rightClick = right && !_prevRight;
        _prevRight = right;
        for (var c = 0; c < 4; c++)
        {
            Ui.TableNextRow();
            Ui.TableNextColumn();
            var live = _snap.Set == _pickSet && _snap.Page == _pickPage && _snap.Combo == c && PromptActive;
            if (live)
                Ui.TextColored(Scheme.Heading, ShoulderName(c));
            else
                Ui.Text(ShoulderName(c));
            for (var k = 0; k < 4; k++)
            {
                Ui.TableNextColumn();
                var b = _config.Order[k];
                var (name, sub, kind) = Describe(PickIndex(c, b));
                var selected = _pickCombo == c && _pickButton == b;
                Ui.PushId($"cell{c}{b}");
                if (kind == 0)
                    Ui.PushStyleColor(StyleColor.Text, Scheme.TextDim);
                var label = (selected && _padMode && !_padInList ? "> " : "") + (kind == 0 ? "empty" : name) + (sub.Length > 0 ? "\n" + sub : "");
                if (_carryCell == c * 4 + b)
                    label = "(moving) " + label;
                var clicked = Ui.Selectable(label + "##cell", selected, SelectableFlags.None, new Vector2(0, lineH * 2 + 8));
                if (kind == 0)
                    Ui.PopStyleColor();
                _cellRects.Add((Ui.ItemRectMin, Ui.ItemRectMax, c, b));
                if (kind is 4 or 5)
                {
                    var fh = MathF.Min(lineH, Ui.ItemRectMax.Y - Ui.ItemRectMin.Y - 6);
                    DrawSelectableFlag(new Vector2(Ui.ItemRectMax.X - fh * 0.75f - 4, Ui.ItemRectMin.Y + 3), fh, 1f);
                }
                if (selected)
                {
                    ChaosGate.Draw.Rect(Ui.ItemRectMin, Ui.ItemRectMax, Scheme.TrimBright, 3f, selected && _padMode && !_padInList ? 2.5f : 1.5f);
                    // What the keyboard or controller carries, shown on the slot it would land on.
                    var carried = _carry?.Name ?? (_carryCell >= 0 ? Describe(PickIndex(_carryCell / 4, _carryCell % 4)).Name : null);
                    if (carried != null)
                    {
                        var tag = "-> " + carried;
                        var ts = SuiteText.Calc(tag);
                        var t0 = new Vector2(Ui.ItemRectMax.X - ts.X - 8, Ui.ItemRectMin.Y - ts.Y * 0.5f);
                        ChaosGate.Draw.RectFilled(t0 - new Vector2(4, 2), t0 + ts + new Vector2(4, 2), Scheme.Highlight, 3f, true);
                        SuiteText.Plain(t0, Scheme.Heading, tag, foreground: true);
                    }
                }
                if (Ui.IsItemClicked())
                {
                    _pressCell = c * 4 + b;
                    _pressOption = null;
                    _pressAt = Ui.MousePos;
                }
                if (clicked && !_dragOn)
                {
                    _pickCombo = c;
                    _pickButton = b;
                    _padInList = false;
                }
                if (Ui.IsItemHovered() && rightClick && kind != 0)
                {
                    _pickCombo = c;
                    _pickButton = b;
                    _clearCell = c * 4 + b;
                }
                if (Ui.IsItemHovered() && !_dragOn)
                    DescriptionTooltip($"{ShoulderName(c)} + {ButtonName(b)}: {name}", SlotDescription(PickIndex(c, b)),
                        kind != 0 ? "Right-click to clear" : null);
                Ui.PopId();
            }
        }
        Ui.EndTable();
    }

    private List<Option> BuildOptions()
    {
        var list = new List<Option>();
        if (!_invOk)
            return list;
        var idx = PickIndex(_pickCombo, _pickButton);
        var cur = _snap.Table.AsSpan(idx * GameHooks.EntrySize, GameHooks.EntrySize);
        int curKind = cur[0], curId = cur[2] | cur[3] << 8, curCat = cur[4];
        var filter = _pickFilter.Trim();
        if (_pickTab == 0)
        {
            foreach (var id in _inv.Skills)
            {
                var info = _catalog?.FindSkill(id);
                var name = info?.Name ?? $"Skill {id}";
                if (filter.Length > 0 && !name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    continue;
                var sp = info?.Sp ?? 0;
                list.Add(new Option($"s{id}", name, sp > 0 ? $"SP {sp}" : "", ShortcutEditor.SkillEntry(id),
                    curKind is 2 or 4 && curId == id, sp > _snap.Sp, info?.Group ?? "Other", info?.Rank ?? 3, _catalog?.SkillDescription(id)));
            }
        }
        else
        {
            foreach (var it in _inv.Items)
            {
                var name = _catalog?.FindItem(it.Category, it.Id) ?? $"Item {it.Category}/{it.Id}";
                if (filter.Length > 0 && !name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    continue;
                list.Add(new Option($"i{it.Category}_{it.Id}", name, it.Count > 0 ? $"x{it.Count}" : "",
                    ShortcutEditor.ItemEntry(it.Category, it.Id), curKind is 3 or 5 && curId == it.Id && curCat == it.Category, false,
                    Description: _catalog?.ItemDescription(it.Category, it.Id)));
            }
        }
        // Skills by group (weapon arts, then spells, then support), each group by name; items by name.
        list.Sort((a, b) =>
        {
            var r = a.Rank.CompareTo(b.Rank);
            if (r == 0)
                r = string.Compare(a.Group, b.Group, StringComparison.OrdinalIgnoreCase);
            return r != 0 ? r : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return list;
    }

    private bool _newSelectable, _keepKind;

    /// <summary>The slot's Targeting Mode, as the game asks for it when a skill or item is set: Active or Selectable.
    /// The game keeps it in the slot (a Selectable skill or item is stored as kind 4 or 5 instead of 2 or 3).</summary>
    private void DrawTargetingToggle(EditSites edit, int idx, int curKind)
    {
        var can = curKind is 2 or 3 or 4 or 5;
        var selectable = can ? curKind is 4 or 5 : _newSelectable;
        Ui.AlignTextToFramePadding();
        Ui.TextDisabled("Targeting:");
        if (Ui.IsItemHovered())
            XeroMods.Tips.Set("The game's Targeting Mode for this slot, as it asks when you set a skill or item. Selectable slots show a flag. "
                + "An empty slot gets the mode chosen here when you set it.");
        Ui.SameLine(0, 8);
        if (Segment("Active##tgt", !selectable, 90) && selectable)
            SetSelectable(edit, idx, curKind, can, false);
        Ui.SameLine(0, 3);
        if (Segment("Selectable##tgt", selectable, 90) && !selectable)
            SetSelectable(edit, idx, curKind, can, true);
        Ui.SameLine(0, 8);
        DrawSelectableFlag(Ui.CursorScreenPos + new Vector2(0, 3), Ui.FrameHeight - 6, selectable ? 1f : 0.25f);
        Ui.Dummy(new Vector2(Ui.FrameHeight * 0.7f, Ui.FrameHeight));
        Ui.SameLine(0, 8);
        Ui.TextDisabled("(T)");
        if (Ui.IsItemHovered())
            XeroMods.Tips.Set("T (or the controller's View/Select button) switches the chosen slot between Active and Selectable.");
    }

    /// <summary>The chosen slot's own border and border size (kept by UI Suite, not the game).</summary>
    private void DrawSlotLook(int idx)
    {
        var key = idx.ToString();
        _config.SlotLooks.TryGetValue(key, out var l);
        var frame = l?.Frame ?? -2;
        var scale = l?.Scale ?? 1f;
        var n = SlotFrame.All.Length;
        var names = new string[n + 2];
        names[0] = "Same as the bar";
        names[1] = "Plain";
        for (var i = 0; i < n; i++)
            names[i + 2] = SlotFrame.All[i].Name;
        var pick = Math.Clamp(frame + 2, 0, n + 1);
        var changed = false;
        Ui.AlignTextToFramePadding();
        Ui.TextDisabled("Border:");
        if (Ui.IsItemHovered())
            XeroMods.Tips.Set("This slot's own border on the skill bar, and its size (to fix a border that covers the text or sticks out).");
        Ui.SameLine(0, 8);
        Ui.SetNextItemWidth(200);
        if (Ui.Combo("##slotborder", ref pick, names))
        {
            frame = pick - 2;
            changed = true;
        }
        Ui.SameLine(0, 8);
        Ui.SetNextItemWidth(150);
        if (Ui.SliderFloat("##slotscale", ref scale, 0.5f, 1.6f, "size %.2fx"))
        {
            scale = MathF.Round(scale * 50f) / 50f;
            changed = true;
        }
        if (l != null && !l.IsPlain)
        {
            Ui.SameLine(0, 8);
            if (Ui.SmallButton("Reset##slotlook"))
            {
                _config.SlotLooks.Remove(key);
                Changed();
                return;
            }
        }
        if (!changed)
            return;
        var look = new SlotLook { Frame = frame, Scale = scale };
        if (look.IsPlain)
            _config.SlotLooks.Remove(key);
        else
            _config.SlotLooks[key] = look;
        Changed();
    }

    private void ToggleTargeting(EditSites edit)
    {
        var idx = PickIndex(_pickCombo, _pickButton);
        int kind = _snap.Table[idx * GameHooks.EntrySize];
        var can = kind is 2 or 3 or 4 or 5;
        SetSelectable(edit, idx, kind, can, can ? kind is 2 or 3 : !_newSelectable);
    }

    private void SetSelectable(EditSites edit, int idx, int curKind, bool can, bool selectable)
    {
        _newSelectable = selectable;
        if (!can)
            return;
        var entry = _snap.Table.AsSpan(idx * GameHooks.EntrySize, GameHooks.EntrySize).ToArray();
        var baseKind = curKind is 4 or 5 ? curKind - 2 : curKind;
        entry[0] = (byte)(selectable ? baseKind + 2 : baseKind);
        _keepKind = true;
        try
        {
            if (Store(edit, idx, entry, out var why))
            {
                _pickMessage = $"{Where(_pickCombo, _pickButton)} is now {(selectable ? "Selectable" : "Active")}.";
                _pickMessageBad = false;
            }
            else
            {
                _pickMessage = $"Could not change {Where(_pickCombo, _pickButton)}: {why}.";
                _pickMessageBad = true;
            }
        }
        finally
        {
            _keepKind = false;
        }
    }

    /// <summary>The flag that marks a Selectable slot (no flag: Active).</summary>
    internal static void DrawSelectableFlag(Vector2 at, float h, float alpha, bool foreground = false)
    {
        var col = new Vector4(1f, 0.72f, 0.18f, alpha);
        var pole = new Vector4(0.95f, 0.95f, 0.95f, alpha);
        var w = MathF.Max(1.5f, h * 0.09f);
        ChaosGate.Draw.RectFilled(at, at + new Vector2(w, h), pole, 0, foreground);
        ChaosGate.Draw.Triangle(at + new Vector2(w, 0), at + new Vector2(w + h * 0.62f, h * 0.24f), at + new Vector2(w, h * 0.48f), col, foreground);
    }

    private void DrawChoices(EditSites edit, List<Option> options)
    {
        var idx = PickIndex(_pickCombo, _pickButton);
        var (curName, curSub, curKind) = Describe(idx);
        Ui.TextDisabled("Choose for");
        Ui.SameLine();
        Ui.TextColored(Scheme.Heading, $"{ShoulderName(_pickCombo)} + {ButtonName(_pickButton)}");
        Ui.SameLine();
        Ui.TextDisabled($"(set {_pickSet + 1}, page {_pickPage + 1})");
        Ui.AlignTextToFramePadding();
        Ui.TextDisabled("Now:");
        Ui.SameLine();
        if (curKind == 0)
            Ui.TextDisabled("empty");
        else
            Ui.Text(curName + (curSub.Length > 0 ? "   " + curSub : "") + (curKind == 1 ? "  (chat message)" : ""));
        if (curKind != 0)
        {
            Ui.SameLine();
            if (Ui.SmallButton("Empty it##clear"))
                Assign(edit, _pickCombo, _pickButton, ShortcutEditor.EmptyEntry(), "");
        }
        DrawTargetingToggle(edit, idx, curKind);
        DrawSlotLook(idx);
        Ui.Spacing();
        var half = (Ui.ContentRegionAvail.X - 4) / 2;
        if (Segment($"Skills ({_inv.Skills.Count})##tabskills", _pickTab == 0, half))
            SetTab(0);
        Ui.SameLine(0, 4);
        if (Segment($"Items ({_inv.Items.Count})##tabitems", _pickTab == 1, half))
            SetTab(1);
        Ui.SetNextItemWidth(-1);
        Ui.InputTextWithHint("##filter", _pickTab == 0 ? "Search skills" : "Search items", ref _pickFilter, 64);
        // While the search box is being typed in, the picker's letter keys stay out of the way.
        if (Ui.IsItemClicked())
            _searchFocus = true;
        else if (GetAsyncKeyState(0x01) < 0 && !Ui.IsItemHovered())
            _searchFocus = false;
        if (!_invOk)
        {
            Ui.TextWrapped("No character is in the world yet, so there is nothing to pick.");
            return;
        }
        if (options.Count == 0)
        {
            Ui.TextDisabled(_pickFilter.Trim().Length > 0 ? "Nothing matches." : _pickTab == 0 ? "No skills to show." : "No items the game lets you put on a shortcut.");
            return;
        }
        if (Ui.BeginChild("##optionlist"))
            DrawOptionList(edit, options);
        Ui.EndChild();
    }

    private void DrawOptionList(EditSites edit, List<Option> options)
    {
        var rowH = SuiteText.Calc("Ag").Y + 6;
        var rows = Math.Max(3, (int)(Ui.ContentRegionAvail.Y / rowH) - 2);
        int from = 0, to = options.Count;
        if (_padMode && _padInList)
        {
            // The window has no scroll call, so with the controller the list shows the page around its cursor.
            _padIndex = Math.Clamp(_padIndex, 0, options.Count - 1);
            if (_padIndex < _padTop)
                _padTop = _padIndex;
            if (_padIndex >= _padTop + rows)
                _padTop = _padIndex - rows + 1;
            _padTop = Math.Clamp(_padTop, 0, Math.Max(0, options.Count - rows));
            from = _padTop;
            to = Math.Min(options.Count, _padTop + rows);
            if (from > 0)
                Ui.TextDisabled($"  ^ {from} more");
        }
        if (Ui.BeginTable("##options", 2, TableFlags.SizingStretchProp))
        {
            Ui.TableSetupColumn("name", TableColumnFlags.WidthStretch);
            Ui.TableSetupColumn("right", TableColumnFlags.WidthFixed, 64);
            string? group = null;
            for (var i = from; i < to; i++)
            {
                var o = options[i];
                if (o.Group.Length > 0 && o.Group != group)
                {
                    // A heading for each group of skills, in the same list.
                    group = o.Group;
                    Ui.TableNextRow();
                    Ui.TableNextColumn();
                    Ui.TextColored(Scheme.Heading, group);
                    Ui.TableNextColumn();
                    Ui.TextDisabled(options.Count(x => x.Group == group).ToString());
                }
                Ui.TableNextRow();
                Ui.TableNextColumn();
                Ui.PushId(o.Key);
                var cursor = _config.PickerKeys && _padInList && i == _padIndex && (_padMode || _carry == null);
                var colored = o.Dim || o.Current;
                if (colored)
                    Ui.PushStyleColor(StyleColor.Text, o.Dim ? Scheme.TextDim : Scheme.Heading);
                var clicked = Ui.Selectable((cursor ? "> " : "  ") + o.Name + (o.Current ? "  (on this slot)" : "") + "##opt",
                    cursor, SelectableFlags.SpanAllColumns);
                if (colored)
                    Ui.PopStyleColor();
                if (Ui.IsItemClicked())
                {
                    _pressOption = o;
                    _pressCell = -1;
                    _pressAt = Ui.MousePos;
                }
                if (clicked && !_dragOn)
                    Assign(edit, _pickCombo, _pickButton, o.Entry, o.Name);
                if (!_dragOn && Ui.IsItemHovered() && !_padMode)
                {
                    _padIndex = i;
                    _padInList = true;
                }
                if (!_dragOn && Ui.IsItemHovered())
                    DescriptionTooltip(o.Name + (o.Right.Length > 0 ? "   " + o.Right : ""), o.Description,
                        o.Dim ? "Costs more SP than the character has right now. Click to set, or drag onto a slot."
                            : "Click to put it on the chosen slot, or drag it onto any slot.");
                Ui.TableNextColumn();
                if (o.Right.Length > 0)
                    Ui.TextDisabled(o.Right);
                Ui.PopId();
            }
            Ui.EndTable();
        }
        if (to < options.Count)
            Ui.TextDisabled($"  v {options.Count - to} more");
    }

    private static readonly System.Text.RegularExpressions.Regex ColourCode = new("#[A-Z]", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>A tooltip with a title, the game's description (its colour codes taken out) and a hint.</summary>
    private void DescriptionTooltip(string title, string? description, string? hint)
    {
        if (!Ui.BeginTooltip())
            return;
        Ui.TextColored(Scheme.Heading, title);
        if (!string.IsNullOrWhiteSpace(description))
        {
            foreach (var line in ColourCode.Replace(description, "").Split('\n'))
                Ui.Text(line.Trim());
        }
        if (hint != null)
            Ui.TextDisabled(hint);
        Ui.EndTooltip();
    }

    private string? SlotDescription(int idx)
    {
        var e = _snap.Table.AsSpan(idx * GameHooks.EntrySize, GameHooks.EntrySize);
        int id = e[2] | e[3] << 8;
        return e[0] switch
        {
            2 or 4 => _catalog?.SkillDescription(id),
            3 or 5 => _catalog?.ItemDescription(e[4], id),
            _ => null,
        };
    }

    private void SetTab(int tab)
    {
        if (_pickTab == tab)
            return;
        _pickTab = tab;
        _padIndex = _padTop = 0;
    }

    // ---- The button by the bar ---------------------------------------------------------------------------------------

    private bool _btnPress, _btnDrag;
    private Vector2 _btnPressMouse, _btnPressOff;

    private void DrawPickerButton()
    {
        if (!_config.ShowPickerButton)
        {
            AppDomain.CurrentDomain.SetData(ButtonSelfPlacedKey, null);
            _btnPress = _btnDrag = false;
            return;
        }
        var s = Math.Clamp(_config.Scale, 0.75f, 2.5f);
        var size = new Vector2(28, 28) * s;
        var off = _config.ButtonMoved ? new Vector2(_config.ButtonX, _config.ButtonY) * s : new Vector2(-size.X, -size.Y - 4 * s);
        var disp = Ui.DisplaySize;
        var stock = _barPos + new Vector2(_barSize.X, 0) + off;
        if (disp.X > 0 && disp.Y > 0)
            stock = Vector2.Clamp(stock, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - size));
        // Its own box in the HUD Layout Editor, where it can be moved or hidden too.
        AppDomain.CurrentDomain.SetData(ButtonSelfPlacedKey, new[] { stock.X, stock.Y, size.X, size.Y });

        var visible = _hooks.Hooked && _haveSnap && (_barShown || PromptActive || _ctx.Game.OverlayMenuOpen);
        var pos = stock;
        if (AppDomain.CurrentDomain.GetData(ButtonMoveKey) is float[] { Length: 4 } mv && mv.All(float.IsFinite))
        {
            if (mv[3] != 0)
                visible = false;
            pos += new Vector2(mv[0], mv[1]);
            size *= Math.Clamp(mv[2], 0.25f, 4f);
        }
        if (!visible)
        {
            _btnPress = _btnDrag = false;
            return;
        }

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoBackground | WindowFlags.NoSavedSettings
            | WindowFlags.NoFocusOnAppearing | WindowFlags.NoNav | WindowFlags.NoScrollWithMouse;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        var clicked = false;
        if (Ui.Begin(ButtonWindowName, flags | UiSuite.ModuleContext.Pass(ButtonWindowName)))
        {
            XeroMods.XeroInput.Window(ButtonKey, Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);
            var bg = Scheme.Plate with { W = Scheme.PlateAlpha * Math.Max(0.4f, _config.Opacity) };
            var accent = _pickerOpen ? Scheme.Heading : Scheme.Text;
            Ui.PushStyleColor(StyleColor.Button, bg);
            clicked = Ui.Button("##pickbtn", size);
            Ui.PopStyleColor();
            var hovered = Ui.IsItemHovered();
            if (Ui.IsItemClicked())
            {
                _btnPress = true;
                _btnPressMouse = Ui.MousePos;
                _btnPressOff = _config.ButtonMoved ? new Vector2(_config.ButtonX, _config.ButtonY) : new Vector2(-28, -32);
            }
            // A two-by-two grid of little slots: the shortcut picker.
            var min = Ui.ItemRectMin;
            var pad = size.X * 0.2f;
            var gap = size.X * 0.08f;
            var q = (size.X - pad * 2 - gap) / 2;
            for (var k = 0; k < 4; k++)
            {
                var o = min + new Vector2(pad + (k % 2) * (q + gap), pad + (k / 2) * (q + gap));
                ChaosGate.Draw.RectFilled(o, o + new Vector2(q, q), accent with { W = hovered ? 1f : 0.8f }, 2f);
            }
            if (hovered && !_btnDrag)
                XeroMods.Tips.Set(_pickerOpen ? "Close the shortcut picker (drag to move this button)" : "Shortcut picker (drag to move this button)");
        }
        Ui.End();
        Ui.PopStyleVar();

        var wasDrag = _btnDrag;
        if (_btnPress)
        {
            var mouse = Ui.MousePos;
            if (GetAsyncKeyState(0x01) < 0)
            {
                if (!_btnDrag && Vector2.Distance(mouse, _btnPressMouse) > 5 && !ModuleContext.LockedInEditor(ButtonKey))
                    _btnDrag = true;
                if (_btnDrag)
                {
                    var o = _btnPressOff + (mouse - _btnPressMouse) / s;
                    _config.ButtonMoved = true;
                    _config.ButtonX = Math.Clamp(o.X, -4000, 4000);
                    _config.ButtonY = Math.Clamp(o.Y, -4000, 4000);
                }
            }
            else
            {
                if (_btnDrag)
                    Changed();
                _btnPress = _btnDrag = false;
            }
        }
        if (clicked && !wasDrag)
            _pickerOpen = !_pickerOpen;
    }

    // ---- Mouse drag ------------------------------------------------------------------------------------------------

    private void HandleDrag(EditSites edit, Vector2 mouse)
    {
        if (_pressOption == null && _pressCell < 0)
            return;
        var down = GetAsyncKeyState(0x01) < 0;
        if (down)
        {
            if (!_dragOn && Vector2.Distance(mouse, _pressAt) > 6)
                _dragOn = true;
            if (_dragOn && Ui.BeginTooltip())
            {
                var what = _pressOption?.Name ?? Describe(PickIndex(_pressCell / 4, _pressCell % 4)).Name;
                Ui.Text(what);
                Ui.TextDisabled(_pressOption != null ? "Drop it on a slot" : "Drop it on another slot to swap them");
                Ui.EndTooltip();
            }
            return;
        }
        if (_dragOn)
        {
            foreach (var (min, max, c, b) in _cellRects)
            {
                if (mouse.X < min.X || mouse.Y < min.Y || mouse.X >= max.X || mouse.Y >= max.Y)
                    continue;
                if (_pressOption != null)
                    Assign(edit, c, b, _pressOption.Entry, _pressOption.Name);
                else if (_pressCell != c * 4 + b)
                    SwapSlots(edit, _pressCell / 4, _pressCell % 4, c, b);
                _pickCombo = c;
                _pickButton = b;
                break;
            }
        }
        _pressOption = null;
        _pressCell = -1;
        _dragOn = false;
    }

    private void SwapSlots(EditSites edit, int c1, int b1, int c2, int b2)
    {
        var i1 = PickIndex(c1, b1);
        var i2 = PickIndex(c2, b2);
        var e1 = _snap.Table.AsSpan(i1 * GameHooks.EntrySize, GameHooks.EntrySize).ToArray();
        var e2 = _snap.Table.AsSpan(i2 * GameHooks.EntrySize, GameHooks.EntrySize).ToArray();
        if (e1.AsSpan().SequenceEqual(e2))
            return;
        _keepKind = true;
        bool ok;
        string why;
        try { ok = Store(edit, i2, e1, out why) && Store(edit, i1, e2, out why); }
        finally { _keepKind = false; }
        if (!ok)
        {
            _pickMessage = $"Could not swap {Where(c1, b1)} and {Where(c2, b2)}: {why}.";
            _pickMessageBad = true;
            return;
        }
        _pickMessage = $"Swapped {ShoulderName(c1)} + {ButtonName(b1)} and {ShoulderName(c2)} + {ButtonName(b2)}.";
        _pickMessageBad = false;
    }

    // ---- Controller ------------------------------------------------------------------------------------------------

    // ---- Keyboard and controller ------------------------------------------------------------------------------------

    /// <summary>What the keyboard or controller is carrying to a slot: a skill or item picked from the list, or the
    /// contents of a slot (FromCell = combo * 4 + button) to move there. Dropped with confirm on a slot.</summary>
    private Option? _carry;
    private int _carryCell = -1;

    private enum Nav { None, Up, Down, Left, Right, Confirm, Back, Clear, PrevTab, NextTab, PageUp, PageDown, PrevSet, NextSet, Switch, Targeting }

    private readonly bool[] _keyHeld = new bool[256];
    private readonly double[] _keyRepeatAt = new double[256];
    private bool _searchFocus;

    /// <summary>The keyboard's presses this frame, as picker moves. The arrows repeat while held. Letter keys are the
    /// game's own (Circle, Square, L1, R1 as the skill bar knows them) and are ignored while the search box is typed in.</summary>
    private List<Nav> ReadKeys(double now)
    {
        var list = new List<Nav>();
        void Key(int vk, Nav n, bool repeat = false)
        {
            var down = GetAsyncKeyState(vk) < 0;
            if (down && !_keyHeld[vk])
            {
                list.Add(n);
                _keyRepeatAt[vk] = now + 0.35;
            }
            else if (down && repeat && now >= _keyRepeatAt[vk])
            {
                list.Add(n);
                _keyRepeatAt[vk] = now + 0.08;
            }
            _keyHeld[vk] = down;
        }
        Key(0x26, Nav.Up, true);
        Key(0x28, Nav.Down, true);
        Key(0x25, Nav.Left, true);
        Key(0x27, Nav.Right, true);
        Key(0x0D, Nav.Confirm);
        Key(0x1B, Nav.Back);
        Key(0x2E, Nav.Clear);
        Key(0x21, Nav.PageUp, true);
        Key(0x22, Nav.PageDown, true);
        Key(0x09, Nav.Switch);
        Key(0x54, Nav.Targeting);
        if (!_searchFocus)
        {
            int Vk(string k) => k.Length == 1 && char.IsAsciiLetterOrDigit(k[0]) ? char.ToUpperInvariant(k[0]) : 0;
            string Face(int i) => _config.FaceKeys[i].Length > 0 ? _config.FaceKeys[i] : DefaultFaceKeys[i];
            string Shoulder(int i) => _config.ShoulderKeys[i].Length > 0 ? _config.ShoulderKeys[i] : DefaultShoulderKeys[i];
            // Cross confirms and Circle goes back, as the game's menus do (and controller A and B); swappable.
            var (ok, back) = _config.PickerCircleConfirms ? (0, 3) : (3, 0);
            if (Vk(Face(ok)) is var circle and > 0) Key(circle, Nav.Confirm);
            if (Vk(Face(2)) is var square and > 0) Key(square, Nav.Clear);
            if (Vk(Face(back)) is var cross and > 0) Key(cross, Nav.Back);
            if (Vk(Shoulder(0)) is var l1 and > 0) Key(l1, Nav.PrevTab);
            if (Vk(Shoulder(1)) is var r1 and > 0) Key(r1, Nav.NextTab);
            Key(0x20, Nav.Confirm);
        }
        else
        {
            // Enter or Escape ends typing in the search box (ImGui lets go of it too).
            if (list.Contains(Nav.Confirm) || list.Contains(Nav.Back))
            {
                _searchFocus = false;
                list.Clear();
            }
            else
                list.RemoveAll(n => n is not (Nav.Up or Nav.Down or Nav.PageUp or Nav.PageDown));
        }
        return list;
    }

    private List<Nav> ReadPad(double now)
    {
        var list = new List<Nav>();
        if (!_pad.Connected && now - _padCheckAt < 2)
            return list;
        _padCheckAt = now;
        _pad.Poll(now);
        if (_padLogged != _pad.Connected)
        {
            _padLogged = _pad.Connected;
            _ctx.Log.Info(_pad.Connected ? "picker: controller found (XInput)" : "picker: no XInput controller");
        }
        var p = _pad.Pressed;
        void B(Gamepad.Buttons b, Nav n) { if ((p & b) != 0) list.Add(n); }
        B(Gamepad.Buttons.Up, Nav.Up);
        B(Gamepad.Buttons.Down, Nav.Down);
        B(Gamepad.Buttons.Left, Nav.Left);
        B(Gamepad.Buttons.Right, Nav.Right);
        B(_config.PickerCircleConfirms ? Gamepad.Buttons.B : Gamepad.Buttons.A, Nav.Confirm);
        B(_config.PickerCircleConfirms ? Gamepad.Buttons.A : Gamepad.Buttons.B, Nav.Back);
        B(Gamepad.Buttons.Y, Nav.Clear);
        B(Gamepad.Buttons.X, Nav.Switch);
        B(Gamepad.Buttons.Back, Nav.Targeting);
        B(Gamepad.Buttons.LT, Nav.PrevTab);
        B(Gamepad.Buttons.RT, Nav.NextTab);
        B(Gamepad.Buttons.LB, Nav.PrevSet);
        B(Gamepad.Buttons.RB, Nav.NextSet);
        return list;
    }

    private double _padCheckAt = -10;
    private bool? _padLogged;

    /// <summary>
    /// Keyboard and controller: the slot grid and the list take turns. In the list, up/down choose and confirm picks
    /// the skill or item up; on the grid, the arrows move to a slot and confirm drops it there. Confirm on a filled
    /// slot with nothing carried picks that slot up (to move or swap it); on an empty one it opens the list for it.
    /// Back drops what is carried, then leaves the list, then closes the picker.
    /// </summary>
    private void HandleNav(EditSites edit, List<Option> options, double now)
    {
        var navs = ReadKeys(now);
        if (_config.PickerController)
            navs.AddRange(ReadPad(now));
        if (now - _pickerOpenedAt < 0.3)
            return;
        if (OpenedByApi)
        {
            // UI Menu presses Back to close the game's menu just before it opens the picker.
            if (now - _pickerOpenedAt < 0.6)
                navs.RemoveAll(x => x == Nav.Back);
            else
                OpenedByApi = false;
        }
        foreach (var n in navs)
        {
            _padMode = true;
            options = Step(edit, n, options);
        }
    }

    private List<Option> Step(EditSites edit, Nav n, List<Option> options)
    {
        if (n is Nav.PrevSet or Nav.NextSet)
        {
            // The six set and page pairs in turn.
            var k = (_pickSet * 2 + _pickPage + (n == Nav.NextSet ? 1 : 5)) % 6;
            _pickSet = k / 2;
            _pickPage = k % 2;
            _pickFollow = false;
            return options;
        }
        if (n is Nav.PrevTab or Nav.NextTab)
        {
            SetTab(n == Nav.PrevTab ? 0 : 1);
            return BuildOptions();
        }
        if (n == Nav.Switch)
        {
            if (_padInList)
                _padInList = false;
            else
                OpenList();
            return options;
        }

        if (!_padInList)
        {
            var col = Math.Max(0, Array.IndexOf(_config.Order, _pickButton));
            switch (n)
            {
                case Nav.Left: col = (col + 3) % 4; break;
                case Nav.Right:
                    if (col == 3 && _carry == null && _carryCell < 0 && _invOk)
                    {
                        OpenList();
                        return options;
                    }
                    col = (col + 1) % 4;
                    break;
                case Nav.Up: _pickCombo = (_pickCombo + 3) % 4; break;
                case Nav.Down: _pickCombo = (_pickCombo + 1) % 4; break;
                case Nav.Targeting:
                    ToggleTargeting(edit);
                    break;
                case Nav.Clear:
                    Assign(edit, _pickCombo, _pickButton, ShortcutEditor.EmptyEntry(), "");
                    break;
                case Nav.Confirm:
                    if (_carry != null)
                    {
                        Assign(edit, _pickCombo, _pickButton, _carry.Entry, _carry.Name);
                        _carry = null;
                    }
                    else if (_carryCell >= 0)
                    {
                        if (_carryCell != _pickCombo * 4 + _pickButton)
                            SwapSlots(edit, _carryCell / 4, _carryCell % 4, _pickCombo, _pickButton);
                        _carryCell = -1;
                    }
                    else if (Describe(PickIndex(_pickCombo, _pickButton)).Kind != 0)
                    {
                        _carryCell = _pickCombo * 4 + _pickButton;
                        _pickMessage = $"Moving {Describe(PickIndex(_pickCombo, _pickButton)).Name}: go to a slot and confirm to put it there (they swap), Back to stop.";
                        _pickMessageBad = false;
                    }
                    else
                        OpenList();
                    break;
                case Nav.Back:
                    if (_carry != null || _carryCell >= 0)
                    {
                        _carry = null;
                        _carryCell = -1;
                        _pickMessage = "";
                    }
                    else
                        _pickerOpen = false;
                    break;
            }
            _pickButton = _config.Order[col];
            return options;
        }

        switch (n)
        {
            case Nav.Up: _padIndex--; break;
            case Nav.Down: _padIndex++; break;
            case Nav.PageUp: _padIndex -= 8; break;
            case Nav.PageDown: _padIndex += 8; break;
            case Nav.Left: _padInList = false; break;
            case Nav.Right: SetTab(1 - _pickTab); options = BuildOptions(); break;
            case Nav.Back:
                // Back from the list goes to the slots when the list was opened from them, else closes the picker.
                if (_listFromSlots)
                    _padInList = false;
                else
                    _pickerOpen = false;
                break;
            case Nav.Targeting:
                ToggleTargeting(edit);
                break;
            case Nav.Clear:
                Assign(edit, _pickCombo, _pickButton, ShortcutEditor.EmptyEntry(), "");
                break;
            case Nav.Confirm:
                if (options.Count > 0)
                {
                    _carry = options[Math.Clamp(_padIndex, 0, options.Count - 1)];
                    _carryCell = -1;
                    _padInList = false;
                    _pickMessage = $"Carrying {_carry.Name}: go to a slot and confirm to put it there, Back to drop it.";
                    _pickMessageBad = false;
                }
                break;
        }
        _padIndex = Math.Clamp(_padIndex, 0, Math.Max(0, options.Count - 1));
        return options;
    }

    private bool _listFromSlots;

    private void OpenList()
    {
        if (!_invOk)
            return;
        _listFromSlots = true;
        _padInList = true;
        var at = BuildOptions().FindIndex(o => o.Current);
        _padIndex = at >= 0 ? at : Math.Max(0, _padIndex);
    }

    // ---- Describing and storing ------------------------------------------------------------------------------------

    /// <summary>What a slot holds, for the grid: its name, a second line (SP cost or count), and its kind.</summary>
    private (string Name, string Sub, int Kind) Describe(int idx)
    {
        var e = _snap.Table.AsSpan(idx * GameHooks.EntrySize, GameHooks.EntrySize);
        int kind = e[0];
        int id = e[2] | e[3] << 8;
        switch (kind)
        {
            case 0:
                return ("(empty)", "", 0);
            case 1:
            {
                var len = e[1..21].IndexOf((byte)0);
                return ("\"" + System.Text.Encoding.UTF8.GetString(e.Slice(1, len < 0 ? 20 : len)) + "\"", "message", 1);
            }
            case 2 or 4:
            {
                var sk = _catalog?.FindSkill(id);
                return (sk?.Name ?? $"Skill {id}", sk is { Sp: > 0 } k ? $"SP {k.Sp}" : "skill", kind);
            }
            case 3 or 5:
            {
                int cat = e[4];
                var name = _catalog?.FindItem(cat, id) ?? $"Item {cat}/{id}";
                var have = _inv.Items.FirstOrDefault(i => i.Category == cat && i.Id == id);
                var sub = !_invOk ? "item" : have.Category == 0 ? "none left" : have.Count > 0 ? $"x{have.Count}" : "item";
                return (name, sub, kind);
            }
            default:
                return ($"Unknown ({kind})", "", kind);
        }
    }

    private void Assign(EditSites edit, int combo, int button, byte[] entry, string what)
    {
        var where = Where(combo, button);
        if (Store(edit, PickIndex(combo, button), entry, out var why))
        {
            _pickMessage = entry[0] == 0 ? $"Cleared {where}." : $"{where} is now {what}.";
            _pickMessageBad = false;
        }
        else
        {
            _pickMessage = $"Could not set {where}: {why}.";
            _pickMessageBad = true;
        }
    }

    private bool Store(EditSites edit, int idx, byte[] entry, out string why)
    {
        // A skill or item dropped on a slot keeps that slot's Targeting Mode (Selectable is kind + 2, as the game
        // stores it); an empty slot takes the mode last chosen in the picker.
        if (entry[0] is ShortcutEditor.KindSkill or ShortcutEditor.KindItem && !_keepKind)
        {
            int cur = _snap.Table[idx * GameHooks.EntrySize];
            var selectable = cur is 4 or 5 || (cur == 0 && _newSelectable);
            if (selectable)
            {
                entry = (byte[])entry.Clone();
                entry[0] += 2;
            }
        }
        if (_editor!.Write(_hooks.State, edit, idx, entry, out why))
        {
            _ctx.Log.Info($"shortcut {idx} set to {Convert.ToHexString(entry, 0, 6)}");
            // Show it at once, before the next read.
            entry.CopyTo(_snap.Table, idx * GameHooks.EntrySize);
            return true;
        }
        _ctx.Log.Info($"shortcut {idx} not set: {why}");
        return false;
    }
}
