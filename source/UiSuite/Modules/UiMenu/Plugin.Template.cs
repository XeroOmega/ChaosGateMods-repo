using WindowsPlus;

namespace UiMenu;

/// <summary>
/// Windows Basic's window template: its presets in this part's settings (Templates, ActiveTemplate) and the shared
/// editor (<see cref="TemplateEditor"/>, without the layout of modules: each of these windows holds what the game puts in
/// it, where the game puts it). The active one is <see cref="BasicStyle.T"/>, which every window paints with. It only
/// changes the look: clicks still reach the game the way they always have.
/// </summary>
internal sealed partial class Plugin
{
    private TemplateEditor? _templates;
    private double _templateAt;

    private TemplateEditor Templates => _templates ??= new TemplateEditor("WindowsBasic", "Windows Basic",
        "One look for every Windows Basic window (the M menu and its screens, shops, NPC talk, the Chaos Gate, character "
        + "select...): sizes, the lit row and hover, the header band, key hints in a footer, scroll bars, colours (on top of "
        + "Menu Colours) and motion. \"Default\" is the built-in look; make your own presets in the editor. The windows stay "
        + "where the game puts them, and clicks work as before.",
        layout: false,
        presets: () => _config.Templates ??= new(),
        getActive: () => _config.ActiveTemplate ?? "Default",
        setActive: n => _config.ActiveTemplate = n,
        changed: Changed,
        time: () => _ctx.Game.Time,
        log: ex => _ctx.Log.Error(ex, "the template editor"),
        frame: (w, up, now, dt) =>
        {
            w.PublishBoxes = false;
            w.Frame(up, _ctx.Game.IsFocused && !_ctx.Game.TextInputOpen, now, dt,
                _config.ColourStyle == 1 ? MenuColors.Vanilla : _colours.Current);
        });

    /// <summary>Once a frame, before any window draws: the active template for every window.</summary>
    private void TemplateFrame(double now, float dt)
    {
        BasicStyle.T = Templates.Active;
        Templates.Draw(now, dt, _config.ColourStyle == 1 ? MenuColors.Vanilla : _colours.Current);
    }

    /// <summary>The wheel over the editor's sample window scrolls it (true: taken).</summary>
    private bool TemplateWheel(int notches)
    {
        if (_templates?.Sample is not { Hovered: true } w || w.Life.State == WindowState.Closed)
            return false;
        w.AddWheel(notches);
        return true;
    }
}
