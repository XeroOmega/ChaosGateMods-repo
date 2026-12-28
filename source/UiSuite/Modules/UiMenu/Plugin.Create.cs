using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>
/// Character creation's modules (Class, Character Edit 1, Character Edit 2, Name): this part reads creation into
/// <see cref="GameCreate.View"/> every frame it shows, and, unless Windows+ wants it, hosts the step's module itself in
/// a window over the game's own panel for that step (Windows Basic's look, opaque: the model and the background stay
/// the game's). The modules and their flow are Windows+' (WindowsPlus.CreateFlow), so both parts show the same ones.
/// </summary>
internal sealed partial class Plugin
{
    private bool ReplaceCreate => May("createbasic", "CreateBasic", _config.ReplaceCreate);
    private WindowsPlus.CreateFlow? _createFlow;
    private double _createDrawAt = -10;
    internal string _createDone = "nothing yet";
    /// <summary>The game units (512 x 448) the Basic panel covers this frame, per sharp window (their texts there aren't
    /// drawn again: the panel shows them).</summary>
    private readonly (float X0, float Y0, float X1, float Y1)?[] _createCover = new (float, float, float, float)?[ScreenHook.SharpWindows.Length];

    // The game's panels for each step, in its 512 x 448 title space (measured at 1920 x 1080, client 0.1.825a).
    private static readonly (float X0, float Y0, float X1, float Y1) ClassPanel = (78, 340, 494, 380);
    private static readonly (float X0, float Y0, float X1, float Y1) LookPanel = (22, 96, 338, 356);
    private static readonly (float X0, float Y0, float X1, float Y1) PointsPanel = (196, 166, 472, 410);
    // The name's: its NAME tag, field bar and hint box (measured at 3440 x 1440).
    private static readonly (float X0, float Y0, float X1, float Y1) NamePanel = (28, 70, 272, 208);

    /// <summary>Creation's own key press: the key's down and up posted to the game's window with its scan code (and the
    /// extended bit for the arrows), held 0.12 s, as Mod Tools' virtual keys (CLASS takes only those: ChaosGate's
    /// posted keys and SendInput's did nothing there). One at a time; false while one is held.</summary>
    private bool CreatePress(int vk, double now)
    {
        if (_createKey != 0 || _step != Step.None || _walk != null)
            return false;
        _createKey = vk;
        _createKeyAt = now;
        PostKeyMessage(vk, true);
        return true;
    }

    private int _createKey;
    private double _createKeyAt;

    private void CreateKeyUp(double now)
    {
        if (_createKey == 0 || now - _createKeyAt < 0.12)
            return;
        PostKeyMessage(_createKey, false);
        _createKey = 0;
    }

    private void PostKeyMessage(int vk, bool down)
    {
        var scan = MapVirtualKeyW((uint)vk, 0);
        var ext = vk is >= 0x21 and <= 0x28 or 0x2D or 0x2E ? 1u << 24 : 0;
        var lp = 1u | (scan << 16) | ext | (down ? 0 : (1u << 30) | (1u << 31));
        PostMessageW(_ctx.Game.WindowHandle, down ? 0x100u : 0x101u, vk, (nint)lp);
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint hwnd, uint msg, nint w, nint l);

    private void DrawCreate()
    {
        var now = _ctx.Game.Time;
        CreateKeyUp(now);
        Array.Clear(_createCover);
        var read = _artOnCreate && _screens.ReadCreate(out var st) && st.Screen != CreateScreen.None ? st : (CreateState?)null;
        GameCreate.Status = !_screens.CreateFound ? _screens.CreateStatus : "found";
        GameCreate.StatusAt = now;
        TurnModel(read, now);
        var v = GameCreate.View;
        if (read is { } s && FillCreate(v, s, now))
            v.At = now;
        var host = ReplaceCreate && !GameCreate.Wanted(now);
        var up = host && GameCreate.Fresh(now);
        // Either host covers the step's texts (Windows+ starts over the same panel). The name's questions are left to
        // the game (CreateFlow), so their texts stay.
        var plus = GameCreate.Wanted(now) && GameCreate.Fresh(now);
        if (up || plus)
        {
            var w = v.Screen switch
            {
                CreateScreen.Class => ScreenHook.CreateWindows[0],
                CreateScreen.Points => ScreenHook.CreateWindows[1],
                CreateScreen.Name when v.Question.Length == 0 => ScreenHook.CreateWindows[2],
                _ => -1,
            };
            if (w >= 0)
                _createCover[w] = v.Screen == CreateScreen.Points ? PointsPanel : (0, 0, 512, 448);
        }
        if (_createFlow == null && !up)
            return;
        if (_createFlow == null)
        {
            _createFlow = new WindowsPlus.CreateFlow(placed: true);
            _createFlow.Window.Runner.Finished += a => _createDone = $"{a.Label}: {a.Outcome}";
        }
        var dt = (float)Math.Clamp(now - _createDrawAt, 0, 0.25);
        _createDrawAt = now;
        var f = _createFlow;
        f.Window.Template = BasicStyle.T;
        f.Window.LookKey = "screens";
        f.Window.PublishBoxes = false;
        f.Window.Frame(up && f.Update(now), _ctx.Game.IsFocused && !_ctx.Game.TextInputOpen, now, dt, Scheme);
    }

    private ModelTurn? _modelTurn;
    /// <summary>A and D are the model turn's now (kept from the game in OnWindowMessage).</summary>
    private volatile bool _turnKeys;
    private float _turnAngle;
    private double _turnAt = -10;
    /// <summary>Radians a second while A or D is held (a full turn in about 3 s).</summary>
    private const float TurnSpeed = MathF.PI * 2f / 3f;

    /// <summary>Character Edit 1 and 2: A / D (smoothly) and the turn buttons (an eighth of a turn a click,
    /// <see cref="GameCreate.TurnNudge"/>) turn the model round; anywhere else it faces front again (the game's own 0,
    /// nothing patched).</summary>
    private void TurnModel(CreateState? read, double now)
    {
        var dt = (float)Math.Clamp(now - _turnAt, 0, 0.1);
        _turnAt = now;
        var nudge = GameCreate.TurnNudge;
        GameCreate.TurnNudge = 0;
        if (!_config.CreateTurn || read is not { Screen: CreateScreen.Look or CreateScreen.Points })
        {
            _turnKeys = GameCreate.TurnOn = false;
            _turnAngle = 0;
            _modelTurn?.Set(0);
            return;
        }
        _modelTurn ??= new ModelTurn(_ctx.Memory);
        GameCreate.TurnStatus = _modelTurn.Status;
        _turnKeys = GameCreate.TurnOn = _modelTurn.Found;
        var dir = 0;
        if (_ctx.Game.IsFocused && !_ctx.Game.TextInputOpen)
            dir = (GetAsyncKeyState(0x44) < 0 ? 1 : 0) - (GetAsyncKeyState(0x41) < 0 ? 1 : 0);   // D, A
        _turnAngle += dir * TurnSpeed * dt + nudge;
        // Kept within -pi..pi (the same turn, and the float stays exact).
        if (_turnAngle > MathF.PI)
            _turnAngle -= MathF.PI * 2f;
        else if (_turnAngle < -MathF.PI)
            _turnAngle += MathF.PI * 2f;
        _modelTurn.Set(_turnAngle);
    }

    private void DisposeCreate()
    {
        _turnKeys = GameCreate.TurnOn = false;
        _modelTurn?.Dispose();
        _modelTurn = null;
    }

    /// <summary>The view from creation's state and its windows' texts; false when the step's panel can't be placed.</summary>
    private bool FillCreate(CreatePlusView v, CreateState s, double now)
    {
        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return false;
        var h = area.Size.Y;
        var x0 = area.Pos.X + (area.Size.X - h * 4f / 3f) * 0.5f;
        var y0 = area.Pos.Y;
        Vector2 At(float x, float y) => new(x0 + x / 512f * (h * 4f / 3f), y0 + y / 448f * h);

        v.Screen = s.Screen;
        v.Class = s.Class;
        v.Type = s.Type;
        v.Color = s.Color;
        v.Height = s.Height;
        v.Width = s.Width;
        v.LookRow = s.LookRow;
        v.Points = s.Points;
        v.PointsRow = s.PointsRow;
        v.Body = h / 448f * 16f;
        v.ConfirmKey = _config.ConfirmKey;
        v.BackKey = _config.BackKey;
        v.PressNow = vk => CreatePress(vk, now);
        v.Press = vk => CreatePress(vk, now);

        // CLASS: its description bar's line (its window's texts).
        var classTexts = _sharpTexts[ScreenHook.CreateWindows[0]];
        v.ClassLine = s.Screen == CreateScreen.Class ? string.Join(" ", classTexts.Select(t => t.Value.Trim()).Where(t => t.Length > 0)) : "";
        // Point allocation: each stat's value, at the game's column right of its label, one row every 20 units from 205.
        Array.Fill(v.StatValues, "");
        if (s.Screen == CreateScreen.Points)
            foreach (var t in _sharpTexts[ScreenHook.CreateWindows[1]])
            {
                var row = (int)MathF.Round((t.Y - 205f) / 20f);
                if (t.X > 245 && row is >= 0 and < 8 && MathF.Abs(t.Y - (205 + row * 20)) < 4)
                    v.StatValues[row] = t.Value.Trim();
            }
        // Points put in per stat (the game's own counts).
        for (var i = 0; i < v.Added.Length; i++)
            v.Added[i] = i < s.Added.Length ? s.Added[i] : -1;
        // Name: what the field shows, its hint, a question and its choices (the window's texts, never logged).
        v.Name = v.NameHint = v.Question = "";
        v.Choices.Clear();
        (float, float, float, float) panel;
        if (s.Screen == CreateScreen.Name)
        {
            var texts = _sharpTexts[ScreenHook.CreateWindows[2]];
            if (texts.Count == 0)
                return false;
            foreach (var t in texts)
            {
                var val = t.Value.Trim();
                if (val.Length == 0)
                    continue;
                if (val.Contains("Char Limit", StringComparison.OrdinalIgnoreCase) || val.Equals("INFO", StringComparison.OrdinalIgnoreCase))
                    v.NameHint = v.NameHint.Length > 0 ? v.NameHint + " " + val : val;
                else if (val.EndsWith('?') || val.EndsWith('.') || val.EndsWith(':'))
                    v.Question = v.Question.Length > 0 ? v.Question + " " + val : val;
                else if (val is "OK" or "Yes" or "Cancel" or "No")
                    v.Choices.Add(val);
                else if (val != "NAME" && v.Name.Length == 0)
                    v.Name = val;
            }
            // The game's name panel; a question's texts that reach past it widen it.
            panel = (MathF.Min(NamePanel.X0, texts.Min(t => t.X) - 8), MathF.Min(NamePanel.Y0, texts.Min(t => t.Y) - 6),
                MathF.Max(NamePanel.X1, texts.Max(t => t.X + t.Value.Length * ScreenHook.GameSpaceAdvance) + 8),
                MathF.Max(NamePanel.Y1, texts.Max(t => t.Y) + 22));
        }
        else
            panel = s.Screen switch
            {
                CreateScreen.Class => ClassPanel,
                CreateScreen.Look => LookPanel,
                _ => PointsPanel,
            };
        v.PictureMax = At(512, 448);
        v.PanelMin = At(panel.Item1, panel.Item2);
        v.PanelMax = At(panel.Item3, panel.Item4);
        return true;
    }
}
