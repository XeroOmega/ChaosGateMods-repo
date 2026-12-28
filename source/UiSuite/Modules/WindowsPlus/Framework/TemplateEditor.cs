using System.Numerics;
using ChaosGate;
using XeroMods;

namespace WindowsPlus;

/// <summary>
/// A window template editor, shared by Windows+ and Windows Basic: the presets ("Default", built in and read-only, and
/// the player's own, kept in the part's settings through the delegates given), the settings card that picks the active
/// one, and the editor: a window with every setting and a live sample window beside it. The sample's buttons act on a
/// pretend list only, never the game. <c>layout</c>: the "Layout of modules" card (Windows+ only: Windows Basic's
/// windows hold what the game puts in them).
/// </summary>
internal sealed class TemplateEditor
{
    private const string DefaultName = "Default";
    private readonly string _id, _name, _about;
    private readonly bool _layout;
    private readonly Func<List<TemplatePreset>> _presets;
    private readonly Func<string> _getActive;
    private readonly Action<string> _setActive;
    private readonly Action _changed;
    private readonly Func<double> _time;
    private readonly Action<Exception> _log;
    private readonly Action<ModularWindow, bool, double, float> _frame;

    public TemplateEditor(string id, string name, string about, bool layout, Func<List<TemplatePreset>> presets, Func<string> getActive,
        Action<string> setActive, Action changed, Func<double> time, Action<Exception> log, Action<ModularWindow, bool, double, float> frame)
    {
        (_id, _name, _about, _layout, _presets, _getActive, _setActive, _changed, _time, _log, _frame) =
            (id, name, about, layout, presets, getActive, setActive, changed, time, log, frame);
    }

    /// <summary>The template the part's windows follow now.</summary>
    public WindowTemplate Active => _active;
    /// <summary>The live sample (the part routes the mouse wheel to it while it is hovered).</summary>
    public ModularWindow? Sample => _tplSample;
    private WindowTemplate _active = WindowTemplate.Default;

    private bool _editorOpen, _editorWasOpen, _editorFailed;
    private string _editing = DefaultName;
    private string _newName = "";
    private string _renameTo = "";
    private string _templateNote = "";
    private double _deleteArmedAt = -10;
    private ModularWindow? _tplSample;
    private int _sampleLit = 2, _sampleCmd;
    private bool _sampleConfirm, _sampleText = true;

    private static readonly string[] Columns = { "As the window has it", "Left", "Body", "Right", "Bottom" };
    private static readonly string[] ColumnKeys = { "", "Left", "Body", "Right", "Bottom" };
    private static readonly string[] ScrollStyles = { "Bar", "Arrows", "Both", "None" };
    private static readonly string[] LitStyles = { "Bar", "Gradient" };
    private static readonly (ModuleRole Role, string Name, string Help)[] Roles =
    {
        (ModuleRole.Commands, "Commands", "The command column (Talk / Buy / Sell, the gate's menu)."),
        (ModuleRole.List, "Lists", "The shop's items, the gate's word and server lists."),
        (ModuleRole.Inspector, "Description", "The description of the item or entry under the mouse."),
        (ModuleRole.Text, "Texts", "An NPC's words, the gate's panels and boxes."),
        (ModuleRole.Status, "Status", "The gate's STATUS gems."),
        (ModuleRole.Quantity, "Quantity", "How many to buy or sell (always shown: the step needs it)."),
    };

    public void Load()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { DefaultName };
        _presets().RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Name) || !seen.Add(p.Name.Trim()));
        foreach (var p in _presets())
        {
            p.Name = p.Name.Trim();
            p.Template = (p.Template ?? new WindowTemplate()).Clamp();
        }
        ResolveActive();
        _editing = _getActive();
    }

    private TemplatePreset? FindPreset(string name) =>
        _presets().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    private void ResolveActive()
    {
        var p = FindPreset(_getActive() ?? DefaultName);
        if (p == null)
            _setActive(DefaultName);
        _active = p?.Template ?? WindowTemplate.Default;
    }

    private List<string> PresetNames() => _presets().Select(p => p.Name).Prepend(DefaultName).ToList();

    private void TemplatesChanged()
    {
        ResolveActive();
        _changed();
    }

    public string Line() =>
        $"template: active {_getActive()}, {_presets().Count} own presets, editor {(_editorOpen ? "open on " + _editing : "shut")}";

    /// <summary>The settings page's card: the active preset and the editor's button.</summary>
    public void DrawSettingsCard()
    {
        Kit.Card("Window template", _about);
        PickActive();
        if (Kit.Action("Template editor", _editorOpen ? "Close" : "Open", "A window with every setting and a sample window that shows them as you change them."))
        {
            _editorOpen = !_editorOpen;
            if (_editorOpen)
                _editing = _getActive();
        }
        Kit.EndCard();
    }

    private void PickActive()
    {
        var names = PresetNames();
        var at = Math.Max(0, names.FindIndex(n => string.Equals(n, _getActive(), StringComparison.OrdinalIgnoreCase)));
        if (Kit.Choice("Used by every window", ref at, names, 0, "The preset every Windows+ window follows."))
        {
            _setActive(names[Math.Clamp(at, 0, names.Count - 1)]);
            TemplatesChanged();
        }
    }

    public void Dispose()
    {
        _tplSample?.Dispose();
        _tplSample = null;
    }

    public void Draw(double now, float dt, UiMenu.MenuColors.Palette menu)
    {
        _menuNow = menu;
        if (!_editorOpen)
        {
            // The sample rolls up as a window does, then goes.
            if (_tplSample != null)
            {
                _frame(_tplSample, false, now, dt);
                if (_tplSample.Life.State == WindowState.Closed)
                    Dispose();
            }
            _editorWasOpen = false;
            return;
        }
        var disp = Ui.DisplaySize;
        var size = new Vector2(560, 640);
        Ui.SetNextWindowSize(size, Cond.FirstUseEver);
        Ui.SetNextWindowSizeConstraints(new Vector2(420, 360), new Vector2(4000, 4000));
        if (!_editorWasOpen)
            Ui.SetNextWindowPos(new Vector2(disp.X * 0.08f, disp.Y * 0.1f), Cond.FirstUseEver);
        _editorWasOpen = true;
        var open = true;
        var query = Kit.Query;
        Kit.Query = "";
        Kit.PushStyle();
        // Solid, as the settings window: the game and the sample behind it would show through.
        Ui.PushStyleColor(StyleColor.WindowBg, Kit.Bg with { W = 0.97f });
        Ui.PushStyleVar(StyleVar.WindowPadding, new Vector2(14, 12));
        var began = Ui.Begin(_name + " template editor###" + _id + ".TemplateEditor", ref open, WindowFlags.NoCollapse);
        Ui.PopStyleVar();
        Vector2 edMin = default, edMax = default;
        if (began)
        {
            edMin = Ui.WindowPos;
            edMax = edMin + Ui.WindowSize;
            XeroInput.Window("UiSuite/" + _name + " template editor###" + _id + ".TemplateEditor", edMin, edMax);
            try
            {
                DrawEditorBody();
            }
            catch (Exception ex)
            {
                // A card left open would break the next ones: close them, say it once.
                Kit.AbortCards();
                if (!_editorFailed)
                    _log(ex);
                _editorFailed = true;
            }
        }
        Ui.End();
        Ui.PopStyleColor();
        Kit.PopStyle();
        Kit.Query = query;
        if (!open)
            _editorOpen = false;

        // The live sample, beside the editor (left of it when there's no room at its right).
        _tplSample ??= NewTemplateSample();
        BuildTemplateSample(_tplSample);
        _tplSample.Template = (FindPreset(_editing)?.Template ?? WindowTemplate.Default);
        if (!_layout)
            _tplSample.Footer = _tplSample.Template.FooterHints ? "Esc: Back" : "";
        if (began)
        {
            var right = edMax.X + 16;
            _tplSample.Anchor = right + 380 < disp.X ? new Vector2(right, edMin.Y) : new Vector2(Math.Max(0, edMin.X - 520), edMin.Y);
        }
        _frame(_tplSample, true, now, dt);
    }

    /// <summary>A text box with a button after it on the same row: the box takes what the button leaves (at most 200,
    /// scaled), so the button stays inside a narrow editor (it ran off the edge at a fixed 200).</summary>
    private static void FieldBeside(string button)
    {
        var k = Kit.K;
        var bw = Ui.CalcTextSize(button).X + 16 * k + 6;
        Ui.SetNextItemWidth(MathF.Max(60 * k, MathF.Min(200 * k, Ui.ContentRegionAvail.X - bw)));
    }

    private void DrawEditorBody()
    {
        var preset = FindPreset(_editing);
        if (preset == null)
            _editing = DefaultName;
        var readOnly = preset == null;

        Kit.Card("Presets", readOnly
            ? "\"Default\" is the built-in look and can't be changed: make a new preset from it to change things."
            : "Changes are saved as you make them and show in the sample at once.");
        var names = PresetNames();
        var at = Math.Max(0, names.FindIndex(n => string.Equals(n, _editing, StringComparison.OrdinalIgnoreCase)));
        if (Kit.Choice("Editing", ref at, names, null, "The preset these settings change."))
        {
            _editing = names[Math.Clamp(at, 0, names.Count - 1)];
            _renameTo = "";
            _templateNote = "";
        }
        PickActive();
        if (Kit.Row("New preset", "A copy of the one shown here, with this name."))
        {
            FieldBeside("New from this");
            Ui.InputTextWithHint("##newname", "Name", ref _newName, 40);
            Ui.SameLine(0, 6);
            if (Ui.Button("New from this"))
            {
                var name = _newName.Trim();
                if (name.Length == 0)
                    name = UniqueName(_editing == DefaultName ? "My template" : _editing + " copy");
                if (FindPreset(name) != null || string.Equals(name, DefaultName, StringComparison.OrdinalIgnoreCase))
                    _templateNote = $"There is already a preset called \"{name}\".";
                else
                {
                    _presets().Add(new TemplatePreset { Name = name, Template = (preset?.Template ?? WindowTemplate.Default).Copy() });
                    _editing = name;
                    _newName = "";
                    _templateNote = $"Made \"{name}\".";
                    TemplatesChanged();
                }
            }
        }
        if (!readOnly && Kit.Row("Rename", "A new name for this preset."))
        {
            FieldBeside("Rename");
            if (_renameTo.Length == 0)
                _renameTo = preset!.Name;
            Ui.InputText("##rename", ref _renameTo, 40);
            Ui.SameLine(0, 6);
            if (Ui.Button("Rename"))
            {
                var name = _renameTo.Trim();
                if (name.Length == 0 || string.Equals(name, DefaultName, StringComparison.OrdinalIgnoreCase)
                    || FindPreset(name) is { } other && other != preset)
                    _templateNote = name.Length == 0 ? "A preset needs a name." : $"There is already a preset called \"{name}\".";
                else
                {
                    var wasActive = string.Equals(_getActive(), preset!.Name, StringComparison.OrdinalIgnoreCase);
                    preset.Name = name;
                    if (wasActive)
                        _setActive(name);
                    _editing = name;
                    _templateNote = $"Renamed to \"{name}\".";
                    TemplatesChanged();
                }
            }
        }
        if (!readOnly)
        {
            var armed = _time() - _deleteArmedAt < 4;
            if (Kit.Action("Delete this preset", armed ? "Click again to delete" : "Delete",
                    "Windows using it go back to Default. A second click within 4 seconds deletes it."))
            {
                if (!armed)
                    _deleteArmedAt = _time();
                else
                {
                    _presets().Remove(preset!);
                    _templateNote = $"Deleted \"{preset!.Name}\".";
                    _editing = DefaultName;
                    _deleteArmedAt = -10;
                    TemplatesChanged();
                }
            }
        }
        if (_templateNote.Length > 0)
            Kit.Note(_templateNote);
        Kit.EndCard();

        var t = preset?.Template ?? WindowTemplate.Default.Copy();
        var changed = false;
        Ui.BeginDisabled(readOnly);
        try
        {
            if (_layout)
                changed |= DrawLayoutCard(t);
            changed |= DrawSizesCard(t, !_layout);
            changed |= DrawScrollCard(t);
            changed |= DrawLookCard(t, !_layout);
            changed |= DrawMotionCard(t);
            DrawSampleCard();
        }
        finally
        {
            Ui.EndDisabled();
        }
        if (changed && !readOnly)
        {
            t.Clamp();
            TemplatesChanged();
        }
    }

    private string UniqueName(string stem)
    {
        var name = stem;
        for (var i = 2; FindPreset(name) != null; i++)
            name = $"{stem} {i}";
        return name;
    }

    private static bool DrawLayoutCard(WindowTemplate t)
    {
        var d = WindowTemplate.Default;
        var changed = false;
        Kit.Card("Layout of modules", "Where each kind of part sits in every window, its order in that column (lower first), "
            + "and whether it shows. OK / Cancel always shows, over the body.");
        foreach (var (role, name, help) in Roles)
        {
            var key = role.ToString();
            t.Places.TryGetValue(key, out var p);
            p ??= new ModulePlace();
            var col = Math.Max(0, Array.IndexOf(ColumnKeys, p.Dock));
            var order = p.Order;
            var shown = p.Shown;
            var hit = false;
            Ui.PushId(key);
            hit |= Kit.Choice(name + ": column", ref col, Columns, 0, help);
            hit |= Kit.SliderInt(name + ": order", ref order, -9, 9, "%d", 0);
            if (role != ModuleRole.Quantity)
                hit |= Kit.Toggle(name + ": shown", ref shown, true);
            Ui.PopId();
            if (hit)
            {
                p.Dock = ColumnKeys[Math.Clamp(col, 0, ColumnKeys.Length - 1)];
                p.Order = order;
                p.Shown = shown || role == ModuleRole.Quantity;
                if (p.Dock == "" && p.Order == 0 && p.Shown)
                    t.Places.Remove(key);
                else
                    t.Places[key] = p;
                changed = true;
            }
        }
        _ = d;
        Kit.EndCard();
        return changed;
    }

    private static bool DrawSizesCard(WindowTemplate t, bool basic)
    {
        var d = WindowTemplate.Default;
        var c = false;
        Kit.Card("Sizes and spacing", "In units at the window's size (UI Suite's window look and the HUD Layout Editor still scale it).");
        float v;
        v = t.Scale; if (Kit.Slider("Window size", ref v, 0.5f, 2.5f, "%.2f", d.Scale)) { t.Scale = v; c = true; }
        v = t.TextScale; if (Kit.Slider("Text size", ref v, 0.6f, 2f, "%.2f", d.TextScale)) { t.TextScale = v; c = true; }
        v = t.Header; if (Kit.Slider("Header height", ref v, 20f, 80f, "%.0f", d.Header)) { t.Header = v; c = true; }
        v = t.Footer; if (Kit.Slider("Footer height", ref v, 16f, 60f, "%.0f", d.Footer)) { t.Footer = v; c = true; }
        v = t.Pad; if (Kit.Slider("Padding", ref v, 0f, 32f, "%.0f", d.Pad, "Between the window's edge and its parts.")) { t.Pad = v; c = true; }
        v = t.Gap; if (!basic && Kit.Slider("Gap between parts", ref v, 0f, 32f, "%.0f", d.Gap)) { t.Gap = v; c = true; }
        v = t.RowPad; if (Kit.Slider("Row spacing", ref v, 0f, 30f, "%.0f", d.RowPad, "Extra height of each command and list row.")) { t.RowPad = v; c = true; }
        v = t.MinWidth; if (!basic && Kit.Slider("Smallest width", ref v, 120f, 800f, "%.0f", d.MinWidth)) { t.MinWidth = v; c = true; }
        v = t.Rounding; if (Kit.Slider("Corner rounding", ref v, 0f, 20f, "%.0f", d.Rounding)) { t.Rounding = v; c = true; }
        Kit.EndCard();
        return c;
    }

    private static bool DrawScrollCard(WindowTemplate t)
    {
        var d = WindowTemplate.Default;
        var c = false;
        Kit.Card("Scroll boxes", "Long lists and texts scroll inside the window. The wheel, the arrows and the bar move the "
            + "view only; the game's cursor stays where it is until you click a row.");
        var style = (int)t.Scroll;
        if (Kit.Choice("Shows", ref style, ScrollStyles, (int)d.Scroll)) { t.Scroll = (ScrollStyle)style; c = true; }
        float v;
        v = t.BarWidth; if (Kit.Slider("Bar width", ref v, 1f, 16f, "%.0f", d.BarWidth)) { t.BarWidth = v; c = true; }
        var n = t.WheelRows; if (Kit.SliderInt("Rows per wheel notch", ref n, 1, 20, "%d", d.WheelRows)) { t.WheelRows = n; c = true; }
        n = t.MaxRows; if (Kit.SliderInt("Rows before scrolling", ref n, 0, 100, n == 0 ? "as many as fit" : "%d", d.MaxRows,
                "The most rows a list shows; past them it scrolls. 0: as many as the window's largest height allows.")) { t.MaxRows = n; c = true; }
        n = t.MinRows; if (Kit.SliderInt("Fewest rows", ref n, 1, 20, "%d", d.MinRows, "The rows a list keeps when the window is short (the shop keeps one more).")) { t.MinRows = n; c = true; }
        var b = t.DragBar; if (Kit.Toggle("Drag the bar", ref b, d.DragBar, "Drag the bar, or click its track, to move the view.")) { t.DragBar = b; c = true; }
        Kit.EndCard();
        return c;
    }

    private static bool DrawLookCard(WindowTemplate t, bool basic)
    {
        var d = WindowTemplate.Default;
        var c = false;
        Kit.Card("Look and colours", "On top of Menu Colours: each colour follows it unless you give your own.");
        var v = t.PlateOpacity;
        if (Kit.Slider("Plate opacity", ref v, 0f, 1.5f, "%.2f", d.PlateOpacity, "Times Menu Colours' plate opacity.")) { t.PlateOpacity = v; c = true; }
        c |= Colour("Plate", t.Plate, x => t.Plate = x, MenuColorsNow().Plate);
        c |= Colour("Edge", t.Edge, x => t.Edge = x, MenuColorsNow().Edge);
        c |= Colour("Lit row", t.Highlight, x => t.Highlight = x, MenuColorsNow().Highlight);
        c |= Colour("Text", t.Text, x => t.Text = x, MenuColorsNow().Text);
        c |= Colour("Headings and trim", t.Heading, x => t.Heading = x, MenuColorsNow().TrimBright);
        var b = t.Diamond; if (Kit.Toggle("Diamond on the lit row", ref b, d.Diamond)) { t.Diamond = b; c = true; }
        b = t.HoverFill; if (Kit.Toggle("Fill under the mouse", ref b, d.HoverFill)) { t.HoverFill = b; c = true; }
        b = t.HeaderBand; if (Kit.Toggle("Header band", ref b, d.HeaderBand)) { t.HeaderBand = b; c = true; }
        var lit = t.LitStyle == "Gradient" ? 1 : 0;
        if (Kit.Choice("Lit row", ref lit, LitStyles, 0, "Bar: a filled bar with a bright rim. Gradient: the classic fade from the row's ends."))
        {
            t.LitStyle = lit == 1 ? "Gradient" : "Bar";
            c = true;
        }
        if (basic)
        {
            b = t.FooterHints;
            if (Kit.Toggle("Key hints in a footer", ref b, d.FooterHints, "A line such as \"Esc: Back\" at the bottom of each window.")) { t.FooterHints = b; c = true; }
        }
        Kit.EndCard();
        return c;
    }

    private static UiMenu.MenuColors.Palette _menuNow = UiMenu.MenuColors.Vanilla;
    private static UiMenu.MenuColors.Palette MenuColorsNow() => _menuNow;

    private static bool Colour(string label, string hex, Action<string> set, Vector4 menu)
    {
        var own = hex.Length > 0;
        var changed = false;
        Ui.PushId(label);
        if (Kit.Toggle(label + ": own colour", ref own, false, "Off: Menu Colours' colour."))
        {
            set(own ? WindowTemplate.ToHex(menu) : "");
            hex = own ? WindowTemplate.ToHex(menu) : "";
            changed = true;
        }
        if (own && Kit.Row(label))
        {
            var col = WindowTemplate.ParseColour(hex) ?? menu;
            if (Ui.ColorEdit("##c", ref col, true))
            {
                set(WindowTemplate.ToHex(col));
                changed = true;
            }
        }
        Ui.PopId();
        return changed;
    }

    private static bool DrawMotionCard(WindowTemplate t)
    {
        var d = WindowTemplate.Default;
        var c = false;
        Kit.Card("Motion", "How windows open, close and change size. 0 seconds: at once.");
        float v;
        v = t.OpenTime; if (Kit.Slider("Opening (seconds)", ref v, 0f, 2f, "%.2f", d.OpenTime)) { t.OpenTime = v; c = true; }
        v = t.CloseTime; if (Kit.Slider("Closing (seconds)", ref v, 0f, 2f, "%.2f", d.CloseTime)) { t.CloseTime = v; c = true; }
        v = t.ResizeTime; if (Kit.Slider("New size (seconds)", ref v, 0f, 1f, "%.3f", d.ResizeTime, "How fast the window springs to a new size when a step changes.")) { t.ResizeTime = v; c = true; }
        var b = t.Unroll; if (Kit.Toggle("Unroll from the header", ref b, d.Unroll)) { t.Unroll = b; c = true; }
        b = t.Fade; if (Kit.Toggle("Fade", ref b, d.Fade)) { t.Fade = b; c = true; }
        Kit.EndCard();
        return c;
    }

    /// <summary>What the sample shows (never saved; for trying the template on).</summary>
    private void DrawSampleCard()
    {
        Ui.EndDisabled();
        try
        {
            Kit.Card("Sample", "The sample window beside this one follows the preset shown here. Its buttons only move a pretend cursor.");
            Kit.Toggle("Sample: talk text", ref _sampleText, true);
            Kit.Toggle("Sample: OK / Cancel", ref _sampleConfirm, false);
            if (Kit.Action("Sample: replay opening", "Replay", "Closes and opens the sample, to see the motion."))
                _tplSample?.Life.Reset();
            Kit.EndCard();
        }
        finally
        {
            Ui.BeginDisabled(FindPreset(_editing) == null);
        }
    }

    private ModularWindow NewTemplateSample()
    {
        var w = new ModularWindow(_id + "-template-sample", _name + " sample") { PublishBoxes = false };
        return w;
    }

    private static readonly string[] SampleItems =
    {
        "Healing Potion", "Mana Potion", "Antidote", "Feather of Return", "Iron Sword", "Oak Shield", "Leather Cap",
        "Traveller's Boots", "Silver Ring", "Fire Scroll", "Ice Scroll", "Bread", "Grilled Fish", "Lantern", "Rope",
        "Map of the Fields", "Whetstone", "Herb Bundle", "Crystal Shard", "Old Key", "Wooden Bow", "Arrows (50)",
    };

    private void BuildTemplateSample(ModularWindow w)
    {
        w.Context = "12,345 GP";
        var tt = FindPreset(_editing)?.Template ?? WindowTemplate.Default;
        w.Footer = _layout ? "Sample: buttons move a pretend cursor only" : tt.FooterHints ? "Esc: Back" : "";
        w.Modules.Clear();
        var cmds = new ActionList("commands") { Lit = _sampleCmd };
        foreach (var (name, i) in new[] { "Talk", "Buy", "Sell", "Leave" }.Select((n, i) => (n, i)))
        {
            var idx = i;
            cmds.Entries.Add(new Entry(name, new LocalAction(name, () => _sampleCmd = idx)));
        }
        w.Modules.Add(cmds);
        var list = new ItemList("list") { Heading = "Item", HeadRight = "Price", HeadRight2 = "Own", Lit = _sampleLit, NameWidth = 200f };
        for (var i = 0; i < SampleItems.Length; i++)
        {
            var idx = i;
            list.Rows.Add(new Entry(SampleItems[i], new LocalAction(SampleItems[i], () => _sampleLit = idx), Greyed: i % 9 == 8,
                Right: $"{(i + 1) * 120:N0}", Right2: $"{i % 4}"));
        }
        // The view stays where it was scrolled (a new list each frame would start at the top).
        if (_sampleList != null)
            list = Keep(list);
        _sampleList = list;
        w.Modules.Add(list);
        w.Modules.Add(new Inspector("inspect", "list")
        {
            Describe = i => i >= 0 && i < SampleItems.Length ? (SampleItems[i], $"What the game says about {SampleItems[i]}: a description long enough to wrap over a few lines, as an item's help text does.") : null,
        });
        if (_sampleText)
        {
            _sampleTalk ??= new TextReader("talk", Dock.Bottom) { Speaker = "Shopkeeper", MaxLines = 3 };
            _sampleTalk.Text = "Welcome, traveller! Have a look around. Everything here is fresh from the fields, and the prices are fair; "
                + "if you need more than one of something, just say how many. Mind the potions, they are stronger than they look.";
            w.Modules.Add(_sampleTalk);
        }
        if (_sampleConfirm)
            w.Modules.Add(new Confirm("confirm")
            {
                Question = "Buy " + SampleItems[Math.Clamp(_sampleLit, 0, SampleItems.Length - 1)] + "?",
                Choices = { new Entry("OK", new LocalAction("OK", () => _sampleConfirm = false)), new Entry("Cancel", new LocalAction("Cancel", () => _sampleConfirm = false)) },
                Lit = 0,
            });
    }

    private ItemList? _sampleList;
    private TextReader? _sampleTalk;

    /// <summary>The new list with the old one's scroll box (so the view keeps its place).</summary>
    private ItemList Keep(ItemList fresh)
    {
        var old = _sampleList!;
        old.Rows = fresh.Rows;
        old.Lit = fresh.Lit;
        return old;
    }
}
