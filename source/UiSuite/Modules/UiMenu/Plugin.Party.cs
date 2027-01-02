using System.Numerics;
using System.Text;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>
/// UI Suite's party card (testing, off by default): the game's own card (bottom left) is skipped (PartyCardHook) and
/// UI Suite draws one from the party the game keeps in its HUD object: each member's name, HP and SP, with gauges, in
/// the menu's colours. Out of a party: your own entry. Shown only while the game would draw its card (so it goes with
/// the HUD in menus and cut-scenes). Placed and hidden in the HUD Layout Editor ("UiSuite: Party card").
/// Not yet: level, EXP, portraits (the stats record and the 0xA8 member records, game-notes "PARTY CARD FOUND").
/// Buffs are UI Suite's Status effects part's (the game's buff icons go with the game's card).
/// </summary>
internal sealed partial class Plugin
{
    private const string PartyWindow = "Party card##UiMenu", PartyPanel = "UiSuite/" + PartyWindow;
    private const string PartySelfPlaced = "HudEditor.SelfPlaced:" + PartyPanel, PartyMove = "HudEditor.Move:" + PartyPanel;
    // HUD object fields (client 0.1.825): the party's 56-byte entries and their count, your own entry out of a party.
    private const int H_Members = 0x15A0, H_MemberCount = 0x15A8, H_Self = 0x2770, MemberStride = 0x38;
    // An entry: the name (a string: capacity +0, pointer +8, length +16), then u16 HP, max HP, SP, max SP.
    private const int E_NamePtr = 8, E_NameLen = 16, E_Hp = 24, E_MaxHp = 26, E_Sp = 28, E_MaxSp = 30;

    private readonly PartyCardHook _party = new();
    private readonly record struct PartyMember(string Name, int Hp, int MaxHp, int Sp, int MaxSp);
    private readonly List<PartyMember> _members = new();
    private uint _partyCallsSeen;
    private double _partyCallsAt = -10;
    /// <summary>For the settings page: what the card read last.</summary>
    private string PartyNow = "";
    private bool _partyLogged;

    private void DrawParty()
    {
        if (!_config.PartyCard || OptionsUp)
        {
            if (_party.Hooked)
                _party.SkipFor(0);
            AppDomain.CurrentDomain.SetData(PartySelfPlaced, null);
            PartyNow = "";
            return;
        }
        _party.Install(_ctx);
        if (!_party.Hooked)
            return;
        // Only while the game draws its card (its calls go on, skipped or not).
        var now = _ctx.Game.Time;
        var calls = _party.CallCount;
        if (calls != _partyCallsSeen)
            (_partyCallsSeen, _partyCallsAt) = (calls, now);
        if (now - _partyCallsAt > 0.25)
        {
            PartyNow = "the game draws no party card now";
            return;
        }
        if (!ReadParty(_party.HudObject))
        {
            // Can't read it: the game's card stays.
            PartyNow = "the party could not be read: the game's card stays";
            if (!_partyLogged)
            {
                _partyLogged = true;
                _ctx.Log.Info("party card: the party could not be read on this client (the game's card stays)");
            }
            return;
        }
        PartyNow = string.Join(", ", _members.Select(m => $"{m.Name} {m.Hp}/{m.MaxHp} HP {m.Sp}/{m.MaxSp} SP"));
        // Once a game start, for bug reports: how many it read (names and numbers stay on the settings page).
        if (!_partyLogged)
        {
            _partyLogged = true;
            _ctx.Log.Info($"party card: reading the game's party ({_members.Count} {(_members.Count == 1 ? "entry" : "entries")})");
        }
        // One call a member each game frame: enough for a stall of ours (UI Suite draws 15-25 times a second there).
        var move = EditorMove(PartyMove);
        _party.SkipFor(8 * Math.Max(1, _members.Count));
        DrawPartyCard(move);
    }

    private bool ReadParty(nint h)
    {
        _members.Clear();
        var mem = _ctx.Memory;
        if (h == 0 || !mem.Read<long>(h + H_MemberCount, out var count) || count is < 0 or > 3)
            return false;
        if (count == 0)
            return Member(h + H_Self);
        if (!mem.Read<nint>(h + H_Members, out var list) || list == 0)
            return false;
        for (var i = 0; i < count; i++)
            Member(list + i * MemberStride);
        return _members.Count > 0;

        bool Member(nint e)
        {
            if (!mem.Read<ushort>(e + E_Hp, out var hp) || !mem.Read<ushort>(e + E_MaxHp, out var maxHp)
                || !mem.Read<ushort>(e + E_Sp, out var sp) || !mem.Read<ushort>(e + E_MaxSp, out var maxSp))
                return false;
            // The same sanity check as Custom HUD's: a real entry has a max HP between 1 and 9999.
            if (maxHp is 0 or > 9999 || maxSp > 9999)
                return false;
            var name = "";
            if (mem.Read<nint>(e + E_NamePtr, out var p) && mem.Read<long>(e + E_NameLen, out var len) && p != 0 && len is > 0 and <= 48)
            {
                Span<byte> b = stackalloc byte[(int)len];
                if (mem.ReadBytes(p, b) == b.Length)
                    name = Encoding.UTF8.GetString(b);
            }
            _members.Add(new PartyMember(name, hp, maxHp, sp, maxSp));
            return true;
        }
    }

    private void DrawPartyCard((float X, float Y, float Scale, bool Hidden)? move)
    {
        var area = HudSpace.Area(_ctx.Game);
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return;
        Look("shop");
        var unit = area.Size.Y / (HudSpace.Height / ShopUnit);
        var grow = LookScale("shop") * (move?.Scale ?? 1f);
        var fs = Math.Clamp(_config.ShopTextSize * unit * grow, 8f, 80f) * _tk;
        var s = fs / 14f;
        var lfs = fs * 0.8f;
        var pal = Scheme;
        var a = _config.Opacity;

        // Sizes: a column each member side by side, as the game's card (name, then HP and SP gauges with numbers).
        var nameW = _members.Select(m => SuiteText.Measure(m.Name, Font.Body, fs).X).DefaultIfEmpty(0).Max();
        var numW = _members.Select(m => MathF.Max(SuiteText.Measure($"{m.Hp}/{m.MaxHp}", Font.Body, lfs).X,
            SuiteText.Measure($"{m.Sp}/{m.MaxSp}", Font.Body, lfs).X)).DefaultIfEmpty(0).Max();
        var labelW = SuiteText.Measure("HP", Font.Body, lfs).X;
        var barW = fs * 6f;
        var pad = 10f * s;
        var colH = fs * 1.3f + 2 * lfs * 1.35f;
        var colW = MathF.Max(nameW + 18f * s, labelW + 8f * s + barW + 8f * s + numW);
        var gap = 18f * s;
        var size = new Vector2(pad * 2 + _members.Count * colW + (_members.Count - 1) * gap, pad * 1.6f + colH);

        // Where the game's card is: along the bottom from the left (the HUD's party group, 0..1696 x 1608..3584),
        // its bottom on the HUD's bottom; moved by the HUD Layout Editor.
        // Where you moved the game's card in the HUD Layout Editor (its "Party status" piece), when it says.
        var (movX, movY) = (0f, 0f);
        if (AppDomain.CurrentDomain.GetData("HudEditor.PieceMoves") is Dictionary<string, float[]> moves
            && moves.TryGetValue("status", out var gm) && gm.Length >= 2 && float.IsFinite(gm[0]) && float.IsFinite(gm[1]))
            (movX, movY) = (gm[0], gm[1]);
        var stock = HudSpace.ToScreen(area, 40f + movX, HudSpace.Height - 48f + movY, HudSpace.Side.Left) - new Vector2(0, size.Y);
        stock = Vector2.Clamp(stock, Vector2.Zero, Vector2.Max(Vector2.Zero, Ui.DisplaySize - size));
        AppDomain.CurrentDomain.SetData(PartySelfPlaced, new[] { stock.X, stock.Y, size.X / (move?.Scale ?? 1f), size.Y / (move?.Scale ?? 1f) });
        if (move is { Hidden: true })
            return;
        var pos = stock + (move is { } mv ? new Vector2(mv.X, mv.Y) : Vector2.Zero);
        var max = pos + size;
        var colX = pos.X + pad;

        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs
            | WindowFlags.NoBringToFrontOnFocus;
        Ui.SetNextWindowPos(pos, Cond.Always);
        Ui.SetNextWindowSize(size, Cond.Always);
        try
        {
            if (!Ui.Begin(PartyWindow, flags | UiSuite.ModuleContext.Pass(PartyWindow)))
                return;
            ChaosGate.Draw.RectFilled(pos, max, pal.Plate with { W = pal.PlateAlpha * a }, 6f * s);
            DrawEdge(pos, max, s, pal, a);
            var y = pos.Y + pad;
            var hpCol = new Vector4(0.42f, 0.86f, 0.48f, 1f);
            var spCol = new Vector4(0.40f, 0.64f, 1f, 1f);
            foreach (var m in _members)
            {
                var x = colX;
                ChaosGate.Draw.Diamond(new Vector2(x + 4f * s, y + fs * 0.55f), 3.5f * s, pal.TrimBright with { W = a });
                SuiteText.Text(new Vector2(x + 14f * s, y), pal.Heading with { W = a }, m.Name, Font.Body, fs);
                var gy = y + fs * 1.3f;
                Gauge("HP", m.Hp, m.MaxHp, hpCol, gy);
                Gauge("SP", m.Sp, m.MaxSp, spCol, gy + lfs * 1.35f);
                colX += colW + gap;
            }
            DrawWindowFrame();
        }
        finally
        {
            Ui.End();
        }

        void Gauge(string label, int v, int vmax, Vector4 col, float gy)
        {
            var x = colX;
            var lh = SuiteText.Measure(label, Font.Body, lfs).Y;
            var rh = lfs * 1.35f;
            SuiteText.Text(new Vector2(x, gy + (rh - lh) / 2), pal.Heading with { W = a }, label, Font.Body, lfs);
            x += labelW + 8f * s;
            var bh = MathF.Max(4f * s, rh * 0.42f);
            var b0 = new Vector2(x, gy + (rh - bh) / 2);
            var b1 = b0 + new Vector2(barW, bh);
            var fill = vmax > 0 ? Math.Clamp(v / (float)vmax, 0f, 1f) : 0f;
            ChaosGate.Draw.RectFilled(b0, b1, pal.Plate with { W = 0.9f * a }, 2f * s);
            if (fill > 0)
                ChaosGate.Draw.Gradient(b0, new Vector2(b0.X + barW * fill, b1.Y), col with { W = a }, col with { W = a },
                    col with { W = 0.7f * a }, col with { W = 0.7f * a });
            ChaosGate.Draw.Rect(b0, b1, pal.Line with { W = a }, 2f * s, 1f * s);
            SuiteText.Text(new Vector2(b1.X + 8f * s, gy + (rh - lh) / 2), pal.Text with { W = a }, $"{v}/{vmax}", Font.Body, lfs);
        }
    }
}
