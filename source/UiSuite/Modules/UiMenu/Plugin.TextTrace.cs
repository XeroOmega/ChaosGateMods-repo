namespace UiMenu;

/// <summary>
/// A dormant data tap for Mod Tools: while an unlocked Mod Tools runs (ModTools.Active), each change of the game's
/// text window (the NPC dialog's or the description's) goes into its trace as the window's raw bytes, to find what
/// marks an NPC's last page. Nothing runs or is kept otherwise.
/// </summary>
internal sealed partial class Plugin
{
    private readonly byte[] _winRaw = new byte[0xA0], _winLast = new byte[0xA0];

    private void TraceTextWindow(bool dialog, string title)
    {
        if (!ModToolsLink.Active || _diag == null)
            return;
        if (!_screens.ReadTextWindowRaw(dialog, _winRaw))
            return;
        // The fade (+0x92) moves every frame of a fade; a change only counts elsewhere.
        _winRaw[0x92] = _winRaw[0x93] = 0;
        if (_winRaw.AsSpan().SequenceEqual(_winLast))
            return;
        _winRaw.CopyTo(_winLast, 0);
        var first = _boxLines.Count > 0 ? _boxLines[0] : "";
        _diag.Trace($"{(dialog ? "dialog" : "help")} window \"{title}\" / \"{first}\" ({_boxLines.Count} lines): "
            + $"0x60 {Convert.ToHexString(_winRaw, 0x60, 0x40)}");
    }
}
