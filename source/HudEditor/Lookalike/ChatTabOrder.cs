using System.Text.Json;

namespace HudEditor.Lookalike;

/// <summary>
/// The order of the chat's tab names: UI Suite's chat box's (its tabs as the player arranged them, in UI Suite's
/// settings file, chat-box.json next to this plugin's settings), else UI Suite's default. The game-look chat copy's tabs
/// and the names written on the game's own blank tabs both follow it, so all three chats read the same.
/// </summary>
internal sealed class ChatTabOrder
{
    /// <summary>UI Suite's chat box tabs, in the order its TabOrder numbers them (ChatboxReplacer.Plugin.Tabs), which is
    /// also its default order.</summary>
    internal static readonly string[] UiSuiteTabs = { "All", "Area", "Party", "World", "Tell", "System" };

    private readonly string? _file;
    private double _nextRead = double.MinValue;
    private int[] _order;

    /// <param name="configDirectory">This plugin's settings folder (pluginConfigs/HudEditor).</param>
    public ChatTabOrder(string configDirectory)
    {
        var root = Path.GetDirectoryName(configDirectory.TrimEnd('/', '\\'));
        _file = root == null ? null : Path.Combine(root, "UiSuite", "chat-box.json");
        _order = Order(null);
    }

    /// <summary>The game chat's tabs (<see cref="GameChatCopy.Tabs"/> indices) in UI Suite's order; read again every
    /// few seconds.</summary>
    public int[] Get(double now)
    {
        if (now < _nextRead)
            return _order;
        _nextRead = now + 3;
        int[]? saved = null;
        try
        {
            if (_file != null && File.Exists(_file))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_file));
                if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("TabOrder", out var t)
                    && t.ValueKind == JsonValueKind.Array)
                    saved = t.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out _))
                        .Select(e => e.GetInt32()).ToArray();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return _order;   // keep the last one
        }
        _order = Order(saved);
        return _order;
    }

    /// <summary>UI Suite's order (its tab numbers; null: its default) as indices of the game chat's tabs; tabs UI Suite
    /// doesn't list go last, in the game's order.</summary>
    internal static int[] Order(int[]? uiSuiteOrder)
    {
        var names = (uiSuiteOrder ?? Enumerable.Range(0, UiSuiteTabs.Length).ToArray())
            .Where(i => i >= 0 && i < UiSuiteTabs.Length).Distinct().Select(i => UiSuiteTabs[i]);
        var order = new List<int>();
        foreach (var n in names)
        {
            var i = Array.IndexOf(GameChatCopy.Tabs, n);
            if (i >= 0 && !order.Contains(i))
                order.Add(i);
        }
        order.AddRange(Enumerable.Range(0, GameChatCopy.Tabs.Length).Where(i => !order.Contains(i)));
        return order.ToArray();
    }
}
