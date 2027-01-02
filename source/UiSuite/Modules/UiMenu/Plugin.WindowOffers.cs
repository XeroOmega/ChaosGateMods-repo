namespace UiMenu;

// Window Control (a separate mod; docs/WindowControl/PLAN.md): the game windows UI Menu can draw its own way in this
// client, what it does with each now, and the player's choice there. Each Replace... below is the setting the drawing
// code follows: the player's own setting while Window Control has no choice for that window, else whether UI Suite was
// picked for it (it then draws even with its own setting off; with the game's own picked it lets go at once, so the
// game draws its window the next frame). Without Window Control nothing changes.
internal sealed partial class Plugin
{
    private bool May(string window, string part, bool own) => _ctx.MayDraw(window, part, own);

    private bool ReplaceMenu => May("menu", "Menu", _config.ReplaceMenu);
    private bool ReplaceScreens => May("screens", "Screens", _config.ReplaceScreens);
    // Windows+ drawing the shops (Plugin.Plus) needs their captures, whatever this part's own settings say.
    private bool ReplaceShops => May("shop", "Shop", _config.ReplaceShops) || PlusShop;
    private bool ReplaceShopChoices => May("choices", "Choices", _config.ReplaceShopChoices) || PlusShop;
    private bool ReplaceHelpBox => May("helpbox", "HelpBox", _config.ReplaceHelpBox) || PlusHelp;
    private bool ReplaceMessageBar => May("messagebar", "MessageBar", _config.ReplaceMessageBar);
    // Windows+ drawing the Chaos Gate (Plugin.GatePlus) needs its captures, whatever this part's own settings say.
    private bool ReplaceChaosGate => May("gate", "Gate", _config.ReplaceChaosGate) || PlusGate;
    private bool ReplaceConfirm => May("gateout", "GateOut", _config.ReplaceConfirm);
    private bool ReplaceCharSelect => May("charselect", "CharSelect", _config.ReplaceCharSelect);
    private bool ReplaceWorldMenu => May("worldmenu", "WorldMenu", _config.ReplaceWorldMenu);
    private bool ReplaceRanking => May("ranking", "Ranking", _config.ReplaceRanking);
    private bool ReplaceLogin => May("loginbox", "LoginBox", _config.ReplaceLogin);
    private bool ReplaceTown => May("town", "Town", _config.TownMenu);
    // The title art and the videos behind it (the login, the World screen, character select).
    private bool ShowTitleArt => May("titleart", "TitleArt", _config.TitleArt);
    private bool PlayTitleVideo => May("titlevideo", "TitleVideo", _config.TitleVideo);

    /// <summary>A sharp-text window with its own settings <paramref name="own"/>, after Window Control's choice for the
    /// window id it belongs to (sharp windows without one follow their own settings).</summary>
    private bool SharpMay(int w, bool own)
    {
        var name = ScreenHook.SharpWindows[w].Name;
        foreach (var (id, part, _, names) in SharpOffers)
            if (Array.IndexOf(names, name) >= 0)
                return May(id, part, own);
        return own;
    }

    private double _windowsAt = -10;

    private static string State(string window, bool found, string why, bool may, bool own) =>
        !found ? "not found: " + why : UiSuite.ModuleContext.DrawState(window, may, own);

    /// <summary>A drawing state with Custom HUD 0.18's clash added (it draws these windows over UI Suite's).</summary>
    /// <summary>The state of a window Windows+ draws now (<paramref name="plus"/>): Windows Basic only reads it for
    /// Windows+ then and draws nothing of it, so it isn't "drawing" (Window Control would warn of two drawers).</summary>
    private static string ForPlus(bool plus, string state) =>
        plus && !state.StartsWith("not found", StringComparison.Ordinal) ? "off (Windows+ draws it; Windows Basic only reads it for Windows+)" : state;

    private string Clash(string state) => state.StartsWith("drawing", StringComparison.Ordinal) && CustomHudClash.Length > 0
        ? "waiting: Custom HUD's \"Draw the game menus\" draws it (turn that off in Custom HUD)" : state;

    /// <summary>Twice a second, from Draw.</summary>
    private void PublishWindows()
    {
        var now = _ctx.Game.Time;
        if (now - _windowsAt < 0.5)
            return;
        _windowsAt = now;
        var c = _config;
        var s = _screens;

        var menu = ReplaceMenu && !ShowGameMenu();
        _ctx.OffersWindow("menu", "Menu", "UI Suite: main menu", !_hook.Hooked ? "not found: " + _hook.Status
            : ReplaceMenu && ShowGameMenu() ? "off (the game's own asked for in the HUD Layout Editor)"
            : UiSuite.ModuleContext.DrawState("menu", menu, c.ReplaceMenu));
        var screens = ReplaceScreens && !_ctx.ShowGamePart("screens");
        _ctx.OffersWindow("screens", "Screens", "UI Suite: item, skill, Status and Equipment screens", !s.Hooked ? "not found: " + s.Status
            : ReplaceScreens && !screens ? "off (the game's own asked for in the HUD Layout Editor)"
            : UiSuite.ModuleContext.DrawState("screens", screens, c.ReplaceScreens));
        _ctx.OffersWindow("shop", "Shop", "UI Suite: shop window and talk box",
            ForPlus(PlusShop, Clash(State("shop", s.ShopHooked || s.TalkHooked, s.ShopStatus, ReplaceShops, c.ReplaceShops))));
        _ctx.OffersWindow("choices", "Choices", "UI Suite: command lists (Talk / Buy / Sell) and OK / Cancel",
            Clash(State("choices", s.ChoicesHooked, s.ChoiceStatus, ReplaceShopChoices, c.ReplaceShopChoices)));
        _ctx.OffersWindow("helpbox", "HelpBox", "UI Suite: help box and NPC words",
            Clash(State("helpbox", s.BoxHooked, s.BoxStatus, ReplaceHelpBox, c.ReplaceHelpBox)));
        _ctx.OffersWindow("messagebar", "MessageBar", "UI Suite: message bar",
            State("messagebar", s.BarHooked, s.BoxStatus, ReplaceMessageBar, c.ReplaceMessageBar));
        _ctx.OffersWindow("gate", "Gate", "UI Suite: Chaos Gate (sharp text)",
            ForPlus(PlusGate, State("gate", s.GateHooked, s.GateStatus, ReplaceChaosGate, c.ReplaceChaosGate)));
        _ctx.OffersWindow("gateout", "GateOut", "UI Suite: Gate Out and Log Out OK / Cancel",
            Clash(State("gateout", _hook.Hooked, _hook.Status, ReplaceConfirm && menu, c.ReplaceConfirm)));
        _ctx.OffersWindow("charselect", "CharSelect", "UI Suite: character select",
            State("charselect", s.CharHooked, s.CharStatus, ReplaceCharSelect, c.ReplaceCharSelect));
        _ctx.OffersWindow("createbasic", "CreateBasic", "UI Suite: character creation (Class, Character Edit 1 and 2, Name)",
            ForPlus(GameCreate.Wanted(now), State("createbasic", s.CreateFound, s.CreateStatus, ReplaceCreate, c.ReplaceCreate)));
        _ctx.OffersWindow("worldmenu", "WorldMenu", "UI Suite: World screen menu (LOBBY / GUILD / BBS / RANKING / QUIT)",
            State("worldmenu", s.WorldHooked, s.WorldStatus, ReplaceWorldMenu, c.ReplaceWorldMenu));
        _ctx.OffersWindow("ranking", "Ranking", "UI Suite: RANKING (the categories, a category's Top 100)",
            ForPlus(GameRanking.Wanted(now), State("ranking", s.SharpHooked(ScreenHook.RankingWindow), _rankingWhy, ReplaceRanking, c.ReplaceRanking)));
        _ctx.OffersWindow("loginbox", "LoginBox", "UI Suite: login box",
            !c.ReplaceLogin && !ReplaceLogin ? UiSuite.ModuleContext.DrawState("loginbox", false, false)
            : _loginWhy.Length > 0 && _loginWhy != "the login box isn't up" ? "not found: " + _loginWhy
            : UiSuite.ModuleContext.DrawState("loginbox", ReplaceLogin, c.ReplaceLogin));
        _ctx.OffersWindow("town", "Town", "UI Suite: town player card and its menu (Receive Card / Party Invite / Inspect / Trade)",
            State("town", s.TownHooked, s.TownStatus, ReplaceTown, c.TownMenu));

        var artFound = _artLogo != null || !_artWhy.StartsWith("art not found", StringComparison.Ordinal) && !_artWhy.StartsWith("the ", StringComparison.Ordinal);
        _ctx.OffersWindow("titleart", "TitleArt", "UI Suite: title art (sword, logo and words, sharp)",
            State("titleart", artFound, _artWhy, ShowTitleArt, c.TitleArt));
        var videoFound = _artVideo != null || _artCharsVideo != null || _artLogo == null;
        _ctx.OffersWindow("titlevideo", "TitleVideo", "UI Suite: title screen videos (World screen, character select)",
            !videoFound ? "not found: " + _artVideoWhy
            : PlayTitleVideo && !ShowTitleArt ? "off (it plays with the title art, which is off)"
            : UiSuite.ModuleContext.DrawState("titlevideo", PlayTitleVideo, c.TitleVideo));

        // Sharp game text: the game keeps its panels, UI Suite draws their texts. One offer per window id; a window id
        // with several of the game's windows (treasure: the list and a map) is drawing when any of them is.
        foreach (var (id, part, label, names) in SharpOffers)
        {
            bool found = false, may = false, own = false;
            for (var i = 0; i < ScreenHook.SharpWindows.Length; i++)
                if (Array.IndexOf(names, ScreenHook.SharpWindows[i].Name) >= 0 && s.SharpHooked(i))
                {
                    found = true;
                    may |= SharpWindowOn(i);
                    own |= SharpOwn(i);
                }
            var state = State(id, found, s.SharpStatus, may, own);
            _ctx.OffersWindow(id, part, label, CustomHudTakes.Contains(id) ? Clash(state) : state);
        }
    }

    /// <summary>The sharp-text windows Custom HUD's "Draw the game menus" also takes (as its author lists them).</summary>
    private static readonly HashSet<string> CustomHudTakes = new() { "trade", "treasure", "grunty", "exchange" };

    private static readonly (string Id, string Part, string Label, string[] Names)[] SharpOffers =
    {
        ("trade", "SharpTrade", "UI Suite: Trade (sharp text)", new[] { "Trade" }),
        ("treasure", "SharpTreasure", "UI Suite: treasure maps (sharp text)", new[] { "Treasure maps list", "Treasure map" }),
        ("grunty", "SharpGrunty", "UI Suite: Hungry Grunty (sharp text)", new[] { "Hungry Grunty" }),
        ("exchange", "SharpExchange", "UI Suite: Treasure Dungeon exchange (sharp text)", new[] { "Treasure Dungeon exchange" }),
        ("login", "SharpLogin", "UI Suite: Login (sharp text)", new[] { "Login" }),
        ("keyboard", "SharpKeyboard", "UI Suite: on-screen keyboard (sharp text)", new[] { "On-screen keyboard" }),
        ("charcreate", "SharpCharCreate", "UI Suite: character creation (sharp text)", new[] { "Character creation", "Point allocation", "Class selection" }),
        ("bbs", "SharpBbs", "UI Suite: BBS (sharp text)", new[] { "BBS" }),
        ("ranking", "SharpRanking", "UI Suite: RANKING (sharp text)", new[] { "RANKING" }),
    };
}
