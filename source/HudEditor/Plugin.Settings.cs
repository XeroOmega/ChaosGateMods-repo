using System.Numerics;
using ChaosGate;

namespace HudEditor;

// The settings, in the wide window every one of Xero's mods uses (XeroMods.SettingsWindow). HudEditor has its own
// Lookalike.Kit, so the shared kit is always written in full here.
public sealed partial class Plugin
{
    private XeroMods.SettingsWindow? _window;

    private XeroMods.SettingsWindow Window => _window ??= new XeroMods.SettingsWindow("HUD Layout Editor", "v" + _ctx.Manifest.Version, "HudEditor",
        ("Editor", "Move and size the game's HUD and other plugins' windows on screen."),
        ("Game HUD", "The parts of the game's own HUD, and more of them to give a box."),
        ("Plugin windows", "Windows of other plugins that have been moved, sized or are on screen now."),
        ("Presets", "Whole layouts saved under a name, to switch between."),
        ("Hidden game parts", "Bring back parts of the game's HUD or menus that are hidden."),
        ("Game-look windows", "Copies of the game's menu, screens and chat, drawn the way the game draws them, that can be moved."),
        ("Hitboxes", VirtualHitboxes.Plugin.Pages[0].About),
        ("Hitboxes: game menu", VirtualHitboxes.Plugin.Pages[1].About),
        ("Hitboxes: editor", VirtualHitboxes.Plugin.Pages[2].About),
        ("Hitboxes: your boxes", VirtualHitboxes.Plugin.Pages[3].About)) { About = new[]
        {
            ("What it is", "Lets you rearrange your screen. Move, resize or hide every part of the game's HUD (chat, minimap, party, prompts) and the windows of other mods."),
            ("Editing", "Press Ctrl+F7 in game (or turn on Edit layout). Drag a box to move it, drag a corner or scroll over it to resize it, and right-click it to put it back. A lock keeps a box where it is."),
            ("Presets", "Save whole layouts under a name and switch between them, for example one for playing and one for streaming."),
            ("Hidden parts", "Shows anything the editor or another mod has hidden, so you can bring it back with one click."),
            ("Game-look windows", "Optional copies of the game's own menu, screens and chat, drawn just like the game draws them, but movable."),
            ("Virtual Hitboxes", "Clickable boxes over the game and your mods' windows: click menus, lists and HUD parts with the mouse, or give a box a key. Press Ctrl+F6 to move, resize, rebind or add boxes. This used to be a separate mod; your boxes carried over."),
        },
        ConfigDirectory = _ctx.ConfigDirectory };

    private const int FirstHitboxesPage = 6;

    private static readonly string[] LookColourKeys = { "vanilla", "menuskin" };

    /// <summary>ChaosGate's own settings window for the plugin: opens the wide one, with a short summary.</summary>
    public void DrawSettings() => Window.DrawLauncher(() =>
    {
        _settingsSeen = _ctx.Game.Time;
        XeroMods.Kit.Status(_editing ? "Editing the layout on screen" : _config.Hotkey ? "Not editing (Ctrl+F7 in game)" : "Not editing",
            _editing ? Colors.Good : Colors.Dim);
        if (HudStatus() is { } s)
            XeroMods.Kit.Status(s.Text, s.Color);
        if (_config.LookWindows || _config.LookChat)
            XeroMods.Kit.Status("Game-look " + (_config.LookWindows && _config.LookChat ? "menu, screens and chat" : _config.LookWindows ? "menu and screens" : "chat") + " on",
                Colors.Good);
        var (hb, hbColour) = HitboxesState();
        XeroMods.Kit.Status(hb, hbColour);
        _hitboxes?.DrawSummary();
    });

    private void DrawWindow() => Window.Draw(_ctx.Game.OverlayMenuOpen, DrawPage);

    private void DrawPage(int page)
    {
        // While the settings are open every piece is sent, so the lists below know what the game draws.
        _settingsSeen = _ctx.Game.Time;
        switch (page)
        {
            case 0: PageEditor(); break;
            case 1: PageGameHud(); break;
            case 2: PagePanels(); break;
            case 3: PagePresets(); break;
            case 4: PageHidden(); break;
            case 5: PageLook(); break;
            case >= FirstHitboxesPage and < FirstHitboxesPage + 4: PageHitboxes(page - FirstHitboxesPage); break;
        }
    }

    private void PageEditor()
    {
        XeroMods.Kit.Card("Edit on screen", "Drag a box to move it, drag a corner or scroll over it to resize, right-click a box to reset it. Hold Shift to stop snapping.");
        var editing = _editing;
        if (XeroMods.Kit.Toggle("Edit layout on screen", ref editing, null, _config.Hotkey ? "Ctrl+F7 switches it in game too." : null))
            SetEditing(editing);
        var hotkey = _config.Hotkey;
        if (XeroMods.Kit.Toggle("Ctrl+F7 switches edit mode", ref hotkey, true))
        {
            _config.Hotkey = hotkey;
            Changed();
        }
        var loose = _config.ShowLoose;
        if (XeroMods.Kit.Toggle("Also edit drawing outside plugin windows", ref loose, false,
                "Some plugins draw things outside their windows, such as name plates and markers. These span the screen and move as one box."))
        {
            _config.ShowLoose = loose;
            Changed();
        }
        var snap = _config.Snap;
        if (XeroMods.Kit.Toggle("Snap", ref snap, true, "Boxes snap to the edges of the screen and of each other while dragged. Hold Shift to stop snapping."))
        {
            _config.Snap = snap;
            Changed();
        }
        if (HudStatus() is { } s)
            XeroMods.Kit.Status(s.Text, s.Color);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Presets", "Save the layout as it is now under a name; load it again on the Presets page.");
        PresetSaveRow();
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Undo and reset");
        if (XeroMods.Kit.Action("Every piece and window", "Reset everything",
                "Puts every piece and window back where the game and its plugin draw it. Locked ones stay."))
        {
            PushUndo();
            foreach (var p in _config.Pieces.Where(p => !p.Locked))
                (p.OffsetX, p.OffsetY, p.Scale, p.Hidden) = (0, 0, 1, false);
            foreach (var p in _config.Panels.Where(p => !p.Locked))
                (p.OffsetX, p.OffsetY, p.Scale, p.Hidden, p.Place) = (0, 0, 1, false, null);
            Changed();
        }
        var lockedCount = _config.Pieces.Count(p => p.Locked) + _config.Panels.Count(p => p.Locked);
        Ui.BeginDisabled(lockedCount == 0);
        if (XeroMods.Kit.Action($"Locked pieces and windows: {lockedCount}", "Unlock all",
                "Unlocks every piece and window, also ones off the screen or under others that can't be clicked. Each row of the Game HUD and Windows pages has its own Lock too."))
        {
            PushUndo();
            foreach (var p in _config.Pieces)
                p.Locked = false;
            foreach (var p in _config.Panels)
                p.Locked = false;
            Changed();
        }
        Ui.EndDisabled();
        if (XeroMods.Kit.Row("The last change"))
        {
            Ui.BeginDisabled(_undo.Count == 0);
            if (Ui.Button("Undo"))
                Undo();
            Ui.EndDisabled();
        }
        XeroMods.Kit.EndCard();
    }

    private void PageGameHud()
    {
        XeroMods.Kit.Card("Game HUD", "Hover a name to see the piece on screen.");
        var drawn = HudLayout.DrawnGroups;
        for (var i = 0; i < _config.Pieces.Count; i++)
        {
            var p = _config.Pieces[i];
            if (!XeroMods.Kit.Row(p.Name))
                continue;
            if (Ui.IsItemHovered())
                _highlight = BoundsOf(p);
            Ui.PushId("piece" + i);
            var custom = p.Rect != null;
            var shown = i < _groupOf.Length && _groupOf[i] >= 0 && (drawn & (1u << _groupOf[i])) != 0;
            Ui.AlignTextToFramePadding();
            if (FallsBack(p))
                Ui.TextColored(Colors.Warn, "(shown: the plugin that replaces it is off)");
            else
                Ui.TextColored(Colors.Dim, shown ? "drawn now" : "not drawn now");
            if (Ui.IsItemHovered())
                _highlight = BoundsOf(p);
            PieceRow(p, custom);
            Ui.PopId();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Find more HUD pieces", "Pieces of the game's HUD that have no box yet, from what the game drew in the last second. Hover one to see it on screen and add it to give it a box.");
        var clips = HudLayout.RecentClips().Where(c => c.Group < 0 && c.Rect.Width > 0 && c.Rect.Height > 0
            && !(c.Rect.Width >= HudLayout.Width && c.Rect.Height >= HudLayout.Height)).Take(30).ToList();
        if (clips.Count == 0)
            XeroMods.Kit.Note("Nothing new drawn right now.");
        foreach (var c in clips)
        {
            var r = c.Rect;
            if (!XeroMods.Kit.Row($"{r.Left},{r.Top}  {r.Width}x{r.Height}"))
                continue;
            if (Ui.IsItemHovered())
                _highlight = r;
            Ui.PushId($"{r.Left},{r.Top},{r.Right},{r.Bottom}");
            if (_config.Pieces.Count >= HudLayout.MaxGroups)
            {
                Ui.AlignTextToFramePadding();
                Ui.TextDisabled("(no room for more boxes)");
            }
            else if (Ui.SmallButton("Add"))
            {
                PushUndo();
                _config.Pieces.Add(new PieceSetting
                {
                    Id = $"custom-{r.Left}-{r.Top}-{r.Right}-{r.Bottom}",
                    Name = $"Piece {_config.Pieces.Count(p => p.Rect != null) + 1}",
                    Rect = new[] { r.Left, r.Top, r.Right, r.Bottom },
                });
                Changed();
            }
            Ui.PopId();
        }
        XeroMods.Kit.EndCard();
    }

    private void PagePanels()
    {
        XeroMods.Kit.Card("Plugin windows");
        var drawn = HudLayout.DrawnPanels().Select(d => d.Key).ToHashSet();
        var any = false;
        foreach (var p in _config.Panels.ToList())
        {
            if (p.Key.StartsWith(_ctx.Manifest.InternalName + "/", StringComparison.Ordinal)
                || (!_config.ShowLoose && p.Key.EndsWith("/#overlay", StringComparison.Ordinal)) || Fixed(p.Key))
                continue;
            var shown = drawn.Contains(p.Key);
            if (!shown && p.OffsetX == 0 && p.OffsetY == 0 && p.Scale == 1 && !p.Hidden)
                continue;
            any = true;
            if (!XeroMods.Kit.Row(PanelLabel(p.Key)))
                continue;
            Ui.PushId(p.Key);
            Ui.AlignTextToFramePadding();
            Ui.TextColored(Colors.Dim, shown ? "on screen now" : "not shown now");
            PanelRow(p);
            Ui.PopId();
        }
        if (!any)
            XeroMods.Kit.Note("Windows of other plugins (Custom HUD, Area Map, Ping...) show here while they are on screen.");
        XeroMods.Kit.EndCard();
    }

    /// <summary>Name and save the layout as it is now (on the Editor and Presets pages).</summary>
    private void PresetSaveRow()
    {
        if (XeroMods.Kit.Row("Save the current layout"))
        {
            var exists = _config.Presets.Any(p => p.Name.Equals(_presetName.Trim(), StringComparison.OrdinalIgnoreCase));
            Ui.SetNextItemWidth(MathF.Max(140, Ui.ContentRegionAvail.X - 110 * XeroMods.Kit.K));
            Ui.InputTextWithHint("##presetname", "Preset name", ref _presetName, 64);
            Ui.SameLine();
            Ui.BeginDisabled(_presetName.Trim().Length == 0);
            if (Ui.Button(exists ? "Overwrite" : "Save"))
            {
                SavePreset(_presetName);
                _presetName = "";
            }
            Ui.EndDisabled();
        }
    }

    private void PagePresets()
    {
        XeroMods.Kit.Card("Presets", "Save the current layout under a name to switch back to it later.");
        PresetSaveRow();
        const string presetHelp = "Windows of plugins that are off keep their place and come back when the plugin is on. " +
                                  "Game HUD pieces the preset hides show again while the plugin that replaces them is off.";
        foreach (var preset in _config.Presets.ToList())
        {
            if (!XeroMods.Kit.Row(preset.Name, presetHelp))
                continue;
            Ui.PushId("preset:" + preset.Name);
            if (Ui.SmallButton("Load"))
                LoadPreset(preset);
            Ui.SameLine();
            if (Ui.SmallButton("Delete"))
            {
                PushUndo();
                _config.Presets.Remove(preset);
                Changed();
            }
            var missing = preset.Panels.Select(p => p.Key.Split('/')[0]).Distinct()
                .Where(n => _enabledKnown && !_enabled.Contains(n)).ToList();
            if (missing.Count > 0)
            {
                Ui.SameLine();
                Ui.TextColored(Colors.Dim, "(off now: " + string.Join(", ", missing) + ")");
                if (Ui.IsItemHovered())
                    XeroMods.Tips.Set(presetHelp);
            }
            Ui.PopId();
        }
        XeroMods.Kit.EndCard();
    }

    private void PageHidden()
    {
        XeroMods.Kit.Card("Show hidden game parts and menus", "Bring back any part of the game's own HUD or menus that is hidden, here or by a plugin that " +
                                                               "draws its own version (a chat box, skill bar or menu). The plugin keeps running; the game's own part shows too.");
        var hiddenPieces = _config.Pieces.Where(p => p.Hidden).ToList();
        foreach (var p in hiddenPieces)
        {
            Ui.PushId("unhide:" + p.Id);
            var show = false;
            if (XeroMods.Kit.Toggle($"{p.Name} (hidden here)", ref show))
            {
                PushUndo();
                p.Hidden = false;
                Changed();
            }
            Ui.PopId();
        }
        foreach (var (key, label) in _vanilla)
        {
            Ui.PushId("vanilla:" + key);
            var show = _config.ShowVanilla.Contains(key);
            if (XeroMods.Kit.Toggle($"{label} ({key.Split('/')[0]})", ref show, null, "Ticked: the game shows its own one again, next to the plugin's."))
            {
                if (show) _config.ShowVanilla.Add(key); else _config.ShowVanilla.Remove(key);
                Changed();
            }
            Ui.PopId();
        }
        // Asked for earlier, by a plugin that is off now: keep the choice, show it dimmed.
        foreach (var key in _config.ShowVanilla.Where(k => _vanilla.All(v => v.Key != k)).ToList())
        {
            if (!XeroMods.Kit.Row(key, "Shown, but its plugin is off now."))
                continue;
            Ui.PushId("vanilla-off:" + key);
            Ui.AlignTextToFramePadding();
            Ui.TextColored(Colors.Dim, "shown (its plugin is off now)");
            Ui.SameLine();
            if (Ui.SmallButton("Forget"))
            {
                _config.ShowVanilla.Remove(key);
                Changed();
            }
            Ui.PopId();
        }
        if (hiddenPieces.Count == 0 && _vanilla.Count == 0)
            XeroMods.Kit.Note("Nothing of the game's is hidden right now.");
        else if (XeroMods.Kit.Action("Everything hidden", "Show them all"))
        {
            PushUndo();
            foreach (var p in hiddenPieces)
                p.Hidden = false;
            foreach (var (key, _) in _vanilla)
                if (!_config.ShowVanilla.Contains(key))
                    _config.ShowVanilla.Add(key);
            Changed();
        }
        XeroMods.Kit.EndCard();
    }

    private void PageLook()
    {
        XeroMods.Kit.Card("Menu and screens");
        var look = _config.LookWindows;
        if (XeroMods.Kit.Toggle("Game-look menu and screens", ref look, false,
                "The game's menu (with its Social, Card and Party pages and its popups) and its Skills, Items, Key Items, Discard, Status and Equipment screens are hidden and drawn again here, the way the game draws them and in the same place, so you can move and size them in the editor. Virtual Hitboxes' boxes follow them. While UI Suite's main menu part runs, it draws the menu instead."))
        {
            _config.LookWindows = look;
            Changed();
        }
        if (_look != null)
            XeroMods.Kit.Note(_look.Status);
        var colours = _config.LookColours == "menuskin" ? 1 : 0;
        if (XeroMods.Kit.Choice("Colours", ref colours, new[] { "Vanilla colours", "Menu Colours (MenuSkin)" }, 0,
                "The copies take the colour Menu Colours shows the game's menus in. While it is off or not installed, they are the game's own blue."))
        {
            _config.LookColours = LookColourKeys[colours];
            Changed();
        }
        if (_look != null && _config.LookColours == "menuskin")
            XeroMods.Kit.Note("Colours: " + _look.ColourStatus);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Chat");
        var chat = _config.LookChat;
        if (XeroMods.Kit.Toggle("Game-look chat", ref chat, false,
                "The game's chat is hidden and drawn again here the way the game draws it (its tabs All, World, Area, Party and Tell, the log, the line you type), so you can move and size it in the editor. Click a tab to switch it; the mouse wheel scrolls the log. While UI Suite's chat box runs, it reads the chat instead."))
        {
            _config.LookChat = chat;
            Changed();
        }
        if (_config.LookChat)
            XeroMods.Kit.Note(_chatCopy?.Status ?? "UI Suite's chat box reads the game's chat; turn it off there to use this");
        var labels = _config.LabelChatTabs;
        if (XeroMods.Kit.Toggle("Name the game's chat tabs", ref labels, true,
                "The game's gradient chat window (chat_log_gradient_window in its settings) draws its tabs blank. This writes their names on them, in the game's order: All, Area, Party, World. Game clients from 0.1.825 name them themselves, so it is off there. Only while that window is on and neither the game-look chat nor UI Suite's chat box is drawn."))
        {
            _config.LabelChatTabs = labels;
            Changed();
        }
        if (_config.LabelChatTabs && _chatCopy is { ClientNamesTabs: true })
            XeroMods.Kit.Note("This game client names its chat tabs itself: nothing to add.");
        else if (_config.LabelChatTabs && !_config.LookChat && _chatCopy != null && !_chatCopy.GradientWindow)
            XeroMods.Kit.Note("The game's gradient chat window is off: its tabs have their names.");
        XeroMods.Kit.EndCard();
    }
}
