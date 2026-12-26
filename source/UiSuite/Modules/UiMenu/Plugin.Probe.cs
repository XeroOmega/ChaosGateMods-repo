namespace UiMenu;

/// <summary>
/// UI Menu's diagnostics, for the separate Mod Tools plugin: its status page and its screen report. Mod Tools calls
/// <see cref="Probe"/> while its window is open; UI Menu itself shows none of this.
/// </summary>
internal sealed partial class Plugin
{
    private const string ProbeKey = "ModTools.Probe:UiMenu";

    /// <summary>The open screen as UI Menu reads it: cursor, the entries in UI Menu's order, and (Status, Equipment) the
    /// game's texts with where it put them.</summary>
    private string ScreenDump()
    {
        if (!_haveScreen && _haveMenu && _menu.CapturePage)
        {
            var pb = new System.Text.StringBuilder();
            var rows = PageRows.ListRows(_pageTexts);
            pb.AppendLine($"page {_menu.Page} popup 0x{_menu.Popup:X} popup cursor {_menu.PopupCursor}, rows {rows.Count}, lit row {PageRows.LitRow(rows)}, captured {_screens.PageCaptures} times");
            foreach (var t in _pageTexts)
                pb.AppendLine($"  text x {t.X:0.0} y {t.Y:0.0} scale {t.Scale:0.00} rgba {t.Colour:X8} flags {t.Flags:X}{(rows.Contains(t) ? " row" : "")}: {t.Value}");
            return pb.ToString();
        }
        if (!_haveScreen)
            return "no screen open";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"screen {_scr.Id} ({ScreenHook.Title(_scr.Id)}), tab {_scr.Tab}, index {_scr.Index}, scroll {_scr.Scroll}, packed 0x{_scr.Packed:X} (expected 0x{ScreenHook.Pack(_scr.Id, _scr.Tab, _scr.Index):X}), entries {_scr.Records.Count}/{_scr.InAll}");
        for (var i = 0; i < _scr.Records.Count; i++)
            sb.AppendLine($"  entry {i}: {Describe(_scr.Id, _scr.Records[i]).Name}");
        foreach (var t in _scr.Texts)
            sb.AppendLine($"  text x {t.X:0.0} y {t.Y:0.0} scale {t.Scale:0.00} rgba {t.Colour:X8} flags {t.Flags:X}: {t.Value}");
        return sb.ToString();
    }

    private Dictionary<string, object> Probe()
    {
        var lines = new List<string> { "hook: " + HookStatus() };
        if (_hook.DescriptionStatus.Length > 0)
            lines.Add("help line: " + _hook.DescriptionStatus);
        var sites = "";
        if (_hook.Found is { } f)
        {
            lines.Add($"draw +0x{f.Draw:X}, calls {string.Join(", ", f.Calls.Select(c => "+0x" + c.ToString("X")))}");
            lines.Add($"popup +0x{f.Popup:X}, cursor +0x{f.Cursor:X}, page +0x{f.Page:X}, list +0x{f.EntriesPtr:X}");
            sites = $"draw +0x{f.Draw:X} popup +0x{f.Popup:X} cursor +0x{f.Cursor:X} page +0x{f.Page:X} list +0x{f.EntriesPtr:X} top +0x{f.TopCursor:X} help +0x{f.Desc:X}";
        }
        lines.Add($"menu drawn {_hook.Sequence} times, hidden {_hook.HiddenCount}; up now: {(_menuVisible ? "yes" : "no")}");
        if (_haveMenu)
        {
            var popup = _menu.Popup == -1 ? "none" : $"0x{_menu.Popup:X}";
            lines.Add($"page {_menu.Page}, popup {popup}, cursor {_menu.Cursor}, popup cursor {_menu.PopupCursor}, options {_menu.Options.Count}, entries {string.Join(" ", _menu.Entries)}");
        }
        lines.Add("screens: " + _screens.Status);
        if (_screens.Found is { } sf)
            lines.Add($"screen draw +0x{sf.Screen:X}, list builder +0x{sf.Builder:X}, tab +0x{sf.Tab:X}, prompt +0x{sf.Busy:X}");
        lines.Add($"screens drawn {_screens.CallCount} times, lists copied {_screens.CopyCount}, hidden {_screens.HiddenCount}; open now: {(_screenOpen ? "screen " + _screens.LastScreen : "no")}");
        if (_haveScreen)
            lines.Add($"tab {_scr.Tab}, index {_scr.Index}, scroll {_scr.Scroll}, cursor 0x{_scr.Packed:X}, entries {_scr.Records.Count}/{_scr.InAll}"
                + (_scr.Packed == ScreenHook.Pack(_scr.Id, _scr.Tab, _scr.Index) ? "" : " (clicks off: cursor differs)"));
        if (_screens.TextStatus.Length > 0)
            lines.Add("status and equipment: " + _screens.TextStatus + $" (texts captured {_screens.CaptureCount} times, {_scr.Texts.Count} now)");
        if (_screens.HintStatus.Length > 0)
            lines.Add("equipment hint box: " + _screens.HintStatus);
        if (_screens.ChoiceStatus.Length > 0)
            lines.Add("shop choices: " + _screens.ChoiceStatus + (ChoiceRead.Length > 0 ? "; now " + ChoiceRead : ""));
        if (_screens.BoxStatus.Length > 0)
            lines.Add("help box: " + _screens.BoxStatus + (BoxRead.Length > 0 ? "; now " + BoxRead : ""));
        if (_screens.ShopStatus.Length > 0)
            lines.Add("shops and talk box: " + _screens.ShopStatus + $"; captured {_screens.ShopCaptures} / {_screens.TalkCaptures} frames");
        if (_screens.HelpStatus.Length > 0)
            lines.Add("screen help box: " + _screens.HelpStatus + (_screens.ParameterHelp == null ? " (parameter texts not read)" : ""));
        lines.Add("names: " + _catalogStatus);
        lines.Add("colours: " + _colours.Status);

        var menu = !_haveMenu ? "menu not up"
            : $"page {_menu.Page} popup 0x{_menu.Popup:X} cursor {_menu.Cursor} popupCursor {_menu.PopupCursor} entries [{string.Join(",", _menu.Entries)}] options [{string.Join(" | ", _menu.Options)}]";
        return new Dictionary<string, object>
        {
            ["lines"] = lines.ToArray(),
            // For the screen report.
            ["imageKey"] = _hook.ImageKey(),
            ["state"] = (long)_hook.State,
            ["sequence"] = _hook.Sequence,
            ["menu"] = menu,
            ["menuSig"] = _haveMenu ? $"{_menu.Page}/{_menu.Popup}/{_menu.Cursor}/{_menu.PopupCursor}" : "closed",
            ["sites"] = sites,
            ["hook"] = HookStatus(),
            ["hooked"] = _hook.Hooked,
            ["hidden"] = _hook.HiddenCount,
            ["help"] = _hook.DescriptionStatus,
            // For the screen snapshot.
            ["screenState"] = (long)_screens.State,
            ["screen"] = ScreenDump(),
        };
    }
}
