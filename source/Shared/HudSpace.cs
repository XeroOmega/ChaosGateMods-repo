using System.Numerics;
using System.Runtime.CompilerServices;
using ChaosGate;

namespace XeroMods;

/// <summary>
/// Where a point of the game's own HUD (4096 x 3584 units) is on screen, for boxes over things the game draws itself
/// (the game never says where its menu is, so a place measured once in HUD units is turned into pixels by rule).
///
/// - Without Fragment Ultrawide the HUD covers the game's picture: 16:9, the 4:3 picture with bars, or stretched.
/// - With Fragment Ultrawide (window wider than 16:9) the HUD is drawn in a 16:9 strip squeezed by
///   k = (16/9) / (window aspect), and each HUD piece is put flush left, in the centre or flush right
///   (ChaosGate overlay ultrawide.cpp: x' = x * k + base, base = 0 / 2048 (1 - k) / 4096 (1 - k)).
///   Y is not changed.
/// </summary>
internal static class HudSpace
{
    public const float Width = 4096f, Height = 3584f;

    /// <summary>Which edge a HUD piece keeps with Fragment Ultrawide: -1 left, 0 centre, 1 right.</summary>
    public enum Side { Left = -1, Centre = 0, Right = 1 }

    private static bool _noFramework;

    /// <summary>The HUD's area on screen (window pixels) and the ultrawide squeeze (1 when off).</summary>
    public static (Vector2 Pos, Vector2 Size, float K) Area(GameInfo game)
    {
        if (!_noFramework)
        {
            try
            {
                var (pos, size, wide) = FromFramework();
                if (size.X > 0 && size.Y > 0)
                {
                    var k = wide && size.X * 9f > size.Y * 16f * 1.01f ? 16f * size.Y / (9f * size.X) : 1f;
                    return (pos, size, k);
                }
            }
            catch (Exception ex) when (ex is TypeLoadException or MissingMethodException or MissingMemberException)
            {
                // ChaosGate before 0.8.37: no HudLayout.ScreenArea; the CRT picture is the HUD's area.
                _noFramework = true;
            }
        }
        var crt = game.Crt;
        return crt.Available && crt.PictureSize.X > 0 && crt.PictureSize.Y > 0
            ? (crt.PicturePos, crt.PictureSize, 1f)
            : (Vector2.Zero, Ui.DisplaySize, 1f);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Vector2 Pos, Vector2 Size, bool Wide) FromFramework()
    {
        var (pos, size) = HudLayout.ScreenArea;
        return (pos, size, HudLayout.UltrawideActive);
    }

    /// <summary>A HUD point in window pixels.</summary>
    public static Vector2 ToScreen((Vector2 Pos, Vector2 Size, float K) area, float x, float y, Side side)
    {
        var (pos, size, k) = area;
        var baseX = ((int)side + 1) * 2048f * (1f - k);
        return pos + new Vector2((x * k + baseX) / Width * size.X, y / Height * size.Y);
    }

    public static Side ParseSide(int v) => v < 0 ? Side.Left : v > 0 ? Side.Right : Side.Centre;
}
