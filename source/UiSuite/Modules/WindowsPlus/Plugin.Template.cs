namespace WindowsPlus;

/// <summary>Windows+' window template: its presets in this part's settings and the shared editor
/// (<see cref="TemplateEditor"/>, with the layout of modules).</summary>
internal sealed partial class Plugin
{
    private TemplateEditor? _templates;

    private TemplateEditor Templates => _templates ??= new TemplateEditor("WindowsPlus", "Windows+",
        "One look and arrangement for every Windows+ window: where each part sits, sizes and spacing, scroll boxes, colours "
        + "(on top of Menu Colours) and motion. \"Default\" is the built-in look; make your own presets in the editor.",
        layout: true,
        presets: () => _config.Templates ??= new(),
        getActive: () => _config.ActiveTemplate ?? "Default",
        setActive: n => _config.ActiveTemplate = n,
        changed: () => _saveAt = _ctx.Game.Time + 0.5,
        time: () => _ctx.Game.Time,
        log: ex => _ctx.Log.Error(ex, "the template editor"),
        frame: (w, up, now, dt) => Frame(w, up, now, dt, sample: true));

    private WindowTemplate ActiveTemplate => Templates.Active;
    private ModularWindow? _tplSample => _templates?.Sample;

    private void LoadTemplates() => Templates.Load();
    private string TemplateLine() => Templates.Line();
    private void DrawTemplateSettings() => Templates.DrawSettingsCard();
    private void DrawTemplateEditor(double now, float dt) => Templates.Draw(now, dt, _colours.Current);
    private void DisposeTemplateEditor() => _templates?.Dispose();
}
