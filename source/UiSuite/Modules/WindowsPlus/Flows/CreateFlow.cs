using System.Numerics;
using UiMenu;

namespace WindowsPlus;

/// <summary>
/// Character creation's window: the module for the step the game is in (Class, Character Edit 1, Character Edit 2,
/// Name), fed by <see cref="GameCreate.View"/>. Two hosts use it: Windows Basic (<c>placed</c>: its look, over the game's
/// own panel for the step, opaque and at least that panel's size, the modules laid out compact) and Windows+ (its own
/// look, starting at the same place, moved and scaled with the HUD Layout Editor). The game keeps its cursor: every
/// click is a walk of it with the game's keys, so the keyboard keeps working as always.
/// </summary>
internal sealed class CreateFlow
{
    public readonly ModularWindow Window;
    private readonly bool _placed;
    private readonly CreateModule _class, _look, _points, _name;

    public CreateFlow(bool placed)
    {
        _placed = placed;
        Window = new ModularWindow(placed ? "createbasic" : "create", "CREATE") { Screen = "Character creation" };
        _class = new ClassModule(placed);
        _look = new LookModule(placed);
        _points = new PointsModule(placed);
        _name = new NameModule(placed);
    }

    public bool Up { get; private set; }
    /// <summary>The scale that fits the step's window (from the last layout), per step: Windows Basic's in the game's panel,
    /// Windows+' between the panel's top and the bottom of the game's 4:3 picture.</summary>
    private readonly float[] _fit = { 1f, 1f, 1f, 1f, 1f };
    private CreateScreen _fitFor;

    public bool Update(double now)
    {
        var v = GameCreate.View;
        // Both hosts leave the name's questions ("Is this okay?", "Create this character.") to the game: their cursor
        // isn't read yet, so a click on a choice couldn't be walked there.
        Up = GameCreate.Fresh(now) && v.Screen != CreateScreen.None && v.PanelMax.X > v.PanelMin.X
             && !(v.Screen == CreateScreen.Name && v.Question.Length > 0);
        if (!Up)
            return false;
        var m = v.Screen switch
        {
            CreateScreen.Class => _class,
            CreateScreen.Look => _look,
            CreateScreen.Points => _points,
            _ => _name,
        };
        m.Now = now;
        // The panel's width less the window's sides (its padding, about 10 units at the window's scale).
        m.PanelWidth = _placed ? MathF.Max(0, v.PanelMax.X - v.PanelMin.X - 24f * Window.Scale) : 0;
        Window.Modules.Clear();
        Window.Modules.Add(m);
        Window.Title = v.Screen switch
        {
            CreateScreen.Class => "CLASS",
            CreateScreen.Look => "CHARACTER EDIT",
            CreateScreen.Points => "POINTS",
            _ => "NAME",
        };
        Window.Context = v.Screen == CreateScreen.Points && _placed ? $"Points {Math.Max(0, v.Points)}" : _placed ? "" : $"{(int)v.Screen} / 4";
        Window.Footer = _placed ? "" : v.Screen == CreateScreen.Name ? "Type the name on your keyboard" : "Click, or use your keys";
        Window.Opaque = true;
        // The game's text size at this window size (its title space's 16 units a line), as character select's.
        var scale = Math.Clamp(v.Body / 16f * 0.75f, 0.5f, 6f);
        {
            // Fitted: shrunk by how much the last layout (at this step) was taller than its room.
            var i = (int)v.Screen;
            var room = _placed ? v.PanelMax.Y - v.PanelMin.Y : v.PictureMax.Y - v.PanelMin.Y - 8f;
            if (_fitFor == v.Screen && Window.LastLayout is { } l && l.Size.Y > room * 1.01f && room > 0)
                _fit[i] = Math.Clamp(_fit[i] * room / l.Size.Y, 0.5f, 1f);
            _fitFor = v.Screen;
            scale *= _fit[i];
        }
        Window.Scale = scale;
        Window.Anchor = v.PanelMin;
        // Both hosts at least the game's panel: its look panel is the game's own drawing (no sharp window to hide), so
        // the window, opaque, is what covers it (Windows+ until it is moved away with the HUD Layout Editor).
        Window.MinSize = v.PanelMax - v.PanelMin;
        return true;
    }
}
