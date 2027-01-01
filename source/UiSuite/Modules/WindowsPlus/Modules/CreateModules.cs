using System.Numerics;
using ChaosGate;
using UiMenu;

namespace WindowsPlus;

/// <summary>
/// Character creation's walk: the game's Up / Down to a row, then its Left / Right to a choice in it, one press at a
/// time (the next once the last landed, or again after <see cref="Retry"/> when the game dropped it), then optionally
/// its confirm once. Gives up when the step changes under it (<c>valid</c>) or after <see cref="Timeout"/>.
/// <para>-1 for the row: no row walk (CLASS has one row); -1 for the value: no value walk (Done, Cancel).</para>
/// <para><c>passOk</c>: the value walk ends once the value has reached or passed the target in the direction it set off
/// (point allocation: one press may spend more than one point).</para>
/// </summary>
internal sealed class CreateWalk : IGameAction
{
    private const int VkLeft = 0x25, VkUp = 0x26, VkRight = 0x27, VkDown = 0x28;
    public const double Retry = 0.25, Timeout = 4.0;
    private readonly int _row, _value;
    private readonly Func<int> _rowNow, _valueNow;
    private readonly Func<int, bool> _pressNow;
    private readonly Func<bool> _confirm, _valid;
    private readonly Func<bool>? _available;
    private readonly bool _confirmToo;
    public bool PassOk;
    private int _dir;
    private double _startedAt, _pressedAt, _thereSince;
    private (int Row, int Value) _pressedFrom;

    public CreateWalk(string label, int row, int value, Func<int> rowNow, Func<int> valueNow, Func<int, bool> pressNow,
        Func<bool> confirm, Func<bool> valid, bool confirmToo, Func<bool>? available = null)
    {
        Label = label;
        (_row, _value, _rowNow, _valueNow, _pressNow, _confirm, _valid, _confirmToo, _available) =
            (row, value, rowNow, valueNow, pressNow, confirm, valid, confirmToo, available);
    }

    public string Label { get; }
    public ActionTier Tier => ActionTier.CursorConfirm;
    public bool Available => _available?.Invoke() ?? true;
    public string Outcome { get; private set; } = "";

    public void Start(double now)
    {
        _startedAt = now;
        _pressedAt = -10;
        _thereSince = -1;
        _pressedFrom = (int.MinValue, int.MinValue);
        _dir = 0;
        Outcome = "";
    }

    public bool Step(double now)
    {
        if (!_valid())
        {
            Outcome = "the step changed";
            return true;
        }
        if (now - _startedAt > Timeout)
        {
            Outcome = "walk timed out";
            return true;
        }
        var r = _rowNow();
        var v = _valueNow();
        if ((_row >= 0 && r < 0) || (_value >= 0 && v < 0))
            return false;
        int key;
        if (_row >= 0 && r != _row)
            key = r < _row ? VkDown : VkUp;
        else if (_value >= 0 && v != _value && !(PassOk && _dir != 0 && (_dir > 0 ? v >= _value : v <= _value)))
        {
            if (_dir == 0)
                _dir = v < _value ? 1 : -1;
            key = v < _value ? VkRight : VkLeft;
        }
        else
        {
            if (!_confirmToo)
            {
                Outcome = _pressedAt < 0 ? "already there" : "walked";
                return true;
            }
            // Confirmed once the game has shown its cursor there for a frame, with the mouse up (as CursorConfirm).
            if (_thereSince < 0)
                _thereSince = now;
            if (now - _thereSince < CursorConfirm.Hold || !MouseGate.Ready())
                return false;
            if (!_confirm())
                return false;
            Outcome = "walked, confirmed";
            return true;
        }
        _thereSince = -1;
        // The last press hasn't landed yet: wait for it, then press again (the game drops some).
        if ((r, v) == _pressedFrom && now - _pressedAt < Retry)
            return false;
        if (!MouseGate.Ready())
            return false;
        if (_pressNow(key))
            (_pressedFrom, _pressedAt) = ((r, v), now);
        return false;
    }
}

/// <summary>What the creation modules share: the view, and the walks and presses bound to the step they're made for.</summary>
internal abstract class CreateModule : IWindowModule
{
    protected CreateModule(string id, bool compact) => (Id, Compact) = (id, compact);

    public string Id { get; }
    public Dock Dock => Dock.Body;
    public bool Dims => false;
    /// <summary>Windows Basic's: laid out to the game's own panel for the step (smaller than Windows+' window).</summary>
    public bool Compact { get; }
    public double Now;
    /// <summary>Windows Basic's: the width the game's panel leaves for the module (screen pixels; 0: none), which its rows fill.</summary>
    public float PanelWidth;

    /// <summary>A compact module's width: the panel's, or what it needs when that is more.</summary>
    protected float Fill(float need) => Compact && PanelWidth > need ? PanelWidth : need;

    protected static CreatePlusView V => GameCreate.View;

    protected bool Same(CreateScreen screen) => GameCreate.Fresh(Now) && V.Screen == screen;

    protected CreateWalk Walk(string label, CreateScreen screen, int row, int value, Func<int> rowNow, Func<int> valueNow,
        bool confirm, Func<bool>? available = null) =>
        new(label, row, value, rowNow, valueNow, vk => V.PressNow(vk), () => V.PressNow(V.ConfirmKey), () => Same(screen), confirm,
            available);

    protected KeyPress Key(string label, CreateScreen screen, int vk, Func<bool>? available = null) =>
        new(label, () => V.PressNow(vk), () => Same(screen) && (available?.Invoke() ?? true));

    public abstract LayoutRequest Measure(WindowContext c, float offeredWidth);
    public abstract void Render(WindowContext c, RectF region, ModuleOutput o, string? hot);

    /// <summary>A chip (a choice in a row): lit when it is the game's choice, its rim when hovered; a slot.</summary>
    protected static void Chip(WindowContext c, ModuleOutput o, string id, RectF r, string label, bool lit, string? hot,
        IGameAction action, Vector4? fill = null)
    {
        var hov = hot == id;
        if (fill is { } f)
        {
            Draw.RectFilled(r.Min, r.Max, c.A(f), 4f * c.S);
            Draw.Rect(r.Min, r.Max, c.A(lit ? c.Pal.TrimBright : hov ? c.Pal.Trim : c.Pal.Line, lit || hov ? 1f : 0.6f), 4f * c.S,
                (lit ? 2.5f : 1f) * c.S);
        }
        else if (lit)
        {
            c.LitRow(r);
            var ts = c.Measure(label);
            c.Text(r.Min + (r.Size - ts) / 2, label, c.Pal.Text);
        }
        else
            c.Button(r, label, hov, action.Available, c.Fs);
        o.Slot(id, r, action, action.Label);
    }

    /// <summary>The model turn's buttons, "&lt; Turn" and "Turn &gt;", ending at <paramref name="right"/>: each click turns
    /// the model an eighth of a turn (A / D turn it smoothly). Nothing while it can't be turned; the width used (0 then).</summary>
    protected static float TurnButtons(WindowContext c, ModuleOutput o, string? hot, float right, float y, float h)
    {
        if (!GameCreate.TurnOn)
            return 0;
        var w = c.Measure("Turn >").X + 16f * c.S;
        var gap = 4f * c.S;
        Chip(c, o, "TurnLeft", new RectF(right - 2 * w - gap, y, w, h), "< Turn", false, hot,
            new LocalAction("Turn the model left", () => GameCreate.TurnNudge -= MathF.PI / 4f, () => GameCreate.TurnOn));
        Chip(c, o, "TurnRight", new RectF(right - w, y, w, h), "Turn >", false, hot,
            new LocalAction("Turn the model right", () => GameCreate.TurnNudge += MathF.PI / 4f, () => GameCreate.TurnOn));
        return 2 * w + gap + 8f * c.S;
    }
}

/// <summary>Class (CLASS): the lit class and its description; Windows+ shows all six as a 3 x 2 grid in the game's
/// hexagon order (a click walks the game's cursor to one; a list was too tall for the room under the hexagons),
/// Windows Basic's bar has &lt; &gt; (one Left / Right each); Choose is the game's confirm.</summary>
internal sealed class ClassModule : CreateModule
{
    public ClassModule(bool compact) : base("class", compact) { }

    private static int Lit() => V.Class;

    public override LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var line = c.RowH(2f);
        if (Compact)
            return new LayoutRequest(260f * c.S, Fill(MathF.Min(offeredWidth, 620f * c.S)), line);
        var col = CreateNames.Classes.Max(n => c.Measure(n).X) + 28f * c.S;
        var w = MathF.Max(3 * col + 16f * c.S, 420f * c.S);
        return new LayoutRequest(w, Math.Max(w, MathF.Min(offeredWidth, 620f * c.S)), 2 * (line - 2f * c.S) + 2 * c.LineH + line);
    }

    public override void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var choose = Key("Choose", CreateScreen.Class, V.ConfirmKey, () => V.Class >= 0);
        var bh = c.RowH(2f) - 6f * c.S;
        var bw = c.Measure("Choose").X + 24f * c.S;
        if (Compact)
        {
            var y = region.Y + 3f * c.S;
            var aw = bh * 1.1f;
            Chip(c, o, "Prev", new RectF(region.X, y, aw, bh), "<", false, hot,
                Key("Previous class", CreateScreen.Class, 0x25));
            var next = new RectF(region.X + region.W - bw - aw - 8f * c.S, y, aw, bh);
            Chip(c, o, "Next", next, ">", false, hot, Key("Next class", CreateScreen.Class, 0x27));
            Chip(c, o, "Choose", new RectF(region.X + region.W - bw, y, bw, bh), "Choose", false, hot, choose);
            var text = V.ClassLine.Length > 0 ? V.ClassLine : V.Class >= 0 ? CreateNames.Classes[V.Class] : "";
            var room = next.X - (region.X + aw) - 16f * c.S;
            var lines = c.Wrap(text, room);
            var ty = y + (bh - lines.Count * c.LineH) / 2;
            foreach (var l in lines.Take(2))
            {
                c.Text(new Vector2(region.X + aw + 8f * c.S + (room - c.Measure(l).X) / 2, ty), l, c.Pal.Text);
                ty += c.LineH;
            }
            return;
        }
        var gap = 6f * c.S;
        var cw = (region.W - 2 * gap) / 3;
        var ry = region.Y;
        for (var i = 0; i < CreateNames.Classes.Length; i++)
        {
            var r = new RectF(region.X + (i % 3) * (cw + gap), ry + (i / 3) * (bh + 4f * c.S), cw, bh);
            var k = i;
            Chip(c, o, "Class" + i, r, CreateNames.Classes[i], i == V.Class, hot,
                Walk(CreateNames.Classes[i], CreateScreen.Class, -1, k, () => 0, Lit, false));
        }
        ry += 2 * (bh + 4f * c.S) + 2f * c.S;
        var cb = new RectF(region.X + region.W - bw, region.Y + region.H - bh, bw, bh);
        foreach (var l in c.Wrap(V.ClassLine, cb.X - region.X - 12f * c.S).Take(2))
        {
            c.Text(new Vector2(region.X + 6f * c.S, ry), l, c.Pal.TextDim);
            ry += c.LineH;
        }
        Chip(c, o, "Choose", cb, "Choose", false, hot, choose);
    }
}

/// <summary>Character Edit 1 (CHARACTER EDIT): Type A-H, Color (six swatches), Height T / A / S, Width B / N / S as rows of
/// chips, the game's choices lit, its row marked; a chip walks the game's cursor to its row and choice; Done walks to
/// Done and confirms.</summary>
internal sealed class LookModule : CreateModule
{
    public LookModule(bool compact) : base("look", compact) { }

    private static int Row() => V.LookRow;

    public override LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var chip = c.RowH(2f);
        var label = CreateNames.LookRows.Max(n => c.Measure(n).X) + 26f * c.S;
        var w = label + CreateNames.Types.Length * (chip + 4f * c.S);
        return new LayoutRequest(w, w, 5 * (chip + 6f * c.S) + c.LineH * (Compact ? 0f : 1f));
    }

    public override void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var chip = c.RowH(2f);
        var gap = 4f * c.S;
        var labelW = CreateNames.LookRows.Max(n => c.Measure(n).X) + 26f * c.S;
        var y = region.Y;
        for (var row = 1; row <= 4; row++)
        {
            var name = CreateNames.LookRows[row - 1];
            var rr = new RectF(region.X, y, labelW - 6f * c.S, chip);
            if (V.LookRow == row)
                c.LitRow(rr);
            c.Text(new Vector2(rr.X + 18f * c.S, y + (chip - c.Fs) / 2), name, c.Pal.Text);
            var (labels, now) = row switch
            {
                1 => (CreateNames.Types, V.Type),
                2 => (CreateNames.Colors, V.Color),
                3 => (CreateNames.Heights, V.Height),
                _ => (CreateNames.Widths, V.Width),
            };
            var x = region.X + labelW;
            for (var k = 0; k < labels.Length; k++)
            {
                var r = new RectF(x, y, chip, chip);
                var rowK = row;
                var kk = k;
                Func<int> value = rowK switch { 1 => () => V.Type, 2 => () => V.Color, 3 => () => V.Height, _ => () => V.Width };
                var label = row switch
                {
                    2 => CreateNames.Colors[k],
                    3 => CreateNames.HeightNames[k],
                    4 => CreateNames.WidthNames[k],
                    _ => "Type " + CreateNames.Types[k],
                };
                Chip(c, o, $"L{row}.{k}", r, row == 2 ? "" : labels[k], k == now, hot,
                    Walk(label, CreateScreen.Look, rowK, kk, Row, value, false), row == 2 ? CreateNames.ColorSwatches[k] : null);
                x += chip + gap;
            }
            y += chip + 6f * c.S;
        }
        var dw = c.Measure("Done").X + 40f * c.S;
        var dr = new RectF(region.X + labelW, y, dw, chip);
        if (V.LookRow == 5)
            c.LitRow(new RectF(region.X, y, labelW - 6f * c.S, chip));
        Chip(c, o, "Done", dr, "Done", false, hot, Walk("Done", CreateScreen.Look, 5, -1, Row, () => 0, true));
        TurnButtons(c, o, hot, region.X + region.W, y, chip);
        if (!Compact && V.Height >= 0 && V.Width >= 0)
            c.Text(new Vector2(region.X + 6f * c.S, y + chip + 4f * c.S),
                $"{CreateNames.HeightNames[V.Height]}, {CreateNames.WidthNames[V.Width]}", c.Pal.TextDim, c.Fs * 0.85f);
    }
}

/// <summary>Character Edit 2 (point allocation): points left, each stat with its value (the game's) and the points put
/// in, - / + (walk to its row, one Left / Right), Done / Cancel (walk and confirm).</summary>
internal sealed class PointsModule : CreateModule
{
    public PointsModule(bool compact) : base("points", compact) { }

    private static int Row() => V.PointsRow;

    public override LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var rh = c.RowH(1f);
        var w = c.Measure("M. Atk").X + c.Measure("888").X + c.Measure("+88").X + 2 * rh + 90f * c.S;
        // Windows Basic's: points left in the header (the game's panel has room for its rows only).
        return new LayoutRequest(w, Fill(MathF.Max(w, 280f * c.S)), ((Compact ? 0 : 1) + 8 + 2) * rh + (Compact ? 4f : 8f) * c.S);
    }

    public override void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var rh = c.RowH(1f);
        var y = region.Y;
        if (!Compact)
        {
            c.Text(new Vector2(region.X + 6f * c.S, y + (rh - c.Fs) / 2), "Points", c.Pal.Heading);
            c.TextRight(region.X + region.W - 6f * c.S, y + (rh - c.Fs) / 2, V.Points >= 0 ? V.Points.ToString() : "?", c.Pal.Text);
            y += rh + 4f * c.S;
        }
        var bw = rh - 4f * c.S;
        for (var i = 0; i < 8; i++)
        {
            var r = new RectF(region.X, y, region.W, rh - 2 * c.S);
            var id = "Stat" + i;
            if (V.PointsRow == i)
                c.LitRow(r);
            else if (hot == id)
                c.HoverRow(r);
            var ty = r.Y + (r.H - c.Fs) / 2;
            c.Text(new Vector2(r.X + 20f * c.S, ty), CreateNames.Stats[i], c.Pal.Text);
            var minus = new RectF(r.X + r.W - 2 * bw - 6f * c.S, r.Y + 1f * c.S, bw, bw);
            var plus = new RectF(r.X + r.W - bw - 2f * c.S, r.Y + 1f * c.S, bw, bw);
            var valueRight = minus.X - 10f * c.S;
            if (V.Added[i] > 0)
            {
                var add = "+" + V.Added[i];
                c.TextRight(valueRight, ty, add, c.Pal.Heading);
                valueRight -= c.Measure(add).X + 8f * c.S;
            }
            c.TextRight(valueRight, ty, V.StatValues[i], c.Pal.Text);
            var k = i;
            o.Slot(id, new RectF(r.X, r.Y, minus.X - r.X - 4f * c.S, r.H),
                Walk(CreateNames.Stats[i], CreateScreen.Points, k, -1, Row, () => 0, false), CreateNames.Stats[i]);
            // One point a click: the stat's points put in (the game's count), one more or one less than now.
            var less = Walk(CreateNames.Stats[i] + " -", CreateScreen.Points, k, V.Added[k] - 1, Row, () => V.Added[k], false,
                () => V.Added[k] > 0);
            var more = Walk(CreateNames.Stats[i] + " +", CreateScreen.Points, k, V.Added[k] + 1, Row, () => V.Added[k], false,
                () => V.Points > 0 && V.Added[k] >= 0);
            less.PassOk = more.PassOk = true;
            Chip(c, o, id + "-", minus, "-", false, hot, less);
            Chip(c, o, id + "+", plus, "+", false, hot, more);
            y += rh;
        }
        y += 4f * c.S;
        // The turn buttons at the Done row's right end; Done's row stops short of them.
        var turnW = TurnButtons(c, o, hot, region.X + region.W, y, rh - 2 * c.S);
        foreach (var (row, label) in new[] { (8, "Done"), (9, "Cancel") })
        {
            var r = new RectF(region.X, y, region.W - (row == 8 ? turnW : 0), rh - 2 * c.S);
            var id = label;
            if (V.PointsRow == row)
                c.LitRow(r);
            else if (hot == id)
                c.HoverRow(r);
            c.Text(new Vector2(r.X + 20f * c.S, r.Y + (r.H - c.Fs) / 2), label, c.Pal.Text);
            o.Slot(id, r, Walk(label, CreateScreen.Points, row, -1, Row, () => 0, true), label);
            y += rh;
        }
    }
}

/// <summary>Name: the name typed so far (the game's field; type on your keyboard as always) with a caret after it,
/// blinking as the game's, and the field's hint; OK is the game's confirm (its own check of the name follows).</summary>
internal sealed class NameModule : CreateModule
{
    public NameModule(bool compact) : base("name", compact) { }

    public override LayoutRequest Measure(WindowContext c, float offeredWidth)
    {
        var w = MathF.Max(c.Measure(new string('W', 16)).X + 40f * c.S, c.Measure(V.NameHint).X + 20f * c.S);
        var h = c.RowH(4f) + (V.NameHint.Length > 0 ? c.LineH : 0) + (Compact ? 0 : c.RowH(2f) + 4f * c.S);
        return new LayoutRequest(w, w, h);
    }

    public override void Render(WindowContext c, RectF region, ModuleOutput o, string? hot)
    {
        var fh = c.RowH(4f);
        var field = new RectF(region.X, region.Y, region.W, fh);
        Draw.RectFilled(field.Min, field.Max, c.A(c.Pal.Plate, 1f), 4f * c.S);
        Draw.Rect(field.Min, field.Max, c.A(c.Pal.Trim), 4f * c.S, 1.25f * c.S);
        var tx = field.X + 10f * c.S;
        var ty = field.Y + (fh - c.Fs) / 2;
        c.Text(new Vector2(tx, ty), V.Name, c.Pal.Text);
        // The caret after the name as the HD font draws it (the game's sits by its own fixed-width font): about 0.6 s on,
        // 0.6 s off.
        if ((Now / 0.6) % 2 < 1)
        {
            var cx = tx + c.Measure(V.Name).X + 2f * c.S;
            Draw.Line(new Vector2(cx, ty), new Vector2(cx, ty + c.Fs), c.A(c.Pal.TrimBright), 2f * c.S);
        }
        var y = field.Y + fh + 2f * c.S;
        if (V.NameHint.Length > 0)
        {
            c.Text(new Vector2(region.X + 6f * c.S, y), V.NameHint, c.Pal.TextDim, c.Fs * 0.85f);
            y += c.LineH;
        }
        if (Compact)
            return;
        var bh = c.RowH(2f) - 4f * c.S;
        var bw = c.Measure("OK").X + 40f * c.S;
        Chip(c, o, "OK", new RectF(region.X + region.W - bw, y + 4f * c.S, bw, bh), "OK", false, hot,
            Key("OK", CreateScreen.Name, V.ConfirmKey, () => V.Name.Length > 0 && V.Question.Length == 0));
    }
}
