using System.Numerics;
using ChaosGate;

namespace UiMenu;

/// <summary>The game's OK / Cancel confirm on its menu (Gate Out's "Return to Town."): hidden, and drawn as an NPC window
/// growing out of the menu's Gate Out row (Plugin.GateOut). The game's confirm stays open underneath and takes the keys
/// as always.</summary>
internal sealed partial class Plugin
{
    private static readonly string[] ConfirmOptions = { "OK", "Cancel" };
    private double _confirmSince = -1;

    /// <summary>The confirm is up on the top-level menu and UI Menu draws it.</summary>
    private bool ConfirmOurs => ReplaceConfirm && _haveMenu && _menu.OtherPopup && !_menu.ListPage && GateOutAsked;

    /// <summary>The confirm is Gate Out's (in a field or dungeon): Log Out is left to the game, a single action.</summary>
    private bool GateOutAsked => _menu.GateFlag && _menu.Cursor >= 0 && _menu.Cursor < _menu.Entries.Count && _menu.Entries[_menu.Cursor] == 26;

    /// <summary>OK: the game's cursor is walked to OK, then confirm is pressed. Cancel: the back key (the game's
    /// Cancel does the same).</summary>
    private void PickConfirm(int index)
    {
        if (_step != Step.None || !ConfirmOurs)
            return;
        if (index != 0)
        {
            Press(_config.BackKey);
            return;
        }
        StartWalk(new Walk(() => _menu.PopupCursor, () => ConfirmOurs, d => d > 0 ? VkDown : VkUp, 0,
            () => Press(_config.ConfirmKey)), _ctx.Game.Time);
    }
}
