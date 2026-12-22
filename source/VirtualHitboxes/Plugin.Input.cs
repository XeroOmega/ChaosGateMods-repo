using ChaosGate;

namespace VirtualHitboxes;

public sealed partial class Plugin
{
    /// <summary>Handle window messages (keyboard and mouse events).</summary>
    private void OnWindowMessage(WindowMessage m)
    {
        // Ctrl+F6: Toggle editor overlay.
        if (m.Msg == WM_KEYDOWN && (int)(m.WParam & 0xFF) == VK_F6
            && _config.Hotkey && (m.LParam & (1L << 30)) == 0
            && !_ctx.Game.TextInputOpen
            && (GetKeyState(VK_CONTROL) & 0x8000) != 0)
        {
            _editorToggleRequested = true;
            m.Handled = true;
            return;
        }

        // In editor mode: handle mouse for hitbox manipulation.
        if (_editorActive)
        {
            if (m.Msg is WM_LBUTTONDOWN or WM_LBUTTONUP or 0x204)
                m.Handled = true;
        }
    }

    /// <summary>Handle mouse input in editor mode.</summary>
    private void HandleEditorMouse(WindowMessage m)
    {
        // Editor mouse handling is integrated into the Draw/Update cycle
        // via ImGui's input system. The window messages here are for
        // detecting clicks that should trigger hitbox actions.
    }

    /// <summary>Track which mouse button state changed this frame.</summary>
    private enum MouseButton
    {
        Left = 0,
        Right = 1,
    }
}
