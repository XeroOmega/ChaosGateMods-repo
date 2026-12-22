using System.Numerics;

namespace VirtualHitboxes;

/// <summary>
/// Generates virtual hitboxes for known game screens. Coordinates are in game HUD space.
/// Auto-detection uses known positions from the game's rendering patterns.
/// </summary>
public sealed class HitboxGenerator
{
    /// <summary>Generate hitboxes for the main menu screen.</summary>
    public static List<HitboxData> GenerateMainMenu(int hudWidth, int hudHeight)
    {
        var hits = new List<HitboxData>();
        var scale = Math.Min(hudWidth / 1920f, hudHeight / 1080f);

        // Typical main menu buttons (positions approximate for 1920x1080, scaled).
        var buttons = new[]
        {
            ("Continue", 0.42f, 0.35f, 0.16f, 0.06f),
            ("New Game", 0.42f, 0.44f, 0.16f, 0.06f),
            ("Options", 0.42f, 0.53f, 0.16f, 0.06f),
            ("Quit", 0.42f, 0.62f, 0.16f, 0.06f),
        };

        foreach (var (label, rx, ry, rw, rh) in buttons)
        {
            hits.Add(new HitboxData
            {
                Id = $"MainMenu.{label}",
                Label = label,
                ParentWindow = ScreenDetector.MainMenu,
                Rect = new[]
                {
                    rx * hudWidth,
                    ry * hudHeight,
                    rw * hudWidth,
                    rh * hudHeight,
                },
                VkCode = 0, // Will be bound dynamically or via companion mod.
                TriggerMode = "SingleClick",
                AutoDetected = true,
            });
        }

        return hits;
    }

    /// <summary>Generate hitboxes for a list-based screen (Skills, Items, Key Items, Discard).</summary>
    public static List<HitboxData> GenerateListScreen(string screenId, string screenLabel,
        int hudWidth, int hudHeight, int listCount)
    {
        var hits = new List<HitboxData>();

        // List area: roughly center of screen.
        var listLeft = 0.25f * hudWidth;
        var listTop = 0.15f * hudHeight;
        var listWidth = 0.5f * hudWidth;
        var itemHeight = Math.Min(0.045f * hudHeight, 40f);
        var maxItems = Math.Min(listCount, 12);

        for (int i = 0; i < maxItems; i++)
        {
            hits.Add(new HitboxData
            {
                Id = $"{screenId}.Item{i}",
                Label = $"Entry {i + 1}",
                ParentWindow = screenId,
                Rect = new[]
                {
                    listLeft,
                    listTop + i * itemHeight,
                    listWidth,
                    itemHeight,
                },
                VkCode = 0,
                TriggerMode = "SingleClick",
                AutoDetected = true,
            });
        }

        // Navigation buttons.
        var navButtons = new[]
        {
            ("Tab Left", 0.15f, 0.50f, 0.08f, 0.06f),
            ("Tab Right", 0.77f, 0.50f, 0.08f, 0.06f),
            ("Select", 0.40f, 0.85f, 0.20f, 0.06f),
        };

        foreach (var (label, rx, ry, rw, rh) in navButtons)
        {
            hits.Add(new HitboxData
            {
                Id = $"{screenId}.{label.Replace(" ", "")}",
                Label = label,
                ParentWindow = screenId,
                Rect = new[] { rx * hudWidth, ry * hudHeight, rw * hudWidth, rh * hudHeight },
                VkCode = 0,
                TriggerMode = "SingleClick",
                AutoDetected = true,
            });
        }

        return hits;
    }

    /// <summary>Generate hitboxes for the status/equipment screens.</summary>
    public static List<HitboxData> GenerateStatusScreen(string screenId, int hudWidth, int hudHeight)
    {
        var hits = new List<HitboxData>();

        // Status screen: character info panel, stat bars, equipment slots.
        var slots = new[]
        {
            ("Head", 0.15f, 0.20f, 0.12f, 0.08f),
            ("Body", 0.15f, 0.30f, 0.12f, 0.08f),
            ("Hands", 0.15f, 0.40f, 0.12f, 0.08f),
            ("Feet", 0.15f, 0.50f, 0.12f, 0.08f),
            ("Accessory1", 0.70f, 0.20f, 0.12f, 0.08f),
            ("Accessory2", 0.70f, 0.30f, 0.12f, 0.08f),
        };

        foreach (var (label, rx, ry, rw, rh) in slots)
        {
            hits.Add(new HitboxData
            {
                Id = $"{screenId}.{label}",
                Label = label,
                ParentWindow = screenId,
                Rect = new[] { rx * hudWidth, ry * hudHeight, rw * hudWidth, rh * hudHeight },
                VkCode = 0,
                TriggerMode = "SingleClick",
                AutoDetected = true,
            });
        }

        return hits;
    }

    /// <summary>Generate hitboxes for the sub-menu screen.</summary>
    public static List<HitboxData> GenerateSubMenu(int hudWidth, int hudHeight)
    {
        var hits = new List<HitboxData>();

        var buttons = new[]
        {
            ("Config", 0.35f, 0.30f, 0.30f, 0.06f),
            ("Options", 0.35f, 0.40f, 0.30f, 0.06f),
            ("Log", 0.35f, 0.50f, 0.30f, 0.06f),
            ("Save", 0.35f, 0.60f, 0.30f, 0.06f),
            ("Load", 0.35f, 0.70f, 0.30f, 0.06f),
            ("Back", 0.35f, 0.85f, 0.30f, 0.06f),
        };

        foreach (var (label, rx, ry, rw, rh) in buttons)
        {
            hits.Add(new HitboxData
            {
                Id = $"SubMenu.{label}",
                Label = label,
                ParentWindow = ScreenDetector.SubMenu,
                Rect = new[] { rx * hudWidth, ry * hudHeight, rw * hudWidth, rh * hudHeight },
                VkCode = 0,
                TriggerMode = "SingleClick",
                AutoDetected = true,
            });
        }

        return hits;
    }

    /// <summary>Generate hitboxes for the member address screen.</summary>
    public static List<HitboxData> GenerateMemberAddress(int hudWidth, int hudHeight)
    {
        return GenerateListScreen(ScreenDetector.MemberAddress, "Member Address",
            hudWidth, hudHeight, 8);
    }

    /// <summary>Generate hitboxes for the card screen.</summary>
    public static List<HitboxData> GenerateCardScreen(int hudWidth, int hudHeight)
    {
        var hits = new List<HitboxData>();

        // Card slots in a grid.
        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 4; col++)
            {
                hits.Add(new HitboxData
                {
                    Id = $"Card.Slot{row * 4 + col}",
                    Label = $"Card Slot {row * 4 + col + 1}",
                    ParentWindow = ScreenDetector.Card,
                    Rect = new[]
                    {
                        (0.2f + col * 0.18f) * hudWidth,
                        (0.2f + row * 0.2f) * hudHeight,
                        0.15f * hudWidth,
                        0.15f * hudHeight,
                    },
                    VkCode = 0,
                    TriggerMode = "SingleClick",
                    AutoDetected = true,
                });
            }
        }

        return hits;
    }

    /// <summary>
    /// Generate all hitboxes for the given screen. Returns empty list for unknown screens.
    /// </summary>
    public static List<HitboxData> GenerateForScreen(string screenId, int hudWidth, int hudHeight)
    {
        return screenId switch
        {
            ScreenDetector.MainMenu => GenerateMainMenu(hudWidth, hudHeight),
            ScreenDetector.SubMenu => GenerateSubMenu(hudWidth, hudHeight),
            ScreenDetector.Skills => GenerateListScreen(ScreenDetector.Skills, "Skills", hudWidth, hudHeight, 10),
            ScreenDetector.Items => GenerateListScreen(ScreenDetector.Items, "Items", hudWidth, hudHeight, 12),
            ScreenDetector.KeyItems => GenerateListScreen(ScreenDetector.KeyItems, "Key Items", hudWidth, hudHeight, 10),
            ScreenDetector.Discard => GenerateListScreen(ScreenDetector.Discard, "Discard", hudWidth, hudHeight, 10),
            ScreenDetector.Status => GenerateStatusScreen(ScreenDetector.Status, hudWidth, hudHeight),
            ScreenDetector.Equipment => GenerateStatusScreen(ScreenDetector.Equipment, hudWidth, hudHeight),
            ScreenDetector.Card => GenerateCardScreen(hudWidth, hudHeight),
            ScreenDetector.MemberAddress => GenerateMemberAddress(hudWidth, hudHeight),
            _ => new List<HitboxData>(),
        };
    }
}
