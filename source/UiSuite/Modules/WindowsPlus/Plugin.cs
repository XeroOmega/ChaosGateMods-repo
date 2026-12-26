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
        if (!BasicOff || !(_config.Shops || _config.Gate))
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

    public void Initialize(ModuleContext context)
    {
        _ctx = context;
        _config = context.LoadConfig<Config>();
        _config.MaxHeight = float.IsFinite(_config.MaxHeight) ? Math.Clamp(_config.MaxHeight, 0.3f, 0.95f) : 0.8f;
        _colours = new MenuColors(context.ConfigDirectory);
        LoadTemplates();
        _windows.Add(_shop.Window);
        _windows.Add(_gate.Window);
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
            "pointer: " + (PointerCheck.Agrees() ? "agrees, " : "DIFFERS, ") + PointerCheck.Last,
            TemplateLine(),
        });
        _shop.Window.Runner.Finished += a => _shopDone = $"{a.Label} [{a.Tier}]: {a.Outcome}";
        _gate.Window.Runner.Finished += a => _gateDone = $"{a.Label} [{a.Tier}]: {a.Outcome}";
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
        foreach (var w in _windows.Where(w => w != _shop.Window && w != _gate.Window))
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
    private void Frame(ModularWindow w, bool up, double now, float dt, bool sample = false)
    {
        w.PublishBoxes = !sample && _config.KeyBoxes;
        w.MaxShare = w.MaxShare with { Y = _config.MaxHeight };
        if (!sample)
            w.Template = ActiveTemplate;
        try
        {
            w.Frame(up, ClicksOk, now, dt, _colours.Current);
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
}
