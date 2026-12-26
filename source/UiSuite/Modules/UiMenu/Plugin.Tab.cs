using System.Numerics;
using ChaosGate;

namespace UiMenu;

/// <summary>
/// The confirm tab: a small closed tab at the bottom right of a window that can ask OK / Cancel (the main menu, the shop
/// window, the help box). When the game asks, the OK / Cancel box opens out of that tab (on top of it), the window that
/// asked dims and stops taking clicks (its Virtual Hitboxes boxes too) until an option is picked. The options are a
/// vertical list, so the game's Up / Down (a controller's too) walk them as always.
/// </summary>
internal sealed partial class Plugin
{
    private const float ConfTabW = 58f, ConfTabH = 9f, ConfTabInset = 18f;
    private static float PopTime => MathF.Max(1e-3f, BasicStyle.OpenTime);

    /// <summary>The only UI Suite window whose clicks count while a confirm is up (null: all of them). Set at the start of
    /// each frame from what was up the frame before.</summary>
    private string? _modalPanel;

    /// <summary>Which window the shop's OK / Cancel opened out of last frame: 0 none, 1 the help box, 2 the shop window.</summary>
    private int _popParent;
    private float _popT;

    /// <summary>Which edge of its window a tab is on: the bottom (at the right), or the right side (near the top).</summary>
    private enum TabSide { Bottom, Right }

    private static (Vector2 Min, Vector2 Max) TabRect(Vector2 pMin, Vector2 pMax, float s, TabSide side = TabSide.Bottom)
    {
        if (side == TabSide.Right)
        {
            var y0 = pMin.Y + ConfTabInset * 2f * s;
            return (new Vector2(pMax.X - 1f * s, y0), new Vector2(pMax.X + ConfTabH * s, y0 + ConfTabW * s));
        }
        var x1 = pMax.X - ConfTabInset * s;
        return (new Vector2(x1 - ConfTabW * s, pMax.Y - 1f * s), new Vector2(x1, pMax.Y + ConfTabH * s));
    }

    /// <summary>How far a pop-out is open (0..1, eased) since <paramref name="since"/>.</summary>
    private float PopOpen(double since)
    {
        var t = (float)Math.Clamp((_ctx.Game.Time - since) / PopTime, 0, 1);
        return 1f - (1f - t) * (1f - t) * (1f - t);
    }

    /// <summary>The box's full place (its top right at the tab's top right, kept on screen) and, opened
    /// <paramref name="t"/>, the part of it shown: it grows out of the tab.</summary>
    private static (Vector2 Pos, Vector2 ShowMin, Vector2 ShowMax) FromTab(Vector2 pMin, Vector2 pMax, Vector2 size, float s, float t,
        TabSide side = TabSide.Bottom)
    {
        var (tMin, tMax) = TabRect(pMin, pMax, s, side);
        var disp = Ui.DisplaySize;
        // Bottom: its top right at the tab's top right, below the window. Right: its top left at the tab, beside it
        // (on the window's left instead when there is no room on the right).
        var pos = side == TabSide.Right ? new Vector2(tMin.X, tMin.Y - ConfTabInset * s) : new Vector2(tMax.X - size.X, tMin.Y);
        if (side == TabSide.Right && pos.X + size.X > disp.X)
            pos.X = pMin.X - size.X;
        pos.X = Math.Clamp(pos.X, 0, Math.Max(0, disp.X - size.X));
        pos.Y = Math.Clamp(pos.Y, 0, Math.Max(0, disp.Y - size.Y));
        var showMin = Vector2.Lerp(tMin, pos, t);
        var showMax = Vector2.Lerp(tMax, pos + size, t);
        return (pos, showMin, showMax);
    }

    /// <summary>The closed tab under a window, in a little window of its own (it hangs below the window's edge). Hidden
    /// while the box is open over it.</summary>
    private void DrawTab(string id, Vector2 pMin, Vector2 pMax, float s, MenuColors.Palette pal, float a, TabSide side = TabSide.Bottom)
    {
        if (a <= 0.01f)
            return;
        var (min, max) = TabRect(pMin, pMax, s, side);
        var flags = WindowFlags.NoDecoration | WindowFlags.NoMove | WindowFlags.NoSavedSettings | WindowFlags.NoNav
            | WindowFlags.NoScrollWithMouse | WindowFlags.NoBackground | WindowFlags.NoFocusOnAppearing | WindowFlags.NoInputs;
        Ui.SetNextWindowPos(min, Cond.Always);
        Ui.SetNextWindowSize(max - min, Cond.Always);
        Ui.PushStyleVar(StyleVar.WindowPadding, Vector2.Zero);
        if (Ui.Begin(id + " tab##UiMenu", flags | UiSuite.ModuleContext.Pass(id + " tab##UiMenu")))
        {
            ChaosGate.Draw.RectFilled(min, max, pal.Plate with { W = pal.PlateAlpha * a }, 4f * s);
            ChaosGate.Draw.Rect(min, max, pal.Edge with { W = a }, 4f * s, 1.5f * s);
        }
        Ui.End();
        Ui.PopStyleVar();
    }

    /// <summary>Dims a window that asked (inside its Begin), as far as the box is open.</summary>
    private static void Dim(Vector2 min, Vector2 max, float s, float t)
    {
        if (t > 0)
            ChaosGate.Draw.RectFilled(min, max, new Vector4(0, 0, 0, 0.5f * t), 6f * s);
    }

    /// <summary>Start of the frame: which window alone takes clicks, from last frame's pop-outs.</summary>
    private void UpdateModal()
    {
        // Gate Out's OK / Cancel: the menu alone (the confirm is on it, Plugin.GateOut).
        _modalPanel = _haveMenu && ConfirmOurs && _confirmSince >= 0 || GateOutChoices ? MenuPanel
            : _popParent != 0 ? ChoicePanel
            : null;
    }
}
