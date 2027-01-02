using System.Runtime.InteropServices;

namespace MouseLook;

/// <summary>The Windows calls the mod uses. Under Wine and Proton they are Wine's own, so nothing here needs X11
/// access, uinput or root: Wine reads the mouse and keyboard the way it does for any game.</summary>
internal static unsafe partial class Win32
{
    /// <summary>dwExtraInfo of every key this mod presses, so its own presses are told apart from the player's.</summary>
    public const nuint Tag = 0x4D4C4B31; // "MLK1"

    public const uint WM_SETCURSOR = 0x0020, WM_ACTIVATEAPP = 0x001C, WM_KILLFOCUS = 0x0008, WM_INPUT = 0x00FF;
    public const uint WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    public const uint WM_MOUSEFIRST = 0x0200, WM_MOUSEWHEEL = 0x020A, WM_XBUTTONDOWN = 0x020B, WM_MOUSELAST = 0x020E;

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct INPUT
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Vk;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public uint Flags;
        [FieldOffset(16)] public uint Time;
        [FieldOffset(24)] public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE
    {
        public ushort UsagePage, Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [LibraryImport("user32.dll")] private static partial uint SendInput(uint count, INPUT* inputs, int size);
    [LibraryImport("user32.dll")] private static partial uint MapVirtualKeyW(uint code, uint type);
    [LibraryImport("user32.dll")] public static partial nuint GetMessageExtraInfo();
    [LibraryImport("user32.dll")] public static partial short GetKeyState(int vk);
    [LibraryImport("user32.dll")] private static partial uint GetRawInputData(nint raw, uint command, void* data, uint* size, uint headerSize);
    [LibraryImport("user32.dll", SetLastError = true)] private static partial int RegisterRawInputDevices(RAWINPUTDEVICE* devices, uint count, uint size);
    [LibraryImport("user32.dll")] private static partial uint GetRegisteredRawInputDevices(RAWINPUTDEVICE* devices, uint* count, uint size);
    [LibraryImport("user32.dll")] public static partial nint SetCursor(nint cursor);
    [LibraryImport("user32.dll")] public static partial int ShowCursor([MarshalAs(UnmanagedType.Bool)] bool show);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool PostMessageW(nint hwnd, uint msg, nuint w, nint l);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool ClipCursor(RECT* rect);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetClientRect(nint hwnd, out RECT rect);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool ClientToScreen(nint hwnd, ref POINT point);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetCursorPos(out POINT point);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool SetCursorPos(int x, int y);

    /// <summary>A real key press or release by scan code (the game reads some keys from the keyboard itself, so a
    /// posted message isn't enough), tagged as this mod's.</summary>
    public static bool SendKey(int vk, bool down)
    {
        var scan = (ushort)MapVirtualKeyW((uint)vk, 0);
        if (scan == 0)
            return false;
        var input = new INPUT { Type = 1, Scan = scan, Flags = 0x0008u | (down ? 0u : 0x0002u), ExtraInfo = Tag };
        return SendInput(1, &input, sizeof(INPUT)) == 1;
    }

    /// <summary>A relative mouse move from WM_INPUT (lParam); false for anything else (keyboard, absolute moves from a
    /// tablet or a remote desktop, or injected moves with no device).</summary>
    public static bool RawMouse(nint lParam, out int dx, out int dy, out ushort buttonFlags, out short wheel)
    {
        dx = dy = 0;
        buttonFlags = 0;
        wheel = 0;
        // RAWINPUTHEADER (24 bytes on x64) + RAWMOUSE (24 bytes).
        var buf = stackalloc byte[64];
        uint size = 64;
        if (GetRawInputData(lParam, 0x10000003 /* RID_INPUT */, buf, &size, 24) == uint.MaxValue || size < 48)
            return false;
        if (*(uint*)buf != 0 /* RIM_TYPEMOUSE */ || *(nint*)(buf + 8) == 0)
            return false;
        var m = buf + 24;
        var flags = *(ushort*)m;
        buttonFlags = *(ushort*)(m + 4);
        wheel = *(short*)(m + 6);
        if ((flags & 1) != 0) // MOUSE_MOVE_ABSOLUTE
            return buttonFlags != 0;
        dx = *(int*)(m + 12);
        dy = *(int*)(m + 16);
        return true;
    }

    /// <summary>How the process takes the mouse as raw input now: not at all, with legacy messages, or with
    /// RIDEV_NOLEGACY (then no WM_LBUTTONDOWN or WM_MOUSEWHEEL arrive and the buttons come from WM_INPUT).</summary>
    public static (bool Registered, bool NoLegacy) MouseRegistration()
    {
        var list = stackalloc RAWINPUTDEVICE[16];
        uint count = 16;
        var n = GetRegisteredRawInputDevices(list, &count, (uint)sizeof(RAWINPUTDEVICE));
        if (n == uint.MaxValue)
            return (false, false);
        for (var i = 0; i < n; i++)
            if (list[i].UsagePage == 1 && list[i].Usage == 2)
                return (true, (list[i].Flags & 0x30) == 0x30);
        return (false, false);
    }

    /// <summary>Asks for raw mouse input to the game window (legacy messages stay). Call on the window's thread.</summary>
    public static bool RegisterMouse(nint hwnd)
    {
        var d = new RAWINPUTDEVICE { UsagePage = 1, Usage = 2, Flags = 0, Target = hwnd };
        return RegisterRawInputDevices(&d, 1, (uint)sizeof(RAWINPUTDEVICE)) != 0;
    }

    public static void UnregisterMouse()
    {
        var d = new RAWINPUTDEVICE { UsagePage = 1, Usage = 2, Flags = 0x1 /* RIDEV_REMOVE */, Target = 0 };
        RegisterRawInputDevices(&d, 1, (uint)sizeof(RAWINPUTDEVICE));
    }

    /// <summary>The middle of the game window's picture, in screen pixels, and its size.</summary>
    public static bool WindowCentre(nint hwnd, out POINT centre, out POINT size)
    {
        centre = size = default;
        if (hwnd == 0 || !GetClientRect(hwnd, out var r) || r.Right - r.Left < 8 || r.Bottom - r.Top < 8)
            return false;
        size = new POINT { X = r.Right - r.Left, Y = r.Bottom - r.Top };
        centre = new POINT { X = size.X / 2, Y = size.Y / 2 };
        return ClientToScreen(hwnd, ref centre);
    }

    public static void Clip(POINT centre, int halfW, int halfH)
    {
        var r = new RECT { Left = centre.X - halfW, Top = centre.Y - halfH, Right = centre.X + halfW, Bottom = centre.Y + halfH };
        ClipCursor(&r);
    }

    public static void Unclip() => ClipCursor(null);

    [LibraryImport("user32.dll")] private static partial int GetClipCursor(RECT* rect);

    /// <summary>Whether the pointer is still held in the rect <see cref="Clip"/> set (Wine or the game may drop it).</summary>
    public static bool Clipped(POINT centre, int halfW, int halfH)
    {
        RECT r;
        return GetClipCursor(&r) != 0 && r.Left == centre.X - halfW && r.Top == centre.Y - halfH
               && r.Right == centre.X + halfW && r.Bottom == centre.Y + halfH;
    }
}
