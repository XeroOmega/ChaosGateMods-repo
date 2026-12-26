using ChaosGate;

namespace VirtualHitboxes;

// The settings, in the wide window every one of Xero's mods uses (XeroMods.SettingsWindow).
sealed partial class Plugin
{
    /// <summary>Where the game's menu and lists are, for its boxes: sliders in HUD units, shown live while the editor is
    /// open (Ctrl+F6) with the game's menu up.</summary>
    private static readonly string[] SideNames = { "Left", "Centre", "Right" };
    private static readonly GameMenuPlace PlaceDefaults = new();

    private XeroMods.SettingsWindow? _window;

    /// <summary>Its settings pages (in its own window, or in the HUD Layout Editor's when run by it).</summary>
    internal static readonly (string Name, string About)[] Pages =
    {
        ("Boxes", "Which clickable boxes run, and how they light up under the mouse."),
        ("Game menu", "Boxes over the game's own menu and its list screens, and where they sit."),
        ("Editor", "Move, size and rebind boxes on screen."),
        ("Your boxes", "The boxes you added and the boxes you changed."),
    };

    private XeroMods.SettingsWindow Window => _window ??= new XeroMods.SettingsWindow("Virtual Hitboxes", "v" + _ctx.Manifest.Version, "VirtualHitboxes",
        Pages) { ConfigDirectory = _ctx.ConfigDirectory };

    /// <summary>ChaosGate's own settings window for the plugin: opens the wide one, with a short summary.</summary>
    public void DrawSettings() => Window.DrawLauncher(DrawSummary);

    /// <summary>A short summary: which boxes run, and the editor.</summary>
    internal void DrawSummary()
    {
        XeroMods.Kit.Status("Boxes that run: " + ProfileName(_config.Profile), _config.Profile == "none" ? Colors.Dim : Colors.Good);
        XeroMods.Kit.Status(_editorActive ? "Editing boxes on screen" : _config.Hotkey ? "Editor closed (Ctrl+F6 in game)" : "Editor closed",
            _editorActive ? Colors.Good : Colors.Dim);
    }

    /// <summary>One of <see cref="Pages"/>, drawn in the HUD Layout Editor's settings window.</summary>
    internal void DrawHostedPage(int page) => DrawPage(page);

    private void DrawWindow() => Window.Draw(_ctx.Game.OverlayMenuOpen, DrawPage);

    private void DrawPage(int page)
    {
        switch (page)
        {
            case 0: PageBoxes(); break;
            case 1: PageGameMenu(); break;
            case 2: PageEditor(); break;
            case 3: PageYourBoxes(); break;
        }
    }

    private void PageBoxes()
    {
        XeroMods.Kit.Card("Which boxes run", "Ctrl+Shift+F6 goes to the next set in game.");
        var pi = Math.Max(0, Array.IndexOf(Profiles, _config.Profile));
        if (XeroMods.Kit.Choice("Boxes that run", ref pi, Profiles.Select(ProfileName).ToArray(), 0,
                "Switched at once, no restart: Ctrl+Shift+F6 goes to the next one. Vanilla: the boxes over the game's own HUD, menu and screens (also when the HUD Layout Editor draws them). Mods: the boxes UI Suite and other plugins give their windows. Your own boxes run in all but None. The editor shows every box."))
            SetProfile(Profiles[pi], notify: false);
        var path = _config.ClickPath;
        if (XeroMods.Kit.Toggle("Run the clicks of UI Suite's menu, screens and pages", ref path, true,
                "On: every click on those windows goes through one place (here), so it can be rebound or moved in the editor. Off: UI Suite handles its clicks itself."))
        {
            _config.ClickPath = path;
            PublishClickPath();
            Changed();
        }
        var auto = _config.AutoDetect;
        if (XeroMods.Kit.Toggle("Boxes over the game's HUD (chat, party status, prompts, minimap)", ref auto, true))
        {
            _config.AutoDetect = auto;
            Changed();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Mouse-over light");
        var hover = _config.HoverHighlight;
        if (XeroMods.Kit.Toggle("Light up boxes with a key under the mouse", ref hover, true))
        {
            _config.HoverHighlight = hover;
            Changed();
        }
        var alpha = _config.HoverAlpha;
        if (XeroMods.Kit.Slider("Light strength", ref alpha, 0.05f, 0.9f, "%.2f", 0.30f))
        {
            _config.HoverAlpha = alpha;
            Changed();
        }
        XeroMods.Kit.EndCard();
    }

    private void PageGameMenu()
    {
        XeroMods.Kit.Card("The game's menu and screens");
        var game = _config.GameMenu;
        if (XeroMods.Kit.Toggle("Boxes over the game's own menu and screens", ref game, true,
                "The game's Personal menu, its sub-menus and the Skills, Items, Key Items and Discard screens get a box per entry and tab: a click moves the game's cursor there and confirms (a list entry: click to select, click again to use). While UI Suite's main menu part runs, UI Suite reads the menu and gives them boxes instead. Line them up in the editor (Shift+drag moves every box of a screen)."))
        {
            _config.GameMenu = game;
            SetGameMenu(game);
            Changed();
        }
        if (_gameMenu != null)
            XeroMods.Kit.Status(_gameMenu.Status, Colors.Dim);
        XeroMods.Kit.EndCard();

        if (_gameMenu == null)
            return;
        XeroMods.Kit.Card("Where the game draws its menu and lists (HUD units)", "Open the game's menu and the editor (Ctrl+F6) to see the boxes move.");
        var g = _config.GamePlace;
        var d = PlaceDefaults;
        void S(string label, float v, float lo, float hi, float def, Action<float> set)
        {
            if (!XeroMods.Kit.Slider(label, ref v, lo, hi, "%.0f", def))
                return;
            set(v);
            Changed();
        }
        S("Menu left", g.MenuX, 0, 4096, d.MenuX, v => g.MenuX = v);
        S("Menu first row", g.MenuY, 0, 3584, d.MenuY, v => g.MenuY = v);
        S("Menu row spacing", g.MenuRow, 40, 600, d.MenuRow, v => g.MenuRow = v);
        S("Menu box height", g.MenuH, 20, 600, d.MenuH, v => g.MenuH = v);
        S("Menu width", g.MenuW, 100, 3000, d.MenuW, v => g.MenuW = v);
        S("List left", g.ListX, 0, 4096, d.ListX, v => g.ListX = v);
        S("List first row", g.ListY, 0, 3584, d.ListY, v => g.ListY = v);
        S("List row spacing", g.ListRow, 40, 600, d.ListRow, v => g.ListRow = v);
        S("List box height", g.ListH, 20, 600, d.ListH, v => g.ListH = v);
        S("List width", g.ListW, 100, 4000, d.ListW, v => g.ListW = v);
        S("Tabs top", g.TabY, 0, 3584, d.TabY, v => g.TabY = v);
        void Side(string label, int v, int def, Action<int> set)
        {
            var i = Math.Clamp(v + 1, 0, 2);
            if (XeroMods.Kit.Choice(label, ref i, SideNames, def + 1, "With Fragment Ultrawide, the edge it keeps."))
            {
                set(i - 1);
                Changed();
            }
        }
        Side("Menu edge", g.MenuSide, d.MenuSide, v => g.MenuSide = v);
        Side("List edge", g.ListSide, d.ListSide, v => g.ListSide = v);
        if (XeroMods.Kit.Action("Every place above", "Defaults"))
        {
            _config.GamePlace = new GameMenuPlace { Version = 2 };
            Changed();
        }
        XeroMods.Kit.EndCard();
    }

    private void PageEditor()
    {
        XeroMods.Kit.Card("Edit on screen");
        var ed = _editorActive;
        if (XeroMods.Kit.Toggle("Edit boxes on screen", ref ed, null, _config.Hotkey ? "Ctrl+F6 opens and closes it in game too." : null))
            SetEditor(ed);
        var hotkey = _config.Hotkey;
        if (XeroMods.Kit.Toggle("Ctrl+F6 opens and closes the editor", ref hotkey, true))
        {
            _config.Hotkey = hotkey;
            Changed();
        }
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("With the HUD Layout Editor");
        var withHud = _config.ShowInHudEditor;
        if (XeroMods.Kit.Toggle("Outline boxes while the HUD Layout Editor edits", ref withHud, false))
        {
            _config.ShowInHudEditor = withHud;
            Changed();
        }
        XeroMods.Kit.EndCard();
    }

    private void PageYourBoxes()
    {
        XeroMods.Kit.Card("Your boxes");
        XeroMods.Kit.Status($"{_config.Custom.Count} boxes of yours, {_config.Overrides.Count} changed boxes.", Colors.Dim);
        if (XeroMods.Kit.Row("Reset all boxes", "Removes your boxes and your changes to other boxes. A backup is kept."))
        {
            if (!_confirmReset)
            {
                if (Ui.SmallButton("Reset all boxes..."))
                    _confirmReset = true;
            }
            else
            {
                Ui.AlignTextToFramePadding();
                Ui.TextColored(Colors.Warn, "Remove your boxes and changes? A backup is kept.");
                if (Ui.SmallButton("Yes, reset"))
                {
                    ResetLayout();
                    _confirmReset = false;
                }
                Ui.SameLine();
                if (Ui.SmallButton("No"))
                    _confirmReset = false;
            }
        }
        XeroMods.Kit.EndCard();
    }
}
