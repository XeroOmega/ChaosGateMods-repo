using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>The game's big box at the bottom of the screen (its text windows: an item's or screen's description, "How
/// many will you buy?", an NPC's words): the game still lays it out, opens, pages and closes it, but its lines aren't
/// drawn; UI Suite draws the same title and lines in its own box, in the menu's colours, fading with the game's.</summary>
internal sealed partial class Plugin
{
    private const string HelpBoxWindow = "Help box##UiMenu";
    private readonly List<string> _boxLines = new();
    /// <summary>The box's title and lines this frame, for the shop's OK / Cancel dialog.</summary>
    private string _confirmTitle = "";
    private readonly List<string> _confirmLines = new();
    /// <summary>For Mod Tools: which of the game's windows UI Suite draws now ("" when none), and the last read.</summary>
    private string BoxNow = "", BoxRead = "";
    private byte _dialogSeen, _helpSeen;
    private double _dialogAt = -10, _helpAt = -10, _boxShownAt = -10;
    /// <summary>The window drawn last (kept while it stays live, so two live windows don't take turns), and its last
    /// good read (held for a moment when one frame's read fails while the game rewrites its texts).</summary>
    private bool _boxDialog;
    private string _boxTitle = "";
    private readonly List<string> _boxHeld = new();
    private float _boxFade;

    /// <summary>Seconds a window stays live after the game last drew it (its draws and UI Suite's frames don't line
    /// up one to one), and a failed read is covered by the last good one.</summary>
    private const double BoxLive = 0.2, BoxHold = 0.15;

    // Where the game's box is, in its menu units (its HUD at an eighth): bottom centre.
    private static readonly Vector2 BoxMin = new(94, 331), BoxMax = new(418, 438);

    private void DrawHelpBox()
    {
        _screens.FallbackState = _hook.State;
        BoxNow = "";
        _confirmTitle = "";
        _confirmLines.Clear();
        if (!ReplaceHelpBox || !_screens.BoxHooked)
            return;
        // Calls of the game's box draw to skip (each frame takes one or two): plenty for the frames between ours.
        _screens.HideBoxFor(30);
        var now = _ctx.Game.Time;
        // Only a window the game drew lately (it leaves a closed one's texts behind).
        bool Live(bool dialog, ref byte seen, ref double at)
        {
            var n = _screens.Drawn(dialog);
            if (n != seen)
                at = now;
            seen = n;
            return now - at < BoxLive;
        }
        var liveDialog = Live(true, ref _dialogSeen, ref _dialogAt);
        var liveHelp = Live(false, ref _helpSeen, ref _helpAt);
        var title = "";
        var fade = 0f;
        bool Read(bool dialog, ref string t, ref float f) =>
            (dialog ? liveDialog : liveHelp) && _screens.ReadTextWindow(dialog, out t, _boxLines, out f);
        // The window drawn last first, then the other.
        var dialogNow = _boxDialog;
        var ok = Read(dialogNow, ref title, ref fade);
        if (!ok)
        {
            dialogNow = !dialogNow;
            ok = Read(dialogNow, ref title, ref fade);
        }
        if (ok)
        {
            _boxDialog = dialogNow;
            _boxTitle = title;
            _boxHeld.Clear();
            _boxHeld.AddRange(_boxLines);
            _boxFade = fade;
            _boxShownAt = now;
        }
        else if ((liveDialog || liveHelp) && now - _boxShownAt < BoxHold && _boxHeld.Count + _boxTitle.Length > 0)
        {
            dialogNow = _boxDialog;
            title = _boxTitle;
            _boxLines.Clear();
            _boxLines.AddRange(_boxHeld);
            fade = _boxFade;
        }
        else
        {
            BoxRead = _screens.State == 0 ? "no HUD state yet" : "closed";
            return;
        }
        BoxNow = dialogNow ? "NPC dialog window" : "description window";
        TraceTextWindow(dialogNow, title);
        BoxRead = $"{BoxNow}: \"{title}\" + {_boxLines.Count} lines, fade {fade:0.00}";
        // Under an OK / Cancel the shop asked, the question ("Health Drink x1", "Buy for 100 GP.") is shown in that
        // dialog beside the shop (Plugin.Choices), not in a box of its own; the game's box stays hidden.
        _confirmTitle = title;
        _confirmLines.Clear();
        _confirmLines.AddRange(_boxLines);
        // A window that offers a text slot (the shop's right column) takes the text; the box isn't drawn.
        if (TakeTextSlot(title, _boxLines, dialogNow, out var host))
        {
            BoxNow += $" (in the {host} window)";
            return;
        }
        if (_shopConfirm)
        {
            BoxNow += " (in the shop's OK / Cancel)";
            return;
        }

        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return;
        Vector2 At(Vector2 u) => HudSpace.ToScreen(area, u.X * ShopUnit, u.Y * ShopUnit, HudSpace.Side.Centre);
        var p0 = At(BoxMin);
        var p1 = At(BoxMax);
        // An OK / Cancel asked from this box (a shop's "Buy for 100 GP.") pops out of its bottom-right corner.
        (_helpBoxRect, _helpBoxAt) = ((p0, p1), _ctx.Game.Time);
        var h = p1.Y - p0.Y;
        Look("helpbox");
        var pal = Scheme;
        var a = _config.Opacity * fade;
        var s = _config.Scale;
        var fs = h * 0.13f;
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs;
        Ui.SetNextWindowPos(p0, Cond.Always);
        Ui.SetNextWindowSize(p1 - p0, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        try
        {
        if (Ui.Begin(HelpBoxWindow, flags | UiSuite.ModuleContext.Pass(HelpBoxWindow)))
        {
            RegisterWindow("UiSuite/" + HelpBoxWindow);
            BasicStyle.Plate(p0, p1, s, pal, a);
            DrawEdge(p0, p1, s, pal, a);
            var hMax = new Vector2(p1.X, p0.Y + h * 0.26f);
            if (title.Length > 0)
            {
                BasicStyle.HeaderBand(p0 + new Vector2(3, 3) * s, hMax - new Vector2(3, 0), pal, a);
                SuiteText.Text(new Vector2(p0.X + h * 0.12f, p0.Y + h * 0.05f), pal.TrimBright with { W = fade }, title, Font.Body, fs * _tk);
                HeaderGlyphs(p0.X + h * 0.12f + SuiteText.Measure(title, Font.Body, fs * _tk).X + 18 * s, p1.X - 44 * s, p0.Y + 3 * s, hMax.Y - p0.Y - 3 * s,
                    s, pal, a, 0x4D3 + title.Length);
                ChaosGate.Draw.Line(new Vector2(p0.X + 8 * s, hMax.Y), new Vector2(p1.X - 8 * s, hMax.Y), pal.Line with { W = a }, 1.5f * s);
            }
            var y = (title.Length > 0 ? hMax.Y : p0.Y) + h * 0.07f;
            foreach (var line in _boxLines)
            {
                SuiteText.Text(new Vector2(p0.X + h * 0.12f, y), pal.Text with { W = fade }, line, Font.Body, fs * _tk);
                y += h * 0.2f;
            }
            if (_popParent == 1)
                Dim(p0, p1, s, _popT);
            DrawWindowFrame();
        }
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar();
        }
        if (ReplaceShopChoices)
            DrawTab("Help box", p0, p1, s, pal, a);
    }
}
