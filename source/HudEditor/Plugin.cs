using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using ChaosGate;
using HudEditor.Lookalike;
using XeroMods;

namespace HudEditor;

public sealed partial class Plugin : IChaosPlugin
{
    private const uint WM_KEYDOWN = 0x100, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_RBUTTONDOWN = 0x204,
        WM_MOUSEWHEEL = 0x20A;
    private const int VK_F7 = 0x76, VK_CONTROL = 0x11, VK_SHIFT = 0x10;
    private const float MinScale = 0.25f, MaxScale = 4f, Handle = 9f, SnapDistance = 8f;

    [LibraryImport("user32.dll")]
    private static partial short GetKeyState(int key);

    private PluginContext _ctx = null!;
    private Config _config = new();
    private double _saveDue = -1;
    private bool _dirty = true;

    // Edit mode, shown over the game; switched in the settings window or with Ctrl+F7.
    private bool _editing;
    // While editing or the settings are open, every piece is sent so DrawnGroups and StockRect cover them all;
    // otherwise only changed ones, so the overlay's HUD hooks stay idle with nothing moved (and Virtual Hitboxes,
    // when it asks for the game's HUD boxes, gets them all).
    private bool _allPieces;
    private double _settingsSeen = double.NegativeInfinity;
    // Index of each piece in the groups last sent to the overlay, or -1 (not sent: not moved).
    private int[] _groupOf = Array.Empty<int>();
    private CompanionCommands _commands = null!;
    private const string EditorName = "HudEditor";
    private volatile bool _toggleRequested;
    private readonly ConcurrentQueue<(uint Msg, int Wheel)> _mouse = new();
    private bool _backdropHovered;
    private Vector2 _toolbarMin, _toolbarMax;
    private string? _selected;
    private Drag _drag;
    private readonly Stack<string> _undo = new();
    private HudRect? _highlight;

    private enum DragKind { None, Move, Corner }

    private struct Drag
    {
        public DragKind Kind;
        public string Id;
        public int Corner;
        public Vector2 StartMouse, StartOffset;
        public float StartScale;
        public Vector2 Fixed;
    }

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        UiSuite.SuiteTextures.Open();
        _ctx = context;
        // The HUD hooks from the next game start (ChaosGate 0.8.37 asks for them; 0.8.36 Core Pack files have them on and
        // no such call, so it is looked up rather than linked).
        context.GetType().GetMethod("RequestHudLayout")?.Invoke(context, new object[] { true });
        _config = context.LoadConfig<Config>();
        _commands = new CompanionCommands(context.ConfigDirectory);
        Normalize();
        _stateFile = Path.GetFullPath(Path.Combine(context.ConfigDirectory, "..", "..", "plugins.json"));
        ReadEnabled();
        context.WindowMessage += OnWindowMessage;
        context.Update += OnUpdate;
        UpdateHitboxes();
        _windowLink = new HudEditorLink(context.Manifest.InternalName);
    }

    // ---- Window Control (a separate mod): the game windows the game-look copies can draw, and what they do now ----

    private HudEditorLink? _windowLink;
    private double _windowsAt = -10;

    private void PublishWindows()
    {
        if (_windowLink is not { } link || _ctx.Game.Time - _windowsAt < 0.5)
            return;
        _windowsAt = _ctx.Game.Time;
        const string off = "off (its own setting)";
        string Look(string? status) => status == null ? off
            : status.StartsWith("drawing", StringComparison.Ordinal) ? "drawing" : "waiting: " + status;
        string Chosen(string window, bool may, bool own) =>
            may ? "" : HudEditorLink.Owner(window) is { } o ? "off (Window Control: " + (o == "game" ? "the game's own" : o) + ")" : own ? "off" : off;
        var look = LookWindowsNow ? Look(_look?.Status ?? "starting") : Chosen("menu", false, _config.LookWindows);
        link.Offers("menu", "LookMenu", "HUD Layout Editor: game-look main menu");
        link.State("LookMenu", look);
        link.Offers("screens", "LookScreens", "HUD Layout Editor: game-look screens");
        link.State("LookScreens", look);
        link.Offers("chat", "LookChat", "HUD Layout Editor: game-look chat copy");
        link.State("LookChat", !LookChatNow ? Chosen("chat", false, _config.LookChat)
            : OtherChat ? "waiting: UI Suite's chat box reads the game's chat"
            : Look(_chatCopy?.Status ?? "starting"));
    }

    public void Dispose()
    {
        XeroMods.ModLink.HookList.Clear("HudEditor");
        AppDomain.CurrentDomain.SetData(PieceMovesKey, null);
        StopHitboxes();
        _windowLink?.Dispose();
        _windowLink = null;
        _window?.Dispose();
        _ctx.WindowMessage -= OnWindowMessage;
        _ctx.Update -= OnUpdate;
        _look?.Dispose();
        _look = null;
        _chatCopy?.Dispose();
        _chatCopy = null;
        // Last: textures a worker finished just as their owner closed (menu icons, portraits).
        UiSuite.SuiteTextures.ReleaseAll();
        if (_saveDue >= 0)
            Save();
        HudLayout.Clear();
        ClearPublishedForOthers();
        XeroInput.LeaveEditor(EditorName);
        XeroInput.RemoveWindows(EditorName + "/");
        AppDomain.CurrentDomain.SetData(PiecesKey, null);
        AppDomain.CurrentDomain.SetData(PieceNamesKey, null);
        foreach (var key in _published)
            AppDomain.CurrentDomain.SetData(MovePrefix + key, null);
        _published.Clear();
    }

    // Self-placed panels: a plugin that draws its window where the editor says, so clicks follow it, publishes its stock
    // rect (window pixels, float[4] x, y, w, h) under SelfPlacedPrefix + key every frame; the editor answers with
    // float[4] offsetX, offsetY, scale, hidden (1 or 0) under MovePrefix + key and leaves the key out of SetPanels.
    private const string SelfPlacedPrefix = "HudEditor.SelfPlaced:", MovePrefix = "HudEditor.Move:";
    // A window whose shape changes (the chat box collapsed, at three lines, growing on a new line) may also publish, under
    // ShapePrefix + key, the part of its stock rect it shows now: float[4] x, y, w, h from the stock rect's top-left, before
    // the editor's scale. The editor's box is drawn, grabbed and snapped as shown; the move stays the full rect's.
    private const string ShapePrefix = "HudEditor.Shape:";

    private static (Vector2 Off, Vector2 Size)? Shape(string key) =>
        AppDomain.CurrentDomain.GetData(ShapePrefix + key) is float[] { Length: 4 } r
        && float.IsFinite(r[0]) && float.IsFinite(r[1]) && float.IsFinite(r[2]) && float.IsFinite(r[3]) && r[2] > 1 && r[3] > 1
            ? (new Vector2(r[0], r[1]), new Vector2(r[2], r[3])) : null;
    private readonly HashSet<string> _published = new();

    /// <summary>A plugin's window or loose drawing that must stay where the plugin draws it (it follows other things):
    /// the plugin sets HudEditor.Fixed:&lt;plugin&gt;/&lt;window&gt; (or &lt;plugin&gt;/#overlay) to true. Not listed, never moved.</summary>
    private const string FixedPrefix = "HudEditor.Fixed:";
    private int _fixedMoved = -1;

    /// <summary>True when the number of moved panels that are fixed changed: a plugin marked a window fixed after the
    /// last Apply (UI Suite's character select card, the first time it's drawn), and its saved move has to come off.</summary>
    private bool FixedChanged()
    {
        var n = 0;
        foreach (var p in _config.Panels)
            if ((p.OffsetX != 0 || p.OffsetY != 0 || p.Scale != 1 || p.Hidden) && Fixed(p.Key))
                n++;
        if (n == _fixedMoved)
            return false;
        _fixedMoved = n;
        return true;
    }

    private static bool Fixed(string key) => AppDomain.CurrentDomain.GetData(FixedPrefix + key) is true || SettingsWindow(key) || SharpOverlay(key);

    /// <summary>A Xero mod's settings window (the shared "Xero's Mods" one, Mod Tools' own, or either minimized bar:
    /// ids "###&lt;id&gt;-settings" and "###&lt;id&gt;-settings-bar"). They are dragged by their caption already; moving
    /// their drawing here would leave ImGui taking their clicks at the old place.</summary>
    private static bool SettingsWindow(string key)
    {
        var id = key.LastIndexOf("###", StringComparison.Ordinal);
        return id >= 0 && (key.EndsWith("-settings", StringComparison.Ordinal) || key.EndsWith("-settings-bar", StringComparison.Ordinal));
    }

    private static float[]? SelfPlaced(string key) =>
        AppDomain.CurrentDomain.GetData(SelfPlacedPrefix + key) is float[] { Length: 4 } r
        && float.IsFinite(r[0]) && float.IsFinite(r[1]) && float.IsFinite(r[2]) && float.IsFinite(r[3]) && r[2] > 0 && r[3] > 0 ? r : null;

    /// <summary>A moved window is drawn on screen: a move that would put it past an edge (the plugin made it bigger, or
    /// places it elsewhere now) draws it pulled back in. Only the drawing: the setting keeps the player's move, so the
    /// window goes back where it was once there is room again. A window bigger than the screen keeps its top-left corner
    /// on screen.</summary>
    private readonly HashSet<string> _toldOffScreen = new();

    private Vector2 KeepOnScreen(PanelSetting p, float[] stock)
    {
        var screen = Ui.DisplaySize;
        var move = new Vector2(p.OffsetX, p.OffsetY);
        if (p.Hidden || screen.X < 64 || screen.Y < 64)
            return move;
        var size = new Vector2(stock[2], stock[3]) * p.Scale;
        var x = Math.Clamp(stock[0] + p.OffsetX, 0, Math.Max(0, screen.X - size.X));
        var y = Math.Clamp(stock[1] + p.OffsetY, 0, Math.Max(0, screen.Y - size.Y));
        var drawn = new Vector2(x - stock[0], y - stock[1]);
        if (Vector2.Distance(drawn, move) < 0.5f)
            return move;
        // Logged once per window (a drag past the edge would otherwise log every frame).
        if (_toldOffScreen.Add(p.Key))
            _ctx.Log.Info($"{p.Key}: its move would put it off screen at {screen.X:0}x{screen.Y:0}; drawn pulled back in ({p.OffsetX:0},{p.OffsetY:0} -> {drawn.X:0},{drawn.Y:0}), the setting kept");
        return drawn;
    }

    // ---- Window moves for every screen size (config version 5) -----------------------------------------------------

    /// <summary>The move each window was given last (by <see cref="Resolve"/> or kept from the config): a move that
    /// differs from it was made by the player (a drag, the wheel, a reset), and sets the window's place anew.</summary>
    private readonly Dictionary<string, (Vector2 Offset, float Scale)> _resolved = new();
    /// <summary>Where each plugin had its window at this screen size, by how often (a window that opens or animates passes
    /// other places for a moment; the move follows the place it rests at).</summary>
    private readonly Dictionary<string, Dictionary<(int, int), int>> _stockSeen = new();
    private Vector2 _resolvedScreen;
    /// <summary>Frames the screen has kept its size. Right after a change the plugins' places are still the old size's
    /// (they are drawn after this runs), and while the game's window is being resized every frame is another size: the
    /// moves wait until the size holds for <see cref="SettleFrames"/> frames, so no window jumps for a frame.</summary>
    private int _screenSteady;
    private Vector2 _loggedScreen;
    private int _sizeChanges;
    private const int SettleFrames = 2;
    private readonly Dictionary<string, DrawnPanel> _drawnBuf = new();
    /// <summary>An older config's pixel moves wait for the first frame that knows the screen's size.</summary>
    private bool _migratePixels;

    /// <summary>Once a frame: each moved window's pixel move for this screen size, from its place; and a move the player
    /// just made becomes the window's place.</summary>
    private void Resolve()
    {
        var screen = Ui.DisplaySize;
        if (screen.X < 64 || screen.Y < 64)
            return;
        if (screen != _resolvedScreen)
        {
            _resolvedScreen = screen;
            _screenSteady = 0;
            _stockSeen.Clear();
            _toldOffScreen.Clear();
            _sizeChanges++;
            return;
        }
        if (_screenSteady < SettleFrames)
        {
            if (++_screenSteady < SettleFrames)
                return;
            // Settled: logged once per resize (a drag of the window's edge passes many sizes).
            if (_loggedScreen.X > 0 && _loggedScreen != screen)
                _ctx.Log.Info($"screen size {_loggedScreen.X:0}x{_loggedScreen.Y:0} -> {screen.X:0}x{screen.Y:0}"
                    + (_sizeChanges > 1 ? $" (through {_sizeChanges - 1} sizes in between)" : "") + ": window moves follow");
            _loggedScreen = screen;
            _sizeChanges = 0;
        }
        if (_migratePixels)
        {
            _migratePixels = false;
            var n = MigratePixels(_config.Panels, screen) + _config.Presets.Sum(pr => MigratePixels(pr.Panels, screen));
            if (n > 0)
                _ctx.Log.Info($"{n} window moves made at {screen.X:0}x{screen.Y:0} now fit every screen size");
            _saveDue = _ctx.Game.Time + 1;
        }
        Dictionary<string, DrawnPanel>? drawn = null;
        foreach (var p in _config.Panels)
        {
            Vector2 stock, size;
            Vector2? pivot = null;
            if (SelfPlaced(p.Key) is { } r)
                (stock, size) = (new Vector2(r[0], r[1]), new Vector2(r[2], r[3]));
            else
            {
                if (drawn == null)
                {
                    drawn = _drawnBuf;
                    drawn.Clear();
                    foreach (var d in HudLayout.DrawnPanels())
                        drawn[d.Key] = d;
                }
                if (!drawn.TryGetValue(p.Key, out var dp) || dp.Size.X < 2 || dp.Size.Y < 2)
                    continue;
                (stock, size, pivot) = (dp.Pos, dp.Size, dp.Anchor);
            }
            stock = UsualStock(p.Key, stock);
            var now = (Offset: new Vector2(p.OffsetX, p.OffsetY), p.Scale);
            Vector2 Centre(Vector2 offset)
            {
                var a = pivot ?? stock;
                return a + offset + (stock - a) * p.Scale + size * p.Scale / 2;
            }
            if (_resolved.TryGetValue(p.Key, out var last) && (Vector2.Distance(last.Offset, now.Offset) > 0.01f || last.Scale != now.Scale))
            {
                // The player moved or sized it: its place from here. Dragged, it takes the anchor it was dropped near;
                // sized, it keeps the one it had.
                var moving = _drag.Kind == DragKind.Move && _drag.Id == "panel:" + p.Key;
                p.Place = now.Offset == Vector2.Zero && now.Scale == 1 ? null
                    : PanelPlace.From(now.Offset, stock, Centre(now.Offset), screen, moving || p.Place is not { StockKnown: true } ? null : p.Place);
                _resolved[p.Key] = now;
                continue;
            }
            if (p.Place is { } place)
            {
                if (!place.StockKnown)
                    place.LearnStock(stock, Centre(place.Offset(stock, screen)), screen);
                var o = place.Offset(stock, screen);
                if (Vector2.Distance(o, now.Offset) > 0.25f)
                {
                    (p.OffsetX, p.OffsetY) = (o.X, o.Y);
                    _dirty = true;
                }
            }
            _resolved[p.Key] = (new Vector2(p.OffsetX, p.OffsetY), p.Scale);
        }
    }

    /// <summary>The place the plugin had its window at most often at this screen size (to the pixel).</summary>
    private Vector2 UsualStock(string key, Vector2 stock)
    {
        if (!_stockSeen.TryGetValue(key, out var seen))
            _stockSeen[key] = seen = new Dictionary<(int, int), int>();
        var at = ((int)MathF.Round(stock.X), (int)MathF.Round(stock.Y));
        seen[at] = seen.GetValueOrDefault(at) + 1;
        if (seen.Count > 64)
        {
            var keep = seen.OrderByDescending(kv => kv.Value).Take(8).ToList();
            seen.Clear();
            foreach (var kv in keep)
                seen[kv.Key] = kv.Value;
        }
        var best = seen.MaxBy(kv => kv.Value).Key;
        return best == at ? stock : new Vector2(best.Item1, best.Item2);
    }

    /// <summary>An older config's pixel moves (made at <paramref name="screen"/>) as places; the count changed.</summary>
    internal static int MigratePixels(List<PanelSetting> panels, Vector2 screen)
    {
        var n = 0;
        foreach (var p in panels)
            if (p.Place == null && (p.OffsetX != 0 || p.OffsetY != 0))
            {
                p.Place = PanelPlace.FromPixels(p.OffsetX, p.OffsetY, screen);
                n++;
            }
        return n;
    }

    /// <summary>UI Suite's sharp text windows sit on the game's own windows (their places follow the game's), so they
    /// aren't the player's to move here.</summary>
    internal static bool SharpOverlay(string key) => key.StartsWith("UiSuite/Sharp text ", StringComparison.Ordinal);

    private void PublishSelfPlaced()
    {
        foreach (var p in _config.Panels)
        {
            if (SelfPlaced(p.Key) is not { } stock)
            {
                if (_published.Remove(p.Key))
                {
                    AppDomain.CurrentDomain.SetData(MovePrefix + p.Key, null);
                    // The overlay moves it again from the next Apply.
                    _dirty = true;
                }
                continue;
            }
            var move = KeepOnScreen(p, stock);
            AppDomain.CurrentDomain.SetData(MovePrefix + p.Key, new[] { move.X, move.Y, p.Scale, p.Hidden ? 1f : 0f });
            // A plugin that starts placing itself after the last Apply (enabled or reloaded later) must leave SetPanels,
            // or its window would be moved twice.
            if (_published.Add(p.Key))
                _dirty = true;
        }
    }

    private void Normalize()
    {
        _config.ShowVanilla = (_config.ShowVanilla ?? new()).Where(k => !string.IsNullOrWhiteSpace(k)).Distinct().ToList();
        if (_config.Version < 4)
        {
            // Panels of plugins that were merged or renamed keep their place (1.3.2: UI Suite 1.0; 1.6.0: UI Suite
            // 2.3's full window names). Version 3 (1.6.0) kept a stale "Main Menu##UiMenu" over the place the player
            // had set under UI Suite 2.2's name; version 4 moves that place over it.
            MovePanels(_config.Panels, _config.Version >= 3);
            foreach (var preset in _config.Presets)
                MovePanels(preset.Panels, _config.Version >= 3);
            _config.Version = 4;
            _saveDue = 0;
        }
        if (_config.Version < 5)
        {
            // Version 5 (1.7.3): window moves fit every screen size. The old config is kept beside it; its pixel moves
            // become places at the first frame (made at the screen size the game has then).
            try
            {
                var current = Path.Combine(_ctx.ConfigDirectory, "config.json");
                var keep = Path.Combine(_ctx.ConfigDirectory, $"config.v4-{DateTime.Now:yyyyMMdd}.json");
                if (File.Exists(current) && !File.Exists(keep))
                    File.Copy(current, keep);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _ctx.Log.Info("the version 4 layout couldn't be copied aside: " + ex.Message);
            }
            _config.Panels.RemoveAll(p => SharpOverlay(p.Key));
            foreach (var preset in _config.Presets)
                preset.Panels.RemoveAll(p => SharpOverlay(p.Key));
            _migratePixels = true;
            _config.Version = 5;
            _saveDue = 0;
        }
        // A new config (or an undo, a preset) brings its own moves: none of them is the player's new move.
        _resolved.Clear();
        foreach (var b in BuiltIn.All)
            if (!_config.Pieces.Any(p => p.Id == b.Id))
                _config.Pieces.Add(new PieceSetting { Id = b.Id, Name = b.Name, Clickable = b.Clickable });
        _config.Pieces.RemoveAll(p => p.Rect is not { Length: 4 } && BuiltIn.All.All(b => b.Id != p.Id));
        foreach (var p in _config.Pieces)
            p.Scale = Math.Clamp(float.IsFinite(p.Scale) ? p.Scale : 1, MinScale, MaxScale);
        foreach (var p in _config.Panels)
            p.Scale = Math.Clamp(float.IsFinite(p.Scale) ? p.Scale : 1, MinScale, MaxScale);
        // Built-ins first, in their own order (it decides which wins the mouse where they overlap), then custom pieces.
        _config.Pieces = BuiltIn.All.Select(b => _config.Pieces.First(p => p.Id == b.Id))
            .Concat(_config.Pieces.Where(p => p.Rect != null && BuiltIn.All.All(b => b.Id != p.Id)))
            .Take(HudLayout.MaxGroups).ToList();
    }

    /// <param name="replacingOnly">Only the renames that replace a stale entry (a config already moved by 1.6.0).</param>
    internal static void MovePanels(List<PanelSetting> panels, bool replacingOnly = false)
    {
        foreach (var p in panels.ToList())
        {
            foreach (var (from, to) in BuiltIn.RenamedPanels)
            {
                if (!p.Key.StartsWith(from, StringComparison.Ordinal))
                    continue;
                // The whole key for a window (UiSuite/Menu), the start of it for a plugin's prefix (SkillBar/).
                if (!from.EndsWith('/') && p.Key != from)
                    continue;
                var replacing = BuiltIn.ReplacingRenames.Contains(from);
                if (replacingOnly && !replacing)
                    break;
                var key = to + p.Key[from.Length..];
                if (panels.Any(o => o.Key == key))
                {
                    if (!replacing)
                        break;
                    panels.RemoveAll(o => o.Key == key);
                }
                p.Key = key;
                break;
            }
        }
    }

    // ---- For other plugins: locks, and game parts they hide ----------------------------------------------------------
    // HudEditor.Locked:<key> is true while the player has locked that window here, so a plugin that also lets its window
    // be dragged by itself stops that too. A plugin that hides a part of the game (its chat, prompt, menu) says so with
    // HudEditor.Vanilla:<plugin>/<id> = a label for the list; HudEditor.ShowVanilla:<plugin>/<id> = true asks it to let
    // the game show that part again. See HudEditorLink.cs for a drop-in helper.
    private const string LockedPrefix = "HudEditor.Locked:", VanillaPrefix = "HudEditor.Vanilla:", ShowVanillaPrefix = "HudEditor.ShowVanilla:";
    private readonly HashSet<string> _lockPublished = new();
    private readonly HashSet<string> _showPublished = new();
    private double _nextVanillaScan;

    /// <summary>Plugin-hidden game parts announced right now: key ("plugin/id") and label.</summary>
    private readonly List<(string Key, string Label)> _vanilla = new();

    private void PublishLocksAndVanilla()
    {
        var locked = _config.Panels.Where(p => p.Locked).Select(p => p.Key).ToHashSet();
        foreach (var key in _lockPublished.Where(k => !locked.Contains(k)).ToList())
        {
            AppDomain.CurrentDomain.SetData(LockedPrefix + key, null);
            _lockPublished.Remove(key);
        }
        foreach (var key in locked)
            if (_lockPublished.Add(key))
                AppDomain.CurrentDomain.SetData(LockedPrefix + key, true);

        var show = _config.ShowVanilla.ToHashSet();
        foreach (var key in _showPublished.Where(k => !show.Contains(k)).ToList())
        {
            AppDomain.CurrentDomain.SetData(ShowVanillaPrefix + key, null);
            _showPublished.Remove(key);
        }
        foreach (var key in show)
            if (_showPublished.Add(key))
                AppDomain.CurrentDomain.SetData(ShowVanillaPrefix + key, true);

        // Which plugins say they hide a game part: they list themselves under HudEditor.Vanilla (a string[] of
        // "plugin/id"), each with its label under HudEditor.Vanilla:<plugin/id>.
        if (_ctx.Game.Time < _nextVanillaScan)
            return;
        _nextVanillaScan = _ctx.Game.Time + 0.5;
        _vanilla.Clear();
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in _enabled)
            if (AppDomain.CurrentDomain.GetData(VanillaPrefix + name) is string[] list)
                foreach (var k in list)
                    keys.Add(k);
        foreach (var k in keys)
            if (AppDomain.CurrentDomain.GetData(VanillaPrefix + k) is string label && label.Length > 0)
                _vanilla.Add((k, label));
    }

    private void ClearPublishedForOthers()
    {
        foreach (var key in _lockPublished)
            AppDomain.CurrentDomain.SetData(LockedPrefix + key, null);
        foreach (var key in _showPublished)
            AppDomain.CurrentDomain.SetData(ShowVanillaPrefix + key, null);
        _lockPublished.Clear();
        _showPublished.Clear();
    }

    // ---- Game-look copies of the game's menu windows and chat (Lookalike/) ------------------------------------------

    private GameWindows? _look;
    private volatile GameChatCopy? _chatCopy;

    /// <summary>The editor's own game-look windows (their keys); the sub-menu moves with the menu, so it has no box.</summary>
    private static readonly HashSet<string> LookKeys = new()
    {
        GameWindows.KeyOf(GameWindows.MenuName), GameWindows.KeyOf(GameWindows.ScreenName),
        GameWindows.KeyOf(GameWindows.HelpName), GameWindows.KeyOf(GameChatCopy.WindowName),
    };

    /// <summary>Where the editor has one of its own windows: the move (window pixels), the size, hidden.</summary>
    private (Vector2 Offset, float Scale, bool Hidden) LookMove(string key)
    {
        var p = _config.Panels.FirstOrDefault(p => p.Key == key);
        return p == null ? (Vector2.Zero, 1f, false) : (new Vector2(p.OffsetX, p.OffsetY), Math.Clamp(p.Scale, MinScale, MaxScale), p.Hidden);
    }

    /// <summary>UI Suite's chat box (or the old Chatbox Replacer) reads the game's chat itself: the copy waits.</summary>
    private bool OtherChat => Replacing("UiSuite", "chat") || Replacing("ChatboxReplacer", "chat");

    /// <summary>The game-look menu and screens run: the player's setting, after Window Control's choice for the menu
    /// and the screens (they are one copy: a choice of another for either stops it).</summary>
    private bool LookWindowsNow
    {
        get
        {
            var menu = _windowLink?.MayDraw("menu", "LookMenu", _config.LookWindows) ?? _config.LookWindows;
            return menu && (_windowLink?.MayDraw("screens", "LookScreens", menu) ?? menu);
        }
    }

    /// <summary>The game-look chat copy draws: the player's setting, after Window Control's choice for the chat.</summary>
    private bool LookChatNow => _windowLink?.MayDraw("chat", "LookChat", _config.LookChat) ?? _config.LookChat;

    private void SyncLook()
    {
        var lookWindows = LookWindowsNow;
        if (lookWindows && _look == null)
            _look = new GameWindows(_ctx, LookMove, () => _config.LookColours == "menuskin");
        else if (!lookWindows && _look != null)
        {
            _look.Dispose();
            _look = null;
        }
        var chat = (LookChatNow || _config.LabelChatTabs) && !OtherChat;
        if (chat && _chatCopy == null)
            _chatCopy = new GameChatCopy(_ctx, () => _config, k => LookMove(k), () => _saveDue = _ctx.Game.Time + 1, () => LookChatNow);
        else if (!chat && _chatCopy != null)
        {
            _chatCopy.Dispose();
            _chatCopy = null;
        }
    }

    // Window thread: hand everything to the render thread.
    private void OnWindowMessage(WindowMessage m)
    {
        _chatCopy?.OnWindowMessage(m);
        if (m.Msg == WM_KEYDOWN && (int)(m.WParam & 0xFF) == VK_F7 && _config.Hotkey && (m.LParam & (1L << 30)) == 0
            && !_ctx.Game.TextInputOpen && (GetKeyState(VK_CONTROL) & 0x8000) != 0)
        {
            _toggleRequested = true;
            m.Handled = true;
            return;
        }
        if (!_editing)
            return;
        if (m.Msg is WM_LBUTTONDOWN or WM_LBUTTONUP or WM_RBUTTONDOWN)
            _mouse.Enqueue((m.Msg, 0));
        else if (m.Msg == WM_MOUSEWHEEL)
            _mouse.Enqueue((m.Msg, (short)((m.WParam >> 16) & 0xFFFF)));
    }

    private void OnUpdate()
    {
        PublishWindows();
        switch (_commands.Poll(_ctx.Game.Time))
        {
            case "ToggleEditor": _toggleRequested = true; break;
            case "OpenEditor": SetEditing(true); break;
            case "CloseEditor": SetEditing(false); break;
            case "ResetLayout": ResetFromCompanion(); break;
        }
        if (_toggleRequested)
        {
            _toggleRequested = false;
            SetEditing(!_editing);
        }
        // Another editor (Virtual Hitboxes) opened: this one gives way.
        if (_editing && XeroInput.OtherEditorOpen(EditorName))
            SetEditing(false, leave: false);
        if (_editing)
            HandleMouse();
        else
            _mouse.Clear();
        SyncLook();
        _look?.Update(_ctx.Game.Time);
        _chatCopy?.Update(_ctx.Game.Time);
        // Each window's move for this screen size, then (so a panel that just started or stopped placing itself is in the
        // same frame's Apply) the moves of the windows that place themselves.
        Resolve();
        PublishSelfPlaced();
        PublishLocksAndVanilla();
        var all = _editing || _ctx.Game.Time - _settingsSeen < 0.5 || AppDomain.CurrentDomain.GetData(WantsHudKey) is true;
        if (all != _allPieces)
        {
            _allPieces = all;
            _dirty = true;
        }
        if (_dirty)
        {
            _dirty = false;
            Apply();
            PublishMoves();
        }
        if (_ctx.Game.Time >= _nextEnabledRead)
        {
            _nextEnabledRead = _ctx.Game.Time + 2;
            if (ReadEnabled() | ReplacesChanged() | FixedChanged())
                _dirty = true;
            UpdateHitboxes();
        }
        PublishPieces();
        if (_saveDue >= 0 && _ctx.Game.Time >= _saveDue)
            Save();
    }

    // ---- For Virtual Hitboxes: where each game HUD piece is on screen now ------------------------------------------
    // HudEditor.Pieces: Dictionary<string, float[5]> by piece id: screen pixels x0, y0, x1, y1 after the editor's
    // move, and 1 when it isn't shown (hidden here, or not drawn this moment). HudEditor.PieceNames: id to name.
    // Virtual Hitboxes sets VirtualHitboxes.WantsHud while it needs them (its editor is open or a HUD box has a key),
    // so every piece is sent to the overlay and "drawn" is known for each.
    private const string PiecesKey = "HudEditor.Pieces", PieceNamesKey = "HudEditor.PieceNames", WantsHudKey = "VirtualHitboxes.WantsHud";

    // HudEditor.PieceMoves: Dictionary<string, float[4]> by piece id: the move (HUD units, as the game's HUD is placed:
    // 4096 x 3584), its scale, and 1 when hidden. Always published (after each change), for a plugin that draws its own
    // version of a game piece and wants it where the player moved the game's (1.8.0; keys only added).
    private const string PieceMovesKey = "HudEditor.PieceMoves";

    private void PublishMoves()
    {
        var moves = new Dictionary<string, float[]>();
        foreach (var p in _config.Pieces)
            moves[p.Id] = new[] { p.OffsetX, p.OffsetY, p.Scale, p.Hidden ? 1f : 0f };
        AppDomain.CurrentDomain.SetData(PieceMovesKey, moves);
    }

    private void PublishPieces()
    {
        if (AppDomain.CurrentDomain.GetData("VirtualHitboxes.Probe") == null)
        {
            if (AppDomain.CurrentDomain.GetData(PiecesKey) != null)
                AppDomain.CurrentDomain.SetData(PiecesKey, null);
            return;
        }
        var (areaPos, areaSize) = Area();
        var ppu = areaSize / new Vector2(HudLayout.Width, HudLayout.Height);
        var drawn = HudLayout.DrawnGroups;
        var pieces = new Dictionary<string, float[]>();
        var names = new Dictionary<string, string>();
        for (var i = 0; i < _config.Pieces.Count; i++)
        {
            var p = _config.Pieces[i];
            var g = i < _groupOf.Length ? _groupOf[i] : -1;
            var (l, t, r, bo) = g >= 0 ? HudLayout.StockRect(g) : (0f, 0f, 0f, 0f);
            if (r <= l || bo <= t)
            {
                var b = BoundsOf(p);
                (l, t, r, bo) = (b.Left, b.Top, b.Right, b.Bottom);
            }
            var min = areaPos + new Vector2(l, t) * ppu + new Vector2(p.OffsetX, p.OffsetY) * ppu;
            var max = min + new Vector2(r - l, bo - t) * ppu * p.Scale;
            // Not drawn now is known only for pieces sent to the overlay.
            var notDrawn = _allPieces && g >= 0 && (drawn & (1u << g)) == 0;
            var hidden = p.Hidden && !FallsBack(p) || notDrawn;
            pieces[p.Id] = new[] { min.X, min.Y, max.X, max.Y, hidden ? 1f : 0f };
            names[p.Id] = p.Name;
        }
        AppDomain.CurrentDomain.SetData(PiecesKey, pieces);
        AppDomain.CurrentDomain.SetData(PieceNamesKey, names);
    }

    /// <summary>Re-Fragmented Companion's reset: everything not locked goes back, after a copy of the settings.</summary>
    private void ResetFromCompanion()
    {
        try
        {
            var current = Path.Combine(_ctx.ConfigDirectory, "config.json");
            if (File.Exists(current))
                File.Copy(current, Path.Combine(_ctx.ConfigDirectory, $"config-before-reset-{DateTime.Now:yyyyMMdd-HHmmss}.json"), true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ctx.Log.Error(ex, "the backup before the reset could not be written; nothing was reset");
            return;
        }
        PushUndo();
        foreach (var p in _config.Pieces.Where(p => !p.Locked))
            (p.OffsetX, p.OffsetY, p.Scale, p.Hidden) = (0, 0, 1, false);
        foreach (var p in _config.Panels.Where(p => !p.Locked))
            (p.OffsetX, p.OffsetY, p.Scale, p.Hidden, p.Place) = (0, 0, 1, false, null);
        Changed();
        _ctx.Notify("HUD Layout Editor", "Layout reset; the old settings are saved beside them.");
    }

    // ---- Plugins that are on, for the fallback of hidden pieces -----------------------------------------------------

    private string _stateFile = "";
    private double _nextEnabledRead;
    private HashSet<string> _enabled = new(StringComparer.OrdinalIgnoreCase);
    private bool _enabledKnown;

    // ChaosGate's data\plugins.json lists the enabled plugins. True when the set changed.
    private bool ReadEnabled()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(_stateFile));
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (doc.RootElement.TryGetProperty("Enabled", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var e in list.EnumerateArray())
                    if (e.GetString() is { Length: > 0 } name)
                        set.Add(name);
            var changed = !_enabledKnown || !set.SetEquals(_enabled);
            _enabled = set;
            _enabledKnown = true;
            return changed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Unknown: keep the last set read; with none, hidden pieces stay as the player set them.
            return false;
        }
    }

    private List<string> EnabledNow() =>
        _enabled.Where(n => !n.Equals(_ctx.Manifest.InternalName, StringComparison.OrdinalIgnoreCase)).OrderBy(n => n).ToList();

    /// <summary>True when a hidden built-in piece shows anyway: some plugin that replaces it was on when it was hidden,
    /// and none of its replacers is on now.</summary>
    private bool FallsBack(PieceSetting p) =>
        p.Hidden && _enabledKnown && p.HiddenWith is { Count: > 0 } with
        && BuiltIn.Replacers.TryGetValue(p.Id, out var replacers)
        && replacers.Any(r => with.Contains(r, StringComparer.OrdinalIgnoreCase))
        && !replacers.Any(r => Replacing(r, p.Id));

    /// <summary>The plugin is on and draws its own version of the piece now. A plugin made of parts (UI Suite) says
    /// which pieces it replaces under <see cref="BuiltIn.ReplacesPrefix"/>.</summary>
    private bool Replacing(string plugin, string piece) =>
        _enabled.Contains(plugin)
        && (AppDomain.CurrentDomain.GetData(BuiltIn.ReplacesPrefix + plugin) is not string[] parts || parts.Contains(piece));

    // What the plugins made of parts said they replace, the last time it was looked at.
    private string _replacesSeen = "";

    private bool ReplacesChanged()
    {
        var now = string.Join(";", BuiltIn.Replacers.Values.SelectMany(v => v).Distinct().Order()
            .Select(n => n + "=" + (AppDomain.CurrentDomain.GetData(BuiltIn.ReplacesPrefix + n) is string[] a ? string.Join(",", a) : "*")));
        if (now == _replacesSeen)
            return false;
        _replacesSeen = now;
        return true;
    }

    // Hidden pieces remember what was on when they were hidden.
    private void NoteHidden()
    {
        foreach (var p in _config.Pieces)
        {
            if (!p.Hidden)
                p.HiddenWith = null;
            else if (p.HiddenWith == null && _enabledKnown)
                p.HiddenWith = EnabledNow();
        }
    }

    // ---- Presets ----------------------------------------------------------------------------------------------------

    private static T Copy<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;

    private void SavePreset(string name)
    {
        name = name.Trim();
        if (name.Length == 0)
            return;
        NoteHidden();
        _config.Presets.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        _config.Presets.Add(new Preset
        {
            Name = name,
            Pieces = Copy(_config.Pieces),
            Panels = Copy(_config.Panels.Where(p => p.OffsetX != 0 || p.OffsetY != 0 || p.Scale != 1 || p.Hidden || p.Locked || p.Place != null).ToList()),
            Plugins = EnabledNow(),
        });
        _config.Presets.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        Changed();
    }

    // Windows of plugins that are off are kept and apply when the plugin is back; hidden game pieces whose replacing
    // plugin is off show (FallsBack); pieces moved off the picture come back to their stock place.
    private void LoadPreset(Preset preset)
    {
        PushUndo();
        // Locked pieces and windows stay as they are.
        var lockedPieces = _config.Pieces.Where(p => p.Locked).ToList();
        var lockedPanels = _config.Panels.Where(p => p.Locked).ToList();
        _config.Pieces = Copy(preset.Pieces).Where(p => lockedPieces.All(l => l.Id != p.Id)).Concat(lockedPieces).ToList();
        _config.Panels = Copy(preset.Panels).Where(p => lockedPanels.All(l => l.Key != p.Key)).Concat(lockedPanels).ToList();
        foreach (var p in _config.Pieces.Where(p => p.Hidden && p.HiddenWith == null))
            p.HiddenWith = preset.Plugins.ToList();
        Normalize();
        Changed();
    }

    // A piece whose moved bounds keep less than 64 HUD units on the picture goes back to its stock place.
    private static bool Rescue(PieceSetting p)
    {
        var b = BoundsOf(p);
        var left = b.Left + p.OffsetX;
        var top = b.Top + p.OffsetY;
        var right = left + b.Width * p.Scale;
        var bottom = top + b.Height * p.Scale;
        const float keep = 64;
        if (right >= keep && bottom >= keep && left <= HudLayout.Width - keep && top <= HudLayout.Height - keep)
            return false;
        (p.OffsetX, p.OffsetY) = (0, 0);
        return true;
    }

    private void SetEditing(bool on, bool leave = true)
    {
        if (on == _editing)
            return;
        _editing = on;
        _drag = default;
        _mouse.Clear();
        if (on)
            XeroInput.EnterEditor(EditorName);
        else
        {
            if (leave)
                XeroInput.LeaveEditor(EditorName);
            _selected = null;
            XeroInput.RemoveWindows(EditorName + "/");
        }
    }

    // ---- Layout -----------------------------------------------------------------------------------------------------

    private static HudRect BoundsOf(PieceSetting p) =>
        p.Rect is { Length: 4 } r ? new HudRect(r[0], r[1], r[2], r[3]) : BuiltIn.All.First(b => b.Id == p.Id).Bounds;

    private static IReadOnlyList<HudClipRule> RulesOf(PieceSetting p) =>
        p.Rect is { Length: 4 } r ? new[] { HudClipRule.Exact(new HudRect(r[0], r[1], r[2], r[3])) }
            : BuiltIn.All.First(b => b.Id == p.Id).Rules;

    private void Apply()
    {
        NoteHidden();
        if (_config.Pieces.Count(Rescue) > 0)
            _saveDue = _ctx.Game.Time + 0.75;
        var groups = new List<HudGroup>();
        _groupOf = new int[_config.Pieces.Count];
        for (var i = 0; i < _config.Pieces.Count; i++)
        {
            var p = _config.Pieces[i];
            var g = new HudGroup
            {
                Bounds = BoundsOf(p),
                Rules = RulesOf(p),
                OffsetX = p.OffsetX,
                OffsetY = p.OffsetY,
                Scale = p.Scale,
                Interactive = p.Clickable,
                Hidden = p.Hidden && !FallsBack(p),
            };
            _groupOf[i] = _allPieces || g.Hidden || g.Scale != 1 || g.OffsetX != 0 || g.OffsetY != 0 ? groups.Count : -1;
            if (_groupOf[i] >= 0)
                groups.Add(g);
        }
        HudLayout.Set(groups);
        HudLayout.SetPanels(_config.Panels
            .Where(p => (p.OffsetX != 0 || p.OffsetY != 0 || p.Scale != 1 || p.Hidden) && SelfPlaced(p.Key) == null
                        && (_config.ShowLoose || !p.Key.EndsWith("/#overlay", StringComparison.Ordinal)) && !Fixed(p.Key))
            .Select(p => new PanelMove(p.Key, p.OffsetX, p.OffsetY, p.Scale, p.Hidden)).ToList());
    }

    private void Changed(bool saveSoon = true)
    {
        _dirty = true;
        if (saveSoon)
            _saveDue = _ctx.Game.Time + 0.75;
    }

    private void Save()
    {
        _saveDue = -1;
        try { _ctx.SaveConfig(_config); }
        catch (Exception ex) { _ctx.Log.Error(ex, "layout could not be saved"); }
    }

    private void PushUndo()
    {
        _undo.Push(JsonSerializer.Serialize(_config));
        if (_undo.Count > 50)
        {
            var keep = _undo.Take(50).Reverse().ToList();
            _undo.Clear();
            foreach (var s in keep)
                _undo.Push(s);
        }
    }

    private void Undo()
    {
        if (_undo.Count == 0)
            return;
        var editingHotkey = _config.Hotkey;
        _config = JsonSerializer.Deserialize<Config>(_undo.Pop()) ?? _config;
        _config.Hotkey = editingHotkey;
        Normalize();
        Changed();
    }

    // ---- Elements: HUD pieces and plugin panels in screen pixels ----------------------------------------------------

    private sealed class Element
    {
        public required string Id;
        public required string Label;
        public Vector2 StockPos, StockSize;
        /// <summary>The part of the stock rect shown now (a window whose shape changes), from its top-left, unscaled.</summary>
        public Vector2 ShapeOff;
        public Vector2? ShapeSize;
        public Vector2 Size => ShapeSize ?? StockSize;
        // The point the element scales around; its stock top-left unless the plugin draws outside its window's corner.
        public Vector2? AnchorAt;
        public PieceSetting? Piece;
        public PanelSetting? Panel;
        public Vector2 PixelsPerUnit = Vector2.One;

        public float Scale
        {
            get => Piece?.Scale ?? Panel!.Scale;
            set { if (Piece != null) Piece.Scale = value; else Panel!.Scale = value; }
        }

        public bool Hidden
        {
            get => Piece?.Hidden ?? Panel!.Hidden;
            set { if (Piece != null) Piece.Hidden = value; else Panel!.Hidden = value; }
        }

        public bool Locked
        {
            get => Piece?.Locked ?? Panel!.Locked;
            set { if (Piece != null) Piece.Locked = value; else Panel!.Locked = value; }
        }

        /// <summary>Its box stays while it isn't drawn (StandIn on the piece or panel).</summary>
        public bool StandIn
        {
            get => Piece?.StandIn ?? Panel!.StandIn;
            set { if (Piece != null) Piece.StandIn = value; else Panel!.StandIn = value; }
        }

        /// <summary>Not drawn now: the box is a faded stand-in, from where it was last seen.</summary>
        public bool Ghost;

        public Vector2 Offset
        {
            get => Piece != null ? new Vector2(Piece.OffsetX, Piece.OffsetY) * PixelsPerUnit : new Vector2(Panel!.OffsetX, Panel.OffsetY);
            set
            {
                if (Piece != null)
                    (Piece.OffsetX, Piece.OffsetY) = (value.X / PixelsPerUnit.X, value.Y / PixelsPerUnit.Y);
                else
                    (Panel!.OffsetX, Panel.OffsetY) = (value.X, value.Y);
            }
        }

        public Vector2 Anchor => AnchorAt ?? StockPos;
        public Vector2 Min => Anchor + Offset + (StockPos + ShapeOff - Anchor) * Scale;
        public Vector2 Max => Min + Size * Scale;

        /// <summary>Moves the element so its (shown) top-left is at min, at its current scale.</summary>
        public void SetMin(Vector2 min) => Offset = min - Anchor - (StockPos + ShapeOff - Anchor) * Scale;
        public bool Contains(Vector2 p) => p.X >= Min.X && p.Y >= Min.Y && p.X < Max.X && p.Y < Max.Y;
        public bool Moved => Offset != Vector2.Zero || Scale != 1 || Hidden;
    }

    private (Vector2 Pos, Vector2 Size) Area()
    {
        var a = HudLayout.ScreenArea;
        return a.Size.X > 0 && a.Size.Y > 0 ? a : (Vector2.Zero, Ui.DisplaySize);
    }

    private List<Element> Elements(bool onlyDrawn)
    {
        var (areaPos, areaSize) = Area();
        var ppu = areaSize / new Vector2(HudLayout.Width, HudLayout.Height);
        var list = new List<Element>();
        var drawn = HudLayout.DrawnGroups;
        for (var i = 0; i < _config.Pieces.Count; i++)
        {
            var p = _config.Pieces[i];
            // The piece's place among the groups sent to the overlay (all of them while editing).
            var gi = i < _groupOf.Length ? _groupOf[i] : -1;
            // One the game doesn't draw now keeps a stand-in box when asked (its stock rect is known all the same).
            var ghost = onlyDrawn && (gi < 0 || (drawn & (1u << gi)) == 0);
            if (ghost && !p.StandIn)
                continue;
            // Where the HUD has the piece now, after Fragment Ultrawide's moves when it is on.
            var (l, t, r, bo) = gi >= 0 ? HudLayout.StockRect(gi) : (0f, 0f, 0f, 0f);
            if (r <= l || bo <= t)
            {
                var b = BoundsOf(p);
                (l, t, r, bo) = (b.Left, b.Top, b.Right, b.Bottom);
            }
            list.Add(new Element
            {
                Id = "hud:" + p.Id,
                Label = p.Name,
                StockPos = areaPos + new Vector2(l, t) * ppu,
                StockSize = new Vector2(r - l, bo - t) * ppu,
                Piece = p,
                PixelsPerUnit = ppu,
                Ghost = ghost,
            });
        }
        var drawnPanels = HudLayout.DrawnPanels();
        foreach (var d in drawnPanels)
        {
            if (d.Plugin == _ctx.Manifest.InternalName && !LookKeys.Contains(d.Key) || d.Size.X < 2 || d.Size.Y < 2 || SettingsWindow(d.Key))
                continue;
            // Drawing outside any window (name plates, markers in the world) spans the screen; only on request, and never
            // a plugin's that follows other things (Virtual Hitboxes' lights sit on the boxes they light).
            if (d.Window == "#overlay" && (!_config.ShowLoose || Fixed(d.Key)))
                continue;
            var setting = _config.Panels.FirstOrDefault(p => p.Key == d.Key);
            if (setting == null)
            {
                setting = new PanelSetting { Key = d.Key };
                _config.Panels.Add(setting);
            }
            // A self-placed panel is drawn already moved; its own stock rect is the one to edit from.
            var self = SelfPlaced(d.Key);
            var shape = self != null ? Shape(d.Key) : null;
            if (setting.StandIn)
                RememberRect(setting, d.Pos, d.Size, d.Anchor);
            list.Add(new Element
            {
                Id = "panel:" + d.Key,
                Label = PanelLabel(d.Key),
                StockPos = self != null ? new Vector2(self[0], self[1]) : d.Pos,
                StockSize = self != null ? new Vector2(self[2], self[3]) : d.Size,
                AnchorAt = self != null ? null : d.Anchor,
                ShapeOff = shape?.Off ?? Vector2.Zero,
                ShapeSize = shape?.Size,
                Panel = setting,
            });
        }
        // Self-placed panels that are hidden are not drawn, but stay editable. One that isn't hidden and isn't drawn
        // (a menu that is closed) has no box until it shows.
        foreach (var p in _config.Panels)
        {
            if (!p.Hidden || list.Any(e => e.Panel == p) || SelfPlaced(p.Key) is not { } r)
                continue;
            list.Add(new Element
            {
                Id = "panel:" + p.Key,
                Label = PanelLabel(p.Key),
                StockPos = new Vector2(r[0], r[1]),
                StockSize = new Vector2(r[2], r[3]),
                Panel = p,
            });
        }
        // Stand-ins: windows not up now keep a faded box where they were last drawn (worked out again for another
        // screen size), so one that only pops up now and then can be placed at any time. Its move applies when it shows.
        if (onlyDrawn)
            foreach (var p in _config.Panels)
            {
                if (!p.StandIn || list.Any(e => e.Panel == p))
                    continue;
                var display = Ui.DisplaySize;
                Vector2 pos, size, anchor;
                if (SelfPlaced(p.Key) is { } r)
                    (pos, size, anchor) = (new Vector2(r[0], r[1]), new Vector2(r[2], r[3]), new Vector2(r[0], r[1]));
                else if (p.LastRect is { Length: 8 } l && l[6] > 0 && l[7] > 0)
                {
                    var k = display / new Vector2(l[6], l[7]);
                    (pos, size, anchor) = (new Vector2(l[0], l[1]) * k, new Vector2(l[2], l[3]) * k, new Vector2(l[4], l[5]) * k);
                }
                else
                    continue;
                list.Add(new Element
                {
                    Id = "panel:" + p.Key,
                    Label = PanelLabel(p.Key),
                    StockPos = pos,
                    StockSize = size,
                    AnchorAt = SelfPlaced(p.Key) != null ? null : anchor,
                    Panel = p,
                    Ghost = true,
                });
            }
        return list;
    }

    /// <summary>Keeps where a stand-in window was last drawn (unmoved), saved when it changes by a pixel or more.</summary>
    private void RememberRect(PanelSetting p, Vector2 pos, Vector2 size, Vector2 anchor)
    {
        var display = Ui.DisplaySize;
        var now = new[] { pos.X, pos.Y, size.X, size.Y, anchor.X, anchor.Y, display.X, display.Y };
        if (p.LastRect is { Length: 8 } old && now.Zip(old).All(v => MathF.Abs(v.First - v.Second) < 1f))
            return;
        p.LastRect = now;
        Changed();
    }

    private static string PanelLabel(string key)
    {
        var slash = key.IndexOf('/');
        var plugin = slash > 0 ? key[..slash] : key;
        var window = slash > 0 ? key[(slash + 1)..] : "";
        // ImGui ids after ## or ### are not shown; with no shown name, the id is the best name there is.
        var hash = window.IndexOf("##", StringComparison.Ordinal);
        if (hash >= 0)
        {
            var id = window[hash..].TrimStart('#');
            window = window[..hash].Trim();
            if (window.Length == 0)
                window = id;
        }
        if (window == "overlay" || window == "#overlay")
            window = "loose drawing";
        window = window.Replace('-', ' ').Replace('_', ' ');
        return string.IsNullOrWhiteSpace(window) ? plugin : $"{plugin}: {window}";
    }

    // ---- Mouse in edit mode -----------------------------------------------------------------------------------------

    private void HandleMouse()
    {
        var mouse = Ui.MousePos;
        var elements = Elements(onlyDrawn: true);
        // Other plugins' windows lie over their own boxes and take the hover from the backdrop, so only the toolbar and,
        // while it is open, ChaosGate's menu keep clicks for themselves. ChaosGate's menu can't be told apart from a
        // plugin's window by hover alone (both take it from the backdrop), so with it open a click also goes to a box
        // when the mouse is over a plugin window that has one (UI Suite's menu and screens, Custom HUD's plates), but not
        // over Xero's settings windows.
        var onToolbar = mouse.X >= _toolbarMin.X && mouse.Y >= _toolbarMin.Y && mouse.X < _toolbarMax.X && mouse.Y < _toolbarMax.Y;
        var free = _ctx.Game.OverlayMenuOpen
            ? !onToolbar && (_backdropHovered || OverPluginWindow(elements, mouse))
            : !onToolbar;
        while (_mouse.TryDequeue(out var e))
        {
            switch (e.Msg)
            {
                case WM_LBUTTONDOWN when free:
                    StartDrag(elements, mouse);
                    break;
                case WM_LBUTTONUP:
                    if (_drag.Kind != DragKind.None)
                        Changed();
                    _drag = default;
                    break;
                case WM_RBUTTONDOWN when free:
                    if (Under(elements, mouse) is { Locked: false } reset)
                    {
                        PushUndo();
                        reset.Offset = Vector2.Zero;
                        reset.Scale = 1;
                        if (reset.Panel != null)
                            reset.Panel.Place = null;
                        reset.Hidden = false;
                        _selected = reset.Id;
                        Changed();
                    }
                    break;
                case WM_MOUSEWHEEL when free && _drag.Kind == DragKind.None:
                    if (Under(elements, mouse) is { Locked: false } wheel)
                    {
                        if (_selected != wheel.Id || _undo.Count == 0)
                            PushUndo();
                        _selected = wheel.Id;
                        var s0 = wheel.Scale;
                        var s1 = Math.Clamp(s0 * MathF.Pow(1.06f, e.Wheel / 120f), MinScale, MaxScale);
                        // Keep the point under the mouse in place.
                        var min = mouse - (mouse - wheel.Min) * (s1 / s0);
                        wheel.Scale = s1;
                        wheel.SetMin(min);
                        Changed();
                    }
                    break;
            }
        }
        if (_drag.Kind != DragKind.None && elements.FirstOrDefault(x => x.Id == _drag.Id) is { } el)
            UpdateDrag(el, elements, mouse);
    }

    /// <summary>The mouse is over a plugin window that has a box here, and not over one of Xero's settings windows.</summary>
    private static bool OverPluginWindow(List<Element> elements, Vector2 mouse)
    {
        foreach (var d in HudLayout.DrawnPanels())
            if (SettingsWindow(d.Key) && mouse.X >= d.Pos.X && mouse.Y >= d.Pos.Y && mouse.X < d.Pos.X + d.Size.X && mouse.Y < d.Pos.Y + d.Size.Y)
                return false;
        return elements.Any(e => e.Panel != null && e.Contains(mouse));
    }

    private Element? Under(List<Element> elements, Vector2 p) =>
        elements.Where(e => e.Contains(p)).OrderBy(e => (e.Max.X - e.Min.X) * (e.Max.Y - e.Min.Y)).FirstOrDefault();

    private static Vector2 Corner(Element e, int i) => i switch
    {
        0 => e.Min,
        1 => new Vector2(e.Max.X, e.Min.Y),
        2 => e.Max,
        _ => new Vector2(e.Min.X, e.Max.Y),
    };

    private void StartDrag(List<Element> elements, Vector2 mouse)
    {
        // The lock icons first (on any box, locked or not; the smallest box's under the mouse), then corner handles of
        // the selected element, then any element's corners, then bodies.
        foreach (var e in elements.Where(e => IconAt(e, mouse) >= 0).OrderBy(e => (e.Max.X - e.Min.X) * (e.Max.Y - e.Min.Y)))
        {
            if (IconAt(e, mouse) == 0)
                e.Locked = !e.Locked;
            else
                e.StandIn = !e.StandIn;
            _selected = e.Id;
            Changed();
            return;
        }
        var ordered = elements.OrderBy(e => e.Id == _selected ? 0 : 1).ToList();
        foreach (var e in ordered.Where(e => !e.Locked))
            for (var c = 0; c < 4; c++)
                if (Vector2.Distance(Corner(e, c), mouse) <= Handle * 1.4f)
                {
                    PushUndo();
                    _selected = e.Id;
                    _drag = new Drag
                    {
                        Kind = DragKind.Corner, Id = e.Id, Corner = c, StartMouse = mouse, StartOffset = e.Offset,
                        StartScale = e.Scale, Fixed = Corner(e, (c + 2) % 4),
                    };
                    return;
                }
        if (Under(elements, mouse) is { } hit)
        {
            if (hit.Locked)
            {
                // Locked: it can be selected (to unlock it in the toolbar) but not moved.
                _selected = hit.Id;
                return;
            }
            PushUndo();
            _selected = hit.Id;
            _drag = new Drag { Kind = DragKind.Move, Id = hit.Id, StartMouse = mouse, StartOffset = hit.Offset, StartScale = hit.Scale };
            return;
        }
        _selected = null;
    }

    private void UpdateDrag(Element e, List<Element> elements, Vector2 mouse)
    {
        var snap = _config.Snap && (GetKeyState(VK_SHIFT) & 0x8000) == 0;
        if (_drag.Kind == DragKind.Move)
        {
            e.Offset = _drag.StartOffset + (mouse - _drag.StartMouse);
            if (snap)
                e.Offset += SnapMove(e, elements);
        }
        else
        {
            // Uniform scale with the opposite corner held still.
            var right = _drag.Corner is 1 or 2;
            var down = _drag.Corner is 2 or 3;
            var dir = new Vector2(right ? 1 : -1, down ? 1 : -1);
            var v = (mouse - _drag.Fixed) * dir;
            var size = e.Size;
            var s = Vector2.Dot(v, size) / Math.Max(1f, Vector2.Dot(size, size));
            s = Math.Clamp(s, MinScale, MaxScale);
            if (snap)
                s = SnapScale(s, e, elements, right, down);
            var newSize = size * s;
            var min = new Vector2(right ? _drag.Fixed.X : _drag.Fixed.X - newSize.X, down ? _drag.Fixed.Y : _drag.Fixed.Y - newSize.Y);
            e.Scale = s;
            e.SetMin(min);
        }
        _dirty = true;
    }

    private IEnumerable<float> Lines(Element self, List<Element> elements, bool x)
    {
        var (pos, size) = Area();
        yield return x ? pos.X : pos.Y;
        yield return x ? pos.X + size.X : pos.Y + size.Y;
        yield return x ? pos.X + size.X / 2 : pos.Y + size.Y / 2;
        foreach (var o in elements)
        {
            if (o.Id == self.Id || o.Hidden)
                continue;
            yield return x ? o.Min.X : o.Min.Y;
            yield return x ? o.Max.X : o.Max.Y;
        }
    }

    private Vector2 SnapMove(Element e, List<Element> elements)
    {
        float Best(float a, float b, float mid, bool x)
        {
            var best = 0f;
            var bestDist = SnapDistance;
            foreach (var l in Lines(e, elements, x))
                foreach (var edge in new[] { a, b, mid })
                    if (MathF.Abs(l - edge) < bestDist)
                        (best, bestDist) = (l - edge, MathF.Abs(l - edge));
            return best;
        }
        var min = e.Min;
        var max = e.Max;
        return new Vector2(Best(min.X, max.X, (min.X + max.X) / 2, true), Best(min.Y, max.Y, (min.Y + max.Y) / 2, false));
    }

    private float SnapScale(float s, Element e, List<Element> elements, bool right, bool down)
    {
        if (MathF.Abs(s - 1) < 0.03f)
            return 1;
        // The moving corner snaps to a nearby line on either axis.
        var size = e.Size;
        var best = s;
        var bestDist = SnapDistance;
        foreach (var l in Lines(e, elements, true))
        {
            var cand = (right ? l - _drag.Fixed.X : _drag.Fixed.X - l) / Math.Max(1f, size.X);
            var dist = MathF.Abs(cand - s) * size.X;
            if (cand >= MinScale && cand <= MaxScale && dist < bestDist)
                (best, bestDist) = (cand, dist);
        }
        foreach (var l in Lines(e, elements, false))
        {
            var cand = (down ? l - _drag.Fixed.Y : _drag.Fixed.Y - l) / Math.Max(1f, size.Y);
            var dist = MathF.Abs(cand - s) * size.Y;
            if (cand >= MinScale && cand <= MaxScale && dist < bestDist)
                (best, bestDist) = (cand, dist);
        }
        return best;
    }
}
