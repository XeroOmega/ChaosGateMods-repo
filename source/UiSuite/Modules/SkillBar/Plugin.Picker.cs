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
            _pressOption = null;
            _pressCell = -1;
            _dragOn = false;
            return;
        }
        Ui.SetNextWindowSize(new Vector2(980, 600), Cond.FirstUseEver);
        Ui.SetNextWindowSizeConstraints(new Vector2(840, 420), new Vector2(4000, 4000));
        var open = true;
        var styled = PushSchemeColours();
        if (Ui.Begin("Shortcut Picker##SkillBar", ref open, WindowFlags.NoCollapse))
            DrawPickerBody();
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
        if (_config.PickerController && _ctx.Game.IsFocused)
        {
            HandlePad(edit, options, now);
            options = BuildOptions();
        }

        DrawSetPage();
        DrawPresets(edit);
        Ui.Separator();

        var avail = Ui.ContentRegionAvail;
        var gridWidth = MathF.Max(380f, avail.X * 0.55f);
        var listHeight = avail.Y - Ui.FrameHeight * 2 - 10;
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

        if (_pickMessage.Length > 0)
            Ui.TextColored(_pickMessageBad ? Colors.Bad : Colors.Good, _pickMessage);
        else
            Ui.TextDisabled("Click a slot, then a skill or item. Or drag a skill, item or slot onto a slot. Right-click a slot to clear it.");
        if (_config.PickerController && _pad.Connected)
            Ui.TextDisabled(_padInList
                ? "Controller: up/down choose · A set · left/right skills or items · LB/RB scroll · B back · Y clear"
                : "Controller: D-pad pick a slot · A choose what goes on it · Y clear · LB/RB set and page · B close");
        else
            Ui.TextDisabled("The game saves a change like one made in its own menu.");
    }

    private void DrawSetPage()
    {
        Ui.AlignTextToFramePadding();
        Ui.Text("Set");
        for (var s = 0; s < 3; s++)
        {
            Ui.SameLine();
            if (Ui.RadioButton($"{s + 1}##set{s}", _pickSet == s))
            {
                _pickSet = s;
                _pickFollow = false;
            }
        }
        Ui.SameLine(0, 24);
        Ui.Text("Page");
        for (var p = 0; p < 2; p++)
        {
            Ui.SameLine();
            if (Ui.RadioButton($"{p + 1}##page{p}", _pickPage == p))
            {
                _pickPage = p;
                _pickFollow = false;
            }
        }
        Ui.SameLine(0, 24);
        if (Ui.Checkbox("Follow the game", ref _pickFollow) && _pickFollow)
        {
            _pickSet = _snap.Set;
            _pickPage = _snap.Page;
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("Shows the set and page the game is on now.");
        Ui.SameLine(0, 24);
        Ui.TextDisabled($"Game: set {_snap.Set + 1}, page {_snap.Page + 1}, SP {_snap.Sp}");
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
        Ui.AlignTextToFramePadding();
        Ui.Text("Preset");
        Ui.SameLine();
        Ui.SetNextItemWidth(200);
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
            Ui.SetTooltip(_presetOnlyShown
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
        Ui.SameLine();
        Ui.Checkbox("Only this set and page", ref _presetOnlyShown);
        if (Ui.IsItemHovered())
            Ui.SetTooltip("Load puts only the shown set and page's 16 slots from the preset; the rest stay as they are.");
        Ui.SameLine(0, 24);
        Ui.SetNextItemWidth(160);
        Ui.InputTextWithHint("##presetname", "Preset name", ref _presetName, 40);
        Ui.SameLine();
        var name = _presetName.Trim();
        var overwrite = presets.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        Ui.BeginDisabled(name.Length == 0);
        if (Ui.Button(overwrite >= 0 ? "Save over" : "Save"))
            SavePreset(name, overwrite);
        Ui.EndDisabled();
        if (Ui.IsItemHovered())
            Ui.SetTooltip("Saves all your shortcuts (every set and page) under this name.");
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
        var lineH = Ui.CalcTextSize("Ag").Y;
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
                var label = (selected && _padMode && !_padInList ? "> " : "") + name + (sub.Length > 0 ? "\n" + sub : "");
                var clicked = Ui.Selectable(label + "##cell", selected, SelectableFlags.None, new Vector2(0, lineH * 2 + 4));
                if (kind == 0)
                    Ui.PopStyleColor();
                _cellRects.Add((Ui.ItemRectMin, Ui.ItemRectMax, c, b));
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

    private void DrawChoices(EditSites edit, List<Option> options)
    {
        var idx = PickIndex(_pickCombo, _pickButton);
        var (curName, curSub, curKind) = Describe(idx);
        Ui.TextColored(Scheme.Heading, $"Set {_pickSet + 1} · page {_pickPage + 1} · {ShoulderName(_pickCombo)} + {ButtonName(_pickButton)}");
        Ui.Text(curKind == 0 ? "Empty" : curName + (curSub.Length > 0 ? "   " + curSub : ""));
        Ui.BeginDisabled(curKind == 0);
        if (Ui.Button("Clear this slot"))
            Assign(edit, _pickCombo, _pickButton, ShortcutEditor.EmptyEntry(), "");
        Ui.EndDisabled();
        if (curKind == 1)
        {
            Ui.SameLine();
            Ui.TextDisabled("(a chat message; set messages in the game's menu)");
        }
        if (Ui.RadioButton($"Skills ({_inv.Skills.Count})", _pickTab == 0))
            SetTab(0);
        Ui.SameLine();
        if (Ui.RadioButton($"Items ({_inv.Items.Count})", _pickTab == 1))
            SetTab(1);
        Ui.SameLine(0, 16);
        Ui.SetNextItemWidth(-1);
        Ui.InputTextWithHint("##filter", "Search", ref _pickFilter, 64);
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
        var rowH = Ui.CalcTextSize("Ag").Y + 6;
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
                var cursor = _padMode && _padInList && i == _padIndex;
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
        if (Ui.Begin(ButtonWindowName + "##SkillBar", flags))
        {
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
                Ui.SetTooltip(_pickerOpen ? "Close the shortcut picker (drag to move this button)" : "Shortcut picker (drag to move this button)");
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
        if (!Store(edit, i2, e1, out var why) || !Store(edit, i1, e2, out why))
        {
            _pickMessage = $"Could not swap {Where(c1, b1)} and {Where(c2, b2)}: {why}.";
            _pickMessageBad = true;
            return;
        }
        _pickMessage = $"Swapped {ShoulderName(c1)} + {ButtonName(b1)} and {ShoulderName(c2)} + {ButtonName(b2)}.";
        _pickMessageBad = false;
    }

    // ---- Controller ------------------------------------------------------------------------------------------------

    private void HandlePad(EditSites edit, List<Option> options, double now)
    {
        _pad.Poll(now);
        var p = _pad.Pressed;
        if (p == Gamepad.Buttons.None)
            return;
        _padMode = true;
        bool Has(Gamepad.Buttons b) => (p & b) != 0;

        if (Has(Gamepad.Buttons.Y))
            Assign(edit, _pickCombo, _pickButton, ShortcutEditor.EmptyEntry(), "");

        if (!_padInList)
        {
            if (Has(Gamepad.Buttons.LB) || Has(Gamepad.Buttons.RB))
            {
                // The six set and page pairs in turn.
                var n = (_pickSet * 2 + _pickPage + (Has(Gamepad.Buttons.RB) ? 1 : 5)) % 6;
                _pickSet = n / 2;
                _pickPage = n % 2;
                _pickFollow = false;
            }
            var col = Math.Max(0, Array.IndexOf(_config.Order, _pickButton));
            if (Has(Gamepad.Buttons.Left)) col = (col + 3) % 4;
            if (Has(Gamepad.Buttons.Right)) col = (col + 1) % 4;
            if (Has(Gamepad.Buttons.Up)) _pickCombo = (_pickCombo + 3) % 4;
            if (Has(Gamepad.Buttons.Down)) _pickCombo = (_pickCombo + 1) % 4;
            _pickButton = _config.Order[col];
            if (Has(Gamepad.Buttons.LT)) SetTab(0);
            if (Has(Gamepad.Buttons.RT)) SetTab(1);
            if (Has(Gamepad.Buttons.A) && _invOk)
            {
                _padInList = true;
                var at = BuildOptions().FindIndex(o => o.Current);
                _padIndex = at >= 0 ? at : 0;
                _padTop = 0;
            }
            else if (Has(Gamepad.Buttons.B))
                _pickerOpen = false;
            return;
        }

        if (Has(Gamepad.Buttons.Up)) _padIndex--;
        if (Has(Gamepad.Buttons.Down)) _padIndex++;
        if (Has(Gamepad.Buttons.LB)) _padIndex -= 8;
        if (Has(Gamepad.Buttons.RB)) _padIndex += 8;
        if (Has(Gamepad.Buttons.Left) || Has(Gamepad.Buttons.LT)) SetTab(0);
        if (Has(Gamepad.Buttons.Right) || Has(Gamepad.Buttons.RT)) SetTab(1);
        _padIndex = Math.Clamp(_padIndex, 0, Math.Max(0, options.Count - 1));
        if (Has(Gamepad.Buttons.A) && !Has(Gamepad.Buttons.Left | Gamepad.Buttons.Right | Gamepad.Buttons.LT | Gamepad.Buttons.RT) && options.Count > 0)
        {
            var o = options[_padIndex];
            Assign(edit, _pickCombo, _pickButton, o.Entry, o.Name);
            _padInList = false;
        }
        else if (Has(Gamepad.Buttons.B))
            _padInList = false;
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
