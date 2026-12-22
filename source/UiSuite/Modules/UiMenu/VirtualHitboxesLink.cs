using System.Collections.Concurrent;
using System.Numerics;
namespace VirtualHitboxes;
public static class VirtualHitboxesLink {
    static ConcurrentDictionary<string, object?[]> Boxes => AppDomain.CurrentDomain.GetData("VirtualHitboxes.ExtBoxes") as ConcurrentDictionary<string, object?[]> ?? Init();
    static ConcurrentDictionary<string, object?[]> Init() { var d = new ConcurrentDictionary<string, object?[]>(); AppDomain.CurrentDomain.SetData("VirtualHitboxes.ExtBoxes", d); return d; }
    static void Touch() => AppDomain.CurrentDomain.SetData("VirtualHitboxes.ExtRev", (AppDomain.CurrentDomain.GetData("VirtualHitboxes.ExtRev") is int r ? r : 0) + 1);
    public static bool Available => AppDomain.CurrentDomain.GetData("VirtualHitboxes.Probe") != null;
    public static void SetScreen(string s) { if (AppDomain.CurrentDomain.GetData("VirtualHitboxes.ExternalScreen") as string != s) { AppDomain.CurrentDomain.SetData("VirtualHitboxes.ExternalScreen", s); Touch(); } }
    public static void ClearAll() { Boxes.Clear(); AppDomain.CurrentDomain.SetData("VirtualHitboxes.ExternalScreen", null); Touch(); }
    public static void ClearScreen() {
        bool had = AppDomain.CurrentDomain.GetData("VirtualHitboxes.ExternalScreen") != null;
        AppDomain.CurrentDomain.SetData("VirtualHitboxes.ExternalScreen", null);
        foreach (var k in Boxes.Keys.Where(k => !k.StartsWith("*/")).ToList()) { Boxes.TryRemove(k, out _); had = true; }
        if (had) Touch();
    }
    public static void PublishHitbox(string sc, string id, string lbl, float x, float y, float w, float h, string? pw = null, int vk = 0, Action? cb = null) {
        var key = $"{sc}/{id}";
        bool isNew = !Boxes.ContainsKey(key);
        Boxes[key] = new object?[] { sc, id, lbl, x, y, w, h, pw ?? "", vk, cb, Environment.TickCount64 };
        if (isNew) Touch();
    }
    public static void RemoveHitbox(string sc, string id) { if (Boxes.TryRemove($"{sc}/{id}", out _)) Touch(); }
    public static bool IsEditorActive => AppDomain.CurrentDomain.GetData("VirtualHitboxes.EditorActive") is true;
    public static Vector4? MenuSkinHighlight => AppDomain.CurrentDomain.GetData("MenuSkin.Highlight") is float[] { Length: 4 } c ? new Vector4(c[0], c[1], c[2], c[3]) : null;
}
