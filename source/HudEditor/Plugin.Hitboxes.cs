using System.Numerics;
using ChaosGate;

namespace HudEditor;

/// <summary>
/// Virtual Hitboxes, merged in (1.7.3): its code runs as a part of the HUD Layout Editor, with its own settings folder
/// (data\pluginConfigs\VirtualHitboxes, so saved boxes and the Companion's commands carry on), its editor (Ctrl+F6) and its
/// shared keys unchanged, so UI Suite and other plugins see it as before. Its pages are in this settings window. While the
/// separate Virtual Hitboxes plugin is still installed and on, this part waits, so the two never run together.
/// </summary>
public sealed partial class Plugin
{
    private const string HitboxesName = "VirtualHitboxes";
    // The separate plugin must have been off this long before the part starts, so its hooks and keys are gone first.
    private const double HitboxesSettle = 2.0;

    private VirtualHitboxes.Plugin? _hitboxes;
    private string? _hitboxesError;
    private double _standaloneSeenAt = -10;

    /// <summary>The separate Virtual Hitboxes plugin is installed and on.</summary>
    private bool StandaloneHitboxes
    {
        get
        {
            if (!_enabled.Contains(HitboxesName))
                return false;
            var dir = Path.GetFullPath(Path.Combine(_ctx.ConfigDirectory, "..", "..", "plugins", HitboxesName));
            return File.Exists(Path.Combine(dir, "plugin.json"));
        }
    }

    /// <summary>Starts or stops the part (each update; the plugin list is read every 2 seconds).</summary>
    private void UpdateHitboxes()
    {
        var now = _ctx.Game.Time;
        if (StandaloneHitboxes)
            _standaloneSeenAt = now;
        var want = _config.Hitboxes && _hitboxesError == null && now - _standaloneSeenAt >= HitboxesSettle;
        if (want && _hitboxes == null)
            StartHitboxes();
        else if (!want && _hitboxes != null)
            StopHitboxes();
    }

    private void StartHitboxes()
    {
        var part = new VirtualHitboxes.Plugin { Hosted = true };
        try
        {
            part.Initialize(_ctx);
            _hitboxes = part;
            _ctx.Log.Info("Virtual Hitboxes started (part of the HUD Layout Editor)");
        }
        catch (Exception ex)
        {
            _hitboxesError = ex.Message;
            _ctx.Log.Error(ex, "Virtual Hitboxes could not start");
            try { part.Dispose(); }
            catch (Exception) { /* half started: nothing more to undo */ }
        }
    }

    private void StopHitboxes()
    {
        if (_hitboxes is not { } part)
            return;
        _hitboxes = null;
        try { part.Dispose(); }
        catch (Exception ex) { _ctx.Log.Error(ex, "Virtual Hitboxes did not stop cleanly"); }
    }

    private void DrawHitboxes()
    {
        if (_hitboxes is not { } part)
            return;
        try { part.Draw(); }
        catch (Exception ex)
        {
            _hitboxesError = ex.Message;
            _ctx.Log.Error(ex, "Virtual Hitboxes stopped after an error");
            StopHitboxes();
        }
    }

    /// <summary>The part's state in words, with its colour.</summary>
    private (string Text, Vector4 Color) HitboxesState()
    {
        if (_hitboxesError != null)
            return ("Virtual Hitboxes stopped after an error: " + _hitboxesError, Colors.Warn);
        if (_config.Hitboxes && _ctx.Game.Time - _standaloneSeenAt < HitboxesSettle)
            return ("Virtual Hitboxes is waiting: turn off (or remove) the separate Virtual Hitboxes plugin; it is part of the HUD Layout Editor now.", Colors.Warn);
        if (_hitboxes != null)
            return ("Virtual Hitboxes on (Ctrl+F6 opens its editor)", Colors.Good);
        return ("Virtual Hitboxes off", Colors.Dim);
    }

    /// <summary>The on / off row and state, on each Virtual Hitboxes page.</summary>
    private void HitboxesRows()
    {
        XeroMods.Kit.Card("Virtual Hitboxes", "Clickable boxes: it runs the clicks of UI Suite's windows, lights boxes over the game's HUD, and lets you move, resize, rebind and add boxes on screen (Ctrl+F6). It was a separate plugin before; its settings and boxes carry over.");
        var on = _config.Hitboxes;
        if (XeroMods.Kit.Toggle("Virtual Hitboxes", ref on, true, "Off: no boxes run; UI Suite handles its own clicks."))
        {
            _config.Hitboxes = on;
            _hitboxesError = null;
            _saveDue = _ctx.Game.Time + 0.5;
        }
        var (text, color) = HitboxesState();
        XeroMods.Kit.Status(text, color);
        if (_hitboxesError != null && XeroMods.Kit.Action("Virtual Hitboxes stopped after an error", "Try again"))
            _hitboxesError = null;
        XeroMods.Kit.EndCard();
    }

    private void PageHitboxes(int page)
    {
        HitboxesRows();
        if (_hitboxes is not { } part)
            return;
        try { part.DrawHostedPage(page); }
        catch (Exception ex)
        {
            _hitboxesError = ex.Message;
            _ctx.Log.Error(ex, "Virtual Hitboxes' settings stopped after an error");
        }
    }
}
