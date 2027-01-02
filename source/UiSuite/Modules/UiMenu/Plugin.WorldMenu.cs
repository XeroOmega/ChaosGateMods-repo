using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>The World screen's menu after login (LOBBY / GUILD / BBS / RANKING / QUIT and the help bar under it, all
/// pictures in the game): the game still runs it, keeps its cursor and acts on its keys; its panels and sprites are
/// skipped while UI Suite draws its own list and help bar where the game's are, in the menu's colours, with the game's
/// cursor lit, clickable. Places are the game's (its units, 512 x 448, measured at 1920 x 1080) across the title
/// screens' picture, as character select's.</summary>
internal sealed partial class Plugin
{
    private const string WorldListWindow = "World menu##UiMenu", WorldHelpWindow = "World menu help##UiMenu";
    private static readonly string[] WorldEntries = { "LOBBY", "GUILD", "BBS", "RANKING", "QUIT" };
    private static readonly string[] WorldHelp =
        { "Join a Lobby", "View Guild Information", "View the BBS Forums", "View the Rankings", "Return to the Desktop" };
    private static readonly string[] WorldWindows = { WorldListWindow, WorldHelpWindow };
    private ushort _worldSeen;
    private double _worldAt = -10;
    private bool _worldFixed;
    /// <summary>The picture rect the World menu and character select were last drawn across (for the diagnostic).</summary>
    private string _worldPicture = "", _charPictureDrawn = "";

    /// <summary>The game's words for the menu (LOBBY / GUILD / BBS and RANKING / QUIT / LIST, each plain, lit and dim; client
    /// 0.1.825a, found with the overlay's texswap dumps): some are drawn outside the menu's function (the glow beside
    /// it), so they are swapped for empty ones while UI Suite draws the menu, and given back the moment it doesn't.</summary>
    private static readonly TextureKey[] WorldWordTextures =
    {
        new(256, 128, 0x93125e0a1ac052ba), new(256, 128, 0xf40a2c94d3e1b784), new(256, 128, 0xf911e28c75b0738e),
        new(256, 128, 0x137676bf0c56d66e), new(256, 128, 0xc103efa10ec5d948), new(256, 128, 0x737bbbfd7264a56c),
    };
    private readonly List<TextureSwap> _worldWords = new();
    private bool _worldWordsHidden;

    /// <summary>The game's menu words hidden or shown (registered the first time they are hidden).</summary>
    private void HideWorldWords(bool hide)
    {
        if (hide == _worldWordsHidden)
            return;
        if (hide && _worldWords.Count == 0)
        {
            if (TextureSwap.State is not (TextureSwapState.On or TextureSwapState.OnWithLog))
                return;
            foreach (var key in WorldWordTextures)
                if (TextureSwap.Register(key, new byte[key.Width * key.Height * 4], 0, "UiSuite World menu words") is { } s)
                    _worldWords.Add(s);
        }
        foreach (var s in _worldWords)
            s.Enabled = hide;
        _worldWordsHidden = hide;
    }

    private void DisposeWorldWords()
    {
        foreach (var s in _worldWords)
            s.Dispose();
        _worldWords.Clear();
        _worldWordsHidden = false;
    }

    private bool WorldLive => ReplaceWorldMenu && _screens.WorldHooked && _ctx.Game.Time - _worldAt < 0.2;

    private void PickWorldEntry(int index)
    {
        if (_step != Step.None || !WorldLive || _screens.WorldCursor < 0)
            return;
        if (_screens.WorldCursor != index)
        {
            StartWalk(new Walk(() => _screens.WorldCursor, () => WorldLive, d => d > 0 ? VkDown : VkUp, index,
                _config.ClickMode == 1 ? null : () => PickWorldEntry(index)), _ctx.Game.Time);
            return;
        }
        _wantCursor = index;
        _confirmAfterMouseUp = true;
        _cursorReady = () => WorldLive && _screens.WorldCursor == index;
        _key = _config.ConfirmKey;
        _step = Step.Cursor;
        _stepAt = _ctx.Game.Time;
    }

    private void DrawWorldMenu()
    {
        var drawn = false;
        try
        {
            drawn = DrawWorldMenuNow();
        }
        finally
        {
            // Also hidden ahead, while character select or the login box is (just) up: the World screen's first frames
            // come before UI Suite's first capture of its menu, and the game's words (its yellow help line) showed there.
            var t = _ctx.Game.Time;
            HideWorldWords(drawn || (ReplaceWorldMenu && (t - _artCharsAt < 1.0 || t - _artLoginAt < 1.0)));
        }
    }

    /// <summary>True when UI Suite drew the menu this frame.</summary>
    private bool DrawWorldMenuNow()
    {
        var plus = GameWorld.Wanted(_ctx.Game.Time);
        if (!ReplaceWorldMenu && !plus)
            return false;
        if (!_screens.CanCapture || !_screens.WorldHooked)
        {
            GameWorld.Status = "the World menu isn't hooked: " + _screens.WorldStatus;
            GameWorld.StatusAt = _ctx.Game.Time;
            return false;
        }
        GameWorld.Status = "found";
        GameWorld.StatusAt = _ctx.Game.Time;
        // As character select: 8 of the game's frames ride out a stall of ours.
        _screens.CaptureWorldFor(8);
        var now = _ctx.Game.Time;
        var n = _screens.WorldCaptures;
        if (n != _worldSeen)
        {
            _worldSeen = n;
            _worldAt = now;
        }
        if (now - _worldAt > 0.2)
            return false;
        var cursor = _screens.WorldCursor;
        if (cursor < 0)
            return false;
        _vhScreen = "World menu";
        _artWorldAt = now;
        _worldPicked = cursor;
        if (!_worldFixed)
        {
            _worldFixed = true;
            foreach (var id in new[] { WorldListWindow, WorldHelpWindow })
                AppDomain.CurrentDomain.SetData("HudEditor.Fixed:UiSuite/" + id, true);
        }

        var (pic0, pic1) = TitleBars.TitlePicture.Rect(_ctx.Game, Ui.DisplaySize);
        var size = pic1 - pic0;
        if (size.X <= 0 || size.Y <= 0)
            return false;
        _worldPicture = $"{pic0.X:0},{pic0.Y:0} to {pic1.X:0},{pic1.Y:0}";
        Vector2 U(float x, float y) => pic0 + new Vector2(x / 512f * size.X, y / 448f * size.Y);
        var uy = size.Y / 448f;
        var fs = Math.Clamp(_config.CharTextSize * 1.5f * uy, 10f, 120f);
        var s = fs / 21f;
        var pal = Scheme;
        Look("menu");

        // The list: the game's entries are right-aligned at about x 440, from y 204, 41 apart (in the picture's units:
        // at 1920 x 1080 it spans the window's width).
        const float top = 204f, step = 41f;
        var rowH = U(0, step).Y - U(0, 0).Y;
        var w = WorldEntries.Max(e => SuiteText.Measure(e, Font.Body, fs * _tk).X);
        var right = U(440, 0).X;
        var pad = 14f * s;
        // 14 units wider on the left than its text needs: the game's own entries reach further left than UI Suite's
        // (the "R" of its RANKING showed beside the window).
        var cover = U(14, 0).X - U(0, 0).X;
        var p0 = new Vector2(right - w - pad * 2.5f - cover, U(0, top).Y - rowH * 0.5f - 20f * s - pad);
        var p1 = new Vector2(right + pad, U(0, top + step * (WorldEntries.Length - 1)).Y + rowH * 0.5f + pad);
        // Windows+ draws the menu: the view instead of our list and help bar (the game's stay hidden, the strip covered).
        if (plus)
        {
            var v = GameWorld.View;
            v.At = now;
            v.Entries.Clear();
            v.Entries.AddRange(WorldEntries);
            v.Cursor = cursor;
            v.Help = WorldHelp[cursor];
            v.Anchor = p0;
            v.Size = p1 - p0;
            v.Body = fs;
            v.ConfirmKey = _config.ConfirmKey;
            v.BackKey = _config.BackKey;
            v.PressNow = vk =>
            {
                if (_step != Step.None || _walk != null || _plusKey != 0)
                    return false;
                Press(vk);
                return true;
            };
            v.Press = vk =>
            {
                if (_step == Step.None && _walk == null && _plusKey == 0)
                    Press(vk);
                else if (_plusKey == 0)
                    _plusKey = vk;
            };
        }
        else
        CharWindow(WorldListWindow, p0, p1, "MENU", s, pal, true, null, () =>
        {
            var a = _config.Opacity;
            for (var i = 0; i < WorldEntries.Length; i++)
            {
                var cy = U(0, top + i * step).Y;
                var h0 = new Vector2(p0.X + pad * 0.5f, cy - rowH * 0.5f);
                var h1 = new Vector2(p1.X - pad * 0.5f, cy + rowH * 0.5f);
                Ui.CursorScreenPos = h0;
                Ui.PushId(WorldListWindow + i);
                Ui.Dummy(h1 - h0);
                var hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                var idx = i;
                Clickable(WorldListWindow + i, WorldEntries[i], h0, h1, "UiSuite/" + WorldListWindow, clicked, () => PickWorldEntry(idx));
                if (hovered && i != cursor)
                    BasicStyle.HoverRow(h0, h1, s, pal, a, rounding: 3f);
                if (i == cursor)
                {
                    BasicStyle.LitRow(h0, h1, s, pal, a, diamond: false);
                    ChaosGate.Draw.Rect(h0, h1, pal.TrimBright with { W = a }, 3f * s, 1.5f * s);
                }
                var tw = SuiteText.Measure(WorldEntries[i], Font.Body, fs * _tk);
                SuiteText.Text(new Vector2(right - tw.X, cy - tw.Y * 0.5f), i == cursor ? pal.TrimBright : pal.Text, WorldEntries[i],
                    Font.Body, fs * _tk);
            }
        });

        // With Title Bars hiding the background: the game's yellow strip under the help bar (a fill, no texture to swap)
        // is covered black from right of the sword (x 125) to the picture's edge, behind every window.
        if (AppDomain.CurrentDomain.GetData(TitleBars.Plugin.HiddenKey) is true)
        {
            var s0 = U(125, 405.5f);
            var s1 = U(512, 454);
            // The strip's end left of the sword (the picture's edge to the blade, x 0 to 6.5).
            var l0 = U(0, 405.5f);
            var l1 = U(6.5f, 454);
            Ui.SetNextWindowPos(l0, Cond.Always);
            Ui.SetNextWindowSize(s1 - l0, Cond.Always);
            Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
            try
            {
                if (Ui.Begin("World strip##UiMenu", WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings
                        | WindowFlags.NoNav | WindowFlags.NoBackground | WindowFlags.NoInputs | WindowFlags.NoFocusOnAppearing
                        | WindowFlags.NoBringToFrontOnFocus))
                {
                    ChaosGate.Draw.RectFilled(s0, s1, new Vector4(0, 0, 0, 1));
                    ChaosGate.Draw.RectFilled(l0, l1, new Vector4(0, 0, 0, 1));
                }
            }
            finally
            {
                Ui.End();
                Ui.PopStyleVar();
            }
        }

        if (plus)
            return true;

        // The help bar: the game's runs along the bottom of the picture, x 157 to 447, y 407 to 452. A plain plate: no
        // header (there's no title), the line in the middle.
        var hfs = fs * 0.8f;
        var b0 = U(157, 407);
        var b1 = U(447, 452);
        Ui.SetNextWindowPos(b0, Cond.Always);
        Ui.SetNextWindowSize(b1 - b0, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        try
        {
            if (Ui.Begin(WorldHelpWindow, WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
                    | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs
                    | UiSuite.ModuleContext.Pass(WorldHelpWindow)))
            {
                RegisterWindow("UiSuite/" + WorldHelpWindow);
                var a = _config.Opacity;
                ChaosGate.Draw.RectFilled(b0, b1, pal.Plate with { W = 1f }, 6f * s);
                DrawEdge(b0, b1, s, pal, a);
                var th = SuiteText.Measure(WorldHelp[cursor], Font.Body, hfs * _tk).Y;
                SuiteText.Text(new Vector2(b0.X + 20f * s, (b0.Y + b1.Y - th) * 0.5f), pal.Text, WorldHelp[cursor], Font.Body, hfs * _tk);
            }
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar();
        }
        return true;
    }
}
