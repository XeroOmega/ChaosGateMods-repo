using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using ChaosGate;

namespace StatusLayout;

/// <summary>
/// Your status effects box, drawn by the plugin with the game's own icons: anywhere in the window, any size, rows or
/// columns, your order, and timers as numbers. It reads your status from the game's HUD and changes nothing in the game.
/// </summary>
internal sealed partial class Plugin : IModule
{
    /// <summary>Its readout on Mod Tools' Linked mods page (and the page Mod Tools has for it).</summary>
    private ModToolsLink? _diag;

    private const uint WM_MOUSEWHEEL = 0x20A;
    private const int VK_LBUTTON = 0x01, VK_SHIFT = 0x10;

    /// <summary>The game's 21 icon places, in its own order. Each shows the first bit if set, else the second
    /// (pairs share a place, such as a stat going down or up). The icon is the bit number.</summary>
    internal static readonly (int A, int B)[] Places =
    {
        (0, 0), (6, 6), (1, 1), (5, 5), (4, 4), (3, 3), (2, 22), (7, 23), (8, 24), (9, 25), (10, 26),
        (11, 27), (12, 28), (13, 29), (14, 30), (15, 31), (16, 32), (17, 33), (18, 34), (20, 20), (21, 21),
    };

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    private ModuleContext _ctx = null!;
    private Config _config = new();
    private GameData _data = null!;
    private ConditionIcons _icons = null!;
    private double _saveDue = -1;
    private readonly ConcurrentQueue<int> _wheel = new();
    private readonly TimerTrack?[] _tracks = new TimerTrack?[64];
    private double _lastLive = -1;
    private volatile bool _overBox;

    public bool HasSettings => true;

    public void Initialize(ModuleContext context)
    {
        _ctx = context;
        _config = context.LoadConfig<Config>();
        Normalize();
        _data = context.Hud.Acquire();
        _diag = new ModToolsLink("UiSuite", "UI Suite");
        _diag.Probe("Status Effects", "Status effects", () => new[] {
            $"client {_ctx.Game.ClientVersion}   reader: {_data.Status} ({_data.Hooks} hooks)   icons: {_icons.Status}",
            $"conditions 0x{_data.Conditions:X}   timers {(_data.TimersOn ? "on" : "off")}: {Convert.ToHexString(_data.Timers)}"});
        _icons = new ConditionIcons(context);
        context.WindowMessage += OnWindowMessage;
        context.Update += OnUpdate;
    }

    public void Dispose()
    {
        _diag?.Dispose();
        _ctx.WindowMessage -= OnWindowMessage;
        _ctx.Update -= OnUpdate;
        _ctx.Hud.Release();
        _icons.Dispose();
        if (_saveDue >= 0)
            Save();
    }

    private void Normalize()
    {
        var d = new Config();
        if (_config.Version < 2)
        {
            // 1.0 placed the game's own icons; its position and size don't carry over. Keep the arrangement.
            var old = _config;
            _config = new Config
            {
                FillColumns = old.FillColumns, GrowUp = old.GrowUp, GrowLeft = old.GrowLeft, Order = old.Order, Hidden = old.Hidden,
                Timers = old.Timers, TextScale = old.TextScale, MinTextSize = old.MinTextSize, TextPlace = old.TextPlace,
                MinutesSeconds = old.MinutesSeconds, WarnSeconds = old.WarnSeconds, TextColor = old.TextColor, WarnColor = old.WarnColor,
                PerLine = old.PerLine == 5 ? d.PerLine : old.PerLine,
            };
            Changed();
        }
        float F(float v, float def, float lo, float hi) => Math.Clamp(float.IsFinite(v) ? v : def, lo, hi);
        _config.X = F(_config.X, d.X, 0f, 1f);
        _config.Y = F(_config.Y, d.Y, 0f, 1f);
        _config.IconSize = F(_config.IconSize, d.IconSize, 8f, 256f);
        _config.Gap = F(_config.Gap, d.Gap, -32f, 128f);
        _config.PerLine = Math.Clamp(_config.PerLine, 1, Places.Length);
        _config.Opacity = F(_config.Opacity, 1f, 0.1f, 1f);
        _config.TextScale = F(_config.TextScale, d.TextScale, 0.2f, 1.5f);
        _config.MinTextSize = F(_config.MinTextSize, d.MinTextSize, 6f, 64f);
        _config.TextPlace = Math.Clamp(_config.TextPlace, 0, 2);
        _config.WarnSeconds = Math.Clamp(_config.WarnSeconds, 0, 60);
        _config.TextColor = Rgb(_config.TextColor, d.TextColor);
        _config.WarnColor = Rgb(_config.WarnColor, d.WarnColor);
        _config.BarColor = Rgb(_config.BarColor, d.BarColor);
        if (!Enum.IsDefined(_config.Timers))
            _config.Timers = TimerMode.Numbers;
        var order = (_config.Order ?? Array.Empty<int>()).Where(i => i >= 0 && i < Places.Length).Distinct().ToList();
        order.AddRange(Enumerable.Range(0, Places.Length).Where(i => !order.Contains(i)));
        _config.Order = order.ToArray();
        _config.Hidden = (_config.Hidden ?? Array.Empty<int>()).Where(i => i >= 0 && i < Places.Length).Distinct().ToArray();
        _config.Version = 2;
    }

    private static float[] Rgb(float[]? v, float[] fallback) =>
        v is { Length: 3 } && v.All(float.IsFinite) ? v.Select(x => Math.Clamp(x, 0f, 1f)).ToArray() : fallback.ToArray();

    internal void Changed() => _saveDue = _ctx.Game.Time + 1.0;

    private void Save()
    {
        _saveDue = -1;
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) { _ctx.Log.Error(ex, "settings could not be saved"); }
    }

    // ---- Window thread --------------------------------------------------------------------------------------------

    private void OnWindowMessage(WindowMessage m)
    {
        if (m.Msg == WM_MOUSEWHEEL && _editing && _overBox)
        {
            _wheel.Enqueue((short)((m.WParam >> 16) & 0xFFFF));
            m.Handled = true;
        }
    }

    // ---- Render thread --------------------------------------------------------------------------------------------

    private void OnUpdate()
    {
        var now = _ctx.Game.Time;
        // UI Suite polls the shared HUD reader once a frame, before this.
        if (_data.Live)
        {
            _lastLive = now;
            for (var bit = GameData.FirstTimed; bit <= GameData.LastTimed; bit++)
            {
                var t = _data.Timer(bit);
                var on = ((_data.Conditions >> bit) & 1) != 0;
                if (t > 0 && on)
                    (_tracks[bit] ??= new TimerTrack()).Observe(t, now);
            }
        }
        if (_saveDue >= 0 && now >= _saveDue)
            Save();
    }

    /// <summary>Your status was read in the last moment (the HUD is up).</summary>
    private bool HudUp => _lastLive >= 0 && _ctx.Game.Time - _lastLive < 0.4;

    // ---- Layout ---------------------------------------------------------------------------------------------------

    /// <summary>The icon a place shows for these conditions, or -1.</summary>
    private static int BitFor(int place, ulong cond)
    {
        var (a, b) = Places[place];
        return ((cond >> a) & 1) != 0 ? a : ((cond >> b) & 1) != 0 ? b : -1;
    }

    /// <summary>Icons to draw, in order: (place, icon bit). While editing, every place shows (hidden ones last).</summary>
    private List<(int Place, int Bit, bool Hidden)> Shown()
    {
        var list = new List<(int, int, bool)>();
        var hidden = _config.Hidden;
        foreach (var p in _config.Order)
        {
            var isHidden = Array.IndexOf(hidden, p) >= 0;
            if (_editing)
            {
                var bit = BitFor(p, _data.Live || HudUp ? _data.Conditions : 0);
                if (!isHidden)
                    list.Add((p, bit >= 0 ? bit : Places[p].B, false));
            }
            else if (!isHidden && HudUp)
            {
                var bit = BitFor(p, _data.Conditions);
                if (bit >= 0)
                    list.Add((p, bit, false));
            }
        }
        if (_editing)
            foreach (var p in _config.Order)
                if (Array.IndexOf(hidden, p) >= 0)
                    list.Add((p, Places[p].B, true));
        return list;
    }

    /// <summary>The top-left corner of the n-th icon on screen.</summary>
    private Vector2 Cell(int n)
    {
        var c = _config;
        var step = c.IconSize + c.Gap;
        int along = n % c.PerLine, across = n / c.PerLine;
        var (col, row) = c.FillColumns ? (across, along) : (along, across);
        var origin = new Vector2(c.X, c.Y) * Ui.DisplaySize;
        return origin + new Vector2(col * step * (c.GrowLeft ? -1 : 1), row * step * (c.GrowUp ? -1 : 1));
    }

    // ---- Order ----------------------------------------------------------------------------------------------------

    internal void ResetLayout()
    {
        var d = new Config();
        _config.X = d.X;
        _config.Y = d.Y;
        _config.IconSize = d.IconSize;
        _config.Gap = d.Gap;
        _config.PerLine = d.PerLine;
        _config.FillColumns = d.FillColumns;
        _config.GrowUp = d.GrowUp;
        _config.GrowLeft = d.GrowLeft;
        _config.Order = d.Order;
        _config.Hidden = d.Hidden;
        Changed();
    }

    /// <summary>Moves a place earlier (-1) or later (+1) in the order.</summary>
    internal void MovePlace(int place, int by)
    {
        var order = _config.Order.ToList();
        var i = order.IndexOf(place);
        var j = Math.Clamp(i + by, 0, order.Count - 1);
        if (i < 0 || i == j)
            return;
        order.RemoveAt(i);
        order.Insert(j, place);
        _config.Order = order.ToArray();
        Changed();
    }

    internal void ToggleHidden(int place)
    {
        var h = _config.Hidden.ToList();
        if (!h.Remove(place))
            h.Add(place);
        _config.Hidden = h.ToArray();
        Changed();
    }

    internal bool IsActive(int place) => HudUp && BitFor(place, _data.Conditions) >= 0;
}
