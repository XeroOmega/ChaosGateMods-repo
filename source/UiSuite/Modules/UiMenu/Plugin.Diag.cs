namespace UiMenu;

/// <summary>A dormant data tap for Mod Tools' "game screens and popups" diagnostic: what UI Suite reads of the game's
/// menu, screens, help box and shop right now. Mod Tools does all the collecting, the text sampling (through the
/// sample buffer UI Suite's text hook fills while Mod Tools switches it on), the grouping and the logging; UI Suite
/// itself shows and logs none of it, and nothing here runs unless Mod Tools calls it.</summary>
internal sealed partial class Plugin
{
    /// <summary>Its Mod Tools link: the "UiMenu/Vanilla" probe and trace lines (Plugin.TextTrace).</summary>
    private ModToolsLink? _diag;
    private readonly List<string> _npcWordsProbe = new();

    private static string[] Texts(List<ScreenHook.Text> list) =>
        list.Select(t => $"({t.X:0.##}, {t.Y:0.##}) scale {t.Scale:0.###} colour {t.Colour:X8} flags {t.Flags:X}: \"{t.Value}\"" + (t.Raw != null ? " raw " + Convert.ToHexString(t.Raw) : "")
            + (t.Value.Contains('?') ? " (has ?: " + string.Join(" ", t.Value.Where(ch => ch == '?' || ch > 0x7E).Select(ch => ((int)ch).ToString("X4"))) + ")" : "")).ToArray();

    private string BoxOtherCaller()
    {
        _screens.NoteOtherBoxCalls(ModToolsLink.Active);
        var (rva, n) = _screens.OtherBoxCall;
        return n == 0 ? "none yet (noting from now)" : $"+0x{rva:X}, {n} calls";
    }

    private Dictionary<string, object> VanillaProbe() => new()
    {
        ["menuUp"] = _menuVisible && !_drewMenuLastFrame && !CaptureOurs,
        ["menu"] = _haveMenu ? MenuKey() : "",
        ["menuCursors"] = _haveMenu ? MenuCursors() : "",
        ["screenUp"] = _screenOpen && !_drewScreenLastFrame,
        ["screen"] = $"{_screens.LastScreen} ({ScreenHook.Title(_screens.LastScreen)})",
        ["helpBoxState"] = _screens.HelpBoxState(),
        ["helpBoxOurs"] = ReplaceHelpBox && _screens.BoxHooked,
        ["over"] = _drewScreenLastFrame && _screenOpen ? "UI Suite's " + ScreenHook.Title(_screens.LastScreen)
            : _drewMenuLastFrame && _menuVisible ? "UI Suite's menu" : "",
        ["choices"] = ChoiceRead,
        ["boxNow"] = BoxNow,
        ["boxRead"] = BoxRead,
        ["shopTexts"] = Texts(_shopTexts),
        ["choiceTexts"] = Texts(_choices),
        // The Chaos Gate as UI Suite read it (its 512 x 448 units): texts, and the scene from its sprites.
        ["gateTexts"] = Texts(_gateTexts),
        ["gateScene"] = GateSceneProbe(),
        ["gateBox"] = string.Join(" / ", _gateBoxHeld),
        // Hungry Grunty's window function (Mistral's Talk / Shop / Identify too): its state and texts, what UI Suite did.
        ["npcState"] = _screens.ReadGrunty(out var gs, out var gc, out var gt, out var gy, out var gn)
            ? $"step {gs}, cursor {gc}, top {gt}, yes / no {gy}, count {gn}" : "not read",
        ["npcTexts"] = ScreenHook.GruntyWindow >= 0 ? Texts(_sharpTexts[ScreenHook.GruntyWindow]) : Array.Empty<string>(),
        ["npcWhy"] = _gruntyWhy,
        ["loginBox"] = _loginWhy.Length > 0 ? _loginWhy : _loginProbe,
        // The text window draw's last caller the box hook doesn't know (its tap is switched on by this probe).
        ["boxOtherCaller"] = BoxOtherCaller(),
        // Its own text window (its words, the Yes / No's question): drawn count and what reads there now.
        ["npcWords"] = $"drawn {_screens.GruntyTextDrawn}, found {_screens.GruntyTextFound}, read "
            + (_screens.ReadGruntyText(out var wt, _npcWordsProbe, out _) ? $"\"{wt}\" / {string.Join(" / ", _npcWordsProbe)}" : "nothing"),
        // Mistral's window (the Treasure Dungeon exchange's function: Talk / Shop / Identify, its lists, Yes / No): its
        // state (for a Mod Tools dump at "exchangeState"), its step (byte +0x227 in 0.1.825a) and texts.
        ["exchangeState"] = (long)_screens.SharpState(ScreenHook.ExchangeWindow),
        ["exchangeStep"] = _screens.SharpStateByte(ScreenHook.ExchangeWindow, 0x227),
        ["mistral"] = (_screens.ReadMistral(out var ms, out var mc) ? $"step {ms}, cursor {mc}" : "no state") + $"; {_mistralWhy}; place {(_mistralCmdMin is { } mp ? $"{mp.X:F0},{mp.Y:F0}" : "none")}, last ended {_mistralEnded}, now {_ctx.Game.Time:F1}, ran {_mistralRunAt:F1}, prompt {_promptAt:F1}; words drawn {_screens.MistralTextDrawn}, found {_screens.MistralTextFound}, read "
            + (_screens.ReadMistralText(out var mt, _npcWordsProbe, out _) ? $"\"{mt}\" / {string.Join(" / ", _npcWordsProbe)}" : "nothing"),
        // Character creation's windows (CLASS, point allocation, name): their rcx / rdx (for Mod Tools dumps at
        // "createState0".. / "createArg0"..).
        ["createState0"] = (long)_screens.SharpState(ScreenHook.CreateWindows[0]),
        ["createState1"] = (long)_screens.SharpState(ScreenHook.CreateWindows[1]),
        ["createState2"] = (long)_screens.SharpState(ScreenHook.CreateWindows[2]),
        ["createArg0"] = (long)_screens.SharpArg2(ScreenHook.CreateWindows[0]),
        ["createArg1"] = (long)_screens.SharpArg2(ScreenHook.CreateWindows[1]),
        ["createArg2"] = (long)_screens.SharpArg2(ScreenHook.CreateWindows[2]),
        ["createStatus"] = _screens.CreateStatus,
        ["keyState"] = $"step {_step}, walk {(_walk != null)}, queued key {_plusKey}, key {_key}, real {_real}, focused {_ctx.Game.IsFocused}, create key {_createKey} at {_createKeyAt:0.00} (now {_ctx.Game.Time:0.00}), mouse ready {WindowsPlus.MouseGate.Ready()} left {WindowsPlus.MouseGate.LeftDown()}",
        ["createArt"] = $"creating {_artCreating}, read ok {_artCreateReadOk}, on {_artOnCreate}, login {_ctx.Game.Time - _artLoginAt:F1} s ago, world {_ctx.Game.Time - _artWorldAt:F1}, chars {_ctx.Game.Time - _artCharsAt:F1}",
        ["createBasic"] = _createFlow is { } cf ? $"up {cf.Up}, state {cf.Window.Life.State}, last click: {cf.Window.LastClick}; done {_createDone}; running {cf.Window.Runner.Running?.Label ?? "nothing"}; press: {cf.Window.LastPress}; hover {cf.Window.HotSlot}" : "not made yet",
        // CLASS's and point allocation's texts (the name's carry the typed name: its count only).
        ["createTexts"] = ScreenHook.CreateWindows.Take(2).Where(w => w >= 0).SelectMany(w => Texts(_sharpTexts[w])).ToArray(),
        ["createTextCounts"] = string.Join(", ", ScreenHook.CreateWindows.Select(w => w >= 0 ? _sharpTexts[w].Count : -1)),
        ["createRead"] = _screens.ReadCreate(out var cs)
            ? $"{cs.Screen}: class {cs.Class}, type {cs.Type} color {cs.Color} height {cs.Height} width {cs.Width} row {cs.LookRow}, points {cs.Points} row {cs.PointsRow} added {string.Join(",", cs.Added)}"
            : "not read",
        ["exchangeTexts"] = ScreenHook.ExchangeWindow >= 0 ? Texts(_sharpTexts[ScreenHook.ExchangeWindow]) : Array.Empty<string>(),
        // Character select as UI Suite read it (game units, 512 x 448) and the picture they're placed across.
        ["charTexts"] = _charTexts.Select(t => $"{t.X:0.#},{t.Y:0.#} {t.Value}").ToArray(),
        ["charSlot"] = CharSlot(_charTexts),
        ["charPicture"] = CharPictureNow(),
        ["charPictureDrawn"] = _charPictureDrawn,
        ["bbsState"] = $"0x{(long)_screens.SharpState(ScreenHook.BoardWindows[0]):X} rdx 0x{(long)_screens.SharpArg2(ScreenHook.BoardWindows[0]):X}",
        ["rankingState"] = $"0x{(long)_screens.SharpState(ScreenHook.BoardWindows[1]):X} rdx 0x{(long)_screens.SharpArg2(ScreenHook.BoardWindows[1]):X}",
        ["rankingTexts"] = BoardTextsNow(1),
        ["bbsTexts"] = BoardTextsNow(0),
        ["charsBoxes"] = _charsBoxesWhy,
        ["charsView"] = _charsView?.Status ?? "not started",
        ["charsFreeze"] = _charsFreeze?.Status ?? "not started",
        ["charsUnder"] = _charsUnder?.Status ?? "not started",
        ["charsOpen"] = _charsOpen?.Status ?? "not started",
        ["worldMenu"] = $"captures {_screens.WorldCaptures}, cursor {_screens.WorldCursor}, live {WorldLive}, picture {_worldPicture}",
        ["textHook"] = _screens.TextStatus,
        ["hooked"] = _screens.Hooked,
    };

    /// <summary>For Mod Tools' session recorder (read each frame while it records): the game's capture counters (they
    /// count what the game drew into UI Suite's hooks, so the frame a window opened in the game is seen), UI Suite's
    /// own drawing times for the same windows, the cursors (for Virtual Hitboxes' plans) and the hooks' states.</summary>
    private Dictionary<string, object> SessionProbe()
    {
        var s = _screens;
        var now = _ctx.Game.Time;
        return new Dictionary<string, object>
        {
            ["time"] = now,
            ["shopCaptures"] = (int)s.ShopCaptures,
            ["talkCaptures"] = (int)s.TalkCaptures,
            ["gateCaptures"] = (int)s.GateCaptures,
            ["charCaptures"] = (int)s.CharCaptures,
            ["textCaptures"] = (long)s.CaptureCount,
            ["pageCaptures"] = (long)s.PageCaptures,
            ["shopDrawnAgo"] = Math.Round(now - _shopBoxAt, 3),
            ["choicesLive"] = ChoicesLive,
            ["choices"] = _choicesHeld.Select(c => c.Value.Trim()).ToArray(),
            ["choiceCursor"] = _cursorHeld,
            ["commands"] = _cmdSeen.ToArray(),
            ["commandPick"] = _cmdPick,
            ["helpBoxState"] = s.HelpBoxState(),
            ["menuUp"] = _menuVisible,
            ["menu"] = _haveMenu ? MenuKey() : "",
            ["menuCursors"] = _haveMenu ? MenuCursors() : "",
            ["screenUp"] = _screenOpen,
            ["screen"] = s.LastScreen,
            ["screenName"] = ScreenHook.Title(s.LastScreen),
            ["screenCursor"] = _haveScreen ? $"tab {_scr.Tab}, index {_scr.Index}, scroll {_scr.Scroll}, rows {_scr.Records.Count}" : "",
            // The help box / NPC dialog window as UI Suite read it this frame (title, lines), and the sharp text windows'
            // texts (index|name|x|y|scale|colour|flags|text, game menu units), for the recorder's dialog and window logs.
            ["box"] = BoxNow,
            ["boxTitle"] = BoxNow.Length > 0 ? _boxTitle : "",
            ["boxLines"] = BoxNow.Length > 0 ? _boxHeld.ToArray() : Array.Empty<string>(),
            ["sharp"] = SharpSample(),
            ["shopWhy"] = _shopWhy,
            ["choiceWhy"] = _choiceWhy,
            ["gruntyWhy"] = _gruntyWhy,
            ["canCapture"] = s.CanCapture,
            ["captureRaw"] = s.CaptureRaw,
            ["hooks"] = $"menu {HookStatus()}; screens {s.Status}; text {s.TextStatus}; box {s.BoxStatus}; choices {s.ChoiceStatus}; shop {s.ShopStatus}; gate {s.GateStatus}; town {s.TownStatus}; chars {s.CharStatus}; world {s.WorldStatus}; sharp {s.SharpStatus}",
        };
    }

    private string CharPictureNow()
    {
        var (a, b) = TitleBars.TitlePicture.Rect(_ctx.Game, ChaosGate.Ui.DisplaySize);
        return $"{a.X:0},{a.Y:0} to {b.X:0},{b.Y:0} on {ChaosGate.Ui.DisplaySize.X:0}x{ChaosGate.Ui.DisplaySize.Y:0}";
    }

    private string[] SharpSample()
    {
        var now = _ctx.Game.Time;
        var list = new List<string>();
        for (var w = 0; w < _sharpTexts.Length; w++)
        {
            if (now - _sharpAt[w] > 0.2)
                continue;
            foreach (var t in _sharpTexts[w])
                list.Add(FormattableString.Invariant($"{w}|{ScreenHook.SharpWindows[w].Name}|{t.X:0.##}|{t.Y:0.##}|{t.Scale:0.###}|{t.Colour:X8}|{t.Flags:X}|{t.Value}"));
        }
        return list.ToArray();
    }

    /// <summary>What the menu hook reads: page and popup, and which kind of state that is.</summary>
    private string MenuKey()
    {
        var m = _menu;
        var kind = m.TopLevel && !m.ListPage ? "top level"
            : m.ListPage && m.Popup == -1 ? "list page " + PageTitle(m.Page)
            : m.PopupList ? "list popup"
            : m.OtherPopup ? "confirm popup"
            : m.SpecialPage ? "special page" : "other";
        var popup = m.Popup == -1 ? "-1" : $"0x{m.Popup:X}";
        return $"{kind}, page 0x{m.Page:X2}, popup {popup}";
    }

    private string MenuCursors()
    {
        var m = _menu;
        var entry = m.Cursor >= 0 && m.Cursor < m.Entries.Count ? MenuHook.Label(m.Entries[m.Cursor], m.GateFlag) : "-";
        return $"cursor {m.Cursor} ({entry}), popup cursor {m.PopupCursor}";
    }

    private readonly List<ScreenHook.Text> _boardProbe = new();

    /// <summary>For the probe: BBS's (0) or RANKING's (1) captured texts, "x,y colour text" each.</summary>
    private string[] BoardTextsNow(int i)
    {
        var w = ScreenHook.BoardWindows[i];
        if (_screens == null || !_screens.ReadSharp(w, _boardProbe))
            return new[] { "none this frame" };
        return _boardProbe.Select(t => $"{t.X:0},{t.Y:0} {t.Colour:X8} {t.Value}").ToArray();
    }
}
