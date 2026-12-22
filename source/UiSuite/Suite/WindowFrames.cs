using System.Numerics;
using ChaosGate;
using SkillBar;

namespace UiSuite;

/// <summary>
/// The chosen window frame, drawn round UI Suite's windows (chat box, Shortcut Picker, status effects box) and, through
/// AppDomain "UiSuite.WindowFrame.Draw", UI Menu's. Nine pieces: the corners keep their shape, the plain stretch of each
/// side stretches or shrinks with the window; on a window too small for the corners the whole frame shrinks to fit.
/// Default (-1) draws nothing, so every window keeps its own look.
/// </summary>
internal static class WindowFrames
{
    /// <summary>(min, max, alpha) → true when a frame was drawn (the caller can leave out its own edge).</summary>
    public const string DrawKey = "UiSuite.WindowFrame.Draw";

    private static FrameTextures? _tex;
    private static readonly Func<Vector2, Vector2, float, bool> Api = (min, max, alpha) => Draw(min, max, alpha);

    /// <summary>-1 = Default (no frame).</summary>
    public static int Chosen { get; set; } = -1;

    /// <summary>The frame's edge, in pixels at 1080 lines.</summary>
    public static float Thickness { get; set; } = 12f;

    public static bool On => Chosen >= 0 && Chosen < WindowFrame.All.Length;

    public static void Start(Action<string> log)
    {
        _tex = new FrameTextures(m => log("[Window frame] " + m), "windows/", WindowFrame.All.Select(f => f.File).ToArray());
        AppDomain.CurrentDomain.SetData(DrawKey, Api);
    }

    public static void Stop()
    {
        if (ReferenceEquals(AppDomain.CurrentDomain.GetData(DrawKey), Api))
            AppDomain.CurrentDomain.SetData(DrawKey, null);
        _tex?.Dispose();
        _tex = null;
    }

    /// <summary>Draws the chosen frame on the inside edge of the rectangle, into the current window. False for Default or
    /// while the picture loads.</summary>
    public static bool Draw(Vector2 min, Vector2 max, float alpha = 1f, bool foreground = false)
    {
        if (!On || _tex?.Get(Chosen) is not { } tex)
            return false;
        var screen = Ui.DisplaySize.Y > 0 ? Ui.DisplaySize.Y / 1080f : 1f;
        Draw(WindowFrame.All[Chosen], tex, min, max, Thickness * screen, new Vector4(1, 1, 1, Math.Clamp(alpha, 0, 1)), foreground);
        return true;
    }

    /// <summary>This window's frame is on (its own choice, or the one for all windows).</summary>
    public static bool OnFor(string key) => WindowLooks.FrameOf(key) is var f && f >= 0 && f < WindowFrame.All.Length;

    /// <summary>Draws this window's frame (its own choice, size and position from <see cref="WindowLooks"/>). A frame
    /// moved out past the window's edge is drawn over the window's clip, on the foreground. False when none is drawn.</summary>
    public static bool Draw(string key, Vector2 min, Vector2 max, float alpha = 1f, bool foreground = false)
    {
        var f = WindowLooks.FrameOf(key);
        if (f < 0 || f >= WindowFrame.All.Length || _tex?.Get(f) is not { } tex)
            return false;
        var screen = Ui.DisplaySize.Y > 0 ? Ui.DisplaySize.Y / 1080f : 1f;
        var off = WindowLooks.OffsetOf(key) * screen;
        if (off != 0)
        {
            min -= new Vector2(off, off);
            max += new Vector2(off, off);
        }
        Draw(WindowFrame.All[f], tex, min, max, WindowLooks.SizeOf(key) * screen, new Vector4(1, 1, 1, Math.Clamp(alpha, 0, 1)), foreground || off > 0);
        return true;
    }

    /// <summary>The frame as nine pieces with an edge of <paramref name="edge"/> pixels.</summary>
    internal static void Draw(WindowFrame f, GameTexture tex, Vector2 min, Vector2 max, float edge, Vector4 tint, bool foreground = false)
    {
        var size = max - min;
        if (size.X < 2 || size.Y < 2)
            return;
        float left = f.Sx0, right = f.W - f.Sx1, top = f.Sy0, bottom = f.H - f.Sy1;
        var k = edge / Math.Max(1, f.Edge);
        k = Math.Min(k, size.X / (left + right));
        k = Math.Min(k, size.Y / (top + bottom));
        float[] xs = { 0, f.Sx0, f.Sx1, f.W };
        float[] ys = { 0, f.Sy0, f.Sy1, f.H };
        // Piece edges on whole pixels, so neighbouring pieces meet without a filtered seam between them.
        min = new Vector2(MathF.Round(min.X), MathF.Round(min.Y));
        max = new Vector2(MathF.Round(max.X), MathF.Round(max.Y));
        float[] sx = { min.X, MathF.Round(min.X + left * k), MathF.Round(max.X - right * k), max.X };
        float[] sy = { min.Y, MathF.Round(min.Y + top * k), MathF.Round(max.Y - bottom * k), max.Y };
        for (var r = 0; r < 3; r++)
            for (var c = 0; c < 3; c++)
            {
                if (r == 1 && c == 1)
                    continue; // the clear middle
                if (xs[c + 1] <= xs[c] || ys[r + 1] <= ys[r] || sx[c + 1] <= sx[c] || sy[r + 1] <= sy[r])
                    continue;
                ChaosGate.Draw.Image(tex, new Vector2(sx[c], sy[r]), new Vector2(sx[c + 1], sy[r + 1]),
                    new Vector2(xs[c] / f.W, ys[r] / f.H), new Vector2(xs[c + 1] / f.W, ys[r + 1] / f.H), tint, foreground);
            }
    }

    /// <summary>The settings' chooser: Default or one of the frames, the edge size and a picture of the chosen one.
    /// True when something changed.</summary>
    public static bool DrawSetting()
    {
        var changed = false;
        var n = WindowFrame.All.Length;
        var names = new string[n + 1];
        names[0] = "Default";
        for (var i = 0; i < n; i++)
            names[i + 1] = WindowFrame.All[i].Name;
        var pick = Chosen + 1;
        Ui.SetNextItemWidth(220);
        if (Ui.Combo("Window frame", ref pick, names))
        {
            Chosen = pick - 1;
            changed = true;
        }
        if (Ui.IsItemHovered())
            Ui.SetTooltip("A frame round every custom window: the chat box, the Shortcut Picker, the status effects box and the main menu's windows. It stretches or shrinks to fit each one. Default keeps each window's own look.");
        Ui.SameLine();
        if (Ui.SmallButton("<##wframe"))
        {
            Chosen = Chosen <= -1 ? n - 1 : Chosen - 1;
            changed = true;
        }
        Ui.SameLine();
        if (Ui.SmallButton(">##wframe"))
        {
            Chosen = Chosen >= n - 1 ? -1 : Chosen + 1;
            changed = true;
        }
        if (!On)
            return changed;
        var t = Thickness;
        Ui.SetNextItemWidth(220);
        if (Ui.SliderFloat("Frame size", ref t, 6f, 30f, "%.0f px"))
        {
            Thickness = t;
            changed = true;
        }
        // Two shapes, wide and tall, so the stretch shows.
        var at = Ui.CursorScreenPos;
        var wide = new Vector2(300, 130);
        var tall = new Vector2(120, 130);
        Ui.Dummy(new Vector2(wide.X + 12 + tall.X, wide.Y));
        if (_tex?.Get(Chosen) is { } tex)
        {
            var f = WindowFrame.All[Chosen];
            var back = new Vector4(0.06f, 0.07f, 0.1f, 0.85f);
            ChaosGate.Draw.RectFilled(at, at + wide, back, 0);
            Draw(f, tex, at, at + wide, Thickness, Vector4.One);
            var t0 = at + new Vector2(wide.X + 12, 0);
            ChaosGate.Draw.RectFilled(t0, t0 + tall, back, 0);
            Draw(f, tex, t0, t0 + tall, Thickness, Vector4.One);
        }
        else
            Ui.TextDisabled("loading...");
        return changed;
    }
}
