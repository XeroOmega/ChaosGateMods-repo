using System.Buffers.Binary;

namespace UiMenu;

/// <summary>Where character creation keeps its state in this client: the creation manager's step byte, and each step's
/// object (an offset in the manager) with the case of the step switch that runs it.</summary>
internal sealed record CreateSites(int Step, int ClassAt, int LookAt, int PointsAt, int NameAt,
    int ClassStep, int LookStep, int PointsStep, int NameStep, int LookRow);

/// <summary>Character creation's state as read this frame.</summary>
internal readonly record struct CreateState(CreateScreen Screen, int Class, int Type, int Color, int Height, int Width,
    int LookRow, int Points, int PointsRow, int[] Added);

internal enum CreateScreen { None, Class, Look, Points, Name }

/// <summary>
/// Character creation (CLASS, CHARACTER EDIT, point allocation, NAME): one manager object runs them from a step switch
/// (<c>movzx eax, byte [rdi+step]; cmp rax, 0xB</c>, a jump table in .rdata), each case calling its step's function
/// with the step's object (<c>lea rdx, [rdi+object]</c>). The CLASS, point allocation and name functions are the sharp
/// windows' (found by their strings); their hook records rdx, so the manager is that rdx less its step's offset. The
/// look step (CHARACTER EDIT, no text of its own) is the case whose function has the look's row code (its row byte,
/// wrapped over 5 rows). Found once, after the sharp windows are hooked, on a worker; the fields inside the steps'
/// objects are client 0.1.825a's, each read value checked against its range (out of range: not read).
/// </summary>
internal sealed unsafe partial class ScreenHook
{
    // movzx eax, byte [rdi+step]; cmp rax, 0xB; ja ..; lea rcx, [rip+table].
    private const string SigCreateStep = "0F B6 87 ?? ?? ?? ?? 48 83 F8 0B 0F 87 ?? ?? ?? ?? 48 8D 0D ?? ?? ?? ??";
    // lea rdx, [rdi+object]; lea rcx, [rbp+..]; lea r8, [rbp+..]; call fn.
    private const string SigCreateCase = "48 8D 97 ?? ?? ?? ?? 48 8D 8D ?? ?? ?? ?? 4C 8D 85 ?? ?? ?? ?? E8";
    // The look's Up: movzx eax, byte [r13+row]; mov ecx, eax; add ecx, -2; imul ecx, ecx, 0x6667 (row - 2 mod 5).
    private const string SigLookRow = "41 0F B6 85 ?? ?? ?? ?? 89 C1 83 C1 FE 69 C9 67 66 00 00";

    // Inside the steps' objects (client 0.1.825a).
    /// <summary>CLASS: the lit hexagon (0..5).</summary>
    private const int ClassCursorAt = 0xB08;
    /// <summary>Point allocation: points put in per stat (8 x u16), points left (u16), its row (0..9: eight stats, Done,
    /// Cancel).</summary>
    private const int PointsAddedAt = 0x8C8, PointsLeftAt = 0x8D8, PointsRowAt = 0x8DA;

    private Task<CreateSites?>? _createFind;
    private CreateSites? _create;
    private string _createWhy = "";
    public string CreateStatus { get; private set; } = "";
    public bool CreateFound => _create != null;

    private int CreateFn(int i)
    {
        var w = i < CreateWindows.Length ? CreateWindows[i] : -1;
        return w >= 0 && w < _sharpSites.Length && _sharpSites[w] > 0 && SharpHooked(w) ? _sharpSites[w] : 0;
    }

    /// <summary>Looks for creation's state again (the sharp windows were (re)hooked).</summary>
    private void FindCreate()
    {
        _create = null;
        _createFind = null;
        int cls = CreateFn(0), pts = CreateFn(1), name = CreateFn(2);
        if (cls == 0 || pts == 0 || name == 0)
        {
            CreateStatus = "character creation's windows aren't hooked (their sharp text is off or wasn't found), so its state isn't read";
            return;
        }
        CreateStatus = "looking for character creation's state";
        _createFind = Task.Run(() =>
        {
            try
            {
                var tx = _menu.Sections().FirstOrDefault(x => x.Name == ".text");
                var rd = _menu.Sections().FirstOrDefault(x => x.Name == ".rdata");
                if (tx.Size == 0 || rd.Size == 0)
                {
                    _createWhy = "the client's sections weren't read";
                    return null;
                }
                var s = FindCreateSites(_menu.ReadSection(tx), tx.Rva, _menu.ReadSection(rd), rd.Rva, cls, pts, name, out var why);
                _createWhy = why;
                return s;
            }
            catch (Exception ex)
            {
                _createWhy = ex.Message;
                return null;
            }
        });
    }

    /// <summary>Takes the worker's result once it's in.</summary>
    private void CreateFindDone()
    {
        if (_createFind is not { IsCompleted: true } t)
            return;
        _createFind = null;
        _create = t.Result;
        CreateStatus = _create is { } c
            ? $"character creation's state found (step +0x{c.Step:X}: CLASS {c.ClassStep} at +0x{c.ClassAt:X}, look {c.LookStep} at +0x{c.LookAt:X} row +0x{c.LookRow:X}, points {c.PointsStep} at +0x{c.PointsAt:X}, name {c.NameStep} at +0x{c.NameAt:X})"
            : "character creation's state was not found in this client (" + _createWhy + "); its screens stay the game's";
        _ctx?.Log.Info(CreateStatus);
    }

    /// <summary>The creation sites from the client's code and .rdata (null with <paramref name="why"/> when not found).</summary>
    internal static CreateSites? FindCreateSites(byte[] code, int textRva, byte[] rdata, int rdataRva, int classFn, int pointsFn,
        int nameFn, out string why)
    {
        static int D(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
        var hits = MenuHook.Scan(code, SigCreateStep, 3);
        if (hits.Count != 1)
        {
            why = hits.Count == 0 ? "its step switch was not found" : "its step switch was found more than once";
            return null;
        }
        var h = hits[0];
        var step = D(code, h + 3);
        var table = textRva + h + 24 + D(code, h + 20);
        var ti = table - rdataRva;
        if (step is <= 0 or > 0x100000 || ti < 0 || ti + 12 * 4 > rdata.Length)
        {
            why = "its step switch looks wrong";
            return null;
        }
        var cases = new (int At, int Fn)[12];
        for (var k = 0; k < cases.Length; k++)
        {
            var c = table + D(rdata, ti + 4 * k) - textRva;
            if (Match(code, c, SigCreateCase))
                cases[k] = (D(code, c + 3), textRva + c + 26 + D(code, c + 22));
        }
        int Case(int fn) => fn == 0 ? -1 : Array.FindIndex(cases, x => x.Fn == fn);
        int kc = Case(classFn), kp = Case(pointsFn), kn = Case(nameFn);
        if (kc < 0 || kp < 0 || kn < 0)
        {
            why = "its CLASS, point allocation or name step wasn't in its switch";
            return null;
        }
        int kl = -1, row = 0;
        for (var k = 0; k < cases.Length && kl < 0; k++)
        {
            if (k == kc || k == kp || k == kn || cases[k].Fn == 0)
                continue;
            var f = cases[k].Fn - textRva;
            if (f < 0 || f >= code.Length)
                continue;
            var fn = code.AsSpan(f, Math.Min(0x2000, code.Length - f)).ToArray();
            if (MenuHook.Scan(fn, SigLookRow, 2) is { Count: 1 } r)
            {
                kl = k;
                row = D(fn, r[0] + 4);
            }
        }
        if (kl < 0 || row is < 5 or > 0x10000)
        {
            why = "its CHARACTER EDIT step wasn't found";
            return null;
        }
        why = "";
        return new CreateSites(step, cases[kc].At, cases[kl].At, cases[kp].At, cases[kn].At, kc, kl, kp, kn, row);
    }

    /// <summary>Creation's state now: the step on screen and each step's values (false when it can't be read; a value
    /// out of its range reads -1).</summary>
    public bool ReadCreate(out CreateState st)
    {
        st = new CreateState(CreateScreen.None, -1, -1, -1, -1, -1, -1, -1, -1, Array.Empty<int>());
        CreateFindDone();
        if (_create is not { } c || _sharp == null)
            return false;
        Span<byte> b = stackalloc byte[32];
        // The manager, from the step that was called last with it (CLASS first: every creation starts there).
        nint m = 0;
        int stepNow = -1;
        foreach (var (i, at) in new[] { (0, c.ClassAt), (1, c.PointsAt), (2, c.NameAt) })
        {
            var w = CreateWindows[i];
            var arg = w >= 0 ? SharpArg2(w) : 0;
            if (arg == 0)
                continue;
            var cand = arg - at;
            if (_mem.ReadBytes(cand + c.Step, b[..1]) != 1)
                continue;
            var s = b[0];
            if (s == c.ClassStep || s == c.LookStep || s == c.PointsStep || s == c.NameStep || m == 0)
            {
                m = cand;
                stepNow = s;
                if (s == c.ClassStep || s == c.LookStep || s == c.PointsStep || s == c.NameStep)
                    break;
            }
        }
        if (m == 0)
            return false;
        var screen = stepNow == c.ClassStep ? CreateScreen.Class : stepNow == c.LookStep ? CreateScreen.Look
            : stepNow == c.PointsStep ? CreateScreen.Points : stepNow == c.NameStep ? CreateScreen.Name : CreateScreen.None;
        static int In(int v, int lo, int hi) => v >= lo && v <= hi ? v : -1;
        var cls = _mem.ReadBytes(m + c.ClassAt + ClassCursorAt, b[..1]) == 1 ? In(b[0], 0, 5) : -1;
        int type = -1, color = -1, height = -1, width = -1, lookRow = -1;
        if (_mem.ReadBytes(m + c.LookAt + c.LookRow - 5, b[..6]) == 6)
        {
            type = In(b[0], 0, 7);
            color = In(b[1], 0, 5);
            height = In(b[2], 0, 2);
            width = In(b[3], 0, 2);
            lookRow = In(b[5], 1, 5);
        }
        int points = -1, pointsRow = -1;
        var added = new int[8];
        if (_mem.ReadBytes(m + c.PointsAt + PointsAddedAt, b[..0x13]) == 0x13)
        {
            for (var i = 0; i < 8; i++)
                added[i] = In(BinaryPrimitives.ReadUInt16LittleEndian(b[(2 * i)..]), 0, 99);
            points = In(BinaryPrimitives.ReadUInt16LittleEndian(b[(PointsLeftAt - PointsAddedAt)..]), 0, 99);
            pointsRow = In(b[PointsRowAt - PointsAddedAt], 0, 9);
        }
        st = new CreateState(screen, cls, type, color, height, width, lookRow, points, pointsRow, added);
        return true;
    }
}
