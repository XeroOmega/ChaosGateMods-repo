using System.Buffers.Binary;
using ChaosGate;
using XeroMods.ModLink;

namespace ModLinkTest;

/// <summary>
/// A developer test of Simple-ModLink (docs/ModLink.md), never published in the plugin lists. Ten seconds after it
/// loads it runs each test once against the running game and writes PASS / FAIL lines to the log and to
/// data\pluginConfigs\ModLinkTest\results.txt:
/// 1. the hook list reads (the other Xero mods' hooks are there, each line in the documented shape);
/// 2. a function another mod hooks is refused, naming that mod;
/// 3. a pass-through hook at the calls of the game's shared list routine (+0x7AB9E0, about 50 callers, which no
///    Xero mod hooks): every call re-aimed (directly or through a stub), the hook published, then taken out with every
///    call pointing at the function again and the entry gone;
/// 4. the shared sites cache: found by a finder the first time, from the cache the second;
/// 5. a stale owner (no tick for 2 s) is ignored.
/// The pass-through cave is only a jump to the function's own start, so the game behaves exactly as without it.
/// </summary>
public sealed class Plugin : IChaosPlugin
{
    private const string Owner = "ModLinkTest";
    private const int ListRoutine = 0x7AB9E0;
    private static readonly byte[] ListStart = { 0x41, 0x56, 0x56, 0x57, 0x53, 0x48, 0x83, 0xEC, 0x38 };

    private PluginContext _ctx = null!;
    private double _startAt = -1;
    private bool _ran;
    private readonly List<string> _out = new();
    private List<CodePatch>? _patches;
    private int _pass, _fail;

    public void Initialize(PluginContext context) => _ctx = context;

    public void Draw()
    {
        HookList.Beat(Owner);
        var now = _ctx.Game.Time;
        if (_startAt < 0)
            _startAt = now;
        if (_ran || now - _startAt < 10)
            return;
        _ran = true;
        try { RunAll(); }
        catch (Exception e) { Fail("the tests threw: " + e); }
        var summary = $"ModLinkTest: {_pass} passed, {_fail} failed";
        _ctx.Log.Info(summary);
        _out.Add(summary);
        try
        {
            Directory.CreateDirectory(_ctx.ConfigDirectory);
            File.WriteAllLines(Path.Combine(_ctx.ConfigDirectory, "results.txt"), _out);
        }
        catch (Exception) { }
    }

    private void Pass(string what) { _pass++; Say("PASS " + what); }
    private void Fail(string what) { _fail++; Say("FAIL " + what); }
    private void Check(bool ok, string what) { if (ok) Pass(what); else Fail(what); }

    private void Say(string line)
    {
        _ctx.Log.Info("ModLinkTest: " + line);
        _out.Add(line);
    }

    private void RunAll()
    {
        var mem = _ctx.Memory;
        var hooker = new CallHooker(mem, Owner, Say);
        var img = mem.ImageBase;

        // 1. Reading the hook list.
        var all = HookList.All();
        var owners = all.Select(a => a.Owner).Distinct().ToList();
        Say($"hook list: {all.Count} hooks from {string.Join(", ", owners)}");
        foreach (var (o, l) in all)
            Say($"  {o}: {l}");
        Check(all.Count > 0, "1a the hook list has hooks in it");
        Check(all.All(a => a.Line.Split('|').Length == 5), "1b every line is name|kind|function|sites|cave");
        Check(owners.Contains("UiSuite"), "1c UI Suite's hooks are listed");

        // 2. A function another mod hooks is refused, with its name.
        var theirs = all.FirstOrDefault(a => a.Owner != Owner && a.Line.Split('|')[1] == "calls");
        if (theirs.Line == null)
            Fail("2 refusal: no other mod's call hook to try");
        else
        {
            var fn = (nint)long.Parse(theirs.Line.Split('|')[2], System.Globalization.NumberStyles.HexNumber);
            var got = hooker.AtCalls("test-taken", fn, hooker.CallsTo(fn), 1, out var why);
            Check(got == null && why.Contains(theirs.Owner), $"2 a function {theirs.Owner} hooks is refused, naming it (\"{why}\")");
        }

        // 3. A pass-through hook at the list routine's calls, then out again.
        var list = img + ListRoutine;
        var head = new byte[ListStart.Length];
        if (mem.ReadBytes(list, head) != head.Length || !head.AsSpan().SequenceEqual(ListStart))
            Fail("3 the list routine isn't at +0x7AB9E0 in this client (test skipped)");
        else
        {
            var calls = hooker.CallsTo(list);
            Say($"3 the list routine has {calls.Count} direct calls");
            var cave = mem.WriteCodeCave("modlinktest-pass", 16, c =>
            {
                var b = new byte[16];
                Array.Fill(b, (byte)0xCC);
                CallHooker.Jump(c, list).CopyTo(b, 0);
                return b;
            });
            _patches = cave == 0 ? null : hooker.AtCalls("modlinktest-pass", list, calls, cave, out var why3);
            if (_patches == null)
                Fail("3a the pass-through hook went in" + (cave == 0 ? " (no cave)" : ""));
            else
            {
                Pass($"3a the pass-through hook went in ({calls.Count} calls, {_patches.Count - calls.Count} stubs)");
                var aimed = calls.Count(s => Target(mem, s) is var t && (t == cave || Jumps(mem, t) == cave));
                Check(aimed == calls.Count, $"3b every call leads to the cave ({aimed} of {calls.Count})");
                Check(HookList.All().Any(a => a.Owner == Owner && a.Line.StartsWith("modlinktest-pass|calls|")), "3c the hook is in the hook list");
                Check(HookList.OwnerOf(list, "someone else") == Owner, "3d another mod asking is told ModLinkTest holds it");
                foreach (var p in _patches)
                    p.Dispose();
                _patches = null;
                HookList.Remove(Owner, "modlinktest-pass");
                var back = calls.Count(s => Target(mem, s) == list);
                Check(back == calls.Count, $"3e taken out: every call points at the function again ({back} of {calls.Count})");
                Check(!HookList.All().Any(a => a.Owner == Owner && a.Line.StartsWith("modlinktest-pass|")), "3f taken out of the hook list");
            }
        }
        hooker.Forget();

        // 4. The shared sites cache.
        var finds = 0;
        nint Finder() { finds++; return list; }
        bool Ok(nint at) => mem.ReadBytes(at, head) == head.Length && head.AsSpan().SequenceEqual(ListStart);
        var a1 = Sites.Find(mem, _ctx.ConfigDirectory, Owner, "list-routine", 1, new Func<nint>[] { () => 0, Finder }, Ok, out var by1);
        var a2 = Sites.Find(mem, _ctx.ConfigDirectory, Owner, "list-routine", 1, new Func<nint>[] { () => 0, Finder }, Ok, out var by2);
        Check(a1 == list && (by1 == 1 || by1 == -1), $"4a found (by finder {by1}; -1 = the cache from an earlier run)");
        Check(a2 == list && by2 == -1, $"4b the second time from the cache (by {by2})");
        var a3 = Sites.Find(mem, _ctx.ConfigDirectory, Owner, "list-routine", 2, new Func<nint>[] { Finder }, Ok, out var by3);
        Check(a3 == list && by3 == 0, $"4c a new finder version doesn't read the old place (by {by3})");
        Say("4 sites file: " + Path.GetFullPath(Path.Combine(_ctx.ConfigDirectory, "..", "xero-sites.txt")) + ", build " + Sites.Build(mem));

        // 5. A stale owner is ignored.
        HookList.Add("ModLinkTestGhost", new HookEntry("ghost", "calls", 0x1234, new[] { 0x5678L }, 0x9ABC));
        Check(HookList.OwnerOf(0x1234, Owner) == "ModLinkTestGhost", "5a a live owner is seen");
        if (AppDomain.CurrentDomain.GetData("ModLink.Hooks.v1.ModLinkTestGhost.tick") is long[] t)
            t[0] = Environment.TickCount64 - 5000;
        Check(HookList.OwnerOf(0x1234, Owner) == null, "5b the same owner without a tick for 5 s is ignored");
        HookList.Clear("ModLinkTestGhost");
    }

    /// <summary>Where the call at <paramref name="site"/> goes.</summary>
    private static nint Target(GameMemory mem, nint site)
    {
        var rel = new byte[4];
        return mem.ReadBytes(site + 1, rel) == 4 ? site + 5 + BinaryPrimitives.ReadInt32LittleEndian(rel) : 0;
    }

    /// <summary>Where a jmp rel32 at <paramref name="at"/> goes (0: not a jmp).</summary>
    private static nint Jumps(GameMemory mem, nint at)
    {
        var b = new byte[5];
        return mem.ReadBytes(at, b) == 5 && b[0] == 0xE9 ? at + 5 + BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(1)) : 0;
    }

    public void Dispose()
    {
        if (_patches != null)
            foreach (var p in _patches)
                p.Dispose();
        HookList.Clear(Owner);
    }
}
