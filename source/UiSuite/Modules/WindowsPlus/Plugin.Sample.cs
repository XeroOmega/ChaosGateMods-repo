using System.Collections.Concurrent;
using System.Numerics;

namespace WindowsPlus;

/// <summary>
/// The dormant tap for Mod Tools' "Windows+ test" card (the test harness lives in Mod Tools, docs/ModularWindow/DESIGN.md
/// section 7): while an unlocked Mod Tools sets <see cref="SampleKey"/>, a sample window is drawn through the framework
/// with the modules and sizes it asks for. Its buttons never touch the game: tier A and B run against a pretend cursor
/// and handler here, and each finished action is reported to Mod Tools' queue. Without Mod Tools, nothing happens.
/// <para>Keys (only added, never changed):</para>
/// <para>UiSuite.WindowsPlus.Sample.v1 (Mod Tools, string): "key=value;..." — modules (commands, list, inspector, text,
/// quantity, confirm, comma separated), rows, cmds, text (characters), lit, kept (0/1: a cursor write holds), walk (0/1:
/// the fallback walk), native (0/1: tier B), title. Null: no sample.</para>
/// <para>UiSuite.WindowsPlus.SampleLog.v1 (Mod Tools makes it, ConcurrentQueue&lt;string&gt;): one line per finished action.</para>
/// <para>UiSuite.WindowsPlus.SampleState.v1 (UI Suite, string[]): the sample's state, layout and regions, each frame.</para>
/// </summary>
internal sealed partial class Plugin
{
    internal const string SampleKey = "UiSuite.WindowsPlus.Sample.v1", SampleLogKey = "UiSuite.WindowsPlus.SampleLog.v1",
        SampleStateKey = "UiSuite.WindowsPlus.SampleState.v1";

    private ModularWindow? _sample;
    private string _sampleSpec = "";
    private int _fakeCursor, _qty = 1;
    private double _walkLanded;
    private string SampleStatus => _sample == null ? "off" : _sample.Life.State + " (" + _sampleSpec + ")";

    private static readonly string[] Words =
    {
        "The", "gate", "hums", "softly", "as", "data", "drifts", "through", "the", "lost", "ground", "of", "this", "field,",
        "and", "every", "word", "you", "speak", "is", "kept", "by", "the", "server", "until", "dawn.",
    };

    private void Report(string line)
    {
        if (AppDomain.CurrentDomain.GetData(SampleLogKey) is ConcurrentQueue<string> q && q.Count < 500)
            q.Enqueue($"{DateTime.Now:HH:mm:ss.fff} {line}");
    }

    private void DrawSample(double now, float dt)
    {
        var spec = ModToolsLink.Active ? AppDomain.CurrentDomain.GetData(SampleKey) as string : null;
        if (spec != null && spec != _sampleSpec)
            BuildSample(spec);
        if (_sample == null)
            return;
        FollowPretend();
        Frame(_sample, spec != null, now, dt);
        if (_sample.Life.State == WindowState.Closed && spec == null)
        {
            DisposeSample();
            return;
        }
        if (_sample.LastLayout is { } l)
            AppDomain.CurrentDomain.SetData(SampleStateKey, new[]
            {
                $"state {_sample.Life.State}, open {_sample.Life.Openness:0.00}, size {l.Size.X:0} x {l.Size.Y:0}"
                    + (l.Clipped ? ", clipped" : "") + (l.Squeezed.Count > 0 ? ", scrolling: " + string.Join(", ", l.Squeezed) : ""),
                "regions: " + string.Join("; ", l.Regions.Select(r => $"{r.Key} {r.Value.X:0},{r.Value.Y:0} {r.Value.W:0}x{r.Value.H:0}")),
                $"pretend cursor {_fakeCursor}, quantity {_qty}, running: {_sample.Runner.Running?.Label ?? "nothing"}",
                $"mouse over: {(_sample.HotSlot.Length > 0 ? _sample.HotSlot : _sample.Hovered ? "the window" : "not the window")}; "
                    + $"last click: {_sample.LastClick}; game focused {(_ctx.Game.IsFocused ? "yes" : "no")}, text box {(_ctx.Game.TextInputOpen ? "open" : "shut")}",
            });
    }

    private void DisposeSample()
    {
        _sample?.Dispose();
        _sample = null;
        _sampleSpec = "";
        AppDomain.CurrentDomain.SetData(SampleStateKey, null);
    }

    private static Dictionary<string, string> Parse(string spec) =>
        spec.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Where(p => p.Length == 2)
            .GroupBy(p => p[0].Trim())
            .ToDictionary(g => g.Key, g => g.Last()[1].Trim());

    private void BuildSample(string spec)
    {
        _sampleSpec = spec;
        var d = Parse(spec);
        int I(string k, int def, int max) => d.TryGetValue(k, out var v) && int.TryParse(v, out var n) ? Math.Clamp(n, 0, max) : def;
        var mods = (d.TryGetValue("modules", out var m) ? m : "commands,list,inspector").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim()).ToHashSet();
        var rows = I("rows", 12, 200);
        var cmds = I("cmds", 4, 12);
        var textLen = I("text", 160, 4000);
        var kept = I("kept", 1, 1) == 1;
        var walk = I("walk", 1, 1) == 1;
        var native = I("native", 0, 1) == 1;
        _fakeCursor = Math.Clamp(I("lit", 0, 200), 0, Math.Max(0, rows - 1));

        // The window stays (its frame springs to the new size); only its modules change.
        if (_sample == null)
        {
            _sample = new ModularWindow("sample", "Windows+ test");
            _sample.Runner.Finished += a => Report($"{a.Label} [{a.Tier}]: {a.Outcome}");
            var disp = ChaosGate.Ui.DisplaySize;
            _sample.Anchor = new Vector2(disp.X * 0.18f, disp.Y * 0.12f);
        }
        var w = _sample;
        w.Title = d.TryGetValue("title", out var t) && t.Length > 0 ? t : "Windows+ test";
        w.Context = "1,234,567 GP";
        w.Footer = "Mod Tools sample: buttons act on a pretend game";
        w.Modules.Clear();

        IGameAction Pick(string label, int index, string list)
        {
            // Tier A against the pretend cursor: the write holds or not (kept), the walk is one press per landed step.
            var a = new CursorConfirm(label, index, () => _fakeCursor,
                i => { if (kept) _fakeCursor = i; return true; },
                () => Report($"pretend confirm pressed on {list} {index}"),
                () => _sample != null,
                walk ? delta =>
                {
                    if (w.Ctx.Now - _walkLanded < 0.06)
                        return true;
                    _walkLanded = w.Ctx.Now;
                    _fakeCursor += Math.Sign(delta);
                    return true;
                } : null);
            return native
                ? new NativeCall(label, () => true, () => true, () => { Report($"pretend handler called for {list} {index}"); _fakeCursor = index; return true; }, a)
                : a;
        }

        if (mods.Contains("commands"))
        {
            var names = new[] { "Talk", "Buy", "Sell", "Feed", "Deposit", "Withdraw", "Random Word", "Warp History", "Inspect", "Trade", "Party Invite", "Send Card" };
            var list = new ActionList("commands") { Heading = "Commands" };
            for (var i = 0; i < cmds; i++)
                list.Entries.Add(new Entry(names[i % names.Length], Pick(names[i % names.Length], i, "command"), Greyed: i == 3));
            list.Lit = mods.Contains("list") ? -1 : Math.Min(_fakeCursor, cmds - 1);
            w.Modules.Add(list);
        }
        if (mods.Contains("text"))
        {
            var words = string.Join(" ", Enumerable.Range(0, Math.Max(1, textLen / 5)).Select(i => Words[i % Words.Length]));
            var text = textLen == 0 ? "" : words.Length > textLen ? words[..textLen] : words;
            w.Modules.Add(new TextReader("text", mods.Contains("list") ? Dock.Bottom : Dock.Body)
            {
                Speaker = "Sample NPC", Text = text,
                Next = new LocalAction("Next page", () => Report("next page (local)")),
            });
        }
        if (mods.Contains("list"))
        {
            var list = new ItemList("list") { Heading = "Item", HeadRight = "Price", HeadRight2 = "Own" };
            for (var i = 0; i < rows; i++)
            {
                var name = i % 7 == 6 ? $"A very long item name to test cutting {i}" : $"Sample item {i + 1}";
                list.Rows.Add(new Entry(name, Pick(name, i, "row"), Greyed: i % 9 == 8, Right: $"{(i + 1) * 120:N0}", Right2: $"{i % 4}"));
            }
            w.Modules.Add(list);
        }
        if (mods.Contains("inspector"))
            w.Modules.Add(new Inspector("inspect", mods.Contains("list") ? "list" : "commands")
            {
                Describe = i => ($"Entry {i + 1}", $"What the game says about entry {i + 1}: a description long enough to wrap over a few lines in the inspector, as an item's help text does."),
            });
        if (mods.Contains("quantity"))
            w.Modules.Add(new Quantity("qty")
            {
                Value = _qty, Max = 20, Total = q => $"{q * 120:N0} GP",
                Set = v => new LocalAction(v > _qty ? "More" : "Less", () => { _qty = v; Report($"pretend quantity written: {v}"); }),
            });
        if (mods.Contains("confirm"))
            w.Modules.Add(new Confirm("confirm")
            {
                Question = "Buy this item?",
                Choices = { new Entry("OK", new LocalAction("OK", () => Report("OK (local)"))), new Entry("Cancel", new LocalAction("Cancel", () => Report("Cancel (local)"))) },
                Lit = 0,
            });
        Report("sample: " + spec);
    }

    /// <summary>Each frame before drawing: the lit rows follow the pretend cursor (as an adapter's follow the game's).</summary>
    private void FollowPretend()
    {
        if (_sample == null)
            return;
        foreach (var md in _sample.Modules)
            switch (md)
            {
                case ItemList l:
                    l.Lit = Math.Clamp(_fakeCursor, 0, Math.Max(0, l.Rows.Count - 1));
                    break;
                case ActionList a when !_sample.Modules.OfType<ItemList>().Any():
                    a.Lit = Math.Clamp(_fakeCursor, 0, Math.Max(0, a.Entries.Count - 1));
                    break;
                case Quantity q:
                    q.Value = _qty;
                    break;
            }
    }
}
