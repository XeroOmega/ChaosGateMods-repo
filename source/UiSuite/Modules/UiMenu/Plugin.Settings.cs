using System.Numerics;
using ChaosGate;

namespace UiMenu;

internal sealed partial class Plugin
{
    private static readonly string[] ColourStyleNames = { "Follow Menu Colours (vanilla when off)", "Always vanilla" };
    private static readonly string[] ClickModeNames = { "Click picks the entry", "Click only moves the cursor" };

    // Keys offered for the game's confirm, back and menu keys; "Learn" takes any other.
    private static readonly (int Vk, string Name)[] KeyChoices =
    {
        (0x0D, "Enter"), (0x20, "Space"), (0x1B, "Escape"), (0x08, "Backspace"), (0x4D, "M"), (0x5A, "Z"), (0x58, "X"),
        (0x43, "C"), (0x45, "E"), (0x46, "F"), (0x51, "Q"), (0x09, "Tab"),
    };

    private int _learning = -1;
    private double _learnStart;
    private readonly bool[] _learnWasDown = new bool[256];

    /// <summary>The menu hook's state, with the key that opens the menu as it is set now.</summary>
    private string HookStatus() => _hook.Hooked ? $"ready (open the menu with {KeyName(_config.MenuKey)})" : _hook.Status;

    internal static string KeyName(int vk)
    {
        foreach (var (v, n) in KeyChoices)
            if (v == vk)
                return n;
        if (vk is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A)
            return ((char)vk).ToString();
        if (vk is >= 0x70 and <= 0x87)
            return "F" + (vk - 0x6F);
        return vk switch
        {
            0x25 => "Left", 0x26 => "Up", 0x27 => "Right", 0x28 => "Down",
            0xBA => ";", 0xBB => "=", 0xBC => ",", 0xBD => "-", 0xBE => ".", 0xBF => "/", 0xC0 => "`", 0xDB => "[",
            0xDC => "\\", 0xDD => "]", 0xDE => "'",
            _ => $"key 0x{vk:X2}",
        };
    }

    /// <summary>The settings' defaults, for each row's Reset.</summary>
    private static readonly Config Defaults = new();

    public void DrawSettings()
    {
        var d = Defaults;
        // What was found in this game client, for players (no Mod Tools needed): include it in a bug report.
        XeroMods.Kit.Card("Game", "What Windows Basic found in your game. If something says it isn't hooked, that part stays the game's own; send this with a bug report, with the newest log in data\\logs.");
        XeroMods.Kit.Status(_hook.Hooked ? $"Connected to the game's menu (open it with {KeyName(_config.MenuKey)})." : "Menu: " + _hook.Status, _hook.Hooked ? Colors.Good : Colors.Warn);
        XeroMods.Kit.Status(_screens.Hooked ? "Connected to the game's screens." : "Screens: " + _screens.Status, _screens.Hooked ? Colors.Good : Colors.Warn);
        foreach (var (name, status) in new[] { ("Help line", _hook.DescriptionStatus), ("Status and Equipment", _screens.TextStatus),
                     ("Equipment hint box", _screens.HintStatus), ("Screen help box", _screens.HelpStatus), ("Help box", _screens.BoxStatus),
                     ("Shop choices", _screens.ChoiceStatus), ("Shops and talk box", _screens.ShopStatus), ("Chaos Gate", _screens.GateStatus), ("Town player card", _screens.TownStatus), ("Character select", _screens.CharStatus), ("World menu", _screens.WorldStatus), ("Sharp game text", _screens.SharpStatus), ("Hungry Grunty", _screens.GruntyStatus), ("Mistral", _screens.MistralStatus) })
            if (status.Length > 0)
                XeroMods.Kit.Note($"{name}: {status}");
        if (CustomHudClash is { Length: > 0 } clash)
            XeroMods.Kit.Status(clash, Colors.Warn);
        UiSuite.ModuleContext.WindowControlStatus(("menu", "Menu", "M menu"), ("screens", "Screens", "Screens"),
            ("shop", "Shop", "Shops and talk box"), ("choices", "Choices", "Command lists"), ("helpbox", "HelpBox", "Help box"),
            ("messagebar", "MessageBar", "Message bar"), ("gate", "Gate", "Chaos Gate"), ("gateout", "GateOut", "Gate Out OK / Cancel"),
            ("charselect", "CharSelect", "Character select"), ("town", "Town", "Town player card"));
        foreach (var (id, part, label, _) in SharpOffers)
            UiSuite.ModuleContext.WindowControlStatus((id, part, label.Replace("UI Suite: ", "")));
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Menu", "Move and size the menu and its button with the HUD Layout Editor (UiSuite / Main Menu, UiSuite / Main Menu Button).");
        Check("Replace the game's menu (M)", () => _config.ReplaceMenu, v => _config.ReplaceMenu = v, d.ReplaceMenu,
            "Draws UI Suite's menu in place of the game's top-level M menu. The game's sub-menus and pages still show as they are.");
        Check("Help on mouse-over", () => _config.HelpTooltips, v => _config.HelpTooltips = v, d.HelpTooltips,
            "Hold the mouse over an entry to see the game's help for it. The game's own help line under the menu is hidden while UI Suite draws the menu.");
        Check("Shortcut opens the Shortcut Picker", () => _config.ShortcutOpensPicker, v => _config.ShortcutOpensPicker = v, d.ShortcutOpensPicker,
            "Clicking Shortcut in the menu closes the menu and opens UI Suite's Shortcut Picker instead of the game's shortcut screen. Needs the Skill bar part on.");
        Check("Social, Card and Member Address too", () => _config.ReplaceSocial, v => _config.ReplaceSocial = v, d.ReplaceSocial,
            "UI Suite draws the Social, Card and Party pages, Member Address and the Card's Send, Edit and Requests screens. Off: the game's own.");
        Check("Show the menu button", () => _config.ShowMenuButton, v => _config.ShowMenuButton = v, d.ShowMenuButton,
            "A small button on screen that opens the menu (it presses the game's menu key). Move it with the HUD Layout Editor.");
        if (XeroMods.Kit.Action("Menu button place", "Reset button place"))
        {
            _config.ButtonMoved = false;
            Changed();
        }
        if (XeroMods.Kit.Action("Menu place", "Reset menu place"))
        {
            _config.X = _config.Y = -1;
            Changed();
        }
        Check("Replace the game's Gate Out OK / Cancel", () => _config.ReplaceConfirm, v => _config.ReplaceConfirm = v, d.ReplaceConfirm,
            "Hides the game's \"Return to Town.\" OK / Cancel and draws it as a box out of the bottom of this menu, in the menu's colours turned over, with a box around the option the cursor is on. The game's keys work as always.");
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Screens", "Move and size the screens with the HUD Layout Editor (UiSuite / Screens).");
        Check("Replace the game's list screens", () => _config.ReplaceScreens, v => _config.ReplaceScreens = v, d.ReplaceScreens,
            "Draws UI Suite's own Skills, Items, Key Items, Discard, Status and Equipment screens over the game's. The game's screen stays open underneath: its keys, tabs, prompts and actions all work as always.");
        Ui.BeginDisabled(!_config.ReplaceScreens);
        foreach (var (id, name) in new[] { (2, "Skills"), (3, "Items"), (4, "Key Items"), (5, "Discard"), (6, "Status"), (7, "Equipment") })
        {
            var on = (_config.ScreenMask & (1 << id)) != 0;
            if (XeroMods.Kit.Toggle(name + " screen", ref on, (d.ScreenMask & (1 << id)) != 0))
            {
                _config.ScreenMask = on ? _config.ScreenMask | (1 << id) : _config.ScreenMask & ~(1 << id);
                Changed();
            }
        }
        Check("Show the selected entry's help under the list", () => _config.SelectedHelp, v => _config.SelectedHelp = v, d.SelectedHelp,
            "For a controller: the help of the entry the game's cursor is on, under the list. Mouse-over help works either way.");
        Slider("Screen width", () => _config.ScreenWidth, v => _config.ScreenWidth = v, 360f, 1000f, "%.0f px", d.ScreenWidth);
        Slider("Screen height", () => _config.ScreenHeight, v => _config.ScreenHeight = v, 260f, 800f, "%.0f px", d.ScreenHeight);
        Check("Status and Equipment fit their content", () => _config.FitCaptured, v => _config.FitCaptured = v, d.FitCaptured,
            "Status and Equipment get a window the size of the game's texts on them, no bigger than the screen size above.");
        Ui.EndDisabled();
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Help box", "The big box at the bottom of the screen.");
        Check("Draw the game's choice lists", () => _config.ReplaceShopChoices, v => _config.ReplaceShopChoices = v, d.ReplaceShopChoices,
            "Draws the small lists in shops and storage (Talk / Buy / Sell, Deposit / Withdraw) and the game's OK / Cancel lists (\"Return to Town.\", warps) in the menu's colours, with the game's cursor on them. Click a choice, or use your keys as always.");
        Check("Draw the game's help box", () => _config.ReplaceHelpBox, v => _config.ReplaceHelpBox = v, d.ReplaceHelpBox,
            "Draws the box at the bottom of the screen (an item's or screen's description, \"How many will you buy?\", an NPC's words in shops and storage) in the menu's colours. The game still opens, pages and closes it, and its keys work as always.");
        Ui.BeginDisabled(!_config.ReplaceHelpBox);
        Check("Help box text inside the shop window", () => _config.ShopTextSlot, v => _config.ShopTextSlot = v, d.ShopTextSlot,
            "While the shop window shows its right column (a price and how many), the help box's text (\"How many will you buy?\", the question of an OK / Cancel) is printed there at once instead of in the box at the bottom.");
        Ui.EndDisabled();
        Check("Keep Talk / Buy / Sell on the shop window", () => _config.ShopCommandTabs, v => _config.ShopCommandTabs = v, d.ShopCommandTabs,
            "When you pick Buy, Sell (or Deposit, Withdraw), the list you picked from stays as the first column on the shop window's left, the picked one lit, with the items to its right.");
        Check("Show the game's messages as a popup", () => _config.ReplaceMessageBar, v => _config.ReplaceMessageBar = v, d.ReplaceMessageBar,
            "The bar the game puts across the middle of the screen (\"Can't use this skill in town.\", \"Return to Town.\") becomes a small popup in the menu's colours. The game still opens and closes it.");
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Chaos Gate", "The Chaos Gate's menu, word screen, server warp and Investigate. The game keeps drawing its own panels, cursor and gems in its own colours.");
        Check("Sharp Chaos Gate text", () => _config.ReplaceChaosGate, v => _config.ReplaceChaosGate = v, d.ReplaceChaosGate,
            "Draws the Chaos Gate's texts in the HD font, at the game's own places and in its own colours (a greyed entry stays grey). Its keys work as always.");
        Ui.BeginDisabled(!_config.ReplaceChaosGate);
        Check("Chaos Gate in UI Suite's windows", () => _config.GateWindows, v => _config.GateWindows = v, d.GateWindows,
            "The gate's menu, Warp History and word screen are drawn in UI Suite's windows and colours at the game's own places: its panels, the lit row, the STATUS jewels (lit in the colour of the game's gem at each spot, dim where it has none) the \"Warp to this server?\" box and the \"Chaos Gate\" name tab over the menu. Off: the game's own panels with sharp text over them.");
        XeroMods.Kit.Note(!_screens.GateHooked ? _screens.GateStatus
            : !_screens.GateBoxHooked || !_screens.GateWarpHooked ? "Chaos Gate: hooked; its \"Warp to this server?\" box was not found and stays the game's"
            : GateNow.Length > 0 ? "Chaos Gate: " + GateNow + (_screens.GateCardHooked ? "" : "; its \"Chaos Gate\" name tab stays the game's")
            : "Chaos Gate: hooked (open the gate to see what it drew)" + (_screens.GateCardHooked ? "" : "; its \"Chaos Gate\" name tab stays the game's"));
        Slider("Chaos Gate text size", () => _config.GateTextSize, v => _config.GateTextSize = v, 8f, 28f, "%.1f", d.GateTextSize);
        Slider("Chaos Gate text height", () => _config.GateTextNudge, v => _config.GateTextNudge = v, -10f, 10f, "%.1f", d.GateTextNudge);
        Ui.EndDisabled();
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Town player card", "Another player targeted in town: their card (name, HP, SP, Interact) and its menu (Receive Card / Party Invite / Inspect / Trade). The game keeps its cursor and every key.");
        Check("Town player card in UI Suite's windows", () => _config.TownMenu, v => _config.TownMenu = v, d.TownMenu,
            "Draws the card and its menu in UI Suite's colours at the game's own places, from what the game would draw (its panels, the lit row, the HP and SP gauges and its texts). Off: the game's own.");
        XeroMods.Kit.Note(!_screens.TownHooked ? _screens.TownStatus
            : TownNow.Length > 0 ? "Town player card: " + TownNow : "Town player card: hooked (target another player in town to see what it drew)");
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Party card (testing)", "The card at the bottom left with your party's names, HP and SP (yours alone out of a party).");
        Check("Party card in UI Suite's look", () => _config.PartyCard, v => _config.PartyCard = v, d.PartyCard,
            "The game's party card is left out and UI Suite draws one from the party the game keeps: each member's name and HP and SP gauges with their numbers, in the menu's colours, only while the game would show its card. Move or hide it in the HUD Layout Editor (\"Party card\"). Not yet: level, EXP and portraits; the game's buff icons go with its card (UI Suite's Status effects shows yours). Turn Custom HUD's party card off with it. Off: the game's own card.");
        XeroMods.Kit.Note(!_config.PartyCard ? "Party card: off (the game's own)" : !_party.Hooked ? "Party card: " + _party.Status
            : PartyNow.Length > 0 ? "Party card: " + PartyNow : "Party card: " + _party.Status);
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Sharp game text", "The game's other windows (discard count, trade, treasure windows, the target box over who you face) keep their own panels and colours; their texts are drawn sharp in the HD font in the same places. The screens before login are in their own group below.");
        Check("Sharp text in the game's windows", () => _config.ReplaceSharpText, v => _config.ReplaceSharpText = v, d.ReplaceSharpText,
            "Draws the texts of the windows below in the HD font, at the game's own places and in its own colours. The game keeps drawing their panels, cursor and icons, and its keys work as always.");
        Ui.BeginDisabled(!_config.ReplaceSharpText);
        Slider("Sharp text size", () => _config.SharpTextSize, v => _config.SharpTextSize = v, 8f, 28f, "%.1f", d.SharpTextSize);
        Slider("Sharp text height", () => _config.SharpTextNudge, v => _config.SharpTextNudge = v, -10f, 10f, "%.1f", d.SharpTextNudge);
        SharpRows(false);
        Ui.EndDisabled();
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Before login", "The screens before you enter the game with LOBBY: the login box, the World screen menu, the title art and its videos (on from the start: the art shows while UI Suite draws the login box or the World screen menu), character select, and the sharp text of the login, keyboard, character creation, BBS and RANKING screens (still being tested, so they start off). Title Bars has its own page.");
        SharpRows(true);
        Check("Draw character select", () => _config.ReplaceCharSelect, v => _config.ReplaceCharSelect = v, d.ReplaceCharSelect,
            "Draws the character's card (name, details, equipment with icons; the character stays in view), Start / Delete and the INFO and CHOICE windows in UI Suite's windows and the menu's colours, with the game's cursor. Click an entry, or use your keys as always. Placed over the game's picture as Title Bars sets it.");
        Check("Walk your character on character select (experimental)", () => _config.CharsWalk, v => _config.CharsWalk = v, d.CharsWalk,
            "On character select, with your character's card up (not Start / Delete, a question or an empty slot): W / S walk your character forward and back, A / D turn it, within a box round its place (the picture's edges and the stairs aren't measured yet). It's back at its place when you leave character select. Works with or without UI Suite drawing character select.");
        if (_config.CharsWalk && WalkStatus.Length > 0)
            Ui.TextDisabled("Character select walk: " + WalkStatus);
        Ui.BeginDisabled(!_config.ReplaceCharSelect);
        Slider("Character select text size", () => _config.CharTextSize, v => _config.CharTextSize = v, 10f, 32f, "%.1f", d.CharTextSize);
        Ui.EndDisabled();
        Check("Draw character creation's panels", () => _config.ReplaceCreate, v => _config.ReplaceCreate = v, d.ReplaceCreate,
            "Character creation's steps in UI Suite's windows over the game's own panels: Class (the lit class and its description, < > to change it, Choose), Character Edit 1 (Type, Color, Height T / A / S, Width B / N / S as buttons, Done), Character Edit 2 (each stat with - / +, points left, Done / Cancel) and Name (the name you type and its hint). Clicks walk the game's own cursor with its keys; the model and the background stay the game's. Windows+ shows the same modules in its own window.");
        if (_config.ReplaceCreate && GameCreate.Status.Length > 0 && GameCreate.Status != "found")
            Ui.TextDisabled("Character creation: " + GameCreate.Status);
        Check("Turn the model with A / D", () => _config.CreateTurn, v => _config.CreateTurn = v, d.CreateTurn,
            "On character creation's Character Edit steps (the look and point allocation): hold A or D to turn your character round and see it from every side. It faces front again when you leave creation. Works with or without the panels above.");
        if (_config.CreateTurn && GameCreate.TurnStatus.Length > 0)
            Ui.TextDisabled("Model turn: " + GameCreate.TurnStatus);
        Check("Draw the World screen menu", () => _config.ReplaceWorldMenu, v => _config.ReplaceWorldMenu = v, d.ReplaceWorldMenu,
            "After login: LOBBY / GUILD / BBS / RANKING / QUIT and the help bar under them in UI Suite's windows and the menu's colours, with the game's cursor. Click an entry, or use your keys as always. Its text follows the character select text size.");
        Check("Draw RANKING", () => _config.ReplaceRanking, v => _config.ReplaceRanking = v, d.ReplaceRanking,
            "The World screen's RANKING in UI Suite's window over its video: the nine categories with the game's cursor (click one to open it), then its Top 100 with each place, name and score. The game's own boxes are hidden meanwhile; keys work as always.");
        if (_config.ReplaceRanking && _rankingWhy.Length > 0)
            Ui.TextDisabled("RANKING: " + _rankingWhy);
        Check("Draw the login box", () => _config.ReplaceLogin, v => _config.ReplaceLogin = v, d.ReplaceLogin,
            "The login box in UI Suite's window and the menu's colours: Players Online, your username, the Password row as random runes, one for each * the game shows (only how many, never what you typed), the status line, and the row you're typing in lit. The game keeps the box: type, switch rows and log in as always. Its text follows the character select text size.");
        if (_config.ReplaceLogin && _loginWhy.Length > 0 && _loginWhy != "off")
            Ui.TextDisabled("Login box: " + _loginWhy);
        Check("Draw the title art", () => _config.TitleArt, v => _config.TitleArt = v, d.TitleArt,
            "While UI Suite draws the login box or the World screen menu: THE WORLD logo and the sword drawn by UI Suite from the upscaled art in pluginConfigs/UiSuite/TitleArt (logo.png, sword.png, key-of-the-twilight.png), over Title Bars' frame, with the game's fall, flash and glow. The game's own copies are hidden meanwhile and come back the moment UI Suite stops drawing them.");
        if (_config.TitleArt && _artWhy.Length > 0)
            Ui.TextDisabled("Title art: " + _artWhy);
        if (_config.TitleArt && _charsBoxesWhy.Length > 0)
            Ui.TextDisabled("Character select: " + _charsBoxesWhy);
        if (_config.TitleArt && _charsView is { Status.Length: > 0 } cv0)
            Ui.TextDisabled("Character select: " + cv0.Status);
        if (_config.TitleArt && _optionsWatch is { Status.Length: > 0 } ow)
            Ui.TextDisabled("Options: " + ow.Status);
        Ui.BeginDisabled(!_config.TitleArt);
        Check("Play the title screen videos", () => _config.TitleVideo, v => _config.TitleVideo = v, d.TitleVideo,
            "With the title art: TitleArt/world-video.bin plays behind the sword and the menu on the World screen (from the flash on), TitleArt/chars-video.bin behind character select (round the character's box, which stays open so your character shows), TitleArt/create-video.bin behind character creation (as the game's own background, under its buttons and the model), and TitleArt/ranking-video.bin behind RANKING and BBS (BBS plays TitleArt/bbs-video.bin instead when there is one). All are made with tools/TitleVideo, loop seamlessly and cover the game's picture at any resolution. They are read from disk a frame at a time, so they need little memory. Each video is its own download, too big for UI Suite's zip together: for one that's missing, " + VideoPacks + " (it shows within a few seconds, no restart).");
        if (_config.TitleArt && _config.TitleVideo && _artVideoWhy.Length > 0)
            Ui.TextDisabled("World video: " + (_artVideo is { Problem.Length: > 0 } wv ? "stopped: " + wv.Problem : _artVideoWhy));
        if (_config.TitleArt && _config.TitleVideo && _artCharsVideoWhy.Length > 0)
            Ui.TextDisabled("Character select video: " + (_artCharsVideo is { Problem.Length: > 0 } cv ? "stopped: " + cv.Problem : _artCharsVideoWhy));
        if (_config.TitleArt && _config.TitleVideo && _artCreateVideoWhy.Length > 0)
            Ui.TextDisabled("Character creation video: " + (_artCreateVideo is { Problem.Length: > 0 } kv ? "stopped: " + kv.Problem : _artCreateVideoWhy)
                + (CharsVideoUnder.Available ? "" : " (needs a ChaosGate with live texture updates; without it creation keeps its plain background)"));
        if (_config.TitleArt && _config.TitleVideo && _artRankingVideoWhy.Length > 0)
            Ui.TextDisabled("RANKING / BBS video: " + (_artRankingVideo is { Problem.Length: > 0 } rv ? "stopped: " + rv.Problem : _artRankingVideoWhy));
        if (_config.TitleArt && _config.TitleVideo && _artBbsVideo != null)
            Ui.TextDisabled("BBS video: its own (bbs-video.bin)" + (_artBbsVideo.Problem.Length > 0 ? ", stopped: " + _artBbsVideo.Problem : ""));
        if (_config.TitleArt && _config.TitleVideo && _artCharsVideo != null)
        {
            if (!CharsVideoUnder.Available)
                Ui.TextDisabled("Under the character: this ChaosGate can't change a texture's pixels while the game runs (TextureSwap.Update, in builds with Xero's changes), so the video plays round the character's box only");
            else
            {
                if (_charsFreeze is { Status.Length: > 0 } fz)
                    Ui.TextDisabled("Under the character: " + fz.Status);
                if (_charsUnder is { Status.Length: > 0 } cu)
                    Ui.TextDisabled("Under the character: " + cu.Status);
                if (_charsOpen is { Status.Length: > 0 } co)
                    Ui.TextDisabled("Character's view: " + co.Status);
                else if (!CharsViewOpen.Available)
                    Ui.TextDisabled("Character's view: this ChaosGate can't change one of the game's clip rects (HudLayout.SetClipOverrides, in builds with Xero's changes), so the character stays cut off at its box");
            }
        }
        Ui.EndDisabled();
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Shops and storage", "The game's shops, storage and the NPC's talk box. The game keeps them open underneath: its keys, cursor and every action work as always.");
        Check("Draw the game's shops and talk box", () => _config.ReplaceShops, v => _config.ReplaceShops = v, d.ReplaceShops,
            "Draws the shop's lists, storage and the NPC's words and choices in the menu's colours, in one UI Suite window in place of the game's own (its panels, cursor bar and icons are hidden): a header, the lists in columns sized to their texts, the item the game's cursor is on lit, each item's icon, and a click on an item picks it.");
        Ui.BeginDisabled(!_config.ReplaceShops);
        Check("Hungry Grunty as a shop", () => _config.ShopGrunty, v => _config.ShopGrunty = v, d.ShopGrunty,
            "Hungry Grunty's Talk / Feed, its feed list and the Yes / No are drawn as the shop's windows, each step growing out of the one before; the game's own panels are hidden. Off: the game's own window (with its texts sharp when Sharp game text is on).");
        Check("Mistral as a shop", () => _config.ShopMistral, v => _config.ShopMistral = v, d.ShopMistral,
            "Mistral (by the canal): its Talk / Shop / Identify, its talk and its exchange list (with the lit exchange's description) are drawn as the shop's windows, in Windows+' window while Windows+ draws the shops; a click walks its cursor and confirms, as its keys do. Its Identify and Yes / No stay the game's own for now. Off: the game's own window (with its texts sharp when Sharp game text is on).");
        Check("Cover the game's panels", () => _config.ShopCover, v => _config.ShopCover = v, d.ShopCover,
            "The shop window is fully opaque. Off: it uses the menu's opacity, so the game's world shows through.");
        Slider("Shop text size", () => _config.ShopTextSize, v => _config.ShopTextSize = v, 8f, 24f, "%.1f", d.ShopTextSize);
        Slider("Plate margin", () => _config.ShopMargin, v => _config.ShopMargin = v, 0f, 30f, "%.0f", d.ShopMargin);
        Ui.EndDisabled();
        XeroMods.Kit.EndCard();

        DrawVanillaBoxSettings();
        DrawPortraitSettings();

        XeroMods.Kit.Card("Look");
        var style = _config.ColourStyle;
        if (XeroMods.Kit.Choice("Colours", ref style, ColourStyleNames, d.ColourStyle))
        {
            _config.ColourStyle = style;
            Changed();
        }
        XeroMods.Kit.Note("Now: " + (_config.ColourStyle == 1 ? "vanilla" : _colours.Status));
        Slider("Size", () => _config.Scale * 100f, v => _config.Scale = v / 100f, 50f, 300f, "%.0f%%", d.Scale * 100f);
        Slider("Width", () => _config.Width, v => _config.Width = v, 160f, 600f, "%.0f px", d.Width);
        Slider("Opacity", () => _config.Opacity * 100f, v => _config.Opacity = v / 100f, 20f, 100f, "%.0f%%", d.Opacity * 100f);
        XeroMods.Kit.EndCard();
        Templates.DrawSettingsCard();

        XeroMods.Kit.Card("Clicks and keys", "A click moves the game's own cursor to the entry, then presses the game's confirm key once.");
        var mode = _config.ClickMode;
        if (XeroMods.Kit.Choice("Clicking an entry", ref mode, ClickModeNames, d.ClickMode))
        {
            _config.ClickMode = mode;
            Changed();
        }
        XeroMods.Kit.Note("Set these to the keys you use in the game:");
        KeyRow(0, "Confirm", () => _config.ConfirmKey, v => _config.ConfirmKey = v);
        KeyRow(1, "Back", () => _config.BackKey, v => _config.BackKey = v);
        KeyRow(2, "Open menu", () => _config.MenuKey, v => _config.MenuKey = v);
        KeyRow(3, "Talk", () => _config.TalkKey, v => _config.TalkKey = v);
        PollLearn();
        XeroMods.Kit.EndCard();
    }

    private void KeyRow(int which, string label, Func<int> get, Action<int> set)
    {
        if (!XeroMods.Kit.Row(label + " key"))
            return;
        Ui.PushId("key" + which);
        var names = KeyChoices.Select(k => k.Name).ToList();
        var cur = Array.FindIndex(KeyChoices, k => k.Vk == get());
        if (cur < 0)
        {
            names.Add(KeyName(get()));
            cur = names.Count - 1;
        }
        Ui.SetNextItemWidth(140 * XeroMods.Kit.K);
        if (Ui.Combo("##k", ref cur, names) && cur < KeyChoices.Length)
        {
            set(KeyChoices[cur].Vk);
            Changed();
        }
        Ui.SameLine();
        if (_learning == which)
        {
            Ui.AlignTextToFramePadding();
            Ui.TextColored(Colors.Accent, "press a key...");
            Ui.SameLine();
            if (Ui.SmallButton("Stop"))
                _learning = -1;
        }
        else if (Ui.SmallButton("Learn"))
        {
            _learning = which;
            _learnStart = _ctx.Game.Time;
            for (var k = 0; k < 256; k++)
                _learnWasDown[k] = GetAsyncKeyState(k) < 0;
        }
        Ui.PopId();
    }

    private void PollLearn()
    {
        if (_learning < 0)
            return;
        if (_ctx.Game.Time - _learnStart > 10)
        {
            _learning = -1;
            return;
        }
        for (var k = 0x08; k < 0xFF; k++)
        {
            if (k is 0x10 or 0x11 or 0x12 or >= 0x01 and <= 0x06)
                continue; // mouse buttons and the generic shift/ctrl/alt
            var down = GetAsyncKeyState(k) < 0;
            if (down && !_learnWasDown[k])
            {
                switch (_learning)
                {
                    case 0: _config.ConfirmKey = k; break;
                    case 1: _config.BackKey = k; break;
                    case 3: _config.TalkKey = k; break;
                    default: _config.MenuKey = k; break;
                }
                _learning = -1;
                Changed();
                return;
            }
            _learnWasDown[k] = down;
        }
    }

    /// <summary>The sharp text windows' own switches: the in-game ones, or the screens before login.</summary>
    private void SharpRows(bool title)
    {
        var d = Defaults;
        for (var w = 0; w < ScreenHook.SharpWindows.Length; w++)
        {
            var sw = ScreenHook.SharpWindows[w];
            if (sw.Title != title)
                continue;
            var bit = 1 << w;
            Check((title ? "Sharp text: " : "") + sw.Name + (!_screens.SharpFound(w) ? " (not found)" : _screens.SharpHooked(w) || (_config.SharpOffMask & bit) != 0 ? "" : " (not hooked yet)"), () => (_config.SharpOffMask & bit) == 0,
                v => _config.SharpOffMask = v ? _config.SharpOffMask & ~bit : _config.SharpOffMask | bit, (d.SharpOffMask & bit) == 0,
                "This window's texts drawn sharp, in the HD font at the game's places and colours. Off: the game draws them as before.");
        }
    }

    private void Check(string label, Func<bool> get, Action<bool> set, bool def, string? tip)
    {
        var v = get();
        if (XeroMods.Kit.Toggle(label, ref v, def, tip))
        {
            set(v);
            Changed();
        }
    }

    private void Slider(string label, Func<float> get, Action<float> set, float min, float max, string format, float def)
    {
        var v = get();
        if (XeroMods.Kit.Slider(label, ref v, min, max, format, def))
        {
            set(v);
            Changed();
        }
    }

    private void DrawPortraitSettings()
    {
        XeroMods.Kit.Card("Status face picture");
        Check("Show the face picture on Status", () => _config.ShowPortrait, v => _config.ShowPortrait = v, Defaults.ShowPortrait,
            "Your character's face, the same picture the game's own Status screen shows, left of your name.");
        if (_portraits.Status.Length > 0)
            XeroMods.Kit.Note(_portraits.Status);
        XeroMods.Kit.EndCard();
    }
}
