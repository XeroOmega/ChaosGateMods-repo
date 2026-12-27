using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>The login box (Windows Basic): UI Suite draws it in its own window and the menu's colours over the game's,
/// from the box's own fields (ScreenHook.ReadLogin): the username, the Password row as random runes, as many as the '*'s the
/// game shows (only the password's length is read, never its characters), the status line, Players Online, and the game's
/// focused row lit. The game keeps the box: it takes every key, types, logs in. Nothing here is clickable (Windows+ adds
/// that). Places are the game's (its units, 512 x 448 over TitlePicture.Rect, measured at 1920 x 1080) across the title screens' picture.</summary>
internal sealed partial class Plugin
{
    private const string LoginBoxWindow = "Login##UiMenu";
    private static readonly string[] LoginWindows = { LoginBoxWindow };
    private uint _loginSeen;
    private double _loginAt = -10;
    private bool _loginFixed;
    /// <summary>Why the login box isn't drawn now (for its settings row and the probe; empty while it is).</summary>
    private string _loginWhy = "";
    /// <summary>The last read, without any text (for the probe): focus, the '*' count, flags, the call count.</summary>
    private string _loginProbe = "";

    /// <summary>The Password row's runes, one per character the game holds: each character typed gets a new random rune
    /// (Backspace, then typing again, gives another); those before it keep theirs. They say nothing of what was typed,
    /// only how many characters there are.</summary>
    private readonly List<uint> _loginGlyphs = new();

    /// <summary>The runes for <paramref name="count"/> characters: new ones drawn for the places past the shortest the
    /// count has been since the last frame.</summary>
    private void LoginGlyphsFor(int count)
    {
        if (_loginGlyphs.Count > count)
            _loginGlyphs.RemoveRange(count, _loginGlyphs.Count - count);
        while (_loginGlyphs.Count < count)
            _loginGlyphs.Add((uint)Random.Shared.Next() | 1u);
    }

    private uint LoginGlyph(int i) => i < _loginGlyphs.Count ? _loginGlyphs[i] : 1u;

    /// <summary>For Windows+: what the box shows, where it is, and the presses (as the gate's: one at a time, never
    /// while the menu's own walk or press runs).</summary>
    private void LoginPlusFill(ScreenHook.LoginView v, Vector2 at, Vector2 size, float fs, double now)
    {
        var p = GameLogin.View;
        p.At = now;
        p.User = v.User;
        p.Status = v.Status;
        p.Glyphs.Clear();
        p.Glyphs.AddRange(_loginGlyphs);
        p.Players = v.Players;
        p.Focus = v.Focus;
        p.Busy = v.Busy;
        p.Reset = v.Reset;
        p.Confirm = v.Confirm;
        p.Anchor = at;
        p.Size = size;
        p.Body = fs;
        p.ConfirmKey = _config.ConfirmKey;
        p.PressNow = vk =>
        {
            if (_step != Step.None || _walk != null || _plusKey != 0)
                return false;
            // The game's text input is always on at the login box: its keys go through it (Up, Down, Enter).
            PressInText(vk);
            return true;
        };
    }

    private bool LoginLive => ReplaceLogin && _ctx.Game.Time - _loginAt < 0.2;

    /// <summary>Windows+ draws the login box now (it asked lately): this part only reads it for Windows+.</summary>
    private bool PlusLogin => GameLogin.Wanted(_ctx.Game.Time);

    private void DrawLogin()
    {
        var now = _ctx.Game.Time;
        var plus = PlusLogin;
        if (!ReplaceLogin && !plus)
        {
            _loginWhy = "off";
            return;
        }
        var w = ScreenHook.LoginWindow;
        if (w < 0 || !_screens.SharpHooked(w))
        {
            _loginWhy = "the login box isn't hooked: " + (_screens.LoginFenceWhy.Length > 0 ? _screens.LoginFenceWhy : _screens.SharpStatus);
            GameLogin.Status = _loginWhy;
            GameLogin.StatusAt = now;
            return;
        }
        GameLogin.Status = "found";
        GameLogin.StatusAt = now;
        if (!_screens.ReadLogin(out var v))
        {
            _loginWhy = "the login box hasn't been drawn";
            return;
        }
        if (v.Calls != _loginSeen)
        {
            _loginSeen = v.Calls;
            _loginAt = now;
        }
        _loginProbe = $"calls {v.Calls}, focus {v.Focus}, user {v.User.Length} chars, stars {v.Stars}, status {v.Status.Length} chars, "
            + $"players {v.Players}, busy {v.Busy}, reset {v.Reset}, confirm {v.Confirm}";
        LoginGlyphsFor(Math.Clamp(v.Stars, 0, 64));
        if (now - _loginAt > 0.2)
        {
            _loginWhy = "the login box isn't up";
            return;
        }
        _loginWhy = "";
        _artLoginAt = now;
        _vhScreen = "Login";
        if (!_loginFixed)
        {
            _loginFixed = true;
            AppDomain.CurrentDomain.SetData("HudEditor.Fixed:UiSuite/" + LoginBoxWindow, true);
        }

        var (pic0, pic1) = TitleBars.TitlePicture.Rect(_ctx.Game, Ui.DisplaySize);
        var size = pic1 - pic0;
        if (size.X <= 0 || size.Y <= 0)
            return;
        Vector2 U(float x, float y) => pic0 + new Vector2(x / 512f * size.X, y / 448f * size.Y);
        var uy = size.Y / 448f;
        // The game's login texts are about 16 of its units high (about 40 px at 1080): 0.8 of the character select size.
        var fs = Math.Clamp(_config.CharTextSize * 1.0f * uy, 8f, 80f);
        var s = fs / 21f;
        var pal = Scheme;
        Look("menu");

        // The game's box: x 96 to 416, y 205 to 390; Players Online at y 235, the fields x 192 to 390 (y 252 to 287 and
        // 307 to 343), their labels right-aligned at x 184, the status line at y 368 from x 123.
        // Its LOGIN tab reaches up and left of the box (x 90, y 193): covered too.
        var p0 = U(90, 192);
        var p1 = U(418, 392);
        var title = v.Reset ? "RESET PASSWORD" : "LOGIN";
        if (plus)
        {
            LoginPlusFill(v, p0, p1 - p0, fs, now);
            return;
        }
        CharWindow(LoginBoxWindow, p0, p1, title, s, pal, true, null, () =>
        {
            var a = _config.Opacity;
            var tfs = fs * _tk;
            if (v.Players >= 0)
            {
                var line = "Players Online: " + v.Players;
                var tw = SuiteText.Measure(line, Font.Body, tfs);
                SuiteText.Text(new Vector2(U(123, 0).X, U(0, 235).Y - tw.Y * 0.5f), pal.Text, line, Font.Body, tfs);
            }
            var second = v.Confirm ? "Confirm:" : v.Reset ? "New pass:" : "Password:";
            // Row 0 the username, row 1 the password ('*'s, as many as the game shows: its length only).
            Row(0, "Username:", v.User, 0, 252, 287);
            Row(1, second, "", Math.Clamp(v.Stars, 0, 64), 307, 343);
            if (v.Status.Length > 0)
            {
                var tw = SuiteText.Measure(v.Status, Font.Body, tfs);
                SuiteText.Text(new Vector2(U(123, 0).X, U(0, 368).Y - tw.Y * 0.5f), pal.TrimBright, v.Status, Font.Body, tfs);
            }

            // text: the username; glyphs: the Password row's count (one random rune each, see _loginGlyphs).
            void Row(int row, string label, string text, int glyphs, float y0, float y1)
            {
                var lit = row == v.Focus;
                var f0 = U(192, y0);
                var f1 = U(390, y1);
                var lw = SuiteText.Measure(label, Font.Body, tfs);
                var cy = (f0.Y + f1.Y) * 0.5f;
                SuiteText.Text(new Vector2(U(184, 0).X - lw.X, cy - lw.Y * 0.5f), lit ? pal.TrimBright : pal.Text, label, Font.Body, tfs);
                ChaosGate.Draw.RectFilled(f0, f1, pal.Plate with { W = a }, 4f * s);
                if (lit)
                    BasicStyle.LitRow(f0, f1, s, pal, a, diamond: false, rim: false);
                ChaosGate.Draw.Rect(f0, f1, (lit ? pal.TrimBright : pal.Edge) with { W = a }, 4f * s, (lit ? 1.5f : 1f) * s);
                // Past the lit row's diamond.
                var x = f0.X + 20f * s;
                var tw = SuiteText.Measure(text, Font.Body, tfs);
                if (text.Length > 0)
                    SuiteText.Text(new Vector2(x, cy - tw.Y * 0.5f), pal.Text, text, Font.Body, tfs);
                if (glyphs > 0)
                {
                    // Runes the size of the text's capitals, kept inside the field.
                    var gh = tfs * 0.72f;
                    var gw = gh * 0.7f;
                    var step = gw + gh * 0.4f;
                    var room = Math.Max(0, (int)((f1.X - 12f * s - x) / step));
                    var n = Math.Min(glyphs, room);
                    for (var i = 0; i < n; i++)
                        XeroMods.Glyphs.Rune(new Vector2(x + i * step, cy - gh * 0.5f), gw, gh, LoginGlyph(i), pal.Text with { W = a },
                            MathF.Max(1f, 1.6f * s));
                    tw = new Vector2(n * step - gh * 0.4f, tw.Y);
                }
                // The caret after the text on the focused row (none while the game is busy logging in).
                if (lit && !v.Busy && (now % 1.0) < 0.6)
                {
                    var cx = x + tw.X + 2f * s;
                    ChaosGate.Draw.Line(new Vector2(cx, cy - tfs * 0.45f), new Vector2(cx, cy + tfs * 0.45f), pal.TrimBright with { W = a }, 1.5f * s);
                }
            }
        }, passive: true);
    }
}
