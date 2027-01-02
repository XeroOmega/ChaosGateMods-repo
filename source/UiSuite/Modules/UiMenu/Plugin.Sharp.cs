using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>Sharp game text: the game's own windows that UI Suite doesn't redraw (discard count, trade, treasure
/// windows, the target box, the login and character creation screens...) keep their panels, cursor and colours; their
/// texts are drawn again sharp in the HD font at the game's places, in the game's colours (see ScreenHook.Sharp).</summary>
internal sealed partial class Plugin
{
    // Each window's last good texts (kept while the buffer is being written or holds another frame).
    private readonly List<ScreenHook.Text>[] _sharpTexts = ScreenHook.SharpWindows.Select(_ => new List<ScreenHook.Text>()).ToArray();
    private readonly List<ScreenHook.Text> _sharpCovered = new();
    private readonly string[] _sharpNames = ScreenHook.SharpWindows.Select((_, i) => "Sharp text " + i + "##UiMenu").ToArray();
    private readonly ushort[] _sharpSeen = new ushort[ScreenHook.SharpWindows.Length];
    private readonly double[] _sharpAt = Enumerable.Repeat(-10.0, ScreenHook.SharpWindows.Length).ToArray();

    /// <summary>A window's sharp text is on: its own switch, and the in-game windows' master switch (the screens before
    /// login have only their own, in the settings' "Before login" group).</summary>
    private bool SharpWindowOn(int w) => SharpMay(w, SharpOwn(w));

    /// <summary>The window's own settings (Sharp game text on, this window not switched off).</summary>
    private bool SharpOwn(int w) => (_config.SharpOffMask & (1 << w)) == 0
        && (_config.ReplaceSharpText || ScreenHook.SharpWindows[w].Title);

    private void DrawSharp()
    {
        // Hungry Grunty's window is captured for UI Suite's own windows too (Plugin.Grunty), sharp text on or not.
        var grunty = GruntyOn;
        var mistral = MistralOn;
        var ranking = RankingOn;
        bool On(int w) => SharpWindowOn(w) || (grunty && w == ScreenHook.GruntyWindow) || (mistral && w == ScreenHook.ExchangeWindow)
            || (ranking && w == ScreenHook.RankingWindow);
        var any = false;
        for (var w = 0; w < ScreenHook.SharpWindows.Length && !any; w++)
            any = On(w);
        if (!any || !_screens.CanCapture)
        {
            _screens.SharpOff();
            _screens.SharpHidePanels(ScreenHook.GruntyWindow, false);
            _screens.SharpHidePanels(ScreenHook.ExchangeWindow, false);
            _screens.SharpHidePanels(ScreenHook.RankingWindow, false);
            GruntyIdle();
            MistralIdle();
            return;
        }
        _screens.SharpFrame(w => _screens.SharpHooked(w) && On(w));
        _screens.SharpHidePanels(ScreenHook.GruntyWindow, grunty && GruntyHides());
        _screens.SharpHidePanels(ScreenHook.RankingWindow, ranking && RankingHides());
        _screens.SharpHidePanels(ScreenHook.ExchangeWindow, mistral && MistralHides());
        var now = _ctx.Game.Time;
        var display = Ui.DisplaySize;
        for (var w = 0; w < ScreenHook.SharpWindows.Length; w++)
        {
            if (!_screens.SharpHooked(w) || !On(w))
            {
                if (w == ScreenHook.GruntyWindow)
                    GruntyIdle();
                if (w == ScreenHook.ExchangeWindow)
                    MistralIdle();
                continue;
            }
            var n = _screens.SharpCaptures(w);
            if (n != _sharpSeen[w])
            {
                _sharpSeen[w] = n;
                _sharpAt[w] = now;
            }
            if (now - _sharpAt[w] > 0.2)
            {
                _sharpTexts[w].Clear();
                if (w == ScreenHook.GruntyWindow)
                    GruntyIdle();
                if (w == ScreenHook.ExchangeWindow)
                    MistralIdle();
                continue;
            }
            _screens.ReadSharp(w, _sharpTexts[w]);
            // Grunty's talk has no texts of its own here (only its words, in its text window).
            if (w == ScreenHook.GruntyWindow && grunty && DrawGrunty(_sharpTexts[w]))
                continue;
            if (w == ScreenHook.ExchangeWindow && mistral && DrawMistral(_sharpTexts[w]))
                continue;
            if (w == ScreenHook.RankingWindow && ranking && DrawRanking(_sharpTexts[w]))
                continue;
            if (_sharpTexts[w].Count == 0)
                continue;

            // The game's menu units (512 x 448): on the HUD (centred with Fragment Ultrawide) or across the title
            // screens' picture.
            Func<float, float, Vector2> at;
            float unit;
            Func<ScreenHook.Text, float>? gameWidth = null;
            if (ScreenHook.SharpWindows[w].GameSpace)
            {
                // A 4:3 box of the full picture height, in the middle (Title Bars' frame may be shorter).
                var area = HudSpace.Area(_ctx.Game);
                if (area.Size.X <= 0 || area.Size.Y <= 0)
                    continue;
                var h = area.Size.Y;
                var x0 = area.Pos.X + (area.Size.X - h * 4f / 3f) * 0.5f;
                var y0 = area.Pos.Y;
                var shift = ScreenHook.SharpWindows[w].ShiftY;
                at = (x, y) => new Vector2(x0 + x / 512f * (h * 4f / 3f), y0 + (y + shift) / 448f * h);
                unit = h / 448f * ScreenHook.SharpWindows[w].Scale;
                if (ScreenHook.SharpWindows[w].Centred)
                {
                    var perChar = ScreenHook.GameSpaceAdvance * ScreenHook.SharpWindows[w].Scale / 512f * (h * 4f / 3f);
                    gameWidth = t => t.Value.Length * perChar * (float.IsFinite(t.Scale) && t.Scale > 0 ? t.Scale : 1f);
                }
            }
            else if (ScreenHook.SharpWindows[w].Title)
            {
                var (p0, p1) = TitleBars.TitlePicture.Rect(_ctx.Game, display);
                var size = p1 - p0;
                if (size.X <= 0 || size.Y <= 0)
                    continue;
                at = (x, y) => p0 + new Vector2(x / 512f * size.X, y / 448f * size.Y);
                unit = size.Y / 448f;
            }
            else
            {
                var area = HudSpace.Area(_ctx.Game);
                if (area.Size.X <= 0 || area.Size.Y <= 0)
                    continue;
                at = (x, y) => HudSpace.ToScreen(area, x * ShopUnit, y * ShopUnit, HudSpace.Side.Centre);
                unit = area.Size.Y / (HudSpace.Height / ShopUnit);
            }

            // Character creation's texts under Windows Basic's panel for the step (last frame's): the panel shows them.
            var texts = _sharpTexts[w];
            if (_createCover[w] is { } cv)
            {
                _sharpCovered.Clear();
                _sharpCovered.AddRange(texts.Where(t => t.X < cv.X0 || t.X > cv.X1 || t.Y < cv.Y0 || t.Y > cv.Y1));
                texts = _sharpCovered;
            }
            DrawCapturedTexts(_sharpNames[w], texts, at, unit, _config.SharpTextSize, _config.SharpTextNudge, gameWidth);
        }
    }
}
