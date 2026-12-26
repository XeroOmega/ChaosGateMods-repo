using System.Numerics;
using ChaosGate;
using XeroMods;

namespace UiMenu;

/// <summary>
/// The shop's OK / Cancel (a purchase, a sale) in three layers:
/// <list type="number">
/// <item>the shop window as it was when the game asked (Plugin.Shop's snapshot), dimmed and not clickable;</item>
/// <item>the OK / Cancel, small buttons one under the other in the shop window's bottom right corner, inside its border,
/// with the game's cursor (a click walks the cursor there and confirms, with the game's own keys);</item>
/// <item>the question the game's help box shows ("Health Drink x1", "Buy for 100 GP."), in the shop's text slot
/// (Plugin.TextSlot): a box in the dimmed window's right column under the price, fitted inside its border (on its tab
/// when there's no room); the help box isn't drawn meanwhile. Nothing else moves or resizes.</item>
/// </list>
/// The dim and the label are drawn on top of everything, so no window order can put them under the shop window.
/// </summary>
internal sealed partial class Plugin
{
    // The confirm the dialog is for, and the shop window's text size and scale (for the buttons' size).
    private double _dlgFor = -10;
    private Vector2 _dlgSize;
    private float _shopBody = 14f, _shopS = 1f;

    /// <summary>A new confirm: forget the last one's question and size.</summary>
    private void ConfirmStarted()
    {
        if (_dlgFor == _confirmStartAt)
            return;
        _dlgFor = _confirmStartAt;
        _dlgSize = Vector2.Zero;
    }

    /// <summary>The OK / Cancel buttons' place: small, one under the other, in the shop window's bottom right corner,
    /// inside its border; <paramref name="n"/> buttons.</summary>
    private (Vector2 Min, Vector2 Max, float Fs, float RowH) ConfirmButtons(int n, IEnumerable<string>? labels = null)
    {
        var (min, max) = _shopBox;
        var s = _shopS;
        var fs = _shopBody * 0.8f;
        var rowH = fs * 1.45f;
        var gap = 3f * s;
        var pad = 8f * s;
        var textW = (labels ?? new[] { "Cancel" }).Select(l => SuiteText.Measure(l, Font.Body, fs * _tk).X).DefaultIfEmpty(0).Max();
        var w = Math.Max(textW + pad * 2.5f, fs * 5f);
        var inner = 14f * s * 0.5f;
        var b1 = new Vector2(max.X - inner, max.Y - inner);
        var b0 = new Vector2(b1.X - w, b1.Y - n * rowH - (n - 1) * gap);
        b0 = Vector2.Max(b0, min + new Vector2(inner));
        return (b0, b1, fs, rowH);
    }

    /// <summary>Layer 1: the shop window (drawn already) dimmed. Layer 3, the question, is its text slot
    /// (Plugin.TextSlot), held for the whole confirm and drawn over the dim, above the buttons.</summary>
    private void DrawShopQuestion(Vector2 pos, Vector2 max, float s, float size)
    {
        ConfirmStarted();
        var t = _choicePopSince < 0 ? 0f : PopOpen(_choicePopSince);
        ChaosGate.Draw.RectFilled(pos, max, new Vector4(0, 0, 0, 0.6f * t), 6f * s, foreground: true);
        var lineH = size * 0.85f * 1.3f;
        var pad = 8f * s;
        var buttons = ConfirmButtons(Math.Max(2, _choicesHeld.Count), _choicesHeld.Select(c => c.Value));
        var above = buttons.Min.Y - 6f * s;
        // The right column under its panels, down to the buttons; else a box above the buttons.
        Vector2 b0, b1;
        if (_shopQuestionArea is { } q && above - q.Min.Y >= lineH * 2 + pad * 2 && q.Max.X - q.Min.X >= size * 5)
            (b0, b1) = (q.Min, new Vector2(q.Max.X, above));
        else
        {
            b1 = new Vector2(buttons.Max.X, above);
            b0 = new Vector2(Math.Max(pos.X + 4 * s, b1.X - (max.X - pos.X) * 0.6f), Math.Max(pos.Y + 4 * s, b1.Y - (lineH * 3 + pad * 2)));
        }
        OfferTextSlot("Shop", ShopWindow, b0, b1, size, s, hold: true, generation: _confirmStartAt, foreground: true);
    }

    /// <summary>Layer 2: the OK / Cancel, small buttons in the shop window's bottom right corner, over its dim.</summary>
    private void DrawShopConfirm(List<ScreenHook.Text> rows, int cursor, float fs, float s, MenuColors.Palette pal)
    {
        ConfirmStarted();
        var now = _ctx.Game.Time;
        if (_choicePopSince < 0)
            _choicePopSince = now;
        var t = PopOpen(_choicePopSince);
        _popParent = 2;
        _popT = t;
        _vhScreen ??= "Shop";
        var (b0, b1, bfs, rowH) = ConfirmButtons(rows.Count, rows.Select(r => r.Value));
        var a = _config.Opacity * Math.Min(1f, t * 1.5f);
        var gap = 3f * _shopS;
        var ss = _shopS;

        // Into the shop window again (the buttons are on it; its own rows take no clicks meanwhile), drawn over its dim.
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing;
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        Ui.PushStyleVar(StyleVar.ItemSpacing, Vector2.Zero);
        try
        {
            if (!Ui.Begin(ShopWindow, flags | UiSuite.ModuleContext.Pass(ShopWindow)))
                return;
            var y = b0.Y;
            for (var i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var h0 = new Vector2(b0.X, y);
                var h1 = new Vector2(b1.X, y + rowH);
                Ui.CursorScreenPos = h0;
                Ui.PushId("shopconfirm" + i);
                Ui.Dummy(h1 - h0);
                var hovered = Ui.IsItemHovered();
                var clicked = Ui.IsItemClicked();
                Ui.PopId();
                var idx = i;
                Clickable("Choice" + i, r.Value, h0, h1, ChoicePanel, clicked, () => PickChoice(idx));
                var lit = i == cursor;
                ChaosGate.Draw.RectFilled(h0, h1, pal.Plate with { W = a }, 4f * ss, true);
                if (lit)
                    BasicStyle.LitRow(h0, h1, ss, pal, a, foreground: true, diamond: false, rim: false);
                else if (hovered)
                    BasicStyle.HoverRow(h0, h1, ss, pal, a, foreground: true, rounding: 4f);
                ChaosGate.Draw.Rect(h0, h1, (lit ? pal.TrimBright : pal.Edge) with { W = a }, 4f * ss, (lit ? 1.5f : 1f) * ss, true);
                var tw = SuiteText.Measure(r.Value, Font.Body, bfs * _tk).X;
                SuiteText.Text(new Vector2((h0.X + h1.X - tw) * 0.5f, y + (rowH - bfs * _tk) * 0.5f),
                    (lit ? pal.TrimBright : pal.Text) with { W = a }, r.Value, Font.Body, bfs * _tk, true);
                y += rowH + gap;
            }
        }
        finally
        {
            Ui.End();
            Ui.PopStyleVar(2);
        }
    }
}
