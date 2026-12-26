using ChaosGate;

namespace ChatboxReplacer;

/// <summary>What UI Suite's chat reader (GameChat.cs, compiled in from UI Suite's source) needs from its host: the
/// game, its memory and a log. UI Suite hands it a part's context; the HUD Layout Editor hands it this.</summary>
internal sealed class ModuleContext
{
    private readonly PluginContext _ctx;
    public ModuleContext(PluginContext ctx) => _ctx = ctx;
    public GameInfo Game => _ctx.Game;
    public GameMemory Memory => _ctx.Memory;
    public PluginLog Log => _ctx.Log;
}
