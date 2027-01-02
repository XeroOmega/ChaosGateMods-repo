namespace UiMenu;

// Saved to data\pluginConfigs\UiSuite\ui-menu.json (first copied from the separate UI Menu plugin's config.json).
public sealed class Config
{
    public int Version { get; set; } = 5;

    /// <summary>Draw our menu in place of the game's top-level M menu (the game's own is hidden while ours shows).</summary>
    public bool ReplaceMenu { get; set; } = true;
    /// <summary>A small button on screen that opens the menu.</summary>
    public bool ShowMenuButton { get; set; } = true;
    /// <summary>The game's help for an entry shows on mouse-over; the game's help line is hidden while ours shows.</summary>
    public bool HelpTooltips { get; set; } = true;

    /// <summary>Draw UI Menu's own Skills, Items, Key Items and Discard screens in place of the game's (bit per screen
    /// id: 2 Skills, 3 Items, 4 Key Items, 5 Discard).</summary>
    public bool ReplaceScreens { get; set; } = true;
    /// <summary>The game's shops, storage and NPC talk box: their texts drawn by UI Suite on plates in the menu's colours
    /// over the game's panels (the game keeps every key and action).</summary>
    public bool ReplaceShops { get; set; } = true;
    /// <summary>The game's big box at the bottom (descriptions, "How many will you buy?", an NPC's words): UI Suite draws
    /// it in the menu's colours; the game still opens, pages and closes it.</summary>
    public bool ReplaceHelpBox { get; set; } = true;
    public bool ReplaceMessageBar { get; set; } = true;
    /// <summary>The Chaos Gate's texts drawn sharp by UI Suite over the game's own panels, in the game's colours.</summary>
    public bool ReplaceChaosGate { get; set; } = true;
    /// <summary>The Chaos Gate's text size in the game's units (at the game's scale 1), and how far down it sits.</summary>
    public float GateTextSize { get; set; } = 16f;
    public float GateTextNudge { get; set; } = 0f;
    /// <summary>The Chaos Gate's screens in UI Suite's own windows (its panels, lit row, STATUS gems and description box
    /// drawn by UI Suite from what the game would draw); off: only its texts are drawn sharp over the game's panels.</summary>
    public bool GateWindows { get; set; } = true;
    /// <summary>The town player card (another player targeted in town) and its menu (Receive Card / Party Invite /
    /// Inspect / Trade) drawn by UI Suite from what the game would draw (testing).</summary>
    public bool TownMenu { get; set; } = true;
    /// <summary>UI Suite's party card in place of the game's (name, HP, SP of each member; testing, off by default).</summary>
    public bool PartyCard { get; set; }
    /// <summary>Character select drawn in UI Suite's windows (testing, before login: off for new players).</summary>
    public bool ReplaceCharSelect { get; set; }
    /// <summary>Character creation's steps (Class, Character Edit 1 and 2, Name) as UI Suite's modules over the game's own
    /// panel for each step (testing, before login: off for new players).</summary>
    public bool ReplaceCreate { get; set; }
    /// <summary>On character creation's Character Edit steps (look and point allocation): A / D turn the character model
    /// round (ModelTurn; it faces front again when creation is left).</summary>
    public bool CreateTurn { get; set; } = true;
    /// <summary>On character select's card: W / S walk your character, A / D turn it, inside limits (CharsModel; it's
    /// back at its place when character select is left).</summary>
    public bool CharsWalk { get; set; } = false;
    /// <summary>The World screen's menu after login (LOBBY / GUILD / BBS / RANKING / QUIT) drawn by UI Suite (on by
    /// default since 2.5.0: the title art shows while it does).</summary>
    public bool ReplaceWorldMenu { get; set; } = true;
    /// <summary>RANKING (the World screen's) in UI Suite's window: the categories, then a category's Top 100.</summary>
    public bool ReplaceRanking { get; set; } = true;
    /// <summary>The login box drawn by UI Suite from its own fields (on by default since 2.5.0: the title art shows while
    /// it does).</summary>
    public bool ReplaceLogin { get; set; } = true;
    /// <summary>THE WORLD logo and the World screen's sword drawn by UI Suite from the upscaled art in
    /// pluginConfigs/UiSuite/TitleArt while it draws the login box or the World menu (the game's copies hidden).</summary>
    public bool TitleArt { get; set; } = true;
    /// <summary>With the title art: the World screen's background video (TitleArt/world-video.bin) played behind it.</summary>
    public bool TitleVideo { get; set; } = true;
    /// <summary>Sharp game text: the game's other windows keep their panels; their texts are drawn sharp by UI Suite.</summary>
    public bool ReplaceSharpText { get; set; } = true;
    /// <summary>Sharp game text windows switched off (bit per window of ScreenHook.SharpWindows). The screens before
    /// login are testing: off for new players.</summary>
    public int SharpOffMask { get; set; } = ScreenHook.TitleSharpMask;
    public float SharpTextSize { get; set; } = 16f;
    public float SharpTextNudge { get; set; } = 0f;
    /// <summary>Character select's text size in the game's units.</summary>
    public float CharTextSize { get; set; } = 20f;
    /// <summary>The shop's command list (Talk / Buy / Sell, Deposit / Withdraw, OK / Cancel): UI Suite draws it; the game
    /// keeps its cursor and keys.</summary>
    public bool ReplaceShopChoices { get; set; } = true;
    /// <summary>The help box's text goes into the shop window's right column while it's up (Plugin.TextSlot).</summary>
    public bool ShopTextSlot { get; set; } = true;
    /// <summary>The command picked (Talk / Buy / Sell) stays as the shop window's first column (Plugin.ShopCommands).</summary>
    public bool ShopCommandTabs { get; set; } = true;
    /// <summary>Hungry Grunty's Talk / Feed, feed list and Yes / No drawn as the shop's windows (Plugin.Grunty).</summary>
    public bool ShopGrunty { get; set; } = true;
    /// <summary>Mistral's Talk / Shop / Identify, its talk and exchange list as the shop's windows: Windows+' window, or
    /// Windows Basic's with Windows+ off (Plugin.Mistral). The key keeps its old name.</summary>
    public bool ShopMistral { get; set; } = true;
    /// <summary>The plates are fully opaque, so the game's own panels underneath don't show through.</summary>
    public bool ShopCover { get; set; } = true;
    /// <summary>The shops' text size, in the game's units (its texts are about 13 high).</summary>
    public float ShopTextSize { get; set; } = 13f;
    /// <summary>How far the plates reach past the texts, in the game's units.</summary>
    public float ShopMargin { get; set; } = 8f;
    public int ScreenMask { get; set; } = 0xFC;
    /// <summary>Also show the selected entry's help under the list (for a controller, where nothing is under the mouse).</summary>
    public bool SelectedHelp { get; set; }
    public float ScreenWidth { get; set; } = 460f;
    public float ScreenHeight { get; set; } = 420f;
    /// <summary>The face picture for each character, by the name the game shows on Status (texture name, e.g. xfl1a_rd).</summary>
    public bool ShowPortrait { get; set; } = true;
    public bool ShortcutOpensPicker { get; set; } = true;
    /// <summary>UI Menu draws the Social, Card and Party lists too.</summary>
    public bool ReplaceSocial { get; set; } = true;

    /// <summary>0 follow Menu Colours (vanilla teal when it is off), 1 always vanilla.</summary>
    public int ColourStyle { get; set; }

    /// <summary>Where the menu's top-left corner is, as a fraction of the screen; negative for the default place.</summary>
    public float X { get; set; } = -1;
    public float Y { get; set; } = -1;
    public float Scale { get; set; } = 1f;
    public float Opacity { get; set; } = 0.92f;
    public float Width { get; set; } = 250f;

    public bool ButtonMoved { get; set; }
    public float ButtonX { get; set; }
    public float ButtonY { get; set; }

    /// <summary>0 a click picks the entry (moves the cursor, then presses the confirm key); 1 a click only moves the
    /// game's cursor and you press confirm yourself.</summary>
    public int ClickMode { get; set; }
    /// <summary>The game's keys, as Windows virtual-key codes: confirm, back, and the key that opens the menu.</summary>
    public int ConfirmKey { get; set; } = 0x0D;
    public int BackKey { get; set; } = 0x1B;
    public int MenuKey { get; set; } = 0x4D;
    /// <summary>The key that talks to someone (the game's Z), shown on the shop's talk prompt.</summary>
    public int TalkKey { get; set; } = 0x5A;

    /// <summary>With the game's own menu and screens showing (Replace off), Virtual Hitboxes gets a box per entry so
    /// they can be clicked too. Where the game draws them, in its own HUD units (4096 x 3584; with Fragment Ultrawide the
    /// HUD is squeezed and put to an edge, see Shared/HudSpace.cs): the first entry's top-left, the row height, the
    /// width and the edge each keeps. Fine-tune in Virtual Hitboxes' editor (Shift+drag moves all).</summary>
    public bool VanillaBoxes { get; set; } = true;
    // Measured on the game's Personal menu (2.3.1); 2.3.0's guesses put the boxes off to the right.
    // (Virtual Hitboxes 1.2's GameMenu.cs has the measurements.)
    public float VanillaMenuX { get; set; } = 774f;
    public float VanillaMenuY { get; set; } = 891f;
    public float VanillaMenuRow { get; set; } = 160f;
    public float VanillaMenuW { get; set; } = 853f;
    /// <summary>With Fragment Ultrawide: -1 keeps the left edge, 0 the centre, 1 the right edge.</summary>
    public int VanillaMenuSide { get; set; }
    public int VanillaListSide { get; set; }
    public float VanillaListX { get; set; } = 776f;
    public float VanillaListY { get; set; } = 898f;
    public float VanillaListRow { get; set; } = 160.5f;
    public float VanillaListW { get; set; } = 1384f;
    public float VanillaTabY { get; set; } = 625f;

    /// <summary>The game's OK / Cancel confirm (Gate Out, Log Out) is hidden and drawn as a box out of the bottom of
    /// UI Menu's menu, in the menu's colours turned over.</summary>
    public bool ReplaceConfirm { get; set; } = true;
    /// <summary>Status and Equipment: the window fits the game's texts instead of the screens' full width.</summary>
    public bool FitCaptured { get; set; } = true;

    // Where the menu was found in this client (reused while the exe is the same).
    public int[]? Sites { get; set; }
    public string SitesKey { get; set; } = "";
    /// <summary>Windows Basic's own window templates (its template editor's presets); "Default" is built in.</summary>
    public List<WindowsPlus.TemplatePreset> Templates { get; set; } = new();
    /// <summary>The preset every Windows Basic window follows ("Default": the built-in look).</summary>
    public string ActiveTemplate { get; set; } = "Default";
}
