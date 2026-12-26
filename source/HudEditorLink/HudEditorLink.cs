// HudEditorLink: drop this one file into your ChaosGate plugin to work with the HUD Layout Editor (1.4.0 or later).
// MIT licence. It needs nothing but .NET: everything goes through AppDomain data, so your plugin still loads and works
// unchanged when the editor isn't installed.
//
// What your plugin gets:
//   - Its window gets a box in the editor that the player can move, size, hide and lock, and your window really moves
//     there (clicks included), because your plugin places it itself with what Place() returns.
//   - Lock: while the player locks your window in the editor, Locked is true: stop your own dragging then.
//   - Game parts you hide (a chat, a prompt, a menu you replace): announce them with HidesGamePart(), and check
//     ShowGamePart() before you hide them, so the player can bring the game's own one back from the editor.
//
// Use:
//   var link = new HudEditorLink(context.Manifest.InternalName);               // once, in Initialize
//   var w = link.Window("My Window");                                            // once per window, same name as Ui.Begin
//   // every frame, before Ui.Begin:
//   var (pos, size, hidden) = w.Place(stockPos, stockSize);                       // your own place and size
//   if (!hidden) { Ui.SetNextWindowPos(pos, Cond.Always); Ui.SetNextWindowSize(size, Cond.Always); Ui.Begin("My Window", ...); }
//   if (!w.Locked) { /* allow your own dragging */ }
//   link.HidesGamePart("chat", "The game's chat");                               // while you hide it
//   bool hideIt = myOption && !link.ShowGamePart("chat");
//   link.Dispose();                                                              // in Dispose
//
// Window Control (a separate mod; optional): who draws each game window, when several mods can.
//   link.Offers("shop", "Shop", "My Mod: shop window");                          // while you can draw it here
//   if (link.MayDraw("shop", "Shop", myOption)) { /* draw it, hide the game's */ } // else let go this frame
//   link.State("Shop", "drawing");                                               // or "waiting", "not found: <why>"
// Without Window Control (or with no choice made for that window), MayDraw returns your own setting: nothing changes.
// The window ids are fixed strings shared by every mod: chat, prompt, menu, screens, charselect, shop, talk, helpbox,
// messagebar, choices, trade, treasure, grunty, exchange, gate, gateout, target, party, notify, login, keyboard,
// charcreate, bbs, ranking, guild (only ever added). Keys: WindowControl.Offers:<plugin> = string[] of
// "<window>|<part>|<label>"; WindowControl.Owner:<window> = "<plugin>/<part>", "game", or unset (set by Window
// Control); WindowControl.State:<plugin>/<part> = a state. Keys are only ever added, never changed.
using System.Numerics;

public sealed class HudEditorLink : IDisposable
{
    private readonly string _plugin;
    private readonly List<LinkedWindow> _windows = new();
    private readonly Dictionary<string, string> _parts = new();
    private readonly SortedDictionary<string, string> _offers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _states = new();

    public const string OffersPrefix = "WindowControl.Offers:", OwnerPrefix = "WindowControl.Owner:",
        StatePrefix = "WindowControl.State:", VersionKey = "WindowControl.Version";

    public HudEditorLink(string pluginInternalName) => _plugin = pluginInternalName;

    /// <summary>A window of yours, keyed "&lt;plugin&gt;/&lt;window name&gt;" in the editor (the name before any ## in Ui.Begin).</summary>
    public LinkedWindow Window(string windowName)
    {
        var w = new LinkedWindow(_plugin + "/" + windowName);
        _windows.Add(w);
        return w;
    }

    /// <summary>Say, every frame or whenever it changes, that you hide a part of the game (id is yours; label is shown
    /// in the editor's "Show hidden game parts" list). Pass null to stop.</summary>
    public void HidesGamePart(string id, string? label)
    {
        if (label == null)
            _parts.Remove(id);
        else
            _parts[id] = label;
        AppDomain.CurrentDomain.SetData("HudEditor.Vanilla:" + _plugin + "/" + id, label);
        AppDomain.CurrentDomain.SetData("HudEditor.Vanilla:" + _plugin, _parts.Keys.Select(k => _plugin + "/" + k).ToArray());
    }

    /// <summary>True while the player asked, in the editor, for the game's own part to show.</summary>
    public bool ShowGamePart(string id) => AppDomain.CurrentDomain.GetData("HudEditor.ShowVanilla:" + _plugin + "/" + id) is true;

    // ---- Window Control --------------------------------------------------------------------------------------------

    /// <summary>Say that <paramref name="part"/> of yours can draw game window <paramref name="window"/> here (only
    /// what was found in this client), with a label for Window Control's list. Pass null to take the offer back.</summary>
    public void Offers(string window, string part, string? label)
    {
        var key = window + "|" + part;
        if (label == null ? !_offers.Remove(key) : _offers.TryGetValue(key, out var was) && was == label)
            return;
        if (label != null)
            _offers[key] = label;
        AppDomain.CurrentDomain.SetData(OffersPrefix + _plugin,
            _offers.Count == 0 ? null : _offers.Select(o => o.Key + "|" + o.Value).ToArray());
    }

    /// <summary>Whether <paramref name="part"/> may draw <paramref name="window"/> (and hide the game's) this frame:
    /// your own setting while no choice is made for the window, true when the player picked this part in Window Control,
    /// false when they picked the game's own or another mod's. Check HudEditor's ShowGamePart too, as before.</summary>
    public bool MayDraw(string window, string part, bool ownSetting) => Decide(Owner(window), _plugin + "/" + part, ownSetting);

    /// <summary>The choice for <paramref name="window"/>: "&lt;plugin&gt;/&lt;part&gt;", "game", or null (none made).</summary>
    public static string? Owner(string window) =>
        AppDomain.CurrentDomain.GetData(OwnerPrefix + window) is string { Length: > 0 } o ? o : null;

    /// <summary>The rule MayDraw follows, for an owner (or null) and a part's "&lt;plugin&gt;/&lt;part&gt;".</summary>
    public static bool Decide(string? owner, string me, bool ownSetting) =>
        owner == null ? ownSetting : string.Equals(owner, me, StringComparison.OrdinalIgnoreCase);

    /// <summary>What <paramref name="part"/> is doing, for Window Control's list: "drawing", "waiting", or
    /// "not found: &lt;why&gt;". Null clears it.</summary>
    public void State(string part, string? state)
    {
        var key = StatePrefix + _plugin + "/" + part;
        if (AppDomain.CurrentDomain.GetData(key) as string == state)
            return;
        AppDomain.CurrentDomain.SetData(key, state);
        if (state == null)
            _states.Remove(key);
        else
            _states.Add(key);
    }

    public void Dispose()
    {
        if (_offers.Count > 0)
            AppDomain.CurrentDomain.SetData(OffersPrefix + _plugin, null);
        _offers.Clear();
        foreach (var key in _states)
            AppDomain.CurrentDomain.SetData(key, null);
        _states.Clear();
        foreach (var w in _windows)
            w.Clear();
        foreach (var id in _parts.Keys)
            AppDomain.CurrentDomain.SetData("HudEditor.Vanilla:" + _plugin + "/" + id, null);
        AppDomain.CurrentDomain.SetData("HudEditor.Vanilla:" + _plugin, null);
        _parts.Clear();
    }

    public sealed class LinkedWindow
    {
        public string Key { get; }
        internal LinkedWindow(string key) => Key = key;

        /// <summary>The player locked this window in the editor: don't let it be dragged.</summary>
        public bool Locked => AppDomain.CurrentDomain.GetData("HudEditor.Locked:" + Key) is true;

        /// <summary>Offset (pixels), scale and hidden as the editor has them; (0, 0), 1, false without the editor.</summary>
        public (Vector2 Offset, float Scale, bool Hidden) Move =>
            AppDomain.CurrentDomain.GetData("HudEditor.Move:" + Key) is float[] { Length: 4 } m && m.All(float.IsFinite)
                ? (new Vector2(m[0], m[1]), Math.Clamp(m[2], 0.25f, 4f), m[3] != 0)
                : (Vector2.Zero, 1f, false);

        /// <summary>Every frame: tells the editor where you would draw the window (window pixels), and returns where to
        /// draw it after the player's move.</summary>
        public (Vector2 Pos, Vector2 Size, bool Hidden) Place(Vector2 stockPos, Vector2 stockSize)
        {
            AppDomain.CurrentDomain.SetData("HudEditor.SelfPlaced:" + Key, new[] { stockPos.X, stockPos.Y, stockSize.X, stockSize.Y });
            var (offset, scale, hidden) = Move;
            return (stockPos + offset, stockSize * scale, hidden);
        }

        internal void Clear() => AppDomain.CurrentDomain.SetData("HudEditor.SelfPlaced:" + Key, null);
    }
}
