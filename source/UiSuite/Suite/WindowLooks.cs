using System.Numerics;
using ChaosGate;

namespace UiSuite;

/// <summary>One window's own look: its frame (or the one chosen for all windows), the frame's size, how far the frame
/// sits outside (+) or inside (-) the window's edge, and its text size.</summary>
public sealed class WindowLook
{
    /// <summary>-2 = the frame chosen for all windows, -1 = Default (the window's own look), else a frame.</summary>
    public int Frame { get; set; } = -2;
    /// <summary>The frame's edge in pixels at 1080 lines; 0 = the size chosen for all windows.</summary>
    public float FrameSize { get; set; }
    /// <summary>Pixels at 1080 lines: + moves the frame out from the window's edge, - in.</summary>
    public float Offset { get; set; }
    /// <summary>Text size, 1 = as before.</summary>
    public float Text { get; set; } = 1f;

    internal bool IsPlain => Frame == -2 && FrameSize <= 0 && Offset == 0 && Text == 1f;
}

/// <summary>
/// Every UI Suite window's own frame and text size, set in UI Suite's settings (Windows) or from the window itself: while
/// the Insert menu is open, each window that takes the mouse shows a small button at its top right that opens the same
/// settings for that window.
/// </summary>
internal static class WindowLooks
{
    public sealed record Known(string Key, string Name, bool HasFrame);

    public static readonly Known[] All =
    {
        new("chat", "Chat box", true),
        new("chat-tab", "Pulled-out chat tabs", true),
        new("picker", "Shortcut Picker", true),
        new("skillbar", "Skill bar", false),
        new("status", "Status effects", false),
        new("menu", "Main menu", true),
        new("submenu", "Menu sub-menus", true),
        new("screens", "Menu screens (Skills, Items, Status...)", true),
        new("pages", "Menu pages (Social, Card, Member Address)", true),
    };

    private static readonly WindowLook Plain = new();

    /// <summary>The saved looks (suite.json Windows), by key.</summary>
    public static Dictionary<string, WindowLook> Map { get; set; } = new();

    /// <summary>Set by the suite each frame: the Insert menu is open, so the windows show their look button.</summary>
    public static bool Editing { get; set; }

    /// <summary>Called when a look changed (the suite saves).</summary>
    public static Action? Changed { get; set; }

    public static WindowLook Get(string key) => Map.TryGetValue(key, out var l) ? l : Plain;

    /// <summary>The window's text size, 1 = as before.</summary>
    public static float Text(string key)
    {
        var t = Get(key).Text;
        return float.IsFinite(t) ? Math.Clamp(t, 0.5f, 2.5f) : 1f;
    }

    public static int FrameOf(string key)
    {
        var f = Get(key).Frame;
        return f == -2 ? WindowFrames.Chosen : f;
    }

    public static float SizeOf(string key)
    {
        var s = Get(key).FrameSize;
        return s > 0 && float.IsFinite(s) ? Math.Clamp(s, 4f, 60f) : WindowFrames.Thickness;
    }

    public static float OffsetOf(string key)
    {
        var o = Get(key).Offset;
        return float.IsFinite(o) ? Math.Clamp(o, -40f, 40f) : 0f;
    }

    private static WindowLook Edit(string key)
    {
        if (!Map.TryGetValue(key, out var l))
            Map[key] = l = new WindowLook();
        return l;
    }

    public static void Normalize()
    {
        Map ??= new();
        foreach (var k in Map.Where(p => p.Value == null || p.Value.IsPlain).Select(p => p.Key).ToList())
            Map.Remove(k);
    }

    /// <summary>The controls for one window. True when something changed.</summary>
    public static bool DrawEditor(Known w)
    {
        var l = Get(w.Key);
        var changed = false;
        Ui.PushId("look-" + w.Key);
        if (w.HasFrame)
        {
            var n = WindowFrame.All.Length;
            var names = new string[n + 2];
            names[0] = "Same as all windows";
            names[1] = "Default (no frame)";
            for (var i = 0; i < n; i++)
                names[i + 2] = WindowFrame.All[i].Name;
            var pick = Math.Clamp(l.Frame + 2, 0, n + 1);
            Ui.SetNextItemWidth(220);
            if (Ui.Combo("Frame", ref pick, names))
            {
                Edit(w.Key).Frame = pick - 2;
                changed = true;
            }
            Ui.SameLine();
            if (Ui.SmallButton("<"))
            {
                Edit(w.Key).Frame = l.Frame <= -2 ? n - 1 : l.Frame - 1;
                changed = true;
            }
            Ui.SameLine();
            if (Ui.SmallButton(">"))
            {
                Edit(w.Key).Frame = l.Frame >= n - 1 ? -2 : l.Frame + 1;
                changed = true;
            }
            var size = l.FrameSize > 0 ? l.FrameSize : WindowFrames.Thickness;
            Ui.SetNextItemWidth(220);
            if (Ui.SliderFloat("Frame size", ref size, 4f, 60f, l.FrameSize > 0 ? "%.0f px" : "%.0f px (as all)"))
            {
                Edit(w.Key).FrameSize = size;
                changed = true;
            }
            if (Ui.IsItemHovered())
                Ui.SetTooltip("How thick this window's frame is. Smaller if it covers the window's text, bigger if it looks thin.");
            var off = l.Offset;
            Ui.SetNextItemWidth(220);
            if (Ui.SliderFloat("Frame position", ref off, -40f, 40f, "%+.0f px"))
            {
                Edit(w.Key).Offset = off;
                changed = true;
            }
            if (Ui.IsItemHovered())
                Ui.SetTooltip("Moves this window's frame out from its edge (+) or in (-), to fix a frame that covers the window's content or sits too far in.");
        }
        var text = l.Text;
        Ui.SetNextItemWidth(220);
        if (Ui.SliderFloat("Text size", ref text, 0.5f, 2.5f, "%.2fx"))
        {
            Edit(w.Key).Text = MathF.Round(text * 20f) / 20f;
            changed = true;
        }
        if (!l.IsPlain)
        {
            Ui.SameLine();
            if (Ui.SmallButton("Reset"))
            {
                Map.Remove(w.Key);
                changed = true;
            }
        }
        Ui.PopId();
        if (changed)
        {
            Normalize();
            Changed?.Invoke();
        }
        return changed;
    }

    /// <summary>The settings' list: every window with its own frame and text size.</summary>
    public static bool DrawSettings()
    {
        var changed = false;
        foreach (var w in All)
        {
            var l = Get(w.Key);
            Ui.PushId("lookhdr-" + w.Key);
            if (Ui.TreeNode(w.Name + (l.IsPlain ? "" : "  (own look)")))
            {
                changed |= DrawEditor(w);
                Ui.TreePop();
            }
            Ui.PopId();
        }
        return changed;
    }

    /// <summary>Inside a window's Begin/End: while the Insert menu is open, a small button at the window's top right that
    /// opens this window's frame and text settings.</summary>
    public static void LookButton(string key, float rightPad = 8f)
    {
        if (!Editing || All.FirstOrDefault(w => w.Key == key) is not { } w)
            return;
        var keep = Ui.CursorScreenPos;
        var bw = Ui.CalcTextSize("Look").X + 12;
        Ui.CursorScreenPos = Ui.WindowPos + new Vector2(Ui.WindowSize.X - bw - rightPad, 4);
        if (Ui.SmallButton("Look##look-" + key))
            Ui.OpenPopup("lookpop-" + key);
        if (Ui.IsItemHovered())
            Ui.SetTooltip(w.Name + ": frame, frame size and position, text size");
        if (Ui.BeginPopup("lookpop-" + key))
        {
            Ui.Text(w.Name);
            Ui.Separator();
            DrawEditor(w);
            Ui.EndPopup();
        }
        Ui.CursorScreenPos = keep;
    }
}
