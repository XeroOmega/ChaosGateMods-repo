using System.Numerics;
using ChaosGate;
using UiMenu;

namespace WindowsPlus;

/// <summary>
/// Windows+: UI Suite's framework for its own versions of the game's interactive windows (shops, NPC talk, Hungry
/// Grunty, the Chaos Gate, the town player menu, the Personal menu's screens), one shell hosting modules
/// (docs/ModularWindow/DESIGN.md). No game window is moved onto it yet (shops come first); until then it draws only Mod
/// Tools' sample window, through a dormant tap that is inert without an unlocked Mod Tools.
/// </summary>
internal sealed partial class Plugin : IModule
{
    private ModuleContext _ctx = null!;
    private Config _config = new();
    private MenuColors _colours = null!;
    private ModToolsLink? _diag;
    private double _lastTime;
    private double _saveAt = -1;
    private readonly List<ModularWindow> _windows = new();
    private readonly ShopFlow _shop = new();
    private string _shopDone = "nothing yet";
    private double _offersAt = -10;

    /// <summary>Window Control's choice for the shop window, else the setting here.</summary>
    /// <summary>Windows Basic (the suite's part "menu") is switched off: nothing reads the game for Windows+.</summary>
    private static bool BasicOff => !UiSuite.ModuleContext.PartOn("menu");
    private double _basicOffSince = -1;
    private bool _basicOffNoted;

    /// <summary>Once a frame: a notice in game the first time Windows+ is on to draw shops or the gate while Windows
    /// Basic is off (again after Windows Basic has been on in between).</summary>
    private void NoteBasicOff(double now)
    {
        if (!BasicOff || !(_config.Shops || _config.Gate || _config.Login || _config.World || _config.Ranking || _config.Chars || _config.Create))
        {
            _basicOffSince = -1;
            if (!BasicOff)
                _basicOffNoted = false;
            return;
        }
        if (_basicOffSince < 0)
            _basicOffSince = now;
        // A moment's grace: the suite may be starting Windows Basic just now.
        if (_basicOffNoted || now - _basicOffSince < 3)
            return;
        _basicOffNoted = true;
        _ctx.Notify("Windows+ can't show its windows", "Windows Basic is off, and it is what reads the game's shops and "
            + "Chaos Gate for Windows+. Turn it on in UI Suite's settings (Overview, or the button on the Windows+ page).",
            ChaosGate.NotifyKind.Warning);
    }

    private bool ShopsOn => _ctx.MayDraw("shop", "ShopPlus", _config.Shops);
    private bool GateOn => _ctx.MayDraw("gate", "GatePlus", _config.Gate);
    private readonly GateFlow _gate = new();
    private string _gateDone = "nothing yet";
    private bool LoginOn => _ctx.MayDraw("loginplus", "LoginPlus", _config.Login);
    private readonly LoginFlow _login = new();
    private string _loginDone = "nothing yet";
    private bool WorldOn => _ctx.MayDraw("worldplus", "WorldPlus", _config.World);
    private readonly WorldFlow _world = new();
    private bool RankingOn => _ctx.MayDraw("rankingplus", "RankingPlus", _config.Ranking);
    private readonly RankingFlow _ranking = new();
    private string _worldDone = "nothing yet";
    private bool CharsOn => _ctx.MayDraw("charsplus", "CharsPlus", _config.Chars);
    private readonly CharFlow _chars = new();
    private string _charsDone = "nothing yet";
    private bool CreateOn => _ctx.MayDraw("createplus", "CreatePlus", _config.Create);
    private readonly CreateFlow _create = new(placed: false);
    private string _createDone = "nothing yet";

    public void Initialize(ModuleContext context)
    {
        _ctx = context;
        _config = context.LoadConfig<Config>();
        _config.MaxHeight = float.IsFinite(_config.MaxHeight) ? Math.Clamp(_config.MaxHeight, 0.3f, 0.95f) : 0.8f;
        _colours = new MenuColors(context.ConfigDirectory);
        LoadTemplates();
        _windows.Add(_shop.Window);
        _windows.Add(_gate.Window);
        _windows.Add(_login.Window);
        _windows.Add(_world.Window);
        _windows.Add(_chars.Window);
        _windows.Add(_create.Window);
        _lastTime = context.Game.Time;
        context.WindowMessage += OnWindowMessage;
        _diag = new ModToolsLink("UiSuite", "UI Suite");
        _diag.Probe("Windows+", "Windows+", () => new[]
        {
            "windows: " + (_windows.Count == 0 ? "none" : string.Join(", ", _windows.Select(w => $"{w.Id} {w.Life.State}"))),
            "sample: " + SampleStatus,
            $"shop: {(ShopsOn ? "on" : "off")}, step {_shop.Step}, Windows Basic: {(UiMenu.GameShop.Status.Length > 0 ? UiMenu.GameShop.Status : "not running")}",
            "shop last click: " + _shop.Window.LastClick,
            $"shop hover: {(_shop.Window.HotSlot.Length > 0 ? _shop.Window.HotSlot : "none")}, running: {_shop.Window.Runner.Running?.Label ?? "nothing"}, last done: {_shopDone}",
            $"shop view: step {UiMenu.GameShop.View.Step}, fresh {UiMenu.GameShop.Fresh(_ctx.Game.Time)}, commands [{string.Join(", ", UiMenu.GameShop.View.Commands)}] lit {UiMenu.GameShop.View.CommandLit}, rows {UiMenu.GameShop.View.Rows.Count} lit {UiMenu.GameShop.View.RowLit}, choices {UiMenu.GameShop.View.Choices.Count}, text {UiMenu.GameShop.View.TextLines.Count} lines",
            $"gate: {(GateOn ? "on" : "off")}, step {_gate.Step}, Windows Basic: {(UiMenu.GameGate.Status.Length > 0 ? UiMenu.GameGate.Status : "not running")}",
            $"gate last click: {_gate.Window.LastClick}, running: {_gate.Window.Runner.Running?.Label ?? "nothing"}, last done: {_gateDone}",
            $"gate press: {_gate.Window.LastPress}; hover {(_gate.Window.HotSlot.Length > 0 ? _gate.Window.HotSlot : "none")}, window hovered {(_gate.Window.Hovered ? "yes" : "no")}",
            $"shop press: {_shop.Window.LastPress}",
            GateViewLine(),
            $"login: {(LoginOn ? "on" : "off")}, up {_login.Up}, Windows Basic: {(UiMenu.GameLogin.Status.Length > 0 ? UiMenu.GameLogin.Status : "not running")}, "
                + $"focus {UiMenu.GameLogin.View.Focus}, last click: {_login.Window.LastClick}, last done: {_loginDone}",
            $"world: {(WorldOn ? "on" : "off")}, up {_world.Up}, Windows Basic: {(UiMenu.GameWorld.Status.Length > 0 ? UiMenu.GameWorld.Status : "not running")}, "
                + $"cursor {UiMenu.GameWorld.View.Cursor}, last click: {_world.Window.LastClick}, last done: {_worldDone}",
            $"chars: {(CharsOn ? "on" : "off")}, up {_chars.Up}, Windows Basic: {(UiMenu.GameChars.Status.Length > 0 ? UiMenu.GameChars.Status : "not running")}, "
                + $"commands [{string.Join(", ", UiMenu.GameChars.View.Commands)}] lit {UiMenu.GameChars.View.CommandCursor}, question {UiMenu.GameChars.View.Question.Length > 0}, "
                + $"choices [{string.Join(", ", UiMenu.GameChars.View.Choices)}] lit {UiMenu.GameChars.View.ChoiceCursor}, last click: {_chars.Window.LastClick}, last done: {_charsDone}",
            $"create: {(CreateOn ? "on" : "off")}, up {_create.Up}, Windows Basic: {(UiMenu.GameCreate.Status.Length > 0 ? UiMenu.GameCreate.Status : "not running")}, "
                + $"step {UiMenu.GameCreate.View.Screen}, last click: {_create.Window.LastClick}, last done: {_createDone}",
            "pointer: " + (PointerCheck.Agrees() ? "agrees, " : "DIFFERS, ") + PointerCheck.Last,
            TemplateLine(),
        });
        _shop.Window.Runner.Finished += a => _shopDone = $"{a.Label} [{a.Tier}]: {a.Outcome}";
        _gate.Window.Runner.Finished += a => _gateDone = $"{a.Label} [{a.Tier}]: {a.Outcome}";
        _login.Window.Runner.Finished += a => _loginDone = $"{a.Label} [{a.Tier}]: {a.Outcome}";
        _world.Window.Runner.Finished += a => _worldDone = $"{a.Label} [{a.Tier}]: {a.Outcome}";
        _chars.Window.Runner.Finished += a => _charsDone = $"{a.Label} [{a.Tier}]: {a.Outcome}";
        _create.Window.Runner.Finished += a => _createDone = $"{a.Label} [{a.Tier}]: {a.Outcome}";
    }

    public void Dispose()
    {
        _ctx.WindowMessage -= OnWindowMessage;
        foreach (var w in _windows)
            w.Dispose();
        _windows.Clear();
        DisposeSample();
        DisposeTemplateEditor();
        VirtualHitboxes.VirtualHitboxesLink.ClearOwner(ModularWindow.BoxOwner);
        _diag?.Dispose();
        if (_saveAt >= 0)
            Save();
    }

    private void Save()
    {
        _saveAt = -1;
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) { _ctx.Log.Error(ex, "saving the settings"); }
    }

    /// <summary>Clicks may run: the game in front, no text box open, the Insert menu shut (as the Main menu part's).</summary>
    private bool ClicksOk => _ctx.Game.IsFocused && !_ctx.Game.TextInputOpen;

    public void Draw()
    {
        var now = _ctx.Game.Time;
        var dt = (float)Math.Clamp(now - _lastTime, 0, 0.25);
        _lastTime = now;
        NoteBasicOff(now);
        _colours.Poll(now);
        if (_saveAt >= 0 && now >= _saveAt)
            Save();
        PointerCheck.GameWindow = _ctx.Game.WindowHandle;
        DrawSample(now, dt);
        DrawTemplateEditor(now, dt);
        PublishOffers(now);
        // Shops: while on, the Main menu part reads them for Windows+ instead of drawing them (UiMenu.GameShop).
        if (ShopsOn)
            UiMenu.GameShop.Want(now);
        Frame(_shop.Window, ShopsOn && _shop.Update(now), now, dt);
        // The Chaos Gate: as the shops (UiMenu.GameGate).
        if (GateOn)
            UiMenu.GameGate.Want(now);
        Frame(_gate.Window, GateOn && _gate.Update(now), now, dt);
        // The login box: as the gate (UiMenu.GameLogin).
        if (LoginOn)
            UiMenu.GameLogin.Want(now);
        Frame(_login.Window, LoginOn && _login.Update(now), now, dt, typing: true);
        // The World screen's menu and character select: as the login box (UiMenu.GameWorld, UiMenu.GameChars).
        if (WorldOn)
            UiMenu.GameWorld.Want(now);
        Frame(_world.Window, WorldOn && _world.Update(now), now, dt);
        if (RankingOn)
            UiMenu.GameRanking.Want(now);
        Frame(_ranking.Window, RankingOn && _ranking.Update(now), now, dt);
        if (CharsOn)
            UiMenu.GameChars.Want(now);
        Frame(_chars.Window, CharsOn && _chars.Update(now), now, dt);
        // Character creation: as character select (UiMenu.GameCreate); the name step's clicks run while the game types.
        if (CreateOn)
            UiMenu.GameCreate.Want(now);
        Frame(_create.Window, CreateOn && _create.Update(now), now, dt, typing: UiMenu.GameCreate.View.Screen == UiMenu.CreateScreen.Name);
        foreach (var w in _windows.Where(w => w != _shop.Window && w != _gate.Window && w != _login.Window && w != _world.Window && w != _ranking.Window
                     && w != _chars.Window && w != _create.Window))
            Frame(w, false, now, dt);
    }

    /// <summary>For Mod Tools: the gate view as read this frame.</summary>
    private static string GateViewLine()
    {
        var v = UiMenu.GameGate.View;
        var panels = string.Join(" | ", v.Panels.Select((p, i) => (i == v.ListPanel ? "LIST " : "") + string.Join(" / ",
            p.Rows.Select(r => (r.Lit ? "*" : "") + (r.Dim ? "~" : "") + r.Text))));
        return $"gate view: step {v.Step}, title {v.Title}, prompt [{string.Join(", ", v.Prompt)}], lit {v.Lit}, scrolls {v.Scrolls}, "
            + $"status {v.Status.Count} rows, box [{string.Join(" / ", v.Box)}], panels: {panels}";
    }

    /// <summary><paramref name="sample"/>: the template editor's sample (its own template, no Virtual Hitboxes boxes).</summary>
    /// <param name="typing">The window is for a box the game types into (the login box): its clicks run while the
    /// game's text input is on (it always is there).</param>
    private void Frame(ModularWindow w, bool up, double now, float dt, bool sample = false, bool typing = false)
    {
        w.PublishBoxes = !sample && _config.KeyBoxes;
        w.MaxShare = w.MaxShare with { Y = _config.MaxHeight };
        if (!sample)
            w.Template = ActiveTemplate;
        try
        {
            w.Frame(up, typing ? _ctx.Game.IsFocused : ClicksOk, now, dt, _colours.Current);
        }
        catch (Exception ex)
        {
            // One window's failure doesn't stop the others; it hands its frame back to the game.
            _ctx.Log.Error(ex, $"window {w.Id}");
            w.Dispose();
        }
    }

    /// <summary>Twice a second: Window Control learns that Windows+ can draw the shop window, and what it does now.</summary>
    private void PublishOffers(double now)
    {
        if (now - _offersAt < 0.5)
            return;
        _offersAt = now;
        var found = now - UiMenu.GameShop.StatusAt < 1 && UiMenu.GameShop.Status == "found";
        _ctx.OffersWindow("shop", "ShopPlus", "UI Suite: Windows+ shops (testing)",
            !found ? "not found: " + (UiMenu.GameShop.Status.Length > 0 ? UiMenu.GameShop.Status : "Windows Basic isn't running")
            : UiSuite.ModuleContext.DrawState("shop", ShopsOn, _config.Shops));
        var gate = now - UiMenu.GameGate.StatusAt < 1 && UiMenu.GameGate.Status == "found";
        _ctx.OffersWindow("gate", "GatePlus", "UI Suite: Windows+ Chaos Gate (testing)",
            !gate ? "not found: " + (UiMenu.GameGate.Status.Length > 0 ? UiMenu.GameGate.Status : "Windows Basic isn't running, or no gate seen yet")
            : UiSuite.ModuleContext.DrawState("gate", GateOn, _config.Gate));
        var login = now - UiMenu.GameLogin.StatusAt < 1 && UiMenu.GameLogin.Status == "found";
        _ctx.OffersWindow("loginplus", "LoginPlus", "UI Suite: Windows+ login box (testing)",
            !login ? "not found: " + (UiMenu.GameLogin.Status.Length > 0 ? UiMenu.GameLogin.Status : "Windows Basic isn't running, or no login box seen yet")
            : UiSuite.ModuleContext.DrawState("loginplus", LoginOn, _config.Login));
        var world = now - UiMenu.GameWorld.StatusAt < 1 && UiMenu.GameWorld.Status == "found";
        _ctx.OffersWindow("worldplus", "WorldPlus", "UI Suite: Windows+ World screen menu (testing)",
            !world ? "not found: " + (UiMenu.GameWorld.Status.Length > 0 ? UiMenu.GameWorld.Status : "Windows Basic isn't running, or no World screen seen yet")
            : UiSuite.ModuleContext.DrawState("worldplus", WorldOn, _config.World));
        var ranking = now - UiMenu.GameRanking.StatusAt < 1 && UiMenu.GameRanking.Status == "found";
        _ctx.OffersWindow("rankingplus", "RankingPlus", "UI Suite: Windows+ RANKING (testing)",
            !ranking ? "not found: " + (UiMenu.GameRanking.Status.Length > 0 ? UiMenu.GameRanking.Status : "Windows Basic isn't running, or no RANKING seen yet")
            : UiSuite.ModuleContext.DrawState("rankingplus", RankingOn, _config.Ranking));
        var chars = now - UiMenu.GameChars.StatusAt < 1 && UiMenu.GameChars.Status == "found";
        _ctx.OffersWindow("charsplus", "CharsPlus", "UI Suite: Windows+ character select (testing)",
            !chars ? "not found: " + (UiMenu.GameChars.Status.Length > 0 ? UiMenu.GameChars.Status : "Windows Basic isn't running, or no character select seen yet")
            : UiSuite.ModuleContext.DrawState("charsplus", CharsOn, _config.Chars));
        var create = now - UiMenu.GameCreate.StatusAt < 1 && UiMenu.GameCreate.Status == "found";
        _ctx.OffersWindow("createplus", "CreatePlus", "UI Suite: Windows+ character creation (testing)",
            !create ? "not found: " + (UiMenu.GameCreate.Status.Length > 0 ? UiMenu.GameCreate.Status : "Windows Basic isn't running, or no character creation seen yet")
            : UiSuite.ModuleContext.DrawState("createplus", CreateOn, _config.Create));
    }

    private void OnWindowMessage(WindowMessage m)
    {
        const uint WmMouseWheel = 0x020A;
        if (m.Msg != WmMouseWheel)
            return;
        var notches = (short)((m.WParam >> 16) & 0xFFFF);
        foreach (var w in _windows.Append(_sample).Append(_tplSample).OfType<ModularWindow>())
            if (w.Hovered && w.Life.State != WindowState.Closed)
            {
                w.AddWheel(notches);
                m.Handled = true;   // the game doesn't zoom the camera while the wheel is over the window
                return;
            }
    }

    public void DrawSettings()
    {
        // Windows+ draws, Windows Basic reads the game: without it no Windows+ window can show.
        if (BasicOff)
        {
            XeroMods.Kit.Card("Windows Basic is off", "Windows+ can't show any window while Windows Basic is off: Windows "
                + "Basic is the part that reads the game's shops and Chaos Gate for it (from what the game draws), and Windows+ "
                + "draws them. Turn Windows Basic on and Windows+ takes over its shops and gate again.");
            XeroMods.Kit.Status("Windows Basic is off: no Windows+ window will show.", XeroMods.Kit.Warn);
            if (XeroMods.Kit.Action("Windows Basic", "Turn on Windows Basic"))
                UiSuite.ModuleContext.TurnPartOn("menu");
            XeroMods.Kit.EndCard();
        }
        XeroMods.Kit.Card("Windows+ (beta)", "UI Suite's new way to draw the game's interactive windows: one window that "
            + "fits what each step shows (the command list, the shop list, the item's description, the quantity, OK / Cancel) "
            + "with every button clickable. A click is one step in the game, as with the game's own keys; your keys and "
            + "controller keep working as always.");
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Shops and storage (testing)", "The shop's talk prompt, its Talk / Buy / Sell, the NPC's words, the "
            + "Buy and Sell lists with each item's description and the game's price and money panels, and the OK / Cancel, in "
            + "one Windows+ window that changes with each step. Needs Windows Basic on (it reads the game's shop).");
        var shops = _config.Shops;
        if (XeroMods.Kit.Toggle("Draw shops and storage with Windows+", ref shops, false))
        {
            _config.Shops = shops;
            _saveAt = _ctx.Game.Time + 0.5;
        }
        var status = _ctx.Game.Time - UiMenu.GameShop.StatusAt > 1 ? "Windows Basic isn't running: turn it on (Overview)."
            : UiMenu.GameShop.Status == "found" ? (ShopsOn ? "Found in the game; Windows+ draws the shops." : "Found in the game; off.")
            : "Not available: " + UiMenu.GameShop.Status;
        XeroMods.Kit.Status(status, UiMenu.GameShop.Status == "found" ? Colors.Text : Colors.Dim);
        UiSuite.ModuleContext.WindowControlStatus(("shop", "ShopPlus", "Shops"));
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Chaos Gate (testing)", "The gate's Investigate prompt, its menu (Random Word / New Keyword / Word List "
            + "/ Warp History / Switch Server), the word and server lists, and the word screen with Part A / B / C, STATUS and "
            + "\"Warp to this server?\", in one Windows+ window. Needs Windows Basic on (it reads the gate).");
        var gateOn = _config.Gate;
        if (XeroMods.Kit.Toggle("Draw the Chaos Gate with Windows+", ref gateOn, false))
        {
            _config.Gate = gateOn;
            _saveAt = _ctx.Game.Time + 0.5;
        }
        // The gate's status is only set while the Main menu part runs the gate's capture (at a gate, or once seen).
        var gateStatus = _ctx.Game.Time - UiMenu.GameGate.StatusAt > 1
            ? (GateOn ? "Waiting for a Chaos Gate (needs Windows Basic on, with its Chaos Gate setting)." : "Off.")
            : UiMenu.GameGate.Status == "found" ? (GateOn ? "Found in the game; Windows+ draws the gate." : "Found in the game; off.")
            : "Not available: " + UiMenu.GameGate.Status;
        XeroMods.Kit.Status(gateStatus, UiMenu.GameGate.Status == "found" ? Colors.Text : Colors.Dim);
        UiSuite.ModuleContext.WindowControlStatus(("gate", "GatePlus", "Chaos Gate"));
        XeroMods.Kit.EndCard();

        XeroMods.Kit.Card("Login box (testing)", "The login box in a Windows+ window over the game's: Players Online, your "
            + "username, the Password row as random runes (one for each character you've typed; only how many, never what), "
            + "the status line and Login. Click a row to move to it, then type as always; Login is one Enter. Needs Windows "
            + "Basic on (it reads the login box).");
        var loginOn = _config.Login;
        if (XeroMods.Kit.Toggle("Draw the login box with Windows+", ref loginOn, false))
        {
            _config.Login = loginOn;
            _saveAt = _ctx.Game.Time + 0.5;
        }
        var loginStatus = _ctx.Game.Time - UiMenu.GameLogin.StatusAt > 1
            ? (LoginOn ? "Waiting for the login box (needs Windows Basic on)." : "Off.")
            : UiMenu.GameLogin.Status == "found" ? (LoginOn ? "Found in the game; Windows+ draws the login box." : "Found in the game; off.")
            : "Not available: " + UiMenu.GameLogin.Status;
        XeroMods.Kit.Status(loginStatus, UiMenu.GameLogin.Status == "found" ? Colors.Text : Colors.Dim);
        UiSuite.ModuleContext.WindowControlStatus(("loginplus", "LoginPlus", "Login box"));
        XeroMods.Kit.EndCard();
        TitleScreenCard("World screen menu (testing)", "LOBBY / GUILD / BBS / RANKING / QUIT in a Windows+ window over the game's, "
            + "the game's cursor lit and the lit entry's help line under it. A click moves the game's cursor there and picks it once, "
            + "as its keys do. Needs Windows Basic on (it reads the menu).", "Draw the World screen menu with Windows+",
            () => _config.World, v => _config.World = v, UiMenu.GameWorld.Status, UiMenu.GameWorld.StatusAt, WorldOn, "World screen menu",
            ("worldplus", "WorldPlus", "World screen menu"));
        TitleScreenCard("RANKING (testing)", "The World screen's RANKING in a Windows+ window: the categories with the game's cursor "
            + "(a click moves it there and opens that one), then a category's Top 100 with each place, name and score. "
            + "Needs Windows Basic on (it reads RANKING).", "Draw RANKING with Windows+",
            () => _config.Ranking, v => _config.Ranking = v, UiMenu.GameRanking.Status, UiMenu.GameRanking.StatusAt, RankingOn, "RANKING",
            ("rankingplus", "RankingPlus", "RANKING"));
        TitleScreenCard("Character select (testing)", "Character select in a Windows+ window where the game's card is (the character "
            + "stays in view): the name, the details and the equipment, Start / Delete with the game's cursor, and its questions "
            + "(\"Start this character?\", \"Return to the desktop?\") with Confirm / Cancel. A click moves the game's cursor there "
            + "and picks it once; Back is the game's back key once. Needs Windows Basic on (it reads character select).",
            "Draw character select with Windows+", () => _config.Chars, v => _config.Chars = v, UiMenu.GameChars.Status,
            UiMenu.GameChars.StatusAt, CharsOn, "character select", ("charsplus", "CharsPlus", "Character select"));
        TitleScreenCard("Character creation (testing)", "Character creation's steps in a Windows+ window over the game's panel "
            + "for each (the model and the background stay in view): Class (all six, the lit one's description, Choose), "
            + "Character Edit 1 (Type A-H, Color, Height T / A / S, Width B / N / S, Done), Character Edit 2 (each stat with - / +, "
            + "points left, Done / Cancel) and Name (the name you type, with its caret). A click walks the game's cursor there with "
            + "its keys. The same modules as Windows Basic's panels. Needs Windows Basic on (it reads character creation).",
            "Draw character creation with Windows+", () => _config.Create, v => _config.Create = v, UiMenu.GameCreate.Status,
            UiMenu.GameCreate.StatusAt, CreateOn, "character creation", ("createplus", "CreatePlus", "Character creation"));

        DrawTemplateSettings();

        XeroMods.Kit.Card("Windows+ windows", "");
        var boxes = _config.KeyBoxes;
        if (XeroMods.Kit.Toggle("Buttons in Virtual Hitboxes", ref boxes, true,
                "Each button is listed in Virtual Hitboxes and the HUD Layout Editor, so you can see it there. The click is always Windows+'s own."))
        {
            _config.KeyBoxes = boxes;
            _saveAt = _ctx.Game.Time + 0.5;
        }
        var mh = _config.MaxHeight;
        if (XeroMods.Kit.Slider("Largest window height", ref mh, 0.3f, 0.95f, "%.2f", 0.8f,
                "Share of the screen's height; past it, long lists and texts scroll."))
        {
            _config.MaxHeight = mh;
            _saveAt = _ctx.Game.Time + 0.5;
        }
        XeroMods.Kit.EndCard();
    }

    /// <summary>A settings card for one of the title screens' windows (its toggle, what Windows Basic found, Window Control).</summary>
    private void TitleScreenCard(string title, string text, string toggle, Func<bool> get, Action<bool> set, string status,
        double statusAt, bool on, string what, (string, string, string) control)
    {
        XeroMods.Kit.Card(title, text);
        var v = get();
        if (XeroMods.Kit.Toggle(toggle, ref v, false))
        {
            set(v);
            _saveAt = _ctx.Game.Time + 0.5;
        }
        var line = _ctx.Game.Time - statusAt > 1 ? (on ? $"Waiting for the {what} (needs Windows Basic on)." : "Off.")
            : status == "found" ? (on ? $"Found in the game; Windows+ draws the {what}." : "Found in the game; off.")
            : "Not available: " + status;
        XeroMods.Kit.Status(line, status == "found" ? Colors.Text : Colors.Dim);
        UiSuite.ModuleContext.WindowControlStatus(control);
        XeroMods.Kit.EndCard();
    }
}
