using System.Numerics;
using ChaosGate;

namespace VirtualHitboxes;

/// <summary>
/// Editor overlay component: manages the Ctrl+F6 editor mode with light-green theme.
/// This is a separate class for clarity; the actual drawing is in Plugin.Draw.cs.
/// </summary>
public sealed class EditorOverlay
{
    // Light-green theme colours (#4ADE80).
    public static readonly Vector4 Green = new(0.29f, 0.87f, 0.50f, 1f);
    public static readonly Vector4 GreenFill = new(0.29f, 0.87f, 0.50f, 0.15f);
    public static readonly Vector4 GreenDim = new(0.29f, 0.87f, 0.50f, 0.5f);
    public static readonly Vector4 GreenDark = new(0.15f, 0.45f, 0.25f, 1f);

    /// <summary>Editor state.</summary>
    public enum EditorState
    {
        Idle,
        Hovering,
        Dragging,
        Resizing,
    }

    private EditorState _state = EditorState.Idle;
    private HitboxData? _selectedHitbox;
    private Vector2 _dragStart;
    private float[]? _dragStartRect;

    /// <summary>Current editor state.</summary>
    public EditorState State => _state;

    /// <summary>The currently selected hitbox in editor mode.</summary>
    public HitboxData? SelectedHitbox => _selectedHitbox;

    /// <summary>Select a hitbox for editing.</summary>
    public void Select(HitboxData? hitbox)
    {
        _selectedHitbox = hitbox;
        _state = hitbox is not null ? EditorState.Hovering : EditorState.Idle;
    }

    /// <summary>Begin dragging a hitbox.</summary>
    public void BeginDrag(HitboxData hitbox, Vector2 mousePos)
    {
        _selectedHitbox = hitbox;
        _dragStart = mousePos;
        _dragStartRect = (float[])hitbox.Rect.Clone();
        _state = EditorState.Dragging;
    }

    /// <summary>Begin resizing a hitbox from a corner handle.</summary>
    public void BeginResize(HitboxData hitbox, Vector2 mousePos, int cornerIndex)
    {
        _selectedHitbox = hitbox;
        _dragStart = mousePos;
        _dragStartRect = (float[])hitbox.Rect.Clone();
        _state = EditorState.Resizing;
    }

    /// <summary>Update drag/resize with current mouse position.</summary>
    public void UpdateDrag(Vector2 mousePos, Vector2 ppu)
    {
        if (_selectedHitbox is null || _state is not (EditorState.Dragging or EditorState.Resizing))
            return;

        var delta = (mousePos - _dragStart) / ppu;

        if (_state == EditorState.Dragging && _dragStartRect is not null)
        {
            // Move the hitbox.
            _selectedHitbox.Rect[0] = _dragStartRect[0] + delta.X;
            _selectedHitbox.Rect[1] = _dragStartRect[1] + delta.Y;
        }
        // Resize logic would go here for corner handles.
    }

    /// <summary>End drag/resize operation.</summary>
    public void EndDrag()
    {
        _state = _selectedHitbox is not null ? EditorState.Hovering : EditorState.Idle;
    }

    /// <summary>Deselect current hitbox and reset state.</summary>
    public void Deselect()
    {
        _selectedHitbox = null;
        _state = EditorState.Idle;
    }
}
