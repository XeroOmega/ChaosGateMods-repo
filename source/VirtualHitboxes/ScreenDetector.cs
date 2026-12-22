namespace VirtualHitboxes;

/// <summary>
/// Detects which game screen is currently active. Uses AppDomain IPC to query
/// UiSuite/UiMenu for the current screen, and falls back to heuristic detection.
/// </summary>
public sealed class ScreenDetector
{
    /// <summary>Main menu screen.</summary>
    public const string MainMenu = "MainMenu";

    /// <summary>Sub-menu (configuration, options, etc.).</summary>
    public const string SubMenu = "SubMenu";

    /// <summary>Skills screen.</summary>
    public const string Skills = "Skills";

    /// <summary>Items screen.</summary>
    public const string Items = "Items";

    /// <summary>Key Items screen.</summary>
    public const string KeyItems = "KeyItems";

    /// <summary>Discard screen.</summary>
    public const string Discard = "Discard";

    /// <summary>Status screen.</summary>
    public const string Status = "Status";

    /// <summary>Equipment screen.</summary>
    public const string Equipment = "Equipment";

    /// <summary>Card screen.</summary>
    public const string Card = "Card";

    /// <summary>Member Address screen.</summary>
    public const string MemberAddress = "MemberAddress";

    /// <summary>Companion-mod-published screen (dynamic).</summary>
    public const string Companion = "Companion";

    private string _currentScreen = "";
    private double _lastProbeTime;

    /// <summary>The currently detected screen identifier.</summary>
    public string CurrentScreen => _currentScreen;

    /// <summary>Whether a known menu/screen is currently open.</summary>
    public bool IsMenuOpen => !string.IsNullOrEmpty(_currentScreen);

    /// <summary>
    /// Probe for the current screen. Call this each update frame.
    /// </summary>
    public void Probe(double gameTime)
    {
        // Throttle IPC probes to once per second.
        if (gameTime < _lastProbeTime + 1)
            return;
        _lastProbeTime = gameTime;

        var screen = "";

        // Try AppDomain IPC: UiMenu publishes the current screen id.
        screen = TryIpcScreen();

        // Try the menu open flag.
        if (string.IsNullOrEmpty(screen))
        {
            if (TryIpcMenuOpen())
                screen = MainMenu;
        }

        _currentScreen = screen;
    }

    private string TryIpcScreen()
    {
        try
        {
            // UiSuite/UiMenu may publish the current screen under this key.
            var data = AppDomain.CurrentDomain.GetData("UiMenu.Screen");
            if (data is string screen && !string.IsNullOrEmpty(screen))
                return screen;

            // Alternative: screen id as an integer.
            data = AppDomain.CurrentDomain.GetData("UiMenu.ScreenId");
            if (data is int id)
                return ScreenIdToString(id);
        }
        catch
        {
        }
        return "";
    }

    private bool TryIpcMenuOpen()
    {
        try
        {
            var data = AppDomain.CurrentDomain.GetData("UiMenu.MenuOpen");
            if (data is bool open)
                return open;
            if (data is Func<bool> func)
                return func();
        }
        catch
        {
        }
        return false;
    }

    private static string ScreenIdToString(int id)
    {
        return id switch
        {
            0 => MainMenu,
            1 => SubMenu,
            2 => Skills,
            3 => Items,
            4 => KeyItems,
            5 => Discard,
            6 => Status,
            7 => Equipment,
            8 => Card,
            9 => MemberAddress,
            _ => "",
        };
    }

    /// <summary>
    /// Check if a companion mod has published a screen for hitbox detection.
    /// Companion mods register under "VirtualHitboxes.Screens" as a string[].
    /// </summary>
    public string[]? GetCompanionScreens()
    {
        try
        {
            return AppDomain.CurrentDomain.GetData("VirtualHitboxes.Screens") as string[];
        }
        catch
        {
            return null;
        }
    }
}
