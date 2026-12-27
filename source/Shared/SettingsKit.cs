using System.Numerics;
using ChaosGate;

namespace XeroMods;

/// <summary>
/// The settings of every one of Xero's mods, in one window: "Xero's Mods", in the look of ChaosGate's own menu
/// (Insert): a chamfered plate with the caption strip, a list on the left of every Xero mod installed (the open mod's
/// pages under it), and the page on the right in cards. Every setting is one row: its name on the left, its control in
/// one column on the right, help on mouse-over, a mark when it differs from its default and a Reset beside it
/// (right-click works too). The search box filters the rows of every page of every mod.
/// <para>Each mod keeps its own <see cref="SettingsWindow"/>, as before: its pages (<see cref="Pages"/>, which it may
/// change at any time) and the page drawing it passes to <see cref="Draw"/> each frame. The first <see cref="Draw"/>
/// joins the shared window (<see cref="SettingsHub"/>, through AppDomain data, so mods built at different times work
/// together); <see cref="Dispose"/>, or the mod no longer drawing (unloaded, crashed), leaves it. One of the mods
/// present draws the window for all; the others only give it their pages. Mods installed but turned off are listed,
/// dimmed, with how to turn them on; with none of Xero's mods loaded there is no window at all.</para>
/// <para>ChaosGate opens a plugin's own settings 420 pixels wide and a plugin can't change that, so this window is drawn
/// from <c>Draw()</c> while the ChaosGate menu is open; <see cref="DrawLauncher"/> goes in the plugin's
/// <c>DrawSettings()</c> and opens it at the mod's own pages.</para>
/// <para><see cref="Standalone"/> (Mod Tools) keeps a window of its own, outside the shared one.</para>
/// </summary>
internal sealed class SettingsWindow : IDisposable
{
    public readonly string Title, Version, Id;
    /// <summary>The pages: name and a one-line description shown under the page's heading. May be replaced at any
    /// time; the shared window reads it every frame.</summary>
    public (string Name, string Description)[] Pages;
    /// <summary>A window of its own, outside "Xero's Mods" (Mod Tools).</summary>
    public bool Standalone { get; init; }
    /// <summary>The mod's features in plain words, one card each (heading, text): shown as a first "About" page before
    /// <see cref="Pages"/>. The page numbers the mod's own drawing gets stay its own (0 is its first page).</summary>
    public (string Heading, string Text)[]? About { get; init; }

    private const string AboutName = "About";
    private const string AboutDescription = "What this mod does, in plain words.";

    /// <summary>The pages as shown: the About page first when there is one, then the mod's own.</summary>
    internal (string Name, string Description)[] AllPages =>
        About is { Length: > 0 } ? Pages.Prepend((AboutName, AboutDescription)).ToArray() : Pages;

    /// <summary>The mod's page drawing, behind the About page when there is one.</summary>
    private System.Action<int> WithAbout(System.Action<int> draw)
    {
        if (About is not { Length: > 0 } about)
            return draw;
        return i =>
        {
            if (i > 0)
                draw(i - 1);
            else if (Kit.Query.Length == 0)
                foreach (var (heading, text) in about)
                {
                    Kit.Card(heading, text);
                    Kit.EndCard();
                }
        };
    }
    /// <summary>The plugin's <c>PluginContext.ConfigDirectory</c>: lets the shared window list Xero's mods installed
    /// but turned off.</summary>
    public string? ConfigDirectory { get; init; }
    public bool Open;
    public int Page;
    private string _search = "";
    private long _launcherFrame = -10, _frame;
    private bool _placed;
    /// <summary>Minimized to its caption strip (a window of its own, as ChaosGate's menu does), until restored or the
    /// ChaosGate menu closes.</summary>
    private bool _minimized, _placeBar;
    private Vector2 _barPos;
    private System.Action<int>? _drawPage;
    private Dictionary<string, object>? _entry;

    public SettingsWindow(string title, string version, string id, params (string Name, string Description)[] pages)
    {
        Title = title;
        Version = version;
        Id = id;
        Pages = pages;
    }

    /// <summary>For the plugin's <c>DrawSettings()</c>: opens the settings the moment ChaosGate's settings window for
    /// the plugin opens (the shared window at this mod), and offers a button for it and a short summary.</summary>
    public void DrawLauncher(System.Action? summary = null)
    {
        // A first call after a pause is ChaosGate's Settings button being pressed: open the wide window too.
        var press = _frame - _launcherFrame > 2;
        _launcherFrame = _frame;
        if (press)
            OpenHere();
        Kit.Begin();
        var open = Standalone ? Open : SettingsHub.IsOpen;
        var name = Standalone ? Title : SettingsHub.Name;
        var label = open ? $"{name} settings are open (click to bring them back)" : $"Open {name} settings";
        if (Ui.Button(label + "##launch", new Vector2(Math.Max(200, Ui.ContentRegionAvail.X), 34 * Kit.K)))
            OpenHere();
        summary?.Invoke();
        Kit.End();
    }

    /// <summary>Opens the settings at this mod's pages (the shared window, or this one when standalone).</summary>
    public void OpenHere()
    {
        if (Standalone)
        {
            Open = true;
            _focus = true;
        }
        else
            SettingsHub.Request(Id);
    }

    private bool _focus;

    /// <summary>Call every frame from <c>Draw()</c>; draws while <paramref name="menuOpen"/> (the ChaosGate menu) is
    /// true. <paramref name="drawPage"/> draws page i with <see cref="Kit"/>'s cards and rows.</summary>
    public void Draw(bool menuOpen, System.Action<int> drawPage)
    {
        _frame++;
        if (Standalone)
        {
            DrawOwn(menuOpen, drawPage);
            return;
        }
        _drawPage = drawPage;
        _entry ??= SettingsHub.Entry(this);
        if (SettingsHub.Beat(_entry, Id))
            SettingsHub.DrawWindow(menuOpen, ConfigDirectory);
    }

    /// <summary>Leaves the shared window (call from the plugin's <c>Dispose</c>).</summary>
    public void Dispose()
    {
        if (_entry != null)
            SettingsHub.Leave(_entry, Id);
        _entry = null;
        _drawPage = null;
    }

    /// <summary>For the shared window: draws page <paramref name="page"/> with this mod's own <see cref="Kit"/> (its
    /// cards, rows and search), or under a search (<paramref name="query"/>) every page, each heading naming the mod
    /// and page. Returns the rows the search matched.</summary>
    internal int DrawFor(int page, string query)
    {
        var pages = AllPages;
        if (_drawPage == null || pages.Length == 0)
            return 0;
        var draw = WithAbout(_drawPage);
        Kit.Query = query;
        Kit.ResetCards();
        try
        {
            return DrawPages(draw, pages, page, query);
        }
        catch (Exception)
        {
            // Close the cards the page left open (this mod's own Kit), so the window drawing it stays balanced.
            Kit.AbortCards();
            throw;
        }
        finally
        {
            Kit.Query = "";
            Kit.PageName = null;
        }
    }

    private int DrawPages(System.Action<int> draw, (string Name, string Description)[] pages, int page, string query)
    {
        {
            if (query.Length > 0)
            {
                Kit.Matches = 0;
                for (var i = 0; i < pages.Length; i++)
                {
                    Kit.PageName = Title + "  //  " + pages[i].Name;
                    Kit.PageShown = false;
                    Ui.PushId(Id + "/p" + i);
                    try { draw(i); }
                    finally { Ui.PopId(); }
                }
                return Kit.Matches;
            }
            page = Math.Clamp(page, 0, pages.Length - 1);
            Kit.PageName = null;
            Ui.PushId(Id + "/p" + page);
            try { draw(page); }
            finally { Ui.PopId(); }
            return 0;
        }
    }

    // ---- Standalone window (Mod Tools) --------------------------------------------------------------------------------

    /// <summary>Standalone only: a file the window keeps its place, size and open / minimized state in between launches
    /// (null: not kept).</summary>
    public string? StateFile { get; init; }
    private bool _stateLoaded;
    private Vector2? _savedPos, _savedSize;
    private Vector2 _lastPos, _lastSize;
    private (bool, bool, Vector2, Vector2, Vector2) _stateWritten;

    private void LoadState()
    {
        _stateLoaded = true;
        if (StateFile is not { } path || !File.Exists(path))
            return;
        try
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            Vector2? V(string v)
            {
                var p = v.Split(',');
                return p.Length == 2 && float.TryParse(p[0], System.Globalization.NumberStyles.Float, inv, out var x)
                    && float.TryParse(p[1], System.Globalization.NumberStyles.Float, inv, out var y) && float.IsFinite(x) && float.IsFinite(y)
                    ? new Vector2(x, y) : null;
            }
            foreach (var line in File.ReadAllLines(path))
            {
                var i = line.IndexOf('=');
                if (i <= 0)
                    continue;
                var (key, value) = (line[..i].Trim(), line[(i + 1)..].Trim());
                switch (key)
                {
                    case "open": Open = value == "1"; break;
                    case "minimized": _minimized = value == "1"; _placeBar = _minimized; break;
                    case "pos": _savedPos = V(value); break;
                    case "size": _savedSize = V(value); break;
                    case "bar": _barPos = V(value) ?? Vector2.Zero; break;
                }
            }
            _stateWritten = (Open, _minimized, _savedPos ?? default, _savedSize ?? default, _barPos);
            (_lastPos, _lastSize) = (_savedPos ?? default, _savedSize ?? default);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void SaveState()
    {
        if (StateFile is not { } path)
            return;
        var now = (Open, _minimized, _lastPos, _lastSize, _barPos);
        if (now == _stateWritten || _lastSize == default)
            return;
        _stateWritten = now;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string V(Vector2 v) => v.X.ToString("0.#", inv) + "," + v.Y.ToString("0.#", inv);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, $"open={(Open ? 1 : 0)}\nminimized={(_minimized ? 1 : 0)}\npos={V(_lastPos)}\nsize={V(_lastSize)}\nbar={V(_barPos)}\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void DrawOwn(bool menuOpen, System.Action<int> drawPage)
    {
        drawPage = WithAbout(drawPage);
        if (!_stateLoaded)
            LoadState();
        SaveState();
        if (!menuOpen && StateFile == null)
            _minimized = false;
        if (!Open || !menuOpen || AllPages.Length == 0)
            return;
        if (_minimized)
        {
            var bar = Chrome.Bar($"{Title} settings (minimized)###{Id}-settings-bar", $"XERO // {Title.ToUpperInvariant()} // {Version}", Id.GetHashCode(),
                ref _placeBar, _barPos, _captionEnd);
            if (bar.Close)
            {
                Open = false;
                _minimized = false;
            }
            else if (bar.Restore)
            {
                _minimized = false;
                _focus = true;
            }
            return;
        }
        Kit.Begin();
        var k = Kit.K;
        var disp = Ui.DisplaySize;
        if (!_placed)
        {
            _placed = true;
            Chrome.Place(k);
            // Where it was last time (kept on screen).
            if (_savedSize is { } ss && _savedPos is { } sp)
            {
                var fit = Vector2.Min(ss, disp);
                Ui.SetNextWindowSize(fit, Cond.Always);
                Ui.SetNextWindowPos(Vector2.Clamp(sp, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - fit)), Cond.Always);
            }
        }
        if (_focus)
        {
            _focus = false;
            Ui.SetNextWindowFocus();
        }
        Ui.SetNextWindowSizeConstraints(new Vector2(640 * k, 420 * k), new Vector2(float.MaxValue, disp.Y * 0.95f));
        Kit.PushStyle();
        Ui.PushStyleColor(StyleColor.WindowBg, Vector4.Zero);
        Ui.PushStyleColor((StyleColor)5 /* Border */, Vector4.Zero);
        var open = true;
        var shown = Ui.Begin($"{Title} settings###{Id}-settings", ref open, WindowFlags.NoTitleBar | WindowFlags.NoCollapse | WindowFlags.NoScrollbar);
        Ui.PopStyleColor(2);
        if (shown)
        {
            var pos = Ui.WindowPos;
            var size = Ui.WindowSize;
            (_lastPos, _lastSize) = (pos, size);
            Kit.Plate(pos, size, 12 * k);
            var (close, minimize, end) = Chrome.Caption(pos, pos.X + size.X, 12 * k, k, $"XERO // {Version}", Id.GetHashCode(), false);
            _captionEnd = end;
            if (close)
                open = false;
            if (minimize)
            {
                _minimized = true;
                _placeBar = true;
                _barPos = pos;
            }
            Chrome.Header(pos, size, k, Title);

            Ui.PushStyleColor(StyleColor.ChildBg, Kit.WithAlpha(Kit.Mix(Kit.Accent, Kit.Bg, 0.04f), 0.85f));
            Ui.BeginChild("##nav", new Vector2(NavWidth(k), 0), ChildFlags.Borders);
            Ui.PopStyleColor();
            Nav(k);
            Ui.EndChild();
            Ui.SameLine();
            Ui.PushStyleColor(StyleColor.ChildBg, Vector4.Zero);
            Ui.BeginChild("##content", Vector2.Zero);
            Ui.PopStyleColor();
            Content(k, drawPage);
            Ui.EndChild();
            Kit.Ornaments(pos, size, k);
        }
        Ui.End();
        Kit.PopStyle();
        Kit.End();
        if (!open)
            Open = false;
    }

    private float _captionEnd;
    private float _navW, _navK;

    /// <summary>Wide enough for the longest page name in the nav font, within 170 to 280 pixels at size 1.</summary>
    private float NavWidth(float k)
    {
        if (_navW > 0 && _navK == k)
            return _navW;
        (_navW, _navK) = (Chrome.NavWidth(k, AllPages.Select(p => p.Name)), k);
        return _navW;
    }

    private void Nav(float k)
    {
        Ui.Spacing();
        var searching = _search.Trim().Length > 0;
        for (var i = 0; i < AllPages.Length; i++)
        {
            if (Chrome.NavRow($"{AllPages[i].Name.ToUpperInvariant()}##page{i}", !searching && Page == i, 17f, 0, false, null, k))
            {
                Page = i;
                _search = "";
            }
        }
        Chrome.NavFoot(Title + "  " + Version, k);
    }

    private void Content(float k, System.Action<int> drawPage)
    {
        Ui.SetNextItemWidth(MathF.Max(200 * k, Ui.ContentRegionAvail.X - 4 * k));
        Ui.InputTextWithHint("##search", "Search every setting", ref _search, 64);
        Ui.Spacing();
        var query = _search.Trim();
        Ui.PushStyleColor(StyleColor.ChildBg, Vector4.Zero);
        // A new child id per page starts each page at its top.
        Ui.BeginChild(query.Length > 0 ? "##found" : "##page" + Page, Vector2.Zero);
        Ui.PopStyleColor();
        Kit.Query = query;
        Kit.ResetCards();
        if (query.Length > 0)
        {
            Kit.Matches = 0;
            for (var i = 0; i < AllPages.Length; i++)
            {
                Kit.PageName = AllPages[i].Name;
                Kit.PageShown = false;
                Ui.PushId("p" + i);
                drawPage(i);
                Ui.PopId();
            }
            if (Kit.Matches == 0)
                Ui.TextColored(Kit.Dim, $"No setting matches \"{query}\".");
        }
        else
        {
            var page = Math.Clamp(Page, 0, AllPages.Length - 1);
            Kit.PageName = null;
            Chrome.PageHeading(AllPages[page].Name, AllPages[page].Description);
            Ui.PushId("p" + page);
            drawPage(page);
            Ui.PopId();
        }
        Kit.Query = "";
        Ui.Dummy(new Vector2(0, 12 * k));
        Ui.EndChild();
    }
}

/// <summary>
/// "Xero's Mods": the one settings window every Xero mod's <see cref="SettingsWindow"/> joins. Everything shared lives
/// in AppDomain data under <see cref="Key"/> and uses only .NET's own types, so each mod (each with its own copy of this
/// file, maybe an older or newer one) reads it the same way:
/// <list type="bullet">
/// <item>"Mods": id → the mod's entry: "Id", "Title", "Version" (strings), "HubVersion" (int), "Pages"
/// (<c>Func&lt;(string, string)[]&gt;</c>), "Draw" (<c>Func&lt;int, string, int&gt;</c>: page, search; returns the
/// matches), "Beat" (<c>long[1]</c>: Environment.TickCount64 of its last frame).</item>
/// <item>"Host": the id of the mod that draws the window: the one with the newest <see cref="HubVersion"/> among those
/// drawing (ties: the first id), kept until it stops drawing or a newer one joins.</item>
/// <item>"State": the window's own state (open, minimized, the mod shown, each mod's page, the search), so it stays as
/// it was when another mod takes over drawing it. Hub 2 adds "Pinned" (bool: drawn with the ChaosGate menu closed too),
/// "Pos" / "Size" (Vector2: where the window was, for the next launch) and "Loaded" (bool: the saved state was read
/// this session). Hub 2 keeps open, minimized, pinned, the mod, place and size in
/// pluginConfigs/XeroMods/settings-window.txt between launches.</item>
/// </list>
/// New keys may be added later; none may change meaning. A future mod that doesn't use this file can join by adding
/// such an entry itself.
/// </summary>
internal static class SettingsHub
{
    public const string Key = "XeroMods.SettingsHub.v1";
    /// <summary>This copy's version of the shared window: the newest one present draws it.</summary>
    public const int HubVersion = 2;
    public const string Name = "Xero's Mods";
    /// <summary>A mod that hasn't drawn for this long is treated as gone (unloaded without Dispose, or stuck).</summary>
    private const long Stale = 1500;

    private static Dictionary<string, object> Root
    {
        get
        {
            lock (AppDomain.CurrentDomain)
            {
                if (AppDomain.CurrentDomain.GetData(Key) is Dictionary<string, object> r)
                    return r;
                r = new Dictionary<string, object>
                {
                    ["Mods"] = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase),
                    ["State"] = new Dictionary<string, object>(),
                };
                AppDomain.CurrentDomain.SetData(Key, r);
                return r;
            }
        }
    }

    private static Dictionary<string, Dictionary<string, object>> Mods(Dictionary<string, object> root) =>
        (Dictionary<string, Dictionary<string, object>>)root["Mods"];

    private static Dictionary<string, object> State(Dictionary<string, object> root) => (Dictionary<string, object>)root["State"];

    private static T Get<T>(Dictionary<string, object> d, string key, T fallback) => d.TryGetValue(key, out var v) && v is T t ? t : fallback;

    internal static Dictionary<string, object> Entry(SettingsWindow w) => new()
    {
        ["Id"] = w.Id,
        ["Title"] = w.Title,
        ["Version"] = w.Version,
        ["HubVersion"] = HubVersion,
        ["Pages"] = new Func<(string, string)[]>(() => w.AllPages),
        ["Draw"] = new Func<int, string, int>(w.DrawFor),
        ["Beat"] = new long[1],
    };

    private static bool Live(Dictionary<string, object> e, long now) => e.TryGetValue("Beat", out var b) && b is long[] { Length: > 0 } t && now - t[0] < Stale;

    /// <summary>Each frame for each mod: joins (or rejoins) the shared window, marks the mod as present, and says
    /// whether this mod draws the window.</summary>
    internal static bool Beat(Dictionary<string, object> entry, string id)
    {
        var root = Root;
        var now = Environment.TickCount64;
        lock (root)
        {
            var mods = Mods(root);
            if (!mods.TryGetValue(id, out var have) || !ReferenceEquals(have, entry))
                mods[id] = entry;
            ((long[])entry["Beat"])[0] = now;
            var host = Get<string?>(root, "Host", null);
            var best = -1;
            foreach (var e in mods.Values)
                if (Live(e, now))
                    best = Math.Max(best, Get(e, "HubVersion", 0));
            if (host == null || !mods.TryGetValue(host, out var h) || !Live(h, now) || Get(h, "HubVersion", 0) < best)
            {
                // A host still drawing (a newer copy took over) may have drawn this frame already: the new one starts
                // drawing from its next frame, so the window isn't drawn twice.
                var handover = host != null && mods.TryGetValue(host, out var old) && Live(old, now);
                // Entries long gone (a mod unloaded without leaving) are dropped, so they don't keep it in memory.
                foreach (var gone in mods.Where(p => !p.Value.TryGetValue("Beat", out var gb) || gb is not long[] { Length: > 0 } ga || now - ga[0] > Stale * 10)
                             .Select(p => p.Key).ToList())
                    mods.Remove(gone);
                host = mods.Where(p => Live(p.Value, now) && Get(p.Value, "HubVersion", 0) == best)
                    .Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault();
                root["Host"] = host!;
                if (handover)
                    return false;
            }
            return string.Equals(host, id, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal static void Leave(Dictionary<string, object> entry, string id)
    {
        var root = Root;
        lock (root)
        {
            var mods = Mods(root);
            if (mods.TryGetValue(id, out var have) && ReferenceEquals(have, entry))
                mods.Remove(id);
            if (string.Equals(Get<string?>(root, "Host", null), id, StringComparison.OrdinalIgnoreCase))
                root.Remove("Host");
        }
    }

    /// <summary>Opens the window at mod <paramref name="id"/>.</summary>
    internal static void Request(string id)
    {
        var root = Root;
        lock (root)
        {
            var s = State(root);
            s["Open"] = true;
            s["Mod"] = id;
            s["Search"] = "";
            s["Focus"] = true;
            s["Minimized"] = false;
        }
    }

    internal static bool IsOpen
    {
        get
        {
            var root = Root;
            lock (root)
                return Get(State(root), "Open", false);
        }
    }

    // ---- Xero's mods installed (turned on or off), read from ChaosGate's folders now and then -------------------------

    internal readonly record struct Installed(string Id, string Name, string Version, bool Enabled);

    private static Installed[] _installed = Array.Empty<Installed>();
    private static long _nextScan;
    private static int _scanning;

    private static Installed[] InstalledMods(string? configDirectory)
    {
        var home = configDirectory is { Length: > 0 } c ? Path.GetDirectoryName(Path.GetDirectoryName(c.TrimEnd('/', '\\'))) : null;
        var now = Environment.TickCount64;
        if (home != null && now >= _nextScan && Interlocked.CompareExchange(ref _scanning, 1, 0) == 0)
        {
            _nextScan = now + 3000;
            Task.Run(() =>
            {
                try { _installed = Scan(home); }
                catch (Exception) { }
                finally { Volatile.Write(ref _scanning, 0); }
            });
        }
        return _installed;
    }

    private static string? Prop(System.Text.Json.JsonElement o, string name)
    {
        if (o.ValueKind != System.Text.Json.JsonValueKind.Object)
            return null;
        foreach (var p in o.EnumerateObject())
            if (p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == System.Text.Json.JsonValueKind.String)
                return p.Value.GetString();
        return null;
    }

    internal static Installed[] Scan(string home)
    {
        var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var state = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(home, "plugins.json")));
            foreach (var p in state.RootElement.EnumerateObject())
                if (p.Name.Equals("Enabled", StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == System.Text.Json.JsonValueKind.Array)
                    foreach (var n in p.Value.EnumerateArray())
                        if (n.ValueKind == System.Text.Json.JsonValueKind.String)
                            enabled.Add(n.GetString()!);
        }
        catch (Exception) { }
        var list = new List<Installed>();
        var root = Path.Combine(home, "plugins");
        if (!Directory.Exists(root))
            return list.ToArray();
        foreach (var dir in Directory.GetDirectories(root))
        {
            try
            {
                var file = Path.Combine(dir, "plugin.json");
                if (!File.Exists(file))
                    continue;
                using var m = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
                var id = Prop(m.RootElement, "InternalName");
                if (id is not { Length: > 0 } || !string.Equals(Prop(m.RootElement, "Author"), "Xero", StringComparison.OrdinalIgnoreCase) || IsStandalone(id))
                    continue;
                list.Add(new Installed(id, Prop(m.RootElement, "Name") ?? id, Prop(m.RootElement, "Version") ?? "", enabled.Contains(id)));
            }
            catch (Exception) { }
        }
        return list.ToArray();
    }

    /// <summary>Xero's mods that keep a window of their own and aren't listed here.</summary>
    private static bool IsStandalone(string id) => id.Equals("ModTools", StringComparison.OrdinalIgnoreCase);

    // ---- The window (drawn by the host mod) ---------------------------------------------------------------------------

    /// <summary>A mod in the list: live (its pages and drawing) or installed but not drawing.</summary>
    private sealed class Row
    {
        public string Id = "", Title = "", Version = "";
        public Func<(string, string)[]>? Pages;
        public Func<int, string, int>? Draw;
        /// <summary>null: on; else why its settings aren't here.</summary>
        public string? Off;
    }

    private static readonly List<Row> Rows = new();
    private static string _error = "", _errorMod = "";
    private static float _captionEnd;

    private static void Collect(Dictionary<string, object> root, string? configDirectory)
    {
        Rows.Clear();
        var now = Environment.TickCount64;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, e) in Mods(root))
        {
            if (!Live(e, now))
                continue;
            seen.Add(id);
            Rows.Add(new Row
            {
                Id = id,
                Title = Get(e, "Title", id),
                Version = Get(e, "Version", ""),
                Pages = Get<Func<(string, string)[]>?>(e, "Pages", null),
                Draw = Get<Func<int, string, int>?>(e, "Draw", null),
            });
        }
        foreach (var m in InstalledMods(configDirectory))
        {
            if (!seen.Add(m.Id))
                continue;
            Rows.Add(new Row
            {
                Id = m.Id,
                Title = m.Name,
                Version = m.Version.Length > 0 ? "v" + m.Version : "",
                Off = m.Enabled
                    ? $"{m.Name} is turned on but hasn't joined this window: it didn't start (ChaosGate's plugin list, Insert, says why), or it's an older version with a settings window of its own (update it)."
                    : $"{m.Name} is installed but turned off. Turn it on in ChaosGate's plugin list (Insert) and its settings appear here.",
            });
        }
        Rows.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The host's call each frame: the window, while the ChaosGate menu is open and the window is.</summary>
    internal static void DrawWindow(bool menuOpen, string? configDirectory)
    {
        // The other mods' delegates are held only while drawing, so a mod unloaded meanwhile can be freed.
        try { DrawWindowNow(menuOpen, configDirectory); }
        finally { Rows.Clear(); }
    }

    private static string _navKey = "";
    private static float _navW;

    private static void DrawWindowNow(bool menuOpen, string? configDirectory)
    {
        var root = Root;
        Dictionary<string, object> s;
        lock (root)
        {
            s = State(root);
            if (!Get(s, "Loaded", false))
            {
                s["Loaded"] = true;
                LoadState(s, configDirectory);
            }
            SaveState(s, configDirectory);
            var pinned = Get(s, "Pinned", false);
            if (!menuOpen && !pinned)
                s["Minimized"] = false;
            if (!menuOpen && !pinned || !Get(s, "Open", false))
                return;
            Collect(root, configDirectory);
        }
        if (Rows.Count == 0)
            return;
        var modId = Get(s, "Mod", "");
        var row = Rows.FirstOrDefault(r => r.Id.Equals(modId, StringComparison.OrdinalIgnoreCase)) ?? Rows.FirstOrDefault(r => r.Off == null) ?? Rows[0];
        var caption = $"XERO // MODS // {row.Title.ToUpperInvariant()} {row.Version}";

        if (Get(s, "Minimized", false))
        {
            var placeBar = Get(s, "PlaceBar", false);
            var bar = Chrome.Bar($"{Name} settings (minimized)###XeroMods-settings-bar", caption, Key.GetHashCode(), ref placeBar, Get(s, "BarPos", Vector2.Zero), _captionEnd);
            s["PlaceBar"] = placeBar;
            if (bar.Close)
            {
                s["Open"] = false;
                s["Minimized"] = false;
            }
            else if (bar.Restore)
            {
                s["Minimized"] = false;
                s["Focus"] = true;
            }
            return;
        }

        Kit.Begin();
        var k = Kit.K;
        var disp = Ui.DisplaySize;
        Chrome.Place(k);
        // Where it was last launch, once (kept on screen).
        if (!_placedSaved && Get<object?>(s, "Size", null) is Vector2 ss && Get<object?>(s, "Pos", null) is Vector2 sp && ss.X > 0)
        {
            var fit = Vector2.Min(ss, disp);
            Ui.SetNextWindowSize(fit, Cond.Always);
            Ui.SetNextWindowPos(Vector2.Clamp(sp, Vector2.Zero, Vector2.Max(Vector2.Zero, disp - fit)), Cond.Always);
        }
        _placedSaved = true;
        if (Get(s, "Focus", false))
        {
            s["Focus"] = false;
            Ui.SetNextWindowFocus();
        }
        Ui.SetNextWindowSizeConstraints(new Vector2(640 * k, 420 * k), new Vector2(float.MaxValue, disp.Y * 0.95f));
        Kit.PushStyle();
        Ui.PushStyleColor(StyleColor.WindowBg, Vector4.Zero);
        Ui.PushStyleColor((StyleColor)5 /* Border */, Vector4.Zero);
        var open = true;
        var shown = Ui.Begin($"{Name} settings###XeroMods-settings", ref open, WindowFlags.NoTitleBar | WindowFlags.NoCollapse | WindowFlags.NoScrollbar);
        Ui.PopStyleColor(2);
        if (shown)
        {
            var pos = Ui.WindowPos;
            var size = Ui.WindowSize;
            s["Pos"] = pos;
            s["Size"] = size;
            Kit.Plate(pos, size, 12 * k);
            var (close, minimize, end) = Chrome.Caption(pos, pos.X + size.X, 12 * k, k, caption, Key.GetHashCode(), false);
            _captionEnd = end;
            if (close)
                open = false;
            if (minimize)
            {
                s["Minimized"] = true;
                s["PlaceBar"] = true;
                s["BarPos"] = pos;
            }
            Chrome.Header(pos, size, k, Name);

            var pages = Pages(row);
            var search = Get(s, "Search", "");
            var pageKey = "Page:" + row.Id;
            var page = Math.Clamp(Get(s, pageKey, 0), 0, Math.Max(0, pages.Length - 1));

            Ui.PushStyleColor(StyleColor.ChildBg, Kit.WithAlpha(Kit.Mix(Kit.Accent, Kit.Bg, 0.04f), 0.85f));
            var navKey = $"{k}|{row.Id}|{pages.Length}|{string.Join("|", Rows.Select(r => r.Id))}";
            if (navKey != _navKey)
                (_navKey, _navW) = (navKey, Chrome.NavWidth(k, Rows.Select(r => r.Title).Concat(pages.Select(p => "   " + p.Item1))));
            var navW = _navW;
            Ui.BeginChild("##nav", new Vector2(navW, 0), ChildFlags.Borders);
            Ui.PopStyleColor();
            Ui.Spacing();
            var searching = search.Trim().Length > 0;
            foreach (var r in Rows)
            {
                var sel = !searching && ReferenceEquals(r, row);
                if (Chrome.NavRow($"{r.Title.ToUpperInvariant()}##mod-{r.Id}", sel, 17f, 0, r.Off != null, r.Off != null ? "OFF" : null, k))
                {
                    s["Mod"] = r.Id;
                    s["Search"] = "";
                    row = r;
                    pages = Pages(row);
                    pageKey = "Page:" + row.Id;
                    page = Math.Clamp(Get(s, pageKey, 0), 0, Math.Max(0, pages.Length - 1));
                    searching = false;
                    search = "";
                }
                if (!ReferenceEquals(r, row) || r.Off != null || searching || pages.Length < 2)
                    continue;
                for (var i = 0; i < pages.Length; i++)
                    if (Chrome.NavRow($"{pages[i].Item1.ToUpperInvariant()}##page-{r.Id}-{i}", page == i, 14.5f, 14 * k, false, null, k))
                    {
                        s[pageKey] = i;
                        page = i;
                    }
            }
            // Stays on screen with the ChaosGate menu closed (the game keeps its keys and mouse outside the window).
            var pin = Get(s, "Pinned", false);
            if (Ui.Checkbox("Keep on screen##XeroMods-pin", ref pin))
                s["Pinned"] = pin;
            if (Ui.IsItemHovered())
                Ui.SetTooltip("Keeps Xero's Mods on screen with the Insert menu closed, and open after a restart. Close it with its X.");
            Chrome.NavFoot(row.Title + "  " + row.Version, k);
            Ui.EndChild();
            Ui.SameLine();
            Ui.PushStyleColor(StyleColor.ChildBg, Vector4.Zero);
            Ui.BeginChild("##content", Vector2.Zero);
            Ui.PopStyleColor();
            Ui.SetNextItemWidth(MathF.Max(200 * k, Ui.ContentRegionAvail.X - 4 * k));
            if (Ui.InputTextWithHint("##search", "Search every setting of every mod", ref search, 64))
                s["Search"] = search;
            Ui.Spacing();
            var query = search.Trim();
            Ui.PushStyleColor(StyleColor.ChildBg, Vector4.Zero);
            // A new child id per mod and page starts each page at its top.
            Ui.BeginChild(query.Length > 0 ? "##found" : $"##page-{row.Id}-{page}", Vector2.Zero);
            Ui.PopStyleColor();
            if (query.Length > 0)
            {
                var matches = 0;
                foreach (var r in Rows)
                    if (r.Off == null)
                        matches += Call(r, -1, query);
                if (matches == 0)
                    Ui.TextColored(Kit.Dim, $"No setting matches \"{query}\".");
            }
            else if (row.Off != null)
            {
                Chrome.PageHeading(row.Title, row.Version);
                Kit.Card("Not running");
                Kit.Status(row.Off, Kit.Warn);
                Kit.EndCard();
            }
            else if (pages.Length > 0)
            {
                Chrome.PageHeading(pages[page].Item1, pages[page].Item2);
                Call(row, page, "");
            }
            Ui.Dummy(new Vector2(0, 12 * k));
            Ui.EndChild();
            Ui.EndChild();
            Kit.Ornaments(pos, size, k);
        }
        Ui.End();
        Kit.PopStyle();
        Kit.End();
        if (!open)
            s["Open"] = false;
    }

    private static bool _placedSaved;
    private static string _stateWritten = "";

    private static string? StatePath(string? configDirectory) =>
        configDirectory is { Length: > 0 } d && Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(d)) is { Length: > 0 } root
            ? Path.Combine(root, "XeroMods", "settings-window.txt") : null;

    private static void LoadState(Dictionary<string, object> s, string? configDirectory)
    {
        if (StatePath(configDirectory) is not { } path || !File.Exists(path))
            return;
        try
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            Vector2? V(string v)
            {
                var p = v.Split(',');
                return p.Length == 2 && float.TryParse(p[0], System.Globalization.NumberStyles.Float, inv, out var x)
                    && float.TryParse(p[1], System.Globalization.NumberStyles.Float, inv, out var y) && float.IsFinite(x) && float.IsFinite(y)
                    ? new Vector2(x, y) : null;
            }
            foreach (var line in File.ReadAllLines(path))
            {
                var i = line.IndexOf('=');
                if (i <= 0)
                    continue;
                var (key, value) = (line[..i].Trim(), line[(i + 1)..].Trim());
                switch (key)
                {
                    case "open": s["Open"] = value == "1"; break;
                    case "minimized": s["Minimized"] = value == "1"; s["PlaceBar"] = value == "1"; break;
                    case "pinned": s["Pinned"] = value == "1"; break;
                    case "mod" when value.Length > 0: s["Mod"] = value; break;
                    case "pos" when V(value) is { } p: s["Pos"] = p; break;
                    case "size" when V(value) is { } z: s["Size"] = z; break;
                    case "bar" when V(value) is { } b: s["BarPos"] = b; break;
                }
            }
            _stateWritten = StateText(s);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string StateText(Dictionary<string, object> s)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string V(string key) => Get<object?>(s, key, null) is Vector2 v ? v.X.ToString("0", inv) + "," + v.Y.ToString("0", inv) : "";
        return $"open={(Get(s, "Open", false) ? 1 : 0)}\nminimized={(Get(s, "Minimized", false) ? 1 : 0)}\npinned={(Get(s, "Pinned", false) ? 1 : 0)}\n"
            + $"mod={Get(s, "Mod", "")}\npos={V("Pos")}\nsize={V("Size")}\nbar={V("BarPos")}\n";
    }

    private static long _stateCheckedAt;

    /// <summary>Writes the window's state when it changed (looked at twice a second).</summary>
    private static void SaveState(Dictionary<string, object> s, string? configDirectory)
    {
        var now = Environment.TickCount64;
        if (now - _stateCheckedAt < 500)
            return;
        _stateCheckedAt = now;
        if (StatePath(configDirectory) is not { } path)
            return;
        var text = StateText(s);
        if (text == _stateWritten)
            return;
        _stateWritten = text;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static (string, string)[] Pages(Row r)
    {
        try { return r.Pages?.Invoke() ?? Array.Empty<(string, string)>(); }
        catch (Exception) { return Array.Empty<(string, string)>(); }
    }

    /// <summary>A mod's page, drawn by the mod itself; a mod that throws shows the error instead of breaking the
    /// window for the others.</summary>
    private static int Call(Row r, int page, string query)
    {
        if (r.Draw == null)
            return 0;
        try
        {
            var n = r.Draw(page, query);
            if (_errorMod == r.Id)
                _errorMod = "";
            return n;
        }
        catch (Exception ex)
        {
            if (_errorMod != r.Id || _error != ex.Message)
                (_errorMod, _error) = (r.Id, ex.Message);
            Kit.ResetCards();
            Ui.TextColored(Kit.Bad, $"{r.Title} couldn't draw this page: {ex.GetType().Name}: {ex.Message}");
            return 0;
        }
    }
}

/// <summary>The parts both settings windows draw: caption strip, minimized bar, header, list rows, page heading.</summary>
internal static class Chrome
{
    public static void Place(float k)
    {
        var disp = Ui.DisplaySize;
        var size = new Vector2(MathF.Min(940 * k, disp.X * 0.9f), MathF.Min(660 * k, disp.Y * 0.85f));
        Ui.SetNextWindowSize(size, Cond.FirstUseEver);
        Ui.SetNextWindowPos((disp - size) * 0.5f, Cond.FirstUseEver);
    }

    /// <summary>The caption strip: the text, the runes, and minimize (restore on the bar) and close, drawn like
    /// ChaosGate's. Returns which button was clicked and where the text ends (from the left).</summary>
    public static (bool Close, bool Minimize, float TextEnd) Caption(Vector2 pos, float right, float cut, float k, string text, int seed, bool minimized)
    {
        var strip = 20 * k;
        cut = MathF.Min(cut, strip * 0.5f - 1);
        var left = Kit.Mix(Kit.Accent, Kit.Bg, 0.42f);
        var faint = Kit.Mix(Kit.Accent, Kit.Bg, 0.08f);
        ChaosGate.Draw.Polygon(new[] { new Vector2(pos.X, pos.Y + cut), new Vector2(pos.X + cut, pos.Y), new Vector2(pos.X + cut, pos.Y + strip), new Vector2(pos.X, pos.Y + strip) }, left);
        ChaosGate.Draw.Gradient(new Vector2(pos.X + cut, pos.Y), new Vector2(right, pos.Y + strip), left, faint, faint, left);
        var textEnd = pos.X + cut + 6 * k + ChaosGate.Draw.TextSpaced(pos + new Vector2(cut + 6 * k, 3 * k), Kit.Mix(Kit.Accent2, Kit.Bg, 0.6f),
            text, 1.5f * k, Font.Mono, 12f * k);
        Glyphs.Strip(new Vector2(textEnd + 14 * k, pos.Y), right - 76 * k, strip, k, seed);

        // Minimize: a line; on the bar, restore: a square.
        var mMin = new Vector2(right - 64 * k, pos.Y);
        var mMax = new Vector2(right - 32 * k, pos.Y + strip);
        var minimize = CaptionButton("##minimize", mMin, mMax, Kit.Mix(Kit.Text, faint, 0.1f));
        var mc = new Vector2(MathF.Floor((mMin.X + mMax.X) * 0.5f), MathF.Floor((mMin.Y + mMax.Y) * 0.5f));
        var g = MathF.Round(4.5f * k);
        if (minimized)
            ChaosGate.Draw.Rect(mc - new Vector2(g, g), mc + new Vector2(g + 1, g + 1), Kit.Text);
        else
            ChaosGate.Draw.Line(mc + new Vector2(-g, 1.5f), mc + new Vector2(g + 1, 1.5f), Kit.Text, 1f);

        // Close, drawn like ChaosGate's: a thin X, red on hover.
        var min = new Vector2(right - 32 * k, pos.Y);
        var max = new Vector2(right, pos.Y + strip);
        var close = CaptionButton("##close", min, max, Kit.Mix(Kit.Bad, Kit.Bg, 0.45f));
        var c = (min + max) * 0.5f;
        g = 4.5f * k;
        ChaosGate.Draw.Line(c + new Vector2(-g, -g), c + new Vector2(g, g), Kit.Text, 1.2f);
        ChaosGate.Draw.Line(c + new Vector2(-g, g), c + new Vector2(g, -g), Kit.Text, 1.2f);
        ChaosGate.Draw.Line(new Vector2(pos.X, pos.Y + strip), new Vector2(right, pos.Y + strip), Kit.WithAlpha(Kit.Border, 0.85f), 1f);
        return (close, minimize, textEnd - pos.X);
    }

    private static bool CaptionButton(string id, Vector2 min, Vector2 max, Vector4 hoverFill)
    {
        Ui.CursorScreenPos = min;
        Ui.Dummy(max - min);
        var hovered = Ui.IsItemHovered();
        var clicked = Ui.IsItemClicked();
        if (hovered)
            ChaosGate.Draw.RectFilled(min + new Vector2(0, 1), max - new Vector2(1, 0), hoverFill);
        return clicked;
    }

    /// <summary>Minimized: only the caption strip, where the window was, in a window of its own (the full window keeps
    /// its size and place). Returns close or restore.</summary>
    public static (bool Close, bool Restore) Bar(string windowId, string text, int seed, ref bool place, Vector2 at, float captionEnd)
    {
        Kit.Begin();
        var k = Kit.K;
        var strip = 20 * k;
        var width = MathF.Ceiling(MathF.Max(captionEnd + 30 * k, 260 * k) + 76 * k);
        if (place)
        {
            place = false;
            Ui.SetNextWindowPos(Vector2.Clamp(at, Vector2.Zero, Vector2.Max(Vector2.Zero, Ui.DisplaySize - new Vector2(width, strip))), Cond.Always);
        }
        Ui.SetNextWindowSize(new Vector2(width, strip), Cond.Always);
        Kit.PushStyle();
        Ui.PushStyleColor(StyleColor.WindowBg, Vector4.Zero);
        Ui.PushStyleColor((StyleColor)5 /* Border */, Vector4.Zero);
        Ui.PushStyleVar((StyleVar)5 /* WindowMinSize */, Vector2.One);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        var open = true;
        var shown = Ui.Begin(windowId, ref open,
            WindowFlags.NoTitleBar | WindowFlags.NoCollapse | WindowFlags.NoScrollbar | WindowFlags.NoResize | WindowFlags.NoSavedSettings);
        Ui.PopStyleVar(2);
        Ui.PopStyleColor(2);
        (bool, bool) r = (false, false);
        if (shown)
        {
            var pos = Ui.WindowPos;
            var (close, restore, _) = Caption(pos, pos.X + Ui.WindowSize.X, 12 * k, k, text, seed, true);
            ChaosGate.Draw.Rect(pos, pos + new Vector2(Ui.WindowSize.X, strip), Kit.WithAlpha(Kit.Border, 0.85f), 0f, 1f);
            r = (close, restore);
        }
        Ui.End();
        Kit.PopStyle();
        Kit.End();
        return r;
    }

    public static void Header(Vector2 pos, Vector2 size, float k, string title)
    {
        var strip = 20 * k;
        var h = strip + 46 * k;
        Glyphs.Sigil(pos + new Vector2(27 * k, strip + 23 * k), 13 * k, k);
        Ui.PushFont(Font.Display, 26f);
        var titleW = Ui.CalcTextSize(title).X;
        Ui.PopFont();
        Kit.Bold(pos + new Vector2(50 * k, strip + 7 * k), Kit.Text, title, Font.Display, 26f * k);
        const string hint = "Right-click a setting to reset it";
        Ui.PushFont(Font.Mono, 12f);
        var hintW = Ui.CalcTextSize(hint).X;
        Ui.PopFont();
        if (50 * k + titleW + 40 * k + hintW + 70 * k < size.X)
            ChaosGate.Draw.Text(pos + new Vector2(size.X - hintW - 70 * k, strip + 17 * k), Kit.WithAlpha(Kit.Dim, 0.8f), hint, Font.Mono, 12f * k);
        Glyphs.Rule(new Vector2(pos.X + 50 * k + titleW + 18 * k, pos.Y + strip + 23 * k), pos.X + size.X - (hintW + 90 * k), k);
        ChaosGate.Draw.Line(new Vector2(pos.X, pos.Y + h), new Vector2(pos.X + size.X, pos.Y + h), Kit.WithAlpha(Kit.Border, 0.85f), 1f);
        Ui.CursorScreenPos = new Vector2(pos.X + 12 * k, pos.Y + h + 10 * k);
    }

    /// <summary>Wide enough for the longest name in the list font, within 170 to 280 pixels at size 1.</summary>
    public static float NavWidth(float k, IEnumerable<string> names)
    {
        Ui.PushFont(Font.Display, 17f);
        var longest = names.Select(n => Ui.CalcTextSize("      " + n.ToUpperInvariant()).X).DefaultIfEmpty(0f).Max();
        Ui.PopFont();
        return Math.Clamp(longest + 30 * k, 170 * k, 280 * k);
    }

    /// <summary>A row of the list: accent bar, hexagon mark, the name (shrunk to fit); dim rows (a mod turned off) show
    /// <paramref name="tag"/> at the right. Returns true when clicked.</summary>
    public static bool NavRow(string label, bool selected, float font, float indent, bool dim, string? tag, float k)
    {
        var rowH = (font >= 17f ? 30 : 25) * k;
        if (indent > 0)
            Ui.Indent(indent);
        var at = Ui.CursorScreenPos;
        var end = at + new Vector2(Ui.ContentRegionAvail.X, rowH);
        var m = Ui.MousePos;
        var hovered = !selected && Ui.IsWindowHovered() && m.X >= at.X && m.X < end.X && m.Y >= at.Y && m.Y < end.Y;
        if (selected)
            Kit.FillCut(at, end, 8 * k, false, true, Kit.Mix(Kit.Accent, Kit.Panel, indent > 0 ? 0.12f : 0.2f));
        else if (hovered)
            ChaosGate.Draw.RectFilled(at, end, Kit.WithAlpha(Kit.Text, 0.06f));
        Ui.PushStyleColor(StyleColor.Header, Vector4.Zero);
        Ui.PushStyleColor(StyleColor.HeaderHovered, Vector4.Zero);
        Ui.PushStyleColor(StyleColor.HeaderActive, Kit.WithAlpha(Kit.Accent, 0.25f));
        var text = selected ? Kit.Text : hovered ? Kit.Mix(Kit.Text, Kit.Dim, 0.6f) : Kit.Dim;
        Ui.PushStyleColor(StyleColor.Text, dim ? Kit.WithAlpha(text, 0.55f) : text);
        var hash = label.IndexOf("##", StringComparison.Ordinal);
        var name = hash >= 0 ? label[..hash] : label;
        var tagW = 0f;
        if (tag != null)
        {
            Ui.PushFont(Font.Mono, 11f);
            tagW = Ui.CalcTextSize(tag).X + 10 * k;
            Ui.PopFont();
        }
        Ui.PushFont(Font.Display, font);
        var room = Ui.ContentRegionAvail.X - 10 * k - tagW;
        var need = Ui.CalcTextSize("      " + name).X;
        if (need > room)
        {
            Ui.PopFont();
            Ui.PushFont(Font.Display, MathF.Max(11f, font * room / need));
        }
        var hit = Ui.Selectable("      " + label, selected, SelectableFlags.None, new Vector2(0, rowH));
        Ui.PopFont();
        Ui.PopStyleColor(4);
        var min = Ui.ItemRectMin;
        var max = Ui.ItemRectMax;
        if (indent <= 0)
            ChaosGate.Draw.RectFilled(min, new Vector2(min.X + (selected ? 3f : 2f) * k, max.Y), selected ? Kit.Accent : Kit.Mix(Kit.Accent, Kit.Panel, 0.35f));
        var mid = new Vector2(min.X + 13 * k, (min.Y + max.Y) / 2);
        var r = (indent > 0 ? 0.7f : 1f) * (selected ? 5f : 3.5f) * k;
        Kit.Hex(mid, r, selected ? Kit.Accent : Kit.WithAlpha(Kit.Dim, dim ? 0.35f : hovered ? 0.9f : 0.6f), true);
        if (tag != null)
            ChaosGate.Draw.Text(new Vector2(max.X - tagW, (min.Y + max.Y) / 2 - 7 * k), Kit.WithAlpha(Kit.Warn, 0.75f), tag, Font.Mono, 11f * k);
        if (indent > 0)
            Ui.Unindent(indent);
        return hit;
    }

    /// <summary>A line at the foot of the list.</summary>
    public static void NavFoot(string text, float k)
    {
        var reserve = Ui.CalcTextSize(text).Y + 18 * k;
        var avail = Ui.ContentRegionAvail;
        if (avail.Y > reserve)
            Ui.Dummy(new Vector2(0, avail.Y - reserve));
        Ui.TextColored(Kit.WithAlpha(Kit.Dim, 0.7f), text);
    }

    public static void PageHeading(string name, string description)
    {
        Ui.PushFont(Font.Display, 22f);
        Ui.Text(name);
        Ui.PopFont();
        if (description.Length > 0)
            Ui.TextColored(Kit.Dim, description);
        Ui.Spacing();
    }
}

/// <summary>Cards and rows for <see cref="SettingsWindow"/> pages (and for any settings body).</summary>
internal static class Kit
{
    /// <summary>The size of the UI: 1 at ChaosGate's 15 px body text.</summary>
    public static float K => Math.Clamp(Ui.CalcTextSize("M").Y / 17f, 0.6f, 4f);

    // The gold and black palette every settings window uses (whatever ChaosGate's own theme is).
    private static Vector4 Hex(uint rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    public static readonly Vector4 Accent = Hex(0xD4AF37), Accent2 = Hex(0xF3D98B), Text = Hex(0xF1E9D2), Dim = Hex(0xA39878),
        Good = Hex(0xA8C66C), Warn = Hex(0xE8B04A), Bad = Hex(0xD9534F);
    public static Vector4 Bg => Hex(0x0B0A08);
    public static Vector4 Frame => Hex(0x1C1810);
    public static Vector4 FrameHover => Hex(0x2B2415);

    private static int _pushed;

    /// <summary>ImGui's own colours (fields, sliders, buttons, lists, scrollbars, popups) in the palette, until
    /// <see cref="PopStyle"/>. ImGui colour indices as ChaosGate's Theme sets them.</summary>
    public static void PushStyle()
    {
        void C(int i, Vector4 c) { Ui.PushStyleColor((StyleColor)i, c); _pushed++; }
        C(0, Text); C(1, Dim); C(4, WithAlpha(Bg, 0.98f)); C(5, WithAlpha(Border, 0.85f));
        C(7, WithAlpha(Frame, 0.95f)); C(8, FrameHover); C(9, Mix(Accent, Frame, 0.3f));
        C(14, WithAlpha(Bg, 0.3f)); C(15, Frame); C(16, FrameHover); C(17, Mix(Accent, Frame, 0.55f));
        C(18, Accent); C(19, WithAlpha(Frame, 0.95f)); C(20, Mix(Accent, Frame, 0.7f)); C(21, Accent2);
        C(22, WithAlpha(Frame, 0.95f)); C(23, FrameHover); C(24, Mix(Accent, Frame, 0.5f));
        C(25, Mix(Accent, Panel, 0.2f)); C(26, WithAlpha(FrameHover, 0.9f)); C(27, Mix(Accent, Panel, 0.45f));
        C(28, WithAlpha(Border, 0.7f)); C(29, Mix(Accent, Border, 0.4f)); C(30, Accent);
        C(31, WithAlpha(Accent, 0.2f)); C(32, WithAlpha(Text, 0.4f)); C(33, Accent); C(34, Accent);
        C(48, Frame); C(49, Border); C(50, WithAlpha(Border, 0.45f)); C(52, WithAlpha(Frame, 0.35f)); C(54, WithAlpha(Accent, 0.35f));
    }

    /// <summary>A ChaosGate theme colour a page passes (Colors.Good, Colors.Dim...) as the palette's own.</summary>
    public static Vector4 Remap(Vector4 c)
    {
        if (c == Colors.Good) return Good;
        if (c == Colors.Warn) return Warn;
        if (c == Colors.Bad) return Bad;
        if (c == Colors.Dim) return Dim;
        if (c == Colors.Text) return Text;
        if (c == Colors.Accent) return Accent;
        if (c == Colors.Accent2) return Accent2;
        return c;
    }

    public static void PopStyle()
    {
        if (_pushed > 0)
            Ui.PopStyleColor(_pushed);
        _pushed = 0;
    }
    public static Vector4 Panel => Mix(Kit.Accent, Bg, 0.07f);
    /// <summary>A card's tint: the background, a touch of the accent, a little darker than the window.</summary>
    public static Vector4 CardFill => Mix(Kit.Accent, Bg * 0.8f, 0.05f);
    public static Vector4 Border => Mix(Kit.Accent, Bg, 0.38f);
    public static Vector4 Mix(Vector4 a, Vector4 b, float t) => Vector4.Lerp(b, a, t) with { W = 1f };
    public static Vector4 WithAlpha(Vector4 c, float a) => c with { W = a };

    internal static string Query = "";
    internal static string? PageName;
    internal static bool PageShown;
    internal static int Matches;

    private static int _depth;

    // ---- Only what shows ----------------------------------------------------------------------------------------------
    // ImGui leaves out its own items past a scrolled list's edge, but shapes drawn straight into the window are kept, out
    // of sight. The HUD Layout Editor sizes a window's box from everything it drew, so a long page would get a box down
    // to the bottom of the screen: shapes past the visible part are left out or cut to it.

    /// <summary>The current window's visible rect (a scrolled list's own, inside a page).</summary>
    private static (Vector2 Min, Vector2 Max) View => (Ui.WindowPos, Ui.WindowPos + Ui.WindowSize);

    public static bool InView(Vector2 a, Vector2 b)
    {
        var (lo, hi) = View;
        return b.Y >= lo.Y && a.Y <= hi.Y && b.X >= lo.X && a.X <= hi.X;
    }

    /// <summary>The rect cut to the visible part's height (empty when none of it shows).</summary>
    public static (Vector2 Min, Vector2 Max) ClipToView(Vector2 a, Vector2 b)
    {
        var (lo, hi) = View;
        return (a with { Y = MathF.Max(a.Y, lo.Y - 2) }, b with { Y = MathF.Min(b.Y, hi.Y + 2) });
    }
    public static void Begin() => _depth++;
    public static void End() => _depth = Math.Max(0, _depth - 1);

    // ---- Shapes ---------------------------------------------------------------------------------------------------

    public static void Plate(Vector2 pos, Vector2 size, float cut)
    {
        FillCut(pos, pos + size, cut, true, true, WithAlpha(Bg * 0.9f, 0.97f));
        OutlineCut(pos + new Vector2(1.5f), pos + size - new Vector2(1.5f), cut, true, true, WithAlpha(Border, 0.85f), 1f);
    }

    private static Vector2[] CutPoints(Vector2 a, Vector2 b, float cut, bool topLeft, bool bottomRight)
    {
        cut = MathF.Min(cut, MathF.Min(b.X - a.X, b.Y - a.Y) * 0.5f);
        var pts = new List<Vector2>(6);
        if (topLeft) { pts.Add(new(a.X, a.Y + cut)); pts.Add(new(a.X + cut, a.Y)); } else pts.Add(a);
        pts.Add(new(b.X, a.Y));
        if (bottomRight) { pts.Add(new(b.X, b.Y - cut)); pts.Add(new(b.X - cut, b.Y)); } else pts.Add(b);
        pts.Add(new(a.X, b.Y));
        return pts.ToArray();
    }

    public static void FillCut(Vector2 a, Vector2 b, float cut, bool topLeft, bool bottomRight, Vector4 color) =>
        ChaosGate.Draw.Polygon(CutPoints(a, b, cut, topLeft, bottomRight), color);

    public static void OutlineCut(Vector2 a, Vector2 b, float cut, bool topLeft, bool bottomRight, Vector4 color, float thickness) =>
        ChaosGate.Draw.Polyline(CutPoints(a, b, cut, topLeft, bottomRight), color, thickness, true);

    public static void Hex(Vector2 centre, float r, Vector4 color, bool filled) => ChaosGate.Draw.Hexagon(centre, r, color);

    public static void Bold(Vector2 pos, Vector4 color, string text, Font font, float size)
    {
        ChaosGate.Draw.Text(pos, color, text, font, size);
        ChaosGate.Draw.Text(pos + new Vector2(MathF.Max(1f, MathF.Round(size / 26f)), 0), color, text, font, size);
    }

    public static void Ornaments(Vector2 pos, Vector2 size, float k)
    {
        var c = WithAlpha(Mix(Kit.Dim, Bg, 0.6f), 0.9f);
        var br = pos + size;
        for (var i = 0; i < 2; i++)
        {
            var o = (6 + i * 7) * k;
            ChaosGate.Draw.Line(new Vector2(br.X - o - 6 * k, br.Y - 4 * k), new Vector2(br.X - o, br.Y - 12 * k), c, MathF.Max(1.5f, 2 * k));
        }
    }

    // ---- Cards ----------------------------------------------------------------------------------------------------

    private sealed class CardState { public string Title = "", Text = "", Key = ""; public bool Opened; public Vector2 Start; public float Width; }
    private static readonly Stack<CardState> Cards = new();
    /// <summary>Each card's height last frame, so its tint goes under this frame's rows.</summary>
    private static readonly Dictionary<string, float> Heights = new();

    /// <summary>Starts a card: a titled group of rows. Under a search it is drawn only when a row in it matches.</summary>
    public static void Card(string title, string text = "")
    {
        Cards.Push(new CardState { Title = title, Text = text });
        if (Query.Length == 0)
            OpenCard();
    }

    private static void OpenCard()
    {
        var c = Cards.Peek();
        if (c.Opened)
            return;
        c.Opened = true;
        if (Query.Length > 0 && PageName != null && !PageShown)
        {
            PageShown = true;
            Ui.PushFont(Font.Display, 18f);
            Ui.TextColored(Kit.Accent, PageName);
            Ui.PopFont();
        }
        var k = K;
        Ui.Spacing();
        c.Start = Ui.CursorScreenPos;
        c.Width = Ui.ContentRegionAvail.X - 2 * k;
        // Keyed by the card and the width it's drawn at (the window moving doesn't add keys); emptied if it ever grows big.
        c.Key = c.Title + "\n" + PageName + "\n" + (int)c.Width;
        if (Heights.Count > 512)
            Heights.Clear();
        if (Heights.TryGetValue(c.Key, out var h) && h > 0)
        {
            var (f0, f1) = ClipToView(c.Start, c.Start + new Vector2(c.Width, h));
            if (f1.Y > f0.Y)
                FillCut(f0, f1, 10 * k, false, true, WithAlpha(CardFill, 0.9f));
        }
        Ui.CursorScreenPos = c.Start + new Vector2(14 * k, 10 * k);
        Ui.BeginGroup();
        Ui.PushFont(Font.Display, 18f);
        Ui.Text(c.Title);
        Ui.PopFont();
        if (c.Text.Length > 0)
            Wrapped(c.Text, Kit.Dim, c.Width - 28 * k);
        Ui.Dummy(new Vector2(c.Width - 28 * k, 4 * k));
    }

    /// <summary>A page threw part-way: ends the groups of the cards it left open.</summary>
    public static void AbortCards()
    {
        while (Cards.Count > 0)
            if (Cards.Pop().Opened)
                Ui.EndGroup();
        _labelBottom = float.MinValue;
    }

    /// <summary>Forgets cards left open (a page that threw part-way through one).</summary>
    public static void ResetCards()
    {
        Cards.Clear();
        _labelBottom = float.MinValue;
    }

    public static void EndCard()
    {
        if (Cards.Count == 0)
            return;
        var c = Cards.Pop();
        if (!c.Opened)
            return;
        var k = K;
        ClearLabel();
        Ui.EndGroup();
        var bottom = Ui.ItemRectMax.Y + 10 * k;
        var a = c.Start;
        var b = new Vector2(c.Start.X + c.Width, bottom);
        Heights[c.Key] = b.Y - a.Y;
        var (v0, v1) = ClipToView(a, b);
        if (v1.Y > v0.Y)
        {
            OutlineCut(v0, v1, 10 * k, false, true, WithAlpha(Border, 0.55f), 1f);
            ChaosGate.Draw.RectFilled(v0, new Vector2(v0.X + 3 * k, v1.Y), Kit.Accent);
        }
        Ui.CursorScreenPos = new Vector2(a.X, bottom + 8 * k);
        Ui.Dummy(new Vector2(c.Width, 1));
    }

    // ---- Rows -----------------------------------------------------------------------------------------------------

    /// <summary>The bottom of the last row's name, which may run below its control (a name on two lines).</summary>
    private static float _labelBottom = float.MinValue;

    /// <summary>Moves below a two-line name the row's control didn't cover.</summary>
    private static void ClearLabel()
    {
        if (_labelBottom == float.MinValue)
            return;
        var at = Ui.CursorScreenPos;
        if (at.Y < _labelBottom + 2)
            Ui.Dummy(new Vector2(1, _labelBottom + 2 - at.Y));
        _labelBottom = float.MinValue;
    }

    /// <summary>Whether a row with this label (and help) shows under the search; opens its card when it does.</summary>
    public static bool Visible(string label, string? help = null)
    {
        ClearLabel();
        if (Query.Length > 0)
        {
            var hit = label.Contains(Query, StringComparison.OrdinalIgnoreCase)
                      || (help?.Contains(Query, StringComparison.OrdinalIgnoreCase) ?? false)
                      || (Cards.Count > 0 && Cards.Peek().Title.Contains(Query, StringComparison.OrdinalIgnoreCase));
            if (!hit)
                return false;
            Matches++;
        }
        if (Cards.Count > 0)
            OpenCard();
        return true;
    }

    private static float RowWidth => Cards.Count > 0 && Cards.Peek().Opened ? Cards.Peek().Width - 28 * K : Ui.ContentRegionAvail.X;

    /// <summary>The label column; returns the x where the control starts and the control's width.</summary>
    private static (float X, float W) Label(string label, string? help, bool changed)
    {
        var k = K;
        var start = Ui.CursorScreenPos;
        var width = RowWidth;
        var colX = start.X + MathF.Max(220 * k, width * 0.46f);
        var h = Ui.FrameHeight;
        if (changed)
            if (InView(start, start + new Vector2(1, h)))
                ChaosGate.Draw.Diamond(new Vector2(start.X - 7 * k, start.Y + h / 2), 3f * k, Kit.Accent);
        // A name too long for the label column goes on two lines (then "..."), the control beside the first.
        var room = colX - start.X - (help != null ? 34 : 12) * k;
        var lines = Ui.CalcTextSize(label).X <= room ? new[] { label } : Tips.Wrap(label, room).Split('\n');
        if (lines.Length > 2)
            lines = new[] { lines[0], Fit(string.Join(" ", lines.Skip(1)), room) };
        var shown = string.Join(" ", lines);
        var hovered = false;
        for (var i = 0; i < lines.Length; i++)
        {
            if (i == 0)
                Ui.AlignTextToFramePadding();
            Ui.TextColored(Kit.Text, lines[i]);
            hovered |= Ui.IsItemHovered();
            if (i == 0 && help != null)
            {
                Ui.SameLine(0, 6 * k);
                Ui.AlignTextToFramePadding();
                Ui.TextColored(WithAlpha(Kit.Dim, 0.75f), "(?)");
                hovered |= Ui.IsItemHovered();
            }
        }
        _labelBottom = Ui.ItemRectMax.Y;
        if (lines.Length > 1)
            Ui.CursorScreenPos = new Vector2(start.X, start.Y);
        if (hovered && (help != null || shown != label))
            Tips.Set(help != null ? (shown != label ? label + "\n\n" : "") + help : label);
        Ui.SameLine();
        Ui.CursorScreenPos = new Vector2(colX, start.Y);
        return (colX, start.X + width - colX);
    }

    private static string Fit(string text, float width)
    {
        if (width <= 0 || Ui.CalcTextSize(text).X <= width)
            return text;
        for (var n = text.Length - 1; n > 3; n--)
        {
            var t = text[..n].TrimEnd() + "...";
            if (Ui.CalcTextSize(t).X <= width)
                return t;
        }
        return text;
    }

    /// <summary>A Reset button after the control when the value isn't its default, and the right-click menu.</summary>
    private static bool ResetTail(string id, bool changed, string defaultText)
    {
        var reset = false;
        if (Ui.BeginPopupContextItem("ctx" + id))
        {
            Ui.TextDisabled("Default: " + defaultText);
            if (Ui.Selectable("Reset to default", false, changed ? SelectableFlags.None : SelectableFlags.Disabled))
                reset = true;
            Ui.EndPopup();
        }
        if (changed)
        {
            Ui.SameLine(0, 6 * K);
            Ui.PushStyleColor(StyleColor.Button, WithAlpha(Panel, 0.8f));
            Ui.PushStyleColor(StyleColor.Text, Kit.Dim);
            if (Ui.SmallButton("Reset##rs" + id))
                reset = true;
            Ui.PopStyleColor(2);
            if (Ui.IsItemHovered())
                Ui.SetTooltip("Back to " + defaultText);
        }
        return reset;
    }

    private const float TailW = 62f;

    /// <summary>An on/off switch.</summary>
    public static bool Toggle(string label, ref bool value, bool? def = null, string? help = null)
    {
        if (!Visible(label, help))
            return false;
        var changed = def.HasValue && value != def.Value;
        Ui.PushId(label);
        Label(label, help, changed);
        var k = K;
        var h = Ui.FrameHeight;
        var at = Ui.CursorScreenPos;
        var size = new Vector2(46 * k, h);
        Ui.Dummy(size);
        var hovered = Ui.IsItemHovered();
        var hit = Ui.IsItemClicked();
        var pill0 = at + new Vector2(0, h * 0.18f);
        var pill1 = at + new Vector2(size.X, h * 0.82f);
        var r = (pill1.Y - pill0.Y) / 2;
        var track = value ? Mix(Kit.Accent, Panel, hovered ? 0.6f : 0.45f) : (hovered ? Mix(Kit.Text, Panel, 0.14f) : Mix(Kit.Text, Panel, 0.07f));
        var seen = InView(pill0, pill1);
        if (seen)
        {
            ChaosGate.Draw.RectFilled(pill0, pill1, track, r);
            ChaosGate.Draw.Rect(pill0, pill1, WithAlpha(value ? Kit.Accent : Border, 0.9f), r, 1f);
        }
        var knobX = value ? pill1.X - r : pill0.X + r;
        if (seen)
            ChaosGate.Draw.RectFilled(new Vector2(knobX - r + 2, pill0.Y + 2), new Vector2(knobX + r - 2, pill1.Y - 2), value ? Kit.Text : Kit.Dim, r);
        Ui.SameLine(0, 10 * k);
        Ui.AlignTextToFramePadding();
        Ui.TextColored(value ? Kit.Text : Kit.Dim, value ? "On" : "Off");
        var reset = def.HasValue && ResetTail(label, changed, def.Value ? "On" : "Off");
        Ui.PopId();
        if (hit)
            value = !value;
        if (reset)
            value = def!.Value;
        return hit || reset;
    }

    public static bool Slider(string label, ref float value, float min, float max, string format = "%.2f", float? def = null, string? help = null)
    {
        if (!Visible(label, help))
            return false;
        var changed = def.HasValue && MathF.Abs(value - def.Value) > 1e-4f;
        Ui.PushId(label);
        var (_, w) = Label(label, help, changed);
        Ui.SetNextItemWidth(MathF.Max(80 * K, w - TailW * K));
        var hit = Ui.SliderFloat("##v", ref value, min, max, format);
        var reset = def.HasValue && ResetTail(label, changed, FormatNumber(def.Value, format));
        Ui.PopId();
        if (reset)
            value = def!.Value;
        return hit || reset;
    }

    public static bool SliderInt(string label, ref int value, int min, int max, string format = "%d", int? def = null, string? help = null)
    {
        if (!Visible(label, help))
            return false;
        var changed = def.HasValue && value != def.Value;
        Ui.PushId(label);
        var (_, w) = Label(label, help, changed);
        Ui.SetNextItemWidth(MathF.Max(80 * K, w - TailW * K));
        var hit = Ui.SliderInt("##v", ref value, min, max, format);
        var reset = def.HasValue && ResetTail(label, changed, def.Value.ToString());
        Ui.PopId();
        if (reset)
            value = def!.Value;
        return hit || reset;
    }

    /// <summary>One of several: buttons side by side when they fit, else a list.</summary>
    public static bool Choice(string label, ref int value, IReadOnlyList<string> items, int? def = null, string? help = null)
    {
        if (!Visible(label, help))
            return false;
        var changed = def.HasValue && value != def.Value;
        Ui.PushId(label);
        var (_, w) = Label(label, help, changed);
        var k = K;
        var hit = false;
        var pad = 18 * k;
        var total = items.Sum(i => Ui.CalcTextSize(i).X + pad) + (items.Count - 1) * 4 * k;
        if (items.Count <= 4 && total <= w - TailW * k)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0)
                    Ui.SameLine(0, 4 * k);
                var sel = value == i;
                Ui.PushStyleColor(StyleColor.Button, sel ? Mix(Kit.Accent, Panel, 0.42f) : WithAlpha(Mix(Kit.Text, Panel, 0.06f), 0.95f));
                Ui.PushStyleColor(StyleColor.ButtonHovered, Mix(Kit.Accent, Panel, sel ? 0.55f : 0.25f));
                Ui.PushStyleColor(StyleColor.Text, sel ? Kit.Text : Kit.Dim);
                if (Ui.Button(items[i] + "##c" + i) && value != i)
                {
                    value = i;
                    hit = true;
                }
                Ui.PopStyleColor(3);
            }
        }
        else
        {
            Ui.SetNextItemWidth(MathF.Max(120 * k, w - TailW * k));
            hit = Ui.Combo("##v", ref value, items);
        }
        var reset = def.HasValue && def.Value >= 0 && def.Value < items.Count && ResetTail(label, changed, items[def.Value]);
        Ui.PopId();
        if (reset)
            value = def!.Value;
        return hit || reset;
    }

    /// <summary>A label with any controls the caller draws after it (in the control column). Returns false (draw
    /// nothing) when the search hides it.</summary>
    public static bool Row(string label, string? help = null)
    {
        if (!Visible(label, help))
            return false;
        Label(label, help, false);
        return true;
    }

    /// <summary>A button in the control column.</summary>
    public static bool Action(string label, string button, string? help = null)
    {
        if (!Visible(label + " " + button, help))
            return false;
        Ui.PushId(label);
        Label(label, help, false);
        var hit = Ui.Button(button);
        Ui.PopId();
        return hit;
    }

    /// <summary>Dim explanatory text, wrapped to the card.</summary>
    public static void Note(string text, Vector4? color = null)
    {
        if (Query.Length > 0)
            return;
        ClearLabel();
        Wrapped(text, color is { } c ? Remap(c) : Dim, RowWidth);
    }

    /// <summary>A status line: a coloured dot and the text.</summary>
    public static void Status(string text, Vector4 color)
    {
        color = Remap(color);
        if (Query.Length > 0)
            return;
        ClearLabel();
        var k = K;
        var at = Ui.CursorScreenPos;
        var h = Ui.FrameHeight;
        if (InView(at, at + new Vector2(10 * k, h)))
            ChaosGate.Draw.Hexagon(at + new Vector2(5 * k, h / 2), 4f * k, color);
        // Wrapped to the card, the lines after the first under the text, not under the mark.
        var lines = Tips.Wrap(text, MathF.Max(120, RowWidth - 20 * k)).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            Ui.CursorScreenPos = new Vector2(at.X + 16 * k, i == 0 ? at.Y : Ui.CursorScreenPos.Y);
            if (i == 0)
                Ui.AlignTextToFramePadding();
            Ui.TextColored(color, lines[i]);
        }
    }

    /// <summary>Text wrapped to a width, without PushTextWrapPos.</summary>
    public static void Wrapped(string text, Vector4 color, float width)
    {
        foreach (var line in Tips.Wrap(text, MathF.Max(120, width)).Split('\n'))
            Ui.TextColored(color, line);
    }

    private static string FormatNumber(float v, string format)
    {
        // A format with no number in it (a word such as "sharp" shown at one end of a slider): the plain value.
        if (!format.Contains('%'))
            return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        var m = System.Text.RegularExpressions.Regex.Match(format, @"%([+ ]?)\.?(\d?)[fd]");
        if (!m.Success)
            return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        var digits = m.Groups[2].Value.Length > 0 ? int.Parse(m.Groups[2].Value) : format[m.Index + m.Length - 1] == 'd' ? 0 : 6;
        var text = v.ToString("F" + digits, System.Globalization.CultureInfo.InvariantCulture);
        if (m.Groups[1].Value == "+" && v >= 0)
            text = "+" + text;
        return (format[..m.Index] + text + format[(m.Index + m.Length)..]).Replace("%%", "%");
    }
}

/// <summary>
/// The settings window's ornaments, in the spirit of the .hack games' interface: runes of the kind the World's texts and
/// gates are written in (made here from strokes on a 3 x 3 grid, picked by a seed, so each mod has its own line of
/// them), triangle marks and "//" breaks, with a slow scan of light moving along. Original shapes, nothing taken from the
/// games.
/// </summary>
internal static class Glyphs
{
    // The strokes a rune is made of: grid points 0..8 (row by row), joined.
    private static readonly (int A, int B)[] Strokes =
    {
        (0, 1), (1, 2), (3, 4), (4, 5), (6, 7), (7, 8), (0, 3), (3, 6), (1, 4), (4, 7), (2, 5), (5, 8),
        (0, 4), (4, 8), (2, 4), (4, 6), (1, 3), (1, 5), (3, 7), (5, 7),
    };

    private static double Now => Environment.TickCount64 / 1000.0;

    private static uint Hash(uint x)
    {
        x ^= x >> 16; x *= 0x7FEB352D; x ^= x >> 15; x *= 0x846CA68B; x ^= x >> 16;
        return x;
    }

    /// <summary>One rune in the box at <paramref name="at"/> (top-left), w x h.</summary>
    public static void Rune(Vector2 at, float w, float h, uint seed, Vector4 color, float thickness)
    {
        Vector2 P(int i) => at + new Vector2(i % 3 * w / 2, i / 3 * h / 2);
        var n = 3 + (int)(seed % 3);
        var used = 0u;
        for (var s = 0; s < n; s++)
        {
            var pick = (int)(Hash(seed + (uint)s * 7919u) % (uint)Strokes.Length);
            if ((used & (1u << pick)) != 0)
                continue;
            used |= 1u << pick;
            var (a, b) = Strokes[pick];
            ChaosGate.Draw.Line(P(a), P(b), color, thickness);
        }
        // Now and then a dot at a free corner, as the World's letters have.
        if (seed % 5 == 0)
            ChaosGate.Draw.Hexagon(P((int)(seed / 5 % 9)), MathF.Max(1f, thickness), color);
    }

    /// <summary>A line of runes between x and right along a strip of height h, with marks and breaks.</summary>
    public static void Strip(Vector2 pos, float right, float h, float k, int seed) =>
        Strip(pos, right, h, k, seed, Kit.WithAlpha(Kit.Mix(Kit.Accent2, Kit.Bg, 0.38f), 0.85f),
            Kit.WithAlpha(Kit.Mix(Kit.Accent2, Kit.Text, 0.6f), 0.95f));

    /// <summary>The same line of runes in other colours (another window's theme): <paramref name="dim"/> at rest,
    /// <paramref name="bright"/> where the scan is.</summary>
    public static void Strip(Vector2 pos, float right, float h, float k, int seed, Vector4 dim, Vector4 bright)
    {
        var gh = MathF.Round(h * 0.5f);
        var gw = MathF.Round(gh * 0.7f);
        var step = gw + 6 * k;
        var y = pos.Y + (h - gh) / 2;
        var count = (int)((right - pos.X) / step);
        if (count < 4)
            return;
        // The scan: one glyph lit, moving one place every 90 ms, with a short fading tail; a pass, then a pause.
        var cycle = count + 24;
        var head = (int)(Now / 0.09 % cycle);
        var x = pos.X;
        for (var i = 0; i < count; i++, x += step)
        {
            var d = head - i;
            var lit = d is >= 0 and < 6 ? 1f - d / 6f : 0f;
            var color = Vector4.Lerp(dim, bright, lit);
            var at = new Vector2(x, y);
            if (i % 9 == 4)
            {
                // A triangle mark (pointing right, then left) in place of a rune.
                var tip = i / 9 % 2 == 0;
                var a = at + new Vector2(tip ? 0 : gw, 0);
                var b = at + new Vector2(tip ? 0 : gw, gh);
                var c = at + new Vector2(tip ? gw : 0, gh / 2);
                ChaosGate.Draw.Triangle(a, b, c, color);
            }
            else if (i % 9 == 8)
            {
                // "//"
                ChaosGate.Draw.Line(at + new Vector2(gw * 0.2f, gh), at + new Vector2(gw * 0.55f, 0), color, MathF.Max(1f, 1.2f * k));
                ChaosGate.Draw.Line(at + new Vector2(gw * 0.6f, gh), at + new Vector2(gw * 0.95f, 0), color, MathF.Max(1f, 1.2f * k));
            }
            else
                Rune(at, gw, gh, Hash((uint)seed ^ (uint)(i * 2654435761u)), color, MathF.Max(1f, 1.1f * k));
        }
    }

    /// <summary>The emblem left of the mod's name: a ring with three triangles pointing in, and a beating centre.</summary>
    public static void Sigil(Vector2 c, float r, float k)
    {
        var accent = Kit.Accent;
        Span<Vector2> ring = stackalloc Vector2[28];
        for (var i = 0; i < ring.Length; i++)
        {
            var a = i * MathF.Tau / ring.Length;
            ring[i] = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
        }
        ChaosGate.Draw.Polyline(ring, Kit.WithAlpha(accent, 0.9f), MathF.Max(1f, 1.4f * k), true);
        var spin = (float)(Now * 0.25 % MathF.Tau);
        for (var t = 0; t < 3; t++)
        {
            var a = spin + t * MathF.Tau / 3 - MathF.PI / 2;
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            var side = new Vector2(-dir.Y, dir.X);
            var outer = c + dir * (r * 1.02f);
            ChaosGate.Draw.Triangle(outer + side * r * 0.3f, outer - side * r * 0.3f, c + dir * (r * 0.42f), accent);
        }
        var beat = 0.5f + 0.5f * MathF.Sin((float)(Now * 2.2));
        ChaosGate.Draw.Hexagon(c, r * (0.16f + 0.06f * beat), Kit.Mix(Kit.Text, accent, 0.4f + 0.4f * beat));
    }

    /// <summary>A thin rule with a rune at each end, filling the header between the name and the hint.</summary>
    public static void Rule(Vector2 from, float to, float k)
    {
        if (to - from.X < 70 * k)
            return;
        var c = Kit.WithAlpha(Kit.Mix(Kit.Accent, Kit.Bg, 0.35f), 0.8f);
        var gh = 9 * k;
        var gw = 6 * k;
        Rune(new Vector2(from.X, from.Y - gh / 2), gw, gh, 0x51u, c, MathF.Max(1f, k));
        Rune(new Vector2(to - gw, from.Y - gh / 2), gw, gh, 0xA7u, c, MathF.Max(1f, k));
        ChaosGate.Draw.Line(new Vector2(from.X + gw + 6 * k, from.Y), new Vector2(to - gw - 6 * k, from.Y), Kit.WithAlpha(c, 0.45f), 1f);
        // Ticks along it, every 24 px, a long one every fourth.
        var n = 0;
        for (var x = from.X + gw + 18 * k; x < to - gw - 12 * k; x += 24 * k, n++)
            ChaosGate.Draw.Line(new Vector2(x, from.Y - (n % 4 == 0 ? 3 : 1.5f) * k), new Vector2(x, from.Y + (n % 4 == 0 ? 3 : 1.5f) * k), Kit.WithAlpha(c, 0.6f), 1f);
    }
}
