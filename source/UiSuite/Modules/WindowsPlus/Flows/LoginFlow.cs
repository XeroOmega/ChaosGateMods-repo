using System.Numerics;
using ChaosGate;
using UiMenu;

namespace WindowsPlus;

/// <summary>
/// The login box on Windows+, fed by the Main menu part's reading of it (<see cref="GameLogin.View"/>), over the game's
/// box: Players Online, the Username and Password rows (the password as random runes, one per character the game holds;
/// nothing else of it is known), the status line, and Login. Every click is one game step: a row the game hasn't
/// focused is one Up or Down (the game's own keys for its rows), Login is one Enter. Typing stays the game's: Windows+
/// windows never take the keyboard.
/// </summary>
internal sealed class LoginFlow
{
    public readonly ModularWindow Window = new("login", "LOGIN") { Screen = "Login", Opaque = true };
    private readonly LoginFields _fields = new("fields", Dock.Body);
    private readonly ActionList _commands = new("commands", Dock.Right) { Heading = "" };
    private const int VkUp = 0x26, VkDown = 0x28;

    public bool Up { get; private set; }

    /// <summary>Once a frame, before the window's frame: the modules for the box now. False: no login box up.</summary>
    public bool Update(double now)
    {
        var v = GameLogin.View;
        Up = GameLogin.Fresh(now);
        if (!Up)
            return false;
        Window.Anchor = v.Anchor;
        Window.Scale = Math.Clamp(v.Body / 16f * 0.75f, 0.5f, 6f);
        Window.Title = v.Reset ? "RESET PASSWORD" : "LOGIN";
        Window.Context = v.Players >= 0 ? "Players Online: " + v.Players : "";
        Window.Footer = v.Busy ? "Connecting..." : "Type in the lit row; click a row to move there";
        Window.Modules.Clear();

        _fields.View = v;
        _fields.Width = v.Size.X;
        _fields.Height = v.Size.Y;
        _fields.Pick = row => new KeyPress(row == 0 ? "Username" : "Password", () => v.PressNow(row == 0 ? VkUp : VkDown),
            () => GameLogin.Fresh(_now) && GameLogin.View.Focus != row && !GameLogin.View.Busy);
        Window.Modules.Add(_fields);

        _commands.Entries.Clear();
        _commands.Lit = -1;
        var label = v.Confirm ? "Confirm" : v.Reset ? "Reset" : "Login";
        _commands.Entries.Add(new Entry(label, new KeyPress(label, () => v.PressNow(v.ConfirmKey),
            () => GameLogin.Fresh(_now) && !GameLogin.View.Busy), Greyed: v.Busy));
        Window.Modules.Add(_commands);
        _now = now;
        return true;
    }

    private double _now;
}

/// <summary>The login box's two rows (label, field; the focused one lit, with a caret), and its status line under
/// them. A row the game hasn't focused is clickable (<see cref="Pick"/>).</summary>
internal sealed class LoginFields : IWindowModule
{
    public LoginFields(string id, Dock dock) => (Id, Dock) = (id, dock);

    public string Id { get; }
    public Dock Dock { get; }
    public bool Dims => false;
    public LoginPlusView View = new();
    /// <summary>The game's box width in pixels: the window reaches at least as wide, so it covers it.</summary>
    public float Width;
    /// <summary>The game's box height in pixels: the window reaches at least as low (its header and footer counted).</summary>
    public float Height;
    public Func<int, IGameAction> Pick = _ => null!;

    private float RowH(WindowContext c) => c.RowH(6f);

    private string Label(int row) => row == 0 ? "Username:" : View.Confirm ? "Confirm:" : View.Reset ? "New pass:" : "Password:";

    public LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var labels = MathF.Max(c.Measure(Label(0)).X, c.Measure(Label(1)).X);
        var w = MathF.Max(labels + 24f * c.S + 260f * c.S, Width * 0.72f);
        var h = 2 * RowH(c) + 8f * c.S + (View.Status.Length > 0 ? c.LineH + 6f * c.S : 0);
        // The game's box can't be hidden: the window covers it whole (its header, footer and padding about 3.6 lines).
        h = MathF.Max(h, Height - 3.6f * c.LineH);
        return new LayoutRequest(MathF.Min(w, offeredWidth), MathF.Min(w, offeredWidth), h);
    }

    public void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var s = c.S;
        var labels = MathF.Max(c.Measure(Label(0)).X, c.Measure(Label(1)).X);
        var fx = region.X + labels + 18f * s;
        var y = region.Y + 4f * s;
        for (var row = 0; row < 2; row++)
        {
            var rh = RowH(c);
            var field = new RectF(fx, y + 3f * s, region.R - fx - 4f * s, rh - 6f * s);
            var lit = row == View.Focus;
            var ls = c.Measure(Label(row));
            c.Text(new Vector2(fx - 10f * s - ls.X, field.Y + (field.H - c.Fs) * 0.5f), Label(row), lit ? c.Pal.TrimBright : c.Pal.Text);
            Draw.RectFilled(field.Min, field.Max, c.A(c.Pal.Plate, 0.95f), 4f * s);
            if (lit)
                c.LitRow(field);
            else if (hot == "Row" + row)
                c.HoverRow(field);
            Draw.Rect(field.Min, field.Max, c.A(lit ? c.Pal.TrimBright : c.Pal.Line), 4f * s, (lit ? 1.5f : 1f) * s);
            var x = field.X + 20f * s;
            var cy = field.Y + field.H * 0.5f;
            var end = x;
            if (row == 0)
            {
                if (View.User.Length > 0)
                {
                    c.Text(new Vector2(x, cy - c.Fs * 0.5f), View.User, c.Pal.Text);
                    end = x + c.Measure(View.User).X;
                }
            }
            else
            {
                // One random rune per character the game holds, kept inside the field.
                var gh = c.Fs * 0.72f;
                var gw = gh * 0.7f;
                var step = gw + gh * 0.4f;
                var n = Math.Min(View.Glyphs.Count, Math.Max(0, (int)((field.R - 12f * s - x) / step)));
                for (var i = 0; i < n; i++)
                    XeroMods.Glyphs.Rune(new Vector2(x + i * step, cy - gh * 0.5f), gw, gh, View.Glyphs[i], c.A(c.Pal.Text),
                        MathF.Max(1f, 1.6f * s));
                if (n > 0)
                    end = x + n * step - gh * 0.4f;
            }
            if (lit && !View.Busy && c.Now % 1.0 < 0.6)
                Draw.Line(new Vector2(end + 2f * s, cy - c.Fs * 0.45f), new Vector2(end + 2f * s, cy + c.Fs * 0.45f), c.A(c.Pal.TrimBright), 1.5f * s);
            if (!lit && !View.Busy)
                o.Slot("Row" + row, field, Pick(row), row == 0 ? "Username" : "Password");
            y += rh;
        }
        if (View.Status.Length > 0)
            c.Text(new Vector2(region.X + 8f * s, y + 6f * s), View.Status, c.Pal.Heading);
    }
}
